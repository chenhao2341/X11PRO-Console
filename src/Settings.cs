using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;

namespace X11App
{
    public class Macro
    {
        public const int DefaultSwitchDelayMs = 150;
        public const int MaxSwitchDelayMs = 2000;
        public string Name;
        public string Category;
        public string Pack;
        public MacroOrigin Origin;
        public string Note;
        public bool Favorite;
        public bool ShouldSerializeFavorite() { return Favorite; }
        public bool ShouldSerializeNote() { return !String.IsNullOrEmpty(Note); }
        internal Macro Copy()
        {
            var copy = (Macro)MemberwiseClone();
            copy.Lines = (string[])Lines.Clone();
            if (Origin != null) copy.Origin = Origin.Copy();
            return copy;
        }
        public string Mode = "单次";
        public int Repeat = 1;
        public bool SideSwitchTakeover;
        public int SwitchDelayMs = DefaultSwitchDelayMs;
        public string[] Lines;
        public bool ShouldSerializeCategory() { return !String.IsNullOrEmpty(Category); }
        public bool ShouldSerializePack() { return !String.IsNullOrEmpty(Pack); }
        public bool ShouldSerializeSideSwitchTakeover() { return SideSwitchTakeover; }
        public bool ShouldSerializeSwitchDelayMs() { return SideSwitchTakeover || SwitchDelayMs != DefaultSwitchDelayMs; }
        public override string ToString() { return Name; }
    }

    public class Profile
    {
        public string Name;
        public string Application;
        public string[] Bindings = new string[3];
        public string[] Shortcuts = new string[3];
        public override string ToString() { return Name; }
    }

    public class Preferences
    {
        internal const int MaxMacros = 1024;
        public int Version = 1;
        public List<Macro> Macros = new List<Macro>();
        public List<Profile> Profiles = new List<Profile>();
        public List<MacroFolder> Folders = new List<MacroFolder>();
        public List<ImportBatch> ImportHistory = new List<ImportBatch>();
        public bool ShouldSerializeFolders() { return Folders.Count > 0; }
        public bool ShouldSerializeImportHistory() { return ImportHistory.Count > 0; }

        internal List<MacroFolder> LibraryFolders()
        {
            var all = Folders.Select(f => f.Copy()).ToList();
            var known = new HashSet<string>(all.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
            foreach (var m in Enumerable.Reverse(Macros))
                if (!String.IsNullOrEmpty(m.Pack) && known.Add(m.Pack)) all.Add(new MacroFolder { Name = m.Pack });
            return all.OrderByDescending(f => f.Pinned).ToList();
        }
        public string Selected;
        public bool MatchApp;
        internal Profile SelectedProfile { get { return Profiles.First(p => p.Name == Selected); } }

        internal Profile ProfileForApplication(string path)
        {
            return Profiles.FirstOrDefault(p => path != null && String.Equals(p.Application, path, StringComparison.OrdinalIgnoreCase))
                ?? Profiles[0];
        }

        internal static Preferences Defaults()
        {
            var settings = new Preferences();
            settings.Macros.Add(new Macro { Name = "复制", Lines = new[] { "按键 Ctrl+C" } });
            settings.Macros.Add(new Macro { Name = "粘贴", Lines = new[] { "按键 Ctrl+V" } });
            settings.Profiles.Add(new Profile { Name = "默认" });
            settings.Selected = "默认";
            return settings;
        }

        internal void Validate()
        {
            if (Version != 1 || Macros == null || Profiles == null || Macros.Count > MaxMacros ||
                Profiles.Count < 1 || Profiles.Count > 50 || Profiles[0] == null || Profiles[0].Name != "默认" ||
                Macros.Any(m => !ValidMacro(m)) ||
                Folders == null || Folders.Count > MaxMacros || Folders.Any(f => f == null || !GoodName(f.Name)) ||
                Folders.Select(f => f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Folders.Count ||
                ImportHistory == null || ImportHistory.Any(b => b == null || !GoodName(b.Pack) || !GoodName(b.Id)) ||
                ImportHistory.Select(b => b.Id).Distinct().Count() != ImportHistory.Count ||
                Profiles.Any(p => p == null || !GoodName(p.Name) || p.Bindings == null || p.Bindings.Length != 3 ||
                    p.Shortcuts == null || p.Shortcuts.Length != 3) ||
                Macros.Select(m => m.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Macros.Count ||
                Profiles.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Profiles.Count ||
                !Profiles.Any(p => p.Name == Selected))
                throw new ArgumentException("配置文件不符合当前软件版本或存在无效项目。");
            foreach (var macro in Macros) MacroStep.ParseAll(macro.Lines);
            foreach (var profile in Profiles)
            {
                if (profile.Bindings.Any(n => !String.IsNullOrEmpty(n) && !Macros.Any(m => m.Name == n)))
                    throw new ArgumentException("配置引用了不存在的宏。");
                for (int i = 0; i < profile.Shortcuts.Length; i++)
                {
                    if (String.IsNullOrEmpty(profile.Shortcuts[i])) continue;
                    if (!String.IsNullOrEmpty(profile.Bindings[i])) throw new ArgumentException("一个按键只能绑定快捷键或宏中的一项。");
                    MacroStep.Parse("按键 " + profile.Shortcuts[i]);
                }
            }
        }

        internal static bool ValidMacro(Macro macro)
        {
            return macro != null && GoodName(macro.Name) &&
                (String.IsNullOrEmpty(macro.Category) || GoodName(macro.Category)) &&
                (String.IsNullOrEmpty(macro.Pack) || GoodName(macro.Pack)) &&
                macro.Lines != null && macro.Repeat >= 1 && macro.Repeat <= 65535 &&
                macro.SwitchDelayMs >= 0 && macro.SwitchDelayMs <= Macro.MaxSwitchDelayMs &&
                (!macro.SideSwitchTakeover || macro.Mode == "按住执行") &&
                (macro.Mode == "单次" || macro.Mode == "定次循环" || macro.Mode == "按住执行" || macro.Mode == "再次按下停止");
        }

        internal static bool GoodName(string name)
        {
            return !String.IsNullOrWhiteSpace(name) && name.Length <= 40 && name == name.Trim() && !name.Any(Char.IsControl);
        }
    }

    internal static class Disk
    {
        private const int MaxDocumentSize = 16 * 1024 * 1024;
        private static readonly string DefaultFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "X11PRO");
        internal static string Folder = DefaultFolder;
        internal static string Config { get { return Path.Combine(Folder, "配置.xml"); } }
        internal static string MacroPacks
        {
            get
            {
                if (!String.Equals(Folder, DefaultFolder, StringComparison.OrdinalIgnoreCase)) return Path.Combine(Folder, "宏包");
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string root = String.IsNullOrEmpty(documents) ? Folder : Path.Combine(documents, "X11PRO Console");
                return Path.Combine(root, "宏包");
            }
        }
        internal static string Snapshot { get { return Path.Combine(Folder, "DPI恢复快照.xml"); } }
        internal static string PendingSnapshot { get { return Path.Combine(Folder, "待确认硬件改动.xml"); } }

        internal static void SaveSettings(Preferences value)
        {
            value.Validate();
            string backup = null;
            if (File.Exists(Config))
            {
                try { Read<Preferences>(Config).Validate(); backup = Config + ".bak"; }
                catch (InvalidOperationException) { backup = DamagedConfigPath(); }
                catch (ArgumentException) { backup = DamagedConfigPath(); }
            }
            SaveDocument(Config, value, backup);
        }

        private static string DamagedConfigPath() { return Config + ".损坏-" + Guid.NewGuid().ToString("N"); }

        internal static Preferences LoadSettings(out string recovery)
        {
            recovery = null;
            if (!File.Exists(Config) && !File.Exists(Config + ".bak")) return Preferences.Defaults();
            try
            {
                var saved = Read<Preferences>(Config);
                saved.Validate();
                return saved;
            }
            catch
            {
                try
                {
                    var previous = Read<Preferences>(Config + ".bak");
                    previous.Validate();
                    recovery = "已从上一份完整配置恢复。";
                    return previous;
                }
                catch
                {
                    recovery = "配置无法读取，已加载默认方案。";
                    return Preferences.Defaults();
                }
            }
        }

        public static T Read<T>(string file)
        {
            var options = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = MaxDocumentSize };
            using (var reader = XmlReader.Create(file, options)) return (T)new XmlSerializer(typeof(T)).Deserialize(reader);
        }

        public static void Save<T>(string file, T value, bool keepPrevious = false)
        {
            SaveDocument(file, value, keepPrevious ? file + ".bak" : null);
        }

        private static void SaveDocument<T>(string file, T value, string backup)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var output = File.Open(tmp, FileMode.CreateNew))
                {
                    new XmlSerializer(typeof(T)).Serialize(output, value);
                    if (output.Length > MaxDocumentSize) throw new IOException("配置超过 16 MB，请减少宏后再保存。");
                    output.Flush(true);
                }
                if (File.Exists(file)) ReplaceDocument(tmp, file, backup);
                else File.Move(tmp, file);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        private static void ReplaceDocument(string source, string destination, string backup)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    File.Replace(source, destination, backup);
                    return;
                }
                catch (IOException error)
                {
                    int code = error.HResult & 0xffff;
                    // A scanner can temporarily hold a file open while the target name is unchanged.
                    if (attempt >= 2 || (code != 32 && code != 33 && code != 1175) ||
                        !File.Exists(source) || !File.Exists(destination)) throw;
                    System.Threading.Thread.Sleep(25 * (attempt + 1));
                }
            }
        }
    }

    public class Backup
    {
        public string Path, Firmware, Original, Target;
        public string VersionPrefixHash;
    }

    internal enum PendingWrite { None, Original, Confirmed, Uncertain }

    internal static class DeviceRecovery
    {
        internal static PendingWrite Reconcile(Reading actual)
        {
            if (!File.Exists(Disk.PendingSnapshot)) return PendingWrite.None;
            var pending = Disk.Read<Backup>(Disk.PendingSnapshot);
            if (!MatchesReceiver(pending, actual)) return PendingWrite.Uncertain;
            var original = new MouseConfig(Convert.FromBase64String(pending.Original));
            var target = new MouseConfig(Convert.FromBase64String(pending.Target));
            if (actual.Config.Matches(target))
            {
                Confirm(pending);
                return PendingWrite.Confirmed;
            }
            if (!actual.Config.Matches(original)) return PendingWrite.Uncertain;
            File.Delete(Disk.PendingSnapshot);
            return PendingWrite.Original;
        }

        internal static MouseConfig Apply(Reading current, MouseConfig target, Func<MouseConfig, MouseConfig> writeAndVerify)
        {
            RequireResolved(Reconcile(current));
            if (target.Matches(current.Config)) return current.Config;
            var pending = new Backup { Path = current.Path, Firmware = current.Firmware, VersionPrefixHash = current.VersionPrefixHash,
                Original = current.Config.Encoded, Target = target.Encoded };
            Disk.Save(Disk.PendingSnapshot, pending);
            var confirmed = writeAndVerify(target);
            if (!confirmed.Matches(target)) throw new IOException("设备回读与目标不同，最近改动待核实。");
            Confirm(pending);
            return confirmed;
        }

        internal static MouseConfig Restore(Reading current, Func<MouseConfig, MouseConfig> writeAndVerify)
        {
            var pending = Reconcile(current);
            RequireResolved(pending);
            if (pending == PendingWrite.Original) return current.Config;

            var backup = Disk.Read<Backup>(Disk.Snapshot);
            if (!MatchesReceiver(backup, current))
                throw new IOException("快照来自其他接收器或固件。请连接原设备。");
            var original = new MouseConfig(Convert.FromBase64String(backup.Original));
            if (!original.Matches(current.Config))
            {
                var target = new MouseConfig(Convert.FromBase64String(backup.Target));
                if (!target.Matches(current.Config))
                    throw new IOException("配置与恢复快照的预期值不同。请先检查鼠标的最新读数。");
                var restored = writeAndVerify(original);
                if (!restored.Matches(original)) throw new IOException("恢复结果与快照不同。请刷新设备后重试。");
                original = restored;
            }
            File.Delete(Disk.Snapshot);
            return original;
        }

        private static void RequireResolved(PendingWrite result)
        {
            if (result == PendingWrite.Uncertain)
                throw new IOException("最近一次硬件改动待核实。请连接原接收器并刷新，检查当前实测值。");
        }

        private static bool MatchesReceiver(Backup snapshot, Reading current)
        {
            // Legacy snapshots have no version prefix and already carry the observed interface path and firmware.
            return current.VerifiedReceiver && String.Equals(snapshot.Path, current.Path, StringComparison.OrdinalIgnoreCase) &&
                snapshot.Firmware == current.Firmware &&
                (snapshot.VersionPrefixHash == null || snapshot.VersionPrefixHash == current.VersionPrefixHash);
        }

        private static void Confirm(Backup pending)
        {
            Disk.Save(Disk.Snapshot, pending);
            File.Delete(Disk.PendingSnapshot);
        }
    }
}
