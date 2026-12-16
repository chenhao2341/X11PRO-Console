using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace X11App
{
    internal sealed class LegacyFile
    {
        public string Name;
        public int Count;
        public IList<LegacyMacro> Entries;
    }

    internal sealed class LegacyMacro
    {
        public string Name;
        public Macro Macro;
        public string Problem;
        public bool IsExtra;
        public int Slot;
    }

    internal static class LegacyG502
    {
        private const int MaxFileBytes = 4 * 1024 * 1024;
        private const int MaxRecordBytes = 4096;
        private const int NameBytes = 60;
        private const int EventBytes = 8;

        internal static List<Macro> PlanImport(IEnumerable<Macro> existing, IEnumerable<Macro> selected)
        {
            return PlanImport(existing, selected.ToArray(), null, null);
        }

        internal static bool SameVersion(Macro stored, Macro entry)
        {
            return !stored.SideSwitchTakeover && stored.Mode == entry.Mode && stored.Repeat == entry.Repeat &&
                (IsLegacyName(stored.Name, entry.Name) || IsLegacyName(entry.Name, stored.Name)) &&
                stored.Lines.SequenceEqual(entry.Lines);
        }

        // Classify every row against the library and earlier *selected* records only.
        internal static List<Macro> PlanImport(IEnumerable<Macro> existing, Macro[] entries,
            ISet<int> selection, Action<int, Macro, Macro> describe)
        {
            var known = existing.ToList();
            var names = new HashSet<string>(known.Select(m => m.Name), StringComparer.OrdinalIgnoreCase);
            var added = new List<Macro>();
            for (int row = 0; row < entries.Length; row++)
            {
                var entry = entries[row];
                if (entry == null) continue;
                var match = known.FirstOrDefault(m => SameVersion(m, entry));
                if (match != null)
                {
                    if (describe != null) describe(row, null, match);
                    continue;
                }

                string name = entry.Name;
                var conflict = known.FirstOrDefault(m => String.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
                for (int i = 2; names.Contains(name); i++)
                {
                    string suffix = " (导入 " + i + ")";
                    name = entry.Name.Substring(0, Math.Min(entry.Name.Length, 40 - suffix.Length)).TrimEnd() + suffix;
                }
                var imported = new Macro { Name = name, Category = entry.Category, Mode = entry.Mode, Repeat = entry.Repeat,
                    Lines = entry.Lines, Note = entry.Note };
                if (describe != null) describe(row, imported, conflict);
                if (selection != null && !selection.Contains(row)) continue;
                if (known.Count >= Preferences.MaxMacros && describe == null)
                    throw new ArgumentException("宏库最多保存 " + Preferences.MaxMacros + " 条。请选择较少的宏。");
                names.Add(name);
                known.Add(imported);
                added.Add(imported);
            }
            return added;
        }

        private static bool IsLegacyName(string stored, string candidate)
        {
            if (String.Equals(stored, candidate, StringComparison.OrdinalIgnoreCase)) return true;
            foreach (string suffixPrefix in new[] { " (导入 ", " (DAT ", " (G502 " })
            {
                int separator = stored.LastIndexOf(suffixPrefix, StringComparison.Ordinal);
                if (separator <= 0 || !stored.EndsWith(")", StringComparison.Ordinal)) continue;
                string suffix = stored.Substring(separator);
                int number;
                if (suffix.Length <= suffixPrefix.Length + 1 ||
                    !Int32.TryParse(suffix.Substring(suffixPrefix.Length, suffix.Length - suffixPrefix.Length - 1), out number) ||
                    number < 2) continue;
                string truncated = candidate.Substring(0, Math.Min(candidate.Length, 40 - suffix.Length)).TrimEnd();
                if (String.Equals(stored.Substring(0, separator), truncated, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public static LegacyFile Load(string path)
        {
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > MaxFileBytes) throw new InvalidDataException("DAT 宏文件超过 4 MB。");
                using (var reader = new StreamReader(stream, Encoding.GetEncoding(936), true))
                    return Parse(reader, Path.GetFileNameWithoutExtension(path));
            }
        }

        public static LegacyFile Parse(TextReader source, string fileName)
        {
            var data = new Dictionary<int, string>();
            string section = "", line, version = null;
            int? count = null;
            while ((line = source.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
                if (line[0] == '[' && line[line.Length - 1] == ']')
                {
                    section = line.Substring(1, line.Length - 2).Trim().ToUpperInvariant();
                    continue;
                }
                int separator = line.IndexOf('=');
                if (separator < 0) continue;
                string key = line.Substring(0, separator).Trim();
                if (section == "INIT" && key.Equals("DAT_VER", StringComparison.OrdinalIgnoreCase))
                    version = line.Substring(separator + 1).Trim();
                if (section != "MACROS") continue;
                if (key.Equals("macroNum", StringComparison.OrdinalIgnoreCase))
                {
                    int value;
                    if (count.HasValue || !Int32.TryParse(line.Substring(separator + 1), NumberStyles.None,
                        CultureInfo.InvariantCulture, out value) || value > 256)
                        throw new InvalidDataException("DAT 文件的宏数量无效。");
                    count = value;
                }
                else
                {
                    int slot;
                    if (!Int32.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out slot) || slot >= 256) continue;
                    if (data.ContainsKey(slot)) throw new InvalidDataException("DAT 文件内同一宏编号出现两次。");
                    data.Add(slot, line.Substring(separator + 1).Trim());
                }
            }
            if (!count.HasValue) throw new InvalidDataException("DAT 文件缺少 [Macros] 段或 macroNum。");
            if (version != null && version != "3" && version != "2" && version != "1" && version != "0")
                throw new InvalidDataException("暂不支持这个 DAT 版本 " + version + "。");

            var entries = new List<LegacyMacro>();
            var slots = Enumerable.Range(0, count.Value).Concat(data.Keys.Where(index => index >= count.Value).OrderBy(index => index));
            foreach (int index in slots)
            {
                var entry = new LegacyMacro { Name = "第 " + (index + 1) + " 条宏", IsExtra = index >= count.Value, Slot = index };
                try
                {
                    string record;
                    if (!data.TryGetValue(index, out record)) throw new InvalidDataException("缺少这条宏的数据。");
                    byte[] bytes = Decode(record);
                    string name = ReadName(bytes);
                    if (Preferences.GoodName(name)) entry.Name = name;
                    entry.Macro = ConvertRecord(entry.Name, bytes, version);
                }
                catch (ArgumentException e) { entry.Problem = e.Message; }
                catch (InvalidDataException e) { entry.Problem = e.Message; }
                entries.Add(entry);
            }
            return new LegacyFile { Name = fileName, Count = count.Value, Entries = entries };
        }

        // Each three-digit group represents one byte.
        // The record starts with a 60-byte UTF-16LE name field.
        private static byte[] Decode(string digits)
        {
            if (digits.Length < 75 * 3 || digits.Length > MaxRecordBytes * 3 || digits.Length % 3 != 0)
                throw new InvalidDataException("宏记录长度不符合 DAT 格式。");
            var bytes = new byte[digits.Length / 3];
            for (int index = 0; index < bytes.Length; index++)
            {
                int offset = index * 3;
                int a = digits[offset] - '0', b = digits[offset + 1] - '0', c = digits[offset + 2] - '0';
                int value = 100 * a + 10 * b + c;
                if (a < 0 || a > 9 || b < 0 || b > 9 || c < 0 || c > 9 || value > 255)
                    throw new InvalidDataException("宏记录含有非法字节。");
                bytes[index] = (byte)value;
            }
            return bytes;
        }

        private static string ReadName(byte[] bytes)
        {
            int length = 0;
            while (length < NameBytes && (bytes[length] != 0 || bytes[length + 1] != 0)) length += 2;
            try { return new UnicodeEncoding(false, false, true).GetString(bytes, 0, length).Trim(); }
            catch (DecoderFallbackException) { return ""; }
        }

        private static int Word(byte[] bytes, int offset)
        {
            return bytes[offset] | bytes[offset + 1] << 8;
        }

        private static Macro ConvertRecord(string name, byte[] bytes, string version)
        {
            // Some files omit DAT_VER but carry the v3 extension at byte 76.
            int start = version == "3" || (version == null && bytes.Length >= 81 && bytes[76] == 10) ? 81 : 75;
            int count = Word(bytes, 63);
            if (count <= 0 || count > (bytes.Length - start) / EventBytes)
                throw new InvalidDataException("宏动作数量与文件长度不符，或此宏为空。");

            int repeat = Math.Max(1, Word(bytes, 61));
            int mode = bytes[60] & 3;
            if (mode == 3) throw new InvalidDataException("无法识别此宏的循环方式。");
            // The DAT loop modes are stored as 2, 1, or 0.
            string modeName = mode == 2 ? "按住执行" : mode == 1 ? "再次按下停止" :
                repeat == 1 ? "单次" : "定次循环";

            var lines = new List<string>(count * 2);
            for (int i = 0; i < count; i++)
            {
                int p = start + i * EventBytes;
                int kind = bytes[p], code = bytes[p + 1], x = Word(bytes, p + 2), y = Word(bytes, p + 4), delay = Word(bytes, p + 6);
                try
                {
                    var line = ActionLine(kind, code, x, y);
                    if (line != null) lines.Add(line);
                    if (delay > 0) lines.Add("等待 " + delay);
                }
                catch (ArgumentException e) { throw new InvalidDataException("第 " + (i + 1) + " 个动作：" + e.Message); }
            }
            return new Macro
            {
                Name = name,
                Mode = modeName,
                Repeat = mode == 0 ? repeat : 1,
                Lines = MacroStep.ParseAll(lines).Select(step => step.ToString()).ToArray()
            };
        }

        private static string ActionLine(int kind, int code, int x, int y)
        {
            if (kind == 0 && code == 0 && x == 0 && y == 0) return null;
            if (code == 0xf6 && kind >= 3 && kind <= 6)
            {
                // The four movement event kinds encode the signs of X and Y.
                return "移动 " + (kind <= 4 ? -x : x) + " " + ((kind & 1) != 0 ? -y : y);
            }
            if (code == 0xf8) throw new ArgumentException("这条 DPI 动作依赖原设备，无法作为 X11PRO 宏导入。");
            // These events reference a separate legacy configuration block.
            if (code == 0xf9 && kind >= 0x0d && kind <= 0x0f)
                throw new ArgumentException("此动作引用旧驱动的附加配置，暂无法等效回放。");
            if (kind >= 1 && kind <= 2 && code >= 0xf0 && code <= 0xf2 && (x != 0 || y != 0))
                throw new ArgumentException("旧驱动鼠标动作含有额外参数，暂无法确认等效回放。");
            if (kind != 1 && kind != 2 || x != 0 || y != 0)
                throw new ArgumentException(String.Format("暂不支持旧驱动事件 0x{0:X2}/0x{1:X2}。", kind, code));

            string operation = kind == 1 ? "按下 " : "松开 ";
            // DAT button codes use F0 for left, F1 for right, and F2 for middle.
            if (code == 0xf0 || code == 0xf1 || code == 0xf2)
                return "鼠标" + operation + (code == 0xf0 ? "左键" : code == 0xf1 ? "右键" : "中键");
            if (code < 8 || code >= 0xf0 || !Enum.IsDefined(typeof(System.Windows.Forms.Keys), code))
                throw new ArgumentException(String.Format("暂不支持键码 0x{0:X2}。", code));
            return operation + MacroStep.KeyName((System.Windows.Forms.Keys)code);
        }
    }
}
