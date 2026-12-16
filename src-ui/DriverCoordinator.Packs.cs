using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace X11App
{
    internal sealed class PackScan
    {
        internal string Folder;
        internal string[] Files;
        internal string[] Hashes;
        internal MacroPackPreviewDto Preview;
        internal Macro[] Entries;

        internal static PackScan Read(string[] selectedFiles, string directory)
        {
            var files = directory == null ? selectedFiles : MacroPackFiles.FindInFolder(directory);
            if (files == null || files.Length == 0) throw new ArgumentException("未找到 DAT 或 X11PRO XML 宏文件。");
            if (files.Length > MacroPackFiles.MaxFiles || files.Sum(f => new FileInfo(f).Length) > 12L * 1024 * 1024)
                throw new ArgumentException("每批最多 64 个文件、12 MB，请减少文件数量。");
            var locks = new List<FileStream>();
            try
            {
                // Keep a consistent view between hashing and decoding the selected files.
                foreach (var path in files) locks.Add(File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read));
                using (var sha = SHA256.Create())
                {
                    var hashes = locks.Select(stream => Convert.ToBase64String(sha.ComputeHash(stream))).ToArray();
                    var preview = DriverCoordinator.PreviewMacroPack(files, directory);
                    preview.token = Guid.NewGuid().ToString("N");
                    return new PackScan
                    {
                        Folder = directory, Files = files, Hashes = hashes, Preview = preview,
                        Entries = preview.rows.Select(row => row.macro == null ? null : new Macro
                        {
                            Name = row.macro.name, Category = row.macro.category,
                            Mode = row.macro.mode, Repeat = row.macro.repeat, Lines = row.macro.lines, Note = row.macro.note
                        }).ToArray()
                    };
                }
            }
            finally { foreach (var stream in locks) stream.Dispose(); }
        }

        internal void Link(MacroFolder folder)
        {
            folder.Directory = Folder;
            folder.Files = Folder == null ? Files : null;
        }
    }

    internal sealed partial class DriverCoordinator
    {
        private int libraryRevision;
        private PackScan pendingScan;
        private bool committingScan;

        private static string SourceLocation(MacroFolder folder)
        {
            if (!String.IsNullOrEmpty(folder.Directory)) return folder.Directory;
            if (folder.Files != null && folder.Files.Length > 0) return String.Join("、", folder.Files);
            if (folder.Name == "." || folder.Name == ".." || folder.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            return Path.Combine(Disk.MacroPacks, folder.Name);
        }

        internal async Task<MacroPackPreviewDto> BeginPackScanAsync(string[] files, string directory, string target = null)
        {
            if (committingScan) throw new ArgumentException("正在导入，请稍候。");
            var scan = await Task.Run(() => PackScan.Read(files, directory));
            if (disposed) throw new OperationCanceledException();
            if (!String.IsNullOrEmpty(target)) scan.Preview.packName = target;
            pendingScan = scan;
            return scan.Preview;
        }

        private static PackScan ScanLinked(MacroFolder folder)
        {
            bool byFile = folder.Files != null && folder.Files.Length > 0 && String.IsNullOrEmpty(folder.Directory);
            var location = byFile ? null : SourceLocation(folder);
            var paths = byFile ? folder.Files : new[] { location };
            foreach (var path in paths)
            {
                if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\") ||
                    (byFile ? !File.Exists(path) : !Directory.Exists(path)) ||
                    (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new ArgumentException("找不到原来的宏文件，请在宏包菜单中选择「重新定位目录」。");
            }
            return PackScan.Read(folder.Files, location);
        }

        internal async Task<MacroPackPreviewDto> CheckPackAsync(string name)
        {
            var folder = settings.LibraryFolders().Single(f => f.Name == name);
            int revision = libraryRevision;
            var scan = await Task.Run(() => ScanLinked(folder));
            if (revision != libraryRevision || committingScan || disposed) throw new ArgumentException("宏库已变更，请重新检查。");
            scan.Preview.packName = name;
            pendingScan = scan;
            return scan.Preview;
        }

        private PackScan ScanFor(string token)
        {
            if (pendingScan == null || token != pendingScan.Preview.token) throw new ArgumentException("预览已过期，请重新选择宏包。");
            return pendingScan;
        }

        internal object PlanPack(string token, int[] indices)
        {
            var scan = ScanFor(token);
            var selected = new HashSet<int>(indices);
            var decisions = new object[scan.Entries.Length];
            int renamed = 0, duplicates = 0;
            var additions = LegacyG502.PlanImport(settings.Macros, scan.Entries, selected, (index, added, conflict) =>
            {
                decisions[index] = new { name = added == null ? null : added.Name, match = conflict == null ? null : conflict.Name };
                if (!selected.Contains(index)) return;
                if (added == null) duplicates++;
                else if (conflict != null) renamed++;
            });
            return new { decisions, added = additions.Count, duplicates, renamed, revision = libraryRevision,
                exceedsCapacity = settings.Macros.Count + additions.Count > Preferences.MaxMacros };
        }

        internal async Task<object> CommitPackAsync(string token, int[] indices, string name, int revision, bool linkOnly)
        {
            var scan = ScanFor(token);
            if (committingScan) throw new ArgumentException("正在处理此批次。");
            name = (name ?? "").Trim();
            if (!Preferences.GoodName(name)) throw new ArgumentException("请输入 1–40 个字符的宏包名称。");
            committingScan = true;
            try
            {
                var fresh = await Task.Run(() => PackScan.Read(scan.Files, scan.Folder));
                if (disposed || pendingScan != scan) throw new OperationCanceledException();
                if (revision != libraryRevision || !scan.Files.SequenceEqual(fresh.Files) || !scan.Hashes.SequenceEqual(fresh.Hashes))
                {
                    fresh.Preview.packName = name;
                    pendingScan = fresh;
                    return new { refreshed = fresh.Preview };
                }
                RequireLibraryRevision(revision);
                var existing = settings.LibraryFolders().FirstOrDefault(f => String.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
                if (existing != null) name = existing.Name;
                if (linkOnly)
                {
                    if (existing == null || scan.Folder == null) throw new ArgumentException("请选择已有宏包的来源目录。");
                    ChangeSettingsOrThrow(p => scan.Link(MacroLibrary.Folder(p, name)));
                    PushFullSync();
                    return new { linked = true, packName = name };
                }
                var selected = new HashSet<int>(indices);
                if (selected.Count == 0 || selected.Any(i => i < 0 || i >= scan.Entries.Length || scan.Entries[i] == null))
                    throw new ArgumentException("请重新勾选可用的记录。");
                var batch = new ImportBatch { Id = Guid.NewGuid().ToString("N"), Pack = name, ImportedAt = DateTimeOffset.Now.ToString("o") };
                var added = LegacyG502.PlanImport(settings.Macros, scan.Entries, selected, (index, macro, match) =>
                {
                    if (macro == null || !selected.Contains(index)) return;
                    var row = scan.Preview.rows[index];
                    macro.Pack = name;
                    macro.Origin = new MacroOrigin { Batch = batch.Id, File = row.file, Slot = row.slot, Digest = MacroLibrary.Digest(macro) };
                });
                if (settings.Macros.Count + added.Count > Preferences.MaxMacros) throw new ArgumentException("宏库最多保存 1024 条。");
                if (added.Count > 0)
                {
                    batch.Added = added.Count;
                    ChangeSettingsOrThrow(p =>
                    {
                        if (existing == null) p.Folders.Insert(0, new MacroFolder { Name = name });
                        scan.Link(MacroLibrary.Folder(p, name));
                        p.Macros.AddRange(added);
                        p.ImportHistory.Insert(0, batch);
                        var active = new HashSet<string>(p.Macros.Where(m => m.Origin != null).Select(m => m.Origin.Batch));
                        p.ImportHistory = p.ImportHistory.Where((b, i) => i < 100 || active.Contains(b.Id)).ToList();
                    });
                    AddDiagnostic("info", "macro", "已导入 " + added.Count + " 条宏到「" + name + "」");
                    PushFullSync();
                }
                return new { addedCount = added.Count, skippedCount = selected.Count - added.Count, packName = name };
            }
            finally { committingScan = false; }
        }

        internal async Task<object> FindPackOriginsAsync(string name)
        {
            var folder = settings.LibraryFolders().Single(f => f.Name == name);
            var members = settings.Macros.Where(m => m.Pack == name && m.Origin == null).ToArray();
            return await Task.Run(() =>
            {
                var scan = ScanLinked(folder);
                return members.Select(m => new
                {
                    name = m.Name,
                    sources = scan.Preview.rows.Where(r => r.macro != null && LegacyG502.SameVersion(m, scan.Entries[r.rowIndex]))
                        .Select(r => r.file + (r.slot < 0 ? "" : " · #" + r.slot)).Distinct().ToArray()
                }).ToArray();
            });
        }

        internal string ExportPackDialog(string name)
        {
            Directory.CreateDirectory(Disk.MacroPacks);
            using (var dialog = new SaveFileDialog
            {
                Title = "导出独立宏包", Filter = "X11PRO 宏包 (*.xml)|*.xml", InitialDirectory = Disk.MacroPacks,
                FileName = name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 ? name + ".xml" : "宏包.xml"
            })
            {
                if (dialog.ShowDialog(Control.FromHandle(hostHandle)) != DialogResult.OK) return null;
                MacroLibrary.Export(settings, name, dialog.FileName);
                return dialog.FileName;
            }
        }

        internal object UndoPack(string id, int revision, bool confirm)
        {
            var batch = settings.ImportHistory.FirstOrDefault(b => b.Id == id);
            if (batch == null) throw new ArgumentException("找不到这个导入批次。");
            var rows = settings.Macros.Where(m => m.Origin != null && m.Origin.Batch == id).Select(m => new
            {
                name = m.Name, edited = MacroLibrary.Changed(m), bindings = MacroLibrary.Bindings(settings, m.Name)
            }).ToArray();
            var removable = new HashSet<string>(rows.Where(r => !r.edited && r.bindings.Length == 0).Select(r => r.name));
            if (confirm && removable.Count > 0)
            {
                RequireLibraryRevision(revision);
                ChangeSettingsOrThrow(p =>
                {
                    p.Macros.RemoveAll(m => removable.Contains(m.Name));
                    p.ImportHistory.Single(b => b.Id == id).Reverted += removable.Count;
                });
                AddDiagnostic("info", "macro", "撤回本次导入的 " + removable.Count + " 条宏");
                PushFullSync();
            }
            return new { rows, count = removable.Count, revision = libraryRevision };
        }

        private void RequireLibraryRevision(int revision)
        {
            if (revision != libraryRevision) throw new ArgumentException("配置已变化，请重新打开预览。");
            if (MacroDraftDirty || recording) throw new ArgumentException("请先保存当前编辑并结束录制。");
        }

        internal void OrganizePack(string action, string name, string value, string[] names, int revision)
        {
            RequireLibraryRevision(revision);
            value = (value ?? "").Trim();
            ChangeSettingsOrThrow(p =>
            {
                var targets = new HashSet<string>(names);
                var members = p.Macros.Where(m => targets.Contains(m.Name)).ToList();
                if (targets.Count != members.Count) throw new ArgumentException("选择的宏已变化，请重新选择。");
                if (action == "move" || action == "favorite" || action == "note")
                {
                    if (members.Count == 0) throw new ArgumentException("请先选择宏。");
                    if (action == "move" && value != "") value = MacroLibrary.Folder(p, value).Name;
                    if (action == "note" && value.Length > 160) throw new ArgumentException("版本备注最多 160 个字符。");
                    foreach (var m in members)
                    {
                        if (action == "move" && m.Pack != value)
                        {
                            m.Pack = value == "" ? null : value;
                            if (m.Origin != null) m.Origin.Edited = true;
                        }
                        if (action == "favorite")
                        {
                            m.Favorite = value == "yes";
                            if (m.Favorite && m.Origin != null) m.Origin.Edited = true;
                        }
                        if (action == "note") m.Note = value;
                        if (MacroLibrary.Changed(m)) m.Origin.Edited = true;
                    }
                    return;
                }
                if (action == "create" || action == "rename")
                {
                    if (!Preferences.GoodName(value) || p.Folders.Any(f => f.Name != name &&
                        String.Equals(f.Name, value, StringComparison.OrdinalIgnoreCase)))
                        throw new ArgumentException("请输入 1–40 个字符且未被占用的文件夹名。");
                    if (action == "create") p.Folders.Insert(0, new MacroFolder { Name = value });
                    else
                    {
                        var folder = MacroLibrary.Folder(p, name);
                        if (folder.Files == null) folder.Directory = SourceLocation(folder);
                        folder.Name = value;
                        foreach (var m in p.Macros.Where(m => m.Pack == name)) m.Pack = value;
                        foreach (var b in p.ImportHistory.Where(b => b.Pack == name)) b.Pack = value;
                    }
                    return;
                }
                var group = MacroLibrary.Folder(p, name);
                if (action == "pin") group.Pinned = !group.Pinned;
                else if (action == "up" || action == "down")
                {
                    int index = p.Folders.IndexOf(group);
                    int other = index + (action == "up" ? -1 : 1);
                    if (other < 0 || other >= p.Folders.Count || p.Folders[other].Pinned != group.Pinned)
                        throw new ArgumentException("已到同一置顶分区的边界。");
                    p.Folders[index] = p.Folders[other];
                    p.Folders[other] = group;
                }
                else if (action == "ungroup" || action == "remove")
                {
                    if (action == "remove") p.Macros.RemoveAll(m => m.Pack == name && MacroLibrary.Bindings(p, m.Name).Length == 0);
                    foreach (var m in p.Macros.Where(m => m.Pack == name))
                    {
                        m.Pack = null;
                        if (m.Origin != null) m.Origin.Edited = true;
                    }
                    p.Folders.Remove(group);
                }
                else throw new ArgumentException("未知的宏包操作。");
            });
            PushFullSync();
        }
    }
}
