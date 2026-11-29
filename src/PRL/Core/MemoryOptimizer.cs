using System;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

namespace PRL.Core
{
    /// <summary>
    /// PRL 自己的内存优化：压缩启动器工作集、回收托管堆；管理员模式下再清理
    /// Windows standby list。不会结束游戏或 Java 进程，也不会清空正在运行的游戏内存。
    /// </summary>
    public static class MemoryOptimizer
    {
        public class Result
        {
            public long BeforeMb { get; set; }
            public long AfterMb { get; set; }
            public long FreedMb => Math.Max(0, AfterMb - BeforeMb);
            public bool IsAdmin { get; set; }
            public bool PurgedStandby { get; set; }
            public bool TrimmedSelf { get; set; }
            public string Error { get; set; }
        }

        [StructLayout(LayoutKind.Sequential)]
        class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct LUID { public uint LowPart; public int HighPart; }

        [StructLayout(LayoutKind.Sequential)]
        struct LUID_AND_ATTRIBUTES { public LUID Luid; public uint Attributes; }

        [StructLayout(LayoutKind.Sequential)]
        struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID_AND_ATTRIBUTES Privileges;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        [DllImport("psapi.dll", SetLastError = true)]
        static extern bool EmptyWorkingSet(IntPtr hProcess);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr min, IntPtr max);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool LookupPrivilegeValue(string systemName, string name, out LUID luid);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool AdjustTokenPrivileges(IntPtr tokenHandle, bool disableAll, ref TOKEN_PRIVILEGES newState,
            uint bufferLength, IntPtr previousState, IntPtr returnLength);

        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr hObject);

        [DllImport("ntdll.dll")]
        static extern int NtSetSystemInformation(int infoClass, ref int info, int length);

        const uint TOKEN_ADJUST_PRIVILEGES = 0x20, TOKEN_QUERY = 0x8, SE_PRIVILEGE_ENABLED = 0x2;
        const int SystemMemoryListInformation = 0x50, MemoryPurgeStandbyList = 4;

        public static long AvailableMb()
        {
            try
            {
                var s = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
                if (!GlobalMemoryStatusEx(s)) return 0;
                return (long)(s.ullAvailPhys / 1024 / 1024);
            }
            catch { return 0; }
        }

        public static bool IsAdmin()
        {
            try
            {
                using (var id = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        /// <summary>aggressive=true 时才尝试清理系统 standby list（需要管理员）。</summary>
        public static Task<Result> OptimizeAsync(bool aggressive)
        {
            return Task.Run(() =>
            {
                var result = new Result { IsAdmin = IsAdmin() };
                try
                {
                    result.BeforeMb = AvailableMb();

                    // 1. 托管堆：LOH 也压一次，缓解长期运行后的碎片
                    GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                    GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);
                    GC.WaitForPendingFinalizers();
                    GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);

                    // 2. 自己进程的工作集
                    try
                    {
                        SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
                        result.TrimmedSelf = EmptyWorkingSet(GetCurrentProcess());
                    }
                    catch { }

                    // 3. 系统 standby list：需要 SeProfileSingleProcessPrivilege
                    if (aggressive && result.IsAdmin)
                    {
                        try
                        {
                            if (EnablePrivilege("SeProfileSingleProcessPrivilege"))
                            {
                                int command = MemoryPurgeStandbyList;
                                result.PurgedStandby = NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int)) == 0;
                            }
                        }
                        catch { }
                    }

                    Thread.Sleep(250);
                    result.AfterMb = AvailableMb();
                }
                catch (Exception ex)
                {
                    result.Error = ex.Message;
                    result.AfterMb = AvailableMb();
                }
                return result;
            });
        }

        static bool EnablePrivilege(string name)
        {
            IntPtr token = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out token)) return false;
                if (!LookupPrivilegeValue(null, name, out var luid)) return false;
                var tp = new TOKEN_PRIVILEGES
                {
                    PrivilegeCount = 1,
                    Privileges = new LUID_AND_ATTRIBUTES { Luid = luid, Attributes = SE_PRIVILEGE_ENABLED },
                };
                return AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero)
                       && Marshal.GetLastWin32Error() == 0;
            }
            finally
            {
                if (token != IntPtr.Zero) CloseHandle(token);
            }
        }
    }
}
