using System;
using System.IO;
using System.Linq;

namespace X11App
{
    internal static class MacroLibraryChecks
    {
        internal static T Field<T>(object data, string name)
        {
            return (T)data.GetType().GetProperty(name).GetValue(data, null);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void WithLibrary(Action<DriverCoordinator, string> test)
        {
            string save = Disk.Folder;
            try
            {
                Disk.Folder = Path.Combine(save, Guid.NewGuid().ToString("N"));
                var data = Preferences.Defaults();
                data.Profiles[0].Bindings[1] = "复制";
                data.Profiles.Add(new Profile { Name = "非当前" });
                Disk.SaveSettings(data);
                var pack = Preferences.Defaults();
                pack.Macros[1].Name = "新增";
                pack.Macros.Add(new Macro { Name = "复制", Lines = new[] { "按键 A" } });
                var file = Path.Combine(Disk.MacroPacks, "演示", "demo.xml");
                Disk.Save(file, new MacroPackDocument { PackName = "演示", Macros = pack.Macros });
                using (var host = new DriverCoordinator(IntPtr.Zero, true, null, action => action())) test(host, file);
            }
            finally { Disk.Folder = save; }
        }

        internal static void PreviewAndUndo()
        {
            WithLibrary((host, file) =>
            {
                var scan = host.BeginPackScanAsync(new[] { file }, null).GetAwaiter().GetResult();
                var all = new[] { 0, 1, 2 };
                var plan = host.PlanPack(scan.token, all);
                Check(Field<int>(plan,"added") == 2 && Field<int>(plan,"duplicates") == 1 &&
                    Field<int>(plan,"renamed") == 1 && scan.packName == "演示", "Conflict counts or suggested name incorrect.");
                Check(Field<int>(host.PlanPack(scan.token, new[] { 1 }), "added") == 1, "Selection ignored.");
                host.CommitPackAsync(scan.token, all, "演示", Field<int>(plan,"revision"), false).GetAwaiter().GetResult();
                var saved = Disk.Read<Preferences>(Disk.Config);
                var id = saved.ImportHistory.Single().Id;
                Check(saved.Macros.Count == 4 && saved.Macros.Last().Name == "复制 (导入 2)" &&
                    saved.Macros.Last().Origin.File == "demo.xml" && saved.Profiles[0].Bindings[1] == "复制", "Wrong merge.");
                host.AssignBinding("非当前", 0, "新增", "");
                var preview = host.UndoPack(id, -1, false);
                Check(Field<int>(preview, "count") == 1, "Inactive profile protection failed.");
                var item = host.BuildSnapshot().macros.Last();
                item.lines = new[] { "按键 B" };
                host.SaveMacro(item, item.name);
                Check(Field<int>(host.UndoPack(id, -1, false), "count") == 0, "Edit not protected.");
                host.AssignBinding("非当前", 0, "", "");
                bool failed = false;
                try { host.UndoPack(id, Field<int>(preview,"revision"), true); }
                catch (ArgumentException) { failed = true; }
                Check(failed, "Stale confirmation accepted.");
                host.UndoPack(id, host.BuildSnapshot().libraryRevision, true);
                using (var other = new DriverCoordinator(IntPtr.Zero, true, null, action => action()))
                {
                    var snapshot = other.BuildSnapshot();
                    Check(snapshot.macros.Count == 3 && snapshot.macros.Last().edited && snapshot.macros.Last().batch == id &&
                        snapshot.macros.Last().lines[0] == "按键 B" && snapshot.importHistory.Single().Reverted == 1 &&
                        snapshot.profiles[0].bindings[1] == "复制" && File.Exists(file), "Unsafe undo or restart.");
                }
            });
        }

        internal static void FoldersAndSourceChanges()
        {
            WithLibrary((host, file) =>
            {
                var scan = host.BeginPackScanAsync(null, Path.GetDirectoryName(file)).GetAwaiter().GetResult();
                var all = new[] { 0, 1, 2 };
                var plan = host.PlanPack(scan.token, all);
                File.AppendAllText(file, Environment.NewLine);
                var response = host.CommitPackAsync(scan.token, all, "演示", Field<int>(plan,"revision"), false).GetAwaiter().GetResult();
                var fresh = Field<MacroPackPreviewDto>(response,"refreshed");
                Check(scan.token != fresh.token && host.BuildSnapshot().macros.Count == 2, "Changed file committed.");
                host.CommitPackAsync(fresh.token, all, "演示", host.BuildSnapshot().libraryRevision, false).GetAwaiter().GetResult();
                var data = Disk.Read<Preferences>(Disk.Config);
                var path = Path.Combine(Disk.Folder, "export.xml");
                MacroLibrary.Export(data, "演示", path);
                var exported = DriverCoordinator.PreviewMacroPack(new[] { path }, null);
                Check(exported.packName == "演示" && exported.rows.Length == 2 && exported.rows.All(r => r.macro.batch == null) &&
                    !File.ReadAllText(path).Contains("Profiles"), "Export carried unrelated data.");
                Action<string,string,string,string[]> organize = (op, name, value, names) =>
                    host.OrganizePack(op, name, value, names ?? new string[0], host.BuildSnapshot().libraryRevision);
                organize("create", "", "空", null);
                organize("up", "演示", "", null);
                organize("pin", "演示", "", null);
                organize("rename", "演示", "版本", null);
                var recheck = host.CheckPackAsync("版本").GetAwaiter().GetResult();
                Check(Field<int>(host.PlanPack(recheck.token, all), "added") == 0, "Source or dedup lost on rename.");
                organize("favorite", "", "yes", new[] { "新增" });
                organize("note", "", "备忘", new[] { "复制 (导入 2)" });
                Check(Field<int>(host.UndoPack(data.ImportHistory.Single().Id, -1, false), "count") == 0, "Metadata unprotected.");
                organize("move", "", "空", new[] { "复制", "粘贴" });
                organize("remove", "空", "", null);
                var current = Disk.Read<Preferences>(Disk.Config);
                current.Validate();
                Check(current.Folders.Single().Pinned && current.Macros.Count == 3 &&
                    current.Macros[0].Name == "复制" && String.IsNullOrEmpty(current.Macros[0].Pack) &&
                    current.Profiles[0].Bindings[1] == "复制" && current.Macros[1].Favorite && current.Macros.Last().Note == "备忘",
                    "Folder operation lost a protected item.");
            });
        }
    }
}
