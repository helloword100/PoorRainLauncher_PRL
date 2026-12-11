# 编译 PRL 发布版：dist\PRL\PRL.exe + dist\PRL-<version>-win-x64.zip
# 需要 .NET SDK 8+（不需要 Visual Studio）。
param([switch]$SkipManifestCheck)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$csproj = "$root\src\PRL\PRL.csproj"
$version = ([regex]::Match([IO.File]::ReadAllText($csproj), '<Version>([^<]+)</Version>')).Groups[1].Value
if ([string]::IsNullOrWhiteSpace($version)) { throw 'csproj 里找不到版本号' }

$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet -and (Test-Path "$env:USERPROFILE\.dotnet\dotnet.exe")) { $dotnet = "$env:USERPROFILE\.dotnet\dotnet.exe" }
if (-not $dotnet) { throw '找不到 dotnet，请先安装 .NET SDK' }

& $dotnet build $csproj -c Release -nologo
if ($LASTEXITCODE -ne 0) { throw '编译失败' }

$bin = "$root\src\PRL\bin\Release"
$dist = Join-Path $root 'dist'
$app = Join-Path $dist 'PRL'
# 只清理构建产物目录，不碰 exe 旁边的用户数据
if (Test-Path $app) { Remove-Item $app -Recurse -Force }
New-Item -ItemType Directory -Force $app | Out-Null

Copy-Item "$bin\PRL.exe" $app -Force
# 真正单文件：不复制 config / WebView2 DLL / runtimes。
Copy-Item "$bin\PRL.exe" (Join-Path $dist 'PRL.exe') -Force
Copy-Item "$root\README.md" $app -Force
Copy-Item "$root\LICENSE" $app -Force
Copy-Item "$root\NOTICE.md" $app -Force
Copy-Item "$root\docs" (Join-Path $app 'docs') -Recurse -Force

# 生成源码包（GPL-3.0 要求随二进制提供修改后的源码）
$tempDir = $env:TEMP
if (-not $tempDir) { $tempDir = Join-Path $env:LOCALAPPDATA 'Temp' }
$sourceStage = Join-Path $tempDir ("prl-src-" + [guid]::NewGuid().ToString('N'))
$stageRoot = Join-Path $sourceStage 'PRL'
Write-Output "源码临时目录：$stageRoot"
New-Item -ItemType Directory -Force $stageRoot | Out-Null
Copy-Item "$root\src" (Join-Path $stageRoot 'src') -Recurse -Force
Copy-Item "$root\docs" (Join-Path $stageRoot 'docs') -Recurse -Force
Copy-Item "$root\release" (Join-Path $stageRoot 'release') -Recurse -Force
Copy-Item "$root\tools" (Join-Path $stageRoot 'tools') -Recurse -Force
Copy-Item "$root\tests" (Join-Path $stageRoot 'tests') -Recurse -Force
foreach ($f in 'README.md','LICENSE','NOTICE.md','build.ps1','publish.ps1','.gitignore') {
    Copy-Item (Join-Path $root $f) $stageRoot -Force
}
Remove-Item (Join-Path $stageRoot 'src\PRL\bin') -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $stageRoot 'src\PRL\obj') -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $stageRoot 'tests\PRL.Tests\bin') -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $stageRoot 'tests\PRL.Tests\obj') -Recurse -Force -ErrorAction SilentlyContinue
$srcZip = Join-Path $dist ("PRL-$version-src.zip")
if (Test-Path $srcZip) { Remove-Item $srcZip -Force }
Compress-Archive -Path $stageRoot -DestinationPath $srcZip -CompressionLevel Optimal
Remove-Item $sourceStage -Recurse -Force -ErrorAction SilentlyContinue
Copy-Item $srcZip $app -Force

$zip = Join-Path $dist ("PRL-$version-win-x64.zip")
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path "$app\*" -DestinationPath $zip -CompressionLevel Optimal

$exe = Get-Item "$app\PRL.exe"
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLower()
"已输出 $($exe.FullName)"
"大小 $([math]::Round($exe.Length / 1KB)) KB   SHA-256 $hash"
"压缩包 $zip"

# 发布清单必须和本次 exe、csproj 版本严格一致，避免“先推 exe 后改清单”的窗口。
$manifestPath = Join-Path $root 'release\update.json'
if (-not $SkipManifestCheck -and (Test-Path $manifestPath)) {
    $manifestText = [IO.File]::ReadAllText($manifestPath, [Text.Encoding]::UTF8).TrimStart([char]0xFEFF)
    $manifest = $manifestText | ConvertFrom-Json
    if ($manifest.payload) {
        $manifest = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($manifest.payload)) | ConvertFrom-Json
    }
    if ([string]$manifest.version -ne $version) { throw "release/update.json 版本 $($manifest.version) 与 csproj $version 不一致" }
    if ([string]$manifest.file.sha256 -ne $hash) { throw "release/update.json SHA-256 与本次 exe 不一致，请重新签名清单" }
    if ([long]$manifest.file.size -ne $exe.Length) { throw "release/update.json 大小与本次 exe 不一致，请重新签名清单" }
    "清单校验通过：$($manifest.version) / $hash"
}
