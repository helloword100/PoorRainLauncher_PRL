using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PRL.Core
{
    public class HomeWidgetDef
    {
        public string Type { get; set; }
        public string Name { get; set; }
        public string Desc { get; set; }
        public string Url { get; set; }
        public bool BuiltIn { get; set; }
    }

    public class HomeWidgetConfig
    {
        public string Type { get; set; }
        public string Title { get; set; }
        public string Url { get; set; }

        public JNode ToJson() => JNode.Obj().Set("type", Type).Set("title", Title).Set("url", Url);
        public static HomeWidgetConfig FromJson(JNode n) => new HomeWidgetConfig
        {
            Type = n["type"].StrOr(""),
            Title = n["title"].StrOr(""),
            Url = n["url"].StrOr(""),
        };
    }

    /// <summary>
    /// 主页小组件注册表。内置组件之外，PRL\widgets.json 可以声明新的链接组件：
    /// [{"type":"link","name":"社区","desc":"...","url":"https://..."}]
    /// 代码里也可以调用 Register 增加新类型，再由 HomeDashboardPage 渲染。
    /// </summary>
    public static class HomeWidgets
    {
        static readonly List<HomeWidgetDef> Registered = new List<HomeWidgetDef>
        {
            new HomeWidgetDef { Type = "account", Name = "账号", Desc = "当前账号与切换入口", BuiltIn = true },
            new HomeWidgetDef { Type = "launch", Name = "启动", Desc = "当前版本与一键启动", BuiltIn = true },
            new HomeWidgetDef { Type = "versions", Name = "最近版本", Desc = "快速打开最近使用的版本", BuiltIn = true },
            new HomeWidgetDef { Type = "stats", Name = "状态", Desc = "版本、内存与 Java 概览", BuiltIn = true },
            new HomeWidgetDef { Type = "links", Name = "快捷入口", Desc = "下载、联机、百宝箱", BuiltIn = true },
            new HomeWidgetDef { Type = "music", Name = "音乐", Desc = "背景音乐播放控制", BuiltIn = true },
        };

        public static IReadOnlyList<HomeWidgetDef> All
        {
            get
            {
                var list = Registered.ToList();
                foreach (var x in LoadExternal())
                {
                    if (list.All(y => !string.Equals(y.Type, x.Type, StringComparison.OrdinalIgnoreCase)))
                        list.Add(x);
                }
                return list;
            }
        }

        public static void Register(HomeWidgetDef def)
        {
            if (def == null || string.IsNullOrWhiteSpace(def.Type)) return;
            Registered.RemoveAll(x => string.Equals(x.Type, def.Type, StringComparison.OrdinalIgnoreCase));
            Registered.Add(def);
        }

        public static List<HomeWidgetConfig> LoadConfig()
        {
            var arr = Settings.GetNode("ui.homeWidgets");
            if (arr.IsArr)
            {
                var list = arr.Select(HomeWidgetConfig.FromJson)
                              .Where(x => !string.IsNullOrWhiteSpace(x.Type)).ToList();
                if (list.Count > 0) return list;
            }
            return new List<HomeWidgetConfig>
            {
                new HomeWidgetConfig { Type = "account" },
                new HomeWidgetConfig { Type = "launch" },
                new HomeWidgetConfig { Type = "versions" },
                new HomeWidgetConfig { Type = "stats" },
            };
        }

        public static void SaveConfig(IEnumerable<HomeWidgetConfig> widgets)
        {
            var arr = JNode.Arr();
            foreach (var w in widgets) arr.Add(w.ToJson());
            Settings.Set("ui.homeWidgets", arr);
        }

        static List<HomeWidgetDef> LoadExternal()
        {
            var list = new List<HomeWidgetDef>();
            try
            {
                var file = Path.Combine(Paths.DataDir, "widgets.json");
                if (!File.Exists(file)) return list;
                var root = JNode.ParseFile(file);
                if (!root.IsArr) return list;
                foreach (var n in root)
                {
                    var type = n["type"].StrOr("link");
                    var name = n["name"].StrOr(n["title"].StrOr("自定义组件"));
                    list.Add(new HomeWidgetDef
                    {
                        Type = type,
                        Name = name,
                        Desc = n["desc"].StrOr("外部组件"),
                        Url = n["url"].StrOr(""),
                        BuiltIn = false,
                    });
                }
            }
            catch (Exception ex) { Log.Warn("读取 widgets.json 失败：" + ex.Message); }
            return list;
        }
    }
}
