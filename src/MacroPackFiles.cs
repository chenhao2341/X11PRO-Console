using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace X11App
{
    internal static class MacroPackFiles
    {
        internal const int MaxFiles = 64;

        internal static string[] FindInFolder(string path)
        {
            var found = new List<string>();
            var pending = new Stack<DirectoryInfo>();
            pending.Push(new DirectoryInfo(path));
            int inspected = 0;
            while (pending.Count != 0)
            {
                foreach (var entry in pending.Pop().EnumerateFileSystemInfos())
                {
                    if (++inspected > 4096) throw new InvalidDataException("文件夹内容过多，请选择存放宏包的子目录。");
                    if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    var directory = entry as DirectoryInfo;
                    if (directory != null) pending.Push(directory);
                    else if (String.Equals(entry.Extension, ".dat", StringComparison.OrdinalIgnoreCase) ||
                        String.Equals(entry.Extension, ".xml", StringComparison.OrdinalIgnoreCase))
                    {
                        found.Add(entry.FullName);
                        if (found.Count > MaxFiles) throw new InvalidDataException("每次最多导入 " + MaxFiles + " 个宏文件。");
                    }
                }
            }
            return found.OrderBy(file => file, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        internal static IEnumerable<LegacyMacro> Read(string path, out string packName)
        {
            packName = null;
            if (String.Equals(Path.GetExtension(path), ".dat", StringComparison.OrdinalIgnoreCase))
                return LegacyG502.Load(path).Entries;
            if (!String.Equals(Path.GetExtension(path), ".xml", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("支持 DAT 和 X11PRO 配置 XML。");

            var source = Disk.Read<MacroPackDocument>(path);
            if (source == null || source.Version != 1 || source.Macros == null || source.Macros.Count > Preferences.MaxMacros)
                throw new InvalidDataException("无法识别此 X11PRO 宏文件。");
            packName = source.PackName;
            return source.Macros.Select((macro, index) =>
            {
                var row = new LegacyMacro { Name = macro != null && Preferences.GoodName(macro.Name) ? macro.Name : "第 " + (index + 1) + " 条宏", Slot = -1 };
                try { row.Macro = Prepare(macro); }
                catch (ArgumentException error) { row.Problem = error.Message; }
                return row;
            }).ToArray();
        }

        internal static Macro Prepare(Macro source)
        {
            if (source == null) throw new ArgumentException("缺少宏数据。");
            // A file import adds actions only. Legacy input takeover remains disabled for new macros.
            var macro = new Macro
            {
                Name = source.Name, Category = source.Category, Mode = source.Mode, Repeat = source.Repeat, Lines = source.Lines,
                Note = source.Note != null && source.Note.Length <= 160 ? source.Note : null
            };
            if (!Preferences.ValidMacro(macro) || macro.Lines.Length == 0)
                throw new ArgumentException("宏的名称、运行模式或动作无效。");
            macro.Lines = MacroStep.ParseAll(macro.Lines).Select(step => step.ToString()).ToArray();
            return macro;
        }
    }
}
