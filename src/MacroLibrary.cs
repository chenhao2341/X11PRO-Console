using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Serialization;

namespace X11App
{
    public class MacroFolder
    {
        public string Name;
        public bool Pinned;
        public string Directory;
        public string[] Files;
        internal MacroFolder Copy() { return (MacroFolder)MemberwiseClone(); }
    }

    public class MacroOrigin
    {
        public string Batch;
        public string File;
        public int Slot;
        public string Digest;
        public bool Edited;
        internal MacroOrigin Copy() { return (MacroOrigin)MemberwiseClone(); }
    }

    public class ImportBatch
    {
        public string Id;
        public string Pack;
        public string ImportedAt;
        public int Added;
        public int Reverted;
        internal ImportBatch Copy() { return (ImportBatch)MemberwiseClone(); }
    }

    // Older macro readers already understand this root and ignore the optional pack name.
    [XmlRoot("Preferences")]
    public class MacroPackDocument
    {
        public int Version = 1;
        public string PackName;
        public List<Macro> Macros;
    }

    internal static class MacroLibrary
    {
        internal static string Digest(Macro m)
        {
            using (var sha = SHA256.Create())
            using (var bytes = new MemoryStream())
            using (var writer = new BinaryWriter(bytes, Encoding.UTF8))
            {
                writer.Write(m.Name);
                writer.Write(m.Category ?? "");
                writer.Write(m.Mode);
                writer.Write(m.Repeat);
                writer.Write(m.Note ?? "");
                writer.Write(m.SideSwitchTakeover);
                writer.Write(m.SwitchDelayMs);
                foreach (string line in m.Lines) writer.Write(line);
                writer.Flush();
                return Convert.ToBase64String(sha.ComputeHash(bytes.ToArray()));
            }
        }

        internal static bool Changed(Macro macro)
        {
            return macro.Origin != null && (macro.Origin.Edited || Digest(macro) != macro.Origin.Digest);
        }

        internal static string[] Bindings(Preferences data, string name)
        {
            var labels = new[] { "中键", "后退侧键", "前进侧键" };
            return data.Profiles.SelectMany(p => p.Bindings.Select((binding, index) =>
                binding == name ? p.Name + " · " + labels[index] : null)).Where(b => b != null).ToArray();
        }

        internal static MacroFolder Folder(Preferences data, string name)
        {
            var folder = data.Folders.FirstOrDefault(f => String.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
            if (folder == null) throw new ArgumentException("此宏包已变更，请重新选择。");
            return folder;
        }

        internal static void Export(Preferences data, string name, string path)
        {
            var macros = data.Macros.Where(m => m.Pack == name).Select(m => new Macro
            {
                Name = m.Name, Category = m.Category, Pack = name, Mode = m.Mode, Repeat = m.Repeat,
                Lines = m.Lines, Note = m.Note
            }).ToList();
            if (macros.Count == 0) throw new ArgumentException("这个宏包里还没有宏。");
            if (!String.Equals(Path.GetExtension(path), ".xml", StringComparison.OrdinalIgnoreCase) ||
                new[] { Disk.Config, Disk.Snapshot, Disk.PendingSnapshot }.Any(file =>
                    String.Equals(Path.GetFullPath(path), Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("请选择独立 XML 文件，避免覆盖当前配置。");
            Disk.Save(path, new MacroPackDocument { PackName = name, Macros = macros });
        }
    }
}
