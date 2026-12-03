using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace X11App
{
    internal enum X11Connection { Other, Receiver, Wired, Bluetooth }

    internal sealed class DeviceCandidate
    {
        public readonly string Path;
        public readonly Guid Container;
        public X11Connection Connection { get { return Device.InputConnection(Path); } }
        public DeviceCandidate(string path, Guid container) { Path = path; Container = container; }

        public static DeviceCandidate Match(DeviceCandidate[] candidates, X11Connection connection, Guid container)
        {
            if (container == Guid.Empty || (connection != X11Connection.Receiver && connection != X11Connection.Wired)) return null;
            var matching = candidates.Where(candidate => candidate.Container == container && candidate.Connection == connection).Take(2).ToArray();
            return matching.Length == 1 ? matching[0] : null;
        }
    }

    internal sealed class ChooseDeviceException : IOException
    {
        public readonly DeviceCandidate[] Candidates;
        public ChooseDeviceException(IEnumerable<string> paths) : base("发现多个 X11 配置接口，请识别要配置的鼠标。")
        {
            Candidates = paths.Select(path => new DeviceCandidate(path, Device.ContainerOf(path))).ToArray();
        }
    }

    internal sealed class ReceiverOfflineException : IOException
    {
        public ReceiverOfflineException(Exception cause = null)
            : base("已发现 2.4G 接收器，鼠标暂未响应。请唤醒鼠标并检查底部模式开关。", cause) { }
    }

    internal sealed class DeviceNotFoundException : IOException
    {
        public DeviceNotFoundException() : base("未发现 X11 配置接口。请插入 2.4G 接收器或使用数据线。") { }
    }

    internal enum BatteryReadStatus { NotRead, Reported, Timeout, InvalidReply, IoError }

    // X11 report layout cross-checked against the vendor WebHID panel
    // and OpenMouse mouse-protocol's K-snake codec.
    internal sealed class MouseConfig
    {
        private readonly byte[] data;
        private static readonly int[] rates = { 125, 250, 500, 1000 };
        public int Active { get { return data[12] - 1; } }
        public int Count { get { return data[11]; } }
        public int Hertz { get { return rates[data[10] - 1]; } }
        public string Encoded { get { return Convert.ToBase64String(data); } }

        internal static bool SupportsRate(int hertz) { return Array.IndexOf(rates, hertz) >= 0; }

        public MouseConfig(byte[] reply)
        {
            data = (byte[])reply.Clone();
            if (data.Length != 64 || data[0] != 0xaa || data[1] != 14 ||
                data[2] != 0xa5 || data[4] != 0x2e || data[8] != 0 ||
                Count < 1 || Count > 6 || Active < 0 || Active >= Count ||
                data[10] < 1 || data[10] > rates.Length ||
                Enumerable.Range(0, Count).Any(i => Dpi(i) < 200 || Dpi(i) > 12000))
                throw new ArgumentException("设备返回的 DPI 配置无效。请唤醒鼠标后重新读取。");
        }

        public int Dpi(int stage) { return data[13 + stage * 2] | (data[14 + stage * 2] << 8); }

        public MouseConfig WithActiveStage(int stage)
        {
            if (stage < 0 || stage >= Count)
                throw new ArgumentException("请选择鼠标支持的 DPI 档位。");
            var copy = (byte[])data.Clone();
            copy[12] = (byte)(stage + 1);
            return new MouseConfig(copy);
        }

        public MouseConfig WithDpi(int stage, int dpi)
        {
            if (stage < 0 || stage >= Count || dpi < 200 || dpi > 12000 || dpi % 100 != 0)
                throw new ArgumentException("请选择有效档位和 200–12000 之间的整百 DPI。");
            var copy = (byte[])data.Clone();
            copy[13 + stage * 2] = (byte)dpi;
            copy[14 + stage * 2] = (byte)(dpi >> 8);
            return new MouseConfig(copy);
        }

        public MouseConfig WithRate(int hertz)
        {
            int index = Array.IndexOf(rates, hertz);
            if (index < 0) throw new ArgumentException("回报率档位无效。");
            var copy = (byte[])data.Clone();
            copy[10] = (byte)(index + 1);
            return new MouseConfig(copy);
        }

        public bool Matches(MouseConfig other)
        {
            // Compare the full DPI table and vendor-exposed performance fields.
            return Enumerable.Range(9, 16).Concat(Enumerable.Range(48, 6)).Concat(new[] { 55 })
                .All(i => data[i] == other.data[i]);
        }

        public byte[] ToWrite()
        {
            var packet = Device.Report(0x0f, 0xae, 0x0a, 0x2f, 1, 1, 0, 0);
            Array.Copy(data, 9, packet, 10, 16);
            Array.Copy(data, 48, packet, 49, 6);
            // The setter and getter place these two flags in opposite nibbles.
            packet[55] = (byte)((data[55] << 4) | (data[55] >> 4));
            return packet;
        }
    }

    internal sealed class Reading
    {
        public string Path, Firmware;
        public MouseConfig Config;
        public int? Battery;
        public BatteryReadStatus BatteryStatus;
        public DateTimeOffset? BatteryReadAt;
        public int? BatteryReplyLength, BatteryRawByte8, BatteryRawByte9;
        public bool Wired { get { return Path.IndexOf("vid_a8a4", StringComparison.OrdinalIgnoreCase) >= 0; } }

        internal void RecordBatteryReply(byte[] reply)
        {
            Battery = Device.DecodeBattery(reply);
            BatteryStatus = Battery.HasValue ? BatteryReadStatus.Reported : BatteryReadStatus.InvalidReply;
            BatteryReplyLength = reply == null ? (int?)null : reply.Length;
            BatteryRawByte8 = BatteryReplyLength > 8 ? (int?)reply[8] : null;
            BatteryRawByte9 = BatteryReplyLength > 9 ? (int?)reply[9] : null;
        }
    }

    internal interface IHardwareDevice : IDisposable
    {
        Reading Read(bool battery = false, bool firmware = true);
        MouseConfig WriteAndVerify(MouseConfig target);
        void CheckOnboardKeys();
    }

    internal sealed class Device : IHardwareDevice
    {
        private const int Size = 65;
        private readonly SafeFileHandle handle;
        private readonly string path;
        private Device(string path)
        {
            this.path = path;
            handle = CreateFile(path, 0xc0000000u, 3, IntPtr.Zero, 3, 0x40000000u, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new IOException("无法打开鼠标配置接口。可关闭同类配置工具后重试。", new Win32Exception(error));
            }
        }
        public void Dispose() { handle.Dispose(); }

        internal static X11Connection InputConnection(string path)
        {
            if (path.IndexOf("vid_a8a5&pid_2255", StringComparison.OrdinalIgnoreCase) >= 0) return X11Connection.Receiver;
            if (path.IndexOf("vid_a8a4&pid_2255", StringComparison.OrdinalIgnoreCase) >= 0) return X11Connection.Wired;
            if (path.IndexOf("{00001812-0000-1000-8000-00805f9b34fb}_dev_vid&012717_pid&32b0", StringComparison.OrdinalIgnoreCase) >= 0)
                return X11Connection.Bluetooth;
            return X11Connection.Other;
        }

        public static Device Connect(string expectedPath = null, DeviceCandidate selected = null)
        {
            var matches = Paths();
            if (matches.Count == 0) throw new DeviceNotFoundException();
            string chosenPath = selected == null ? matches[0] : selected.Path;
            bool selectedValid = selected != null && selected.Container != Guid.Empty &&
                matches.Contains(chosenPath, StringComparer.OrdinalIgnoreCase) && ContainerOf(chosenPath) == selected.Container;
            if (matches.Count > 1 && !selectedValid) throw new ChooseDeviceException(matches);
            if ((selected != null && !selectedValid) || (expectedPath != null && !String.Equals(chosenPath, expectedPath, StringComparison.OrdinalIgnoreCase)))
                throw new IOException("配置接口已变更，请刷新设备后重试。");
            return new Device(chosenPath);
        }

        internal static Guid ContainerOf(string path)
        {
            // DEVPKEY_Device_InstanceId and DEVPKEY_Device_ContainerId (devpkey.h).
            var instanceKey = new DevProperty { Category = new Guid("78c34fc8-104a-4aca-9ea4-524d52996e57"), Id = 256 };
            var containerKey = new DevProperty { Category = new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), Id = 2 };
            var instance = new byte[1024];
            uint type, device, length = (uint)instance.Length;
            if (CM_Get_Device_Interface_PropertyW(path, ref instanceKey, out type, instance, ref length, 0) != 0 || type != 0x12 || length < 2 || length > instance.Length)
                return Guid.Empty;
            string id = System.Text.Encoding.Unicode.GetString(instance, 0, (int)length).TrimEnd('\0');
            if (CM_Locate_DevNodeW(out device, id, 0) != 0) return Guid.Empty;
            var container = new byte[16];
            length = (uint)container.Length;
            if (CM_Get_DevNode_PropertyW(device, ref containerKey, out type, container, ref length, 0) != 0 || type != 0x0d || length != container.Length)
                return Guid.Empty;
            var result = new Guid(container);
            return result == new Guid("00000000-0000-0000-ffff-ffffffffffff") ? Guid.Empty : result;
        }

        public Reading Read(bool battery = false, bool firmware = true)
        {
            bool wired = path.IndexOf("vid_a8a4", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!wired)
            {
                try
                {
                    if (Exchange(Report(0xed, 0, 1, 0x2e, 0, 0), 900)[8] != 2)
                        throw new ReceiverOfflineException();
                }
                catch (TimeoutException ex) { throw new ReceiverOfflineException(ex); }
            }
            var reading = new Reading { Path = path, Config = ReadConfig() };
            if (firmware)
            {
                try
                {
                    var reply = Exchange(Report(3), 450);
                    if (reply.Skip(23).Take(3).All(x => x >= '0' && x <= '9'))
                        reading.Firmware = String.Join(".", reply.Skip(23).Take(3).Select(x => (char)x));
                }
                catch (IOException) { }
                catch (TimeoutException) { }
            }
            if (battery)
            {
                try
                {
                    var reply = Exchange(Report(0x30, 0xa5, 0x0b, 0x2e, 1, 1, 0, 0, 0), 450, keepTruncatedReply: true);
                    reading.RecordBatteryReply(reply);
                }
                catch (IOException) { reading.BatteryStatus = BatteryReadStatus.IoError; }
                catch (TimeoutException) { reading.BatteryStatus = BatteryReadStatus.Timeout; }
                reading.BatteryReadAt = DateTimeOffset.Now;
            }
            return reading;
        }

        internal static int? DecodeBattery(byte[] reply)
        {
            if (reply == null || reply.Length != Size - 1 || reply[0] != 0xaa || reply[1] != 0x30 ||
                reply[2] != 0xa5 || reply[4] != 0x0a || reply[8] > 100) return null;
            return reply[8];
        }

        public void CheckOnboardKeys()
        {
            var request = Report(0x08, 0xa5, 0x0b, 0x20);
            var first = DecodeOnboardKeys(Exchange(request, 900));
            var next = DecodeOnboardKeys(Exchange(request, 900));
            if (!first.SequenceEqual(next))
                throw new IOException("板载按键的两次读回不同，无法确认备份。");
        }

        internal static byte[] DecodeOnboardKeys(byte[] reply)
        {
            if (reply.Length < 40 || reply[0] != 0xaa || reply[1] != 0x08 || reply[2] != 0xa5 || reply[4] != 0x20)
                throw new IOException("板载按键查询回复格式异常。");
            var map = reply.Skip(8).Take(32).ToArray();
            if (map.All(value => value == 0xff))
                throw new IOException("设备返回全 FF，无法读取板载按键。");
            if (Enumerable.Range(0, 8).Any(slot => map[slot * 4] == 0 || map[slot * 4] == 0xff))
                throw new IOException("设备未返回完整的板载按键表。");
            return map;
        }

        private MouseConfig ReadConfig() { return new MouseConfig(Exchange(Report(0x0e, 0xa5, 0x0b, 0x2f, 1, 1, 0, 0, 0), 950)); }

        public MouseConfig WriteAndVerify(MouseConfig target)
        {
            try { Exchange(target.ToWrite(), 900); }
            catch (TimeoutException) { /* The SET reply can be absent. Verify through separate GET requests. */ }
            return VerifyWriteReadback(target, () =>
            {
                Thread.Sleep(300);
                return ReadConfig();
            });
        }

        internal static MouseConfig VerifyWriteReadback(MouseConfig target, Func<MouseConfig> readConfig)
        {
            MouseConfig actual = null;
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                actual = readConfig();
                InputTrace.Write("device.verify get=" + attempt + " target_hz=" + target.Hertz + " configured_hz=" + actual.Hertz +
                    " target_stage=" + (target.Active + 1) + " active_stage=" + (actual.Active + 1));
                if (!target.Matches(actual))
                    throw new IOException("第 " + attempt + " 次设备回读与预期不一致。请刷新检查实际值和恢复记录。");
            }
            return actual;
        }

        internal static byte[] Report(byte command, params byte[] fields)
        {
            var report = new byte[Size];
            report[1] = 0x55;
            report[2] = command;
            Array.Copy(fields, 0, report, 3, fields.Length);
            return report;
        }

        private byte[] Exchange(byte[] request, int timeout, bool keepTruncatedReply = false)
        {
            if (!HidD_FlushQueue(handle))
                throw new IOException("无法清理旧的鼠标回复，已停止本次通信。", new Win32Exception(Marshal.GetLastWin32Error()));
            if (Transfer(request, true, timeout) != Size) throw new IOException("配置报告未完整发送。");
            return ReadMatchingReply(request[2], timeout, (buffer, remaining) => Transfer(buffer, false, remaining), keepTruncatedReply);
        }

        internal static byte[] ReadMatchingReply(byte command, int timeout, Func<byte[], int, int> read, bool keepTruncatedReply)
        {
            var timer = Stopwatch.StartNew();
            var buffer = new byte[Size];
            byte[] truncatedReply = null;
            while (timer.ElapsedMilliseconds < timeout)
            {
                int count;
                try { count = read(buffer, Math.Max(1, timeout - (int)timer.ElapsedMilliseconds)); }
                catch (TimeoutException)
                {
                    if (truncatedReply != null) return truncatedReply;
                    throw;
                }
                if (count < 3 || buffer[0] != 0 || buffer[1] != 0xaa || buffer[2] != command) continue;
                if (count == Size) return buffer.Skip(1).ToArray();
                if (keepTruncatedReply && count < Size && truncatedReply == null)
                    truncatedReply = buffer.Skip(1).Take(count - 1).ToArray();
            }
            if (truncatedReply != null) return truncatedReply;
            throw new TimeoutException("鼠标回复超时。");
        }

        private int Transfer(byte[] bytes, bool write, int timeout)
        {
            using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset))
            {
                var buffer = GCHandle.Alloc(bytes, GCHandleType.Pinned);
                var ov = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(IoOverlapped)));
                try
                {
                    Marshal.StructureToPtr(new IoOverlapped { Event = ready.SafeWaitHandle.DangerousGetHandle() }, ov, false);
                    int count;
                    bool ok = write
                        ? WriteFile(handle, buffer.AddrOfPinnedObject(), bytes.Length, out count, ov)
                        : ReadFile(handle, buffer.AddrOfPinnedObject(), bytes.Length, out count, ov);
                    if (ok) return count;
                    int error = Marshal.GetLastWin32Error();
                    if (error != 997) throw new IOException("USB 通信失败。", new Win32Exception(error));
                    if (!ready.WaitOne(timeout))
                    {
                        CancelIoEx(handle, ov);
                        GetOverlappedResult(handle, ov, out count, true);
                        throw new TimeoutException("鼠标回复超时。请检查连接或唤醒鼠标。");
                    }
                    if (!GetOverlappedResult(handle, ov, out count, false))
                        throw new IOException("USB 通信中断。", new Win32Exception(Marshal.GetLastWin32Error()));
                    if (write && count != Size) throw new IOException("配置报告未完整发送。");
                    return count;
                }
                finally { Marshal.FreeHGlobal(ov); buffer.Free(); }
            }
        }

        internal static List<string> Paths()
        {
            Guid hid;
            HidD_GetHidGuid(out hid);
            IntPtr info = SetupDiGetClassDevs(ref hid, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (info == new IntPtr(-1)) throw new Win32Exception(Marshal.GetLastWin32Error());
            var paths = new List<string>();
            try
            {
                var item = new InterfaceData { Size = Marshal.SizeOf(typeof(InterfaceData)) };
                for (int i = 0; SetupDiEnumDeviceInterfaces(info, IntPtr.Zero, ref hid, i, ref item); i++)
                {
                    int needed;
                    SetupDiGetDeviceInterfaceDetail(info, ref item, IntPtr.Zero, 0, out needed, IntPtr.Zero);
                    if (needed < 8) continue;
                    var detail = Marshal.AllocHGlobal(needed);
                    try
                    {
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(info, ref item, detail, needed, out needed, IntPtr.Zero)) continue;
                        string candidate = Marshal.PtrToStringUni(IntPtr.Add(detail, 4)).ToLowerInvariant();
                        if (candidate.IndexOf("hid#vid_a8a5&pid_2255", StringComparison.Ordinal) < 0 &&
                            candidate.IndexOf("hid#vid_a8a4&pid_2255", StringComparison.Ordinal) < 0) continue;
                        using (var file = CreateFile(candidate, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                        {
                            IntPtr desc;
                            if (file.IsInvalid || !HidD_GetPreparsedData(file, out desc)) continue;
                            try
                            {
                                var caps = new ushort[32];
                                if (HidP_GetCaps(desc, caps) == 0x110000 && caps[0] == 0x10 && caps[1] == 0xff01 &&
                                    caps[2] == Size && caps[3] == Size && caps[4] == 0) paths.Add(candidate);
                            }
                            finally { HidD_FreePreparsedData(desc); }
                        }
                    }
                    finally { Marshal.FreeHGlobal(detail); }
                }
                if (Marshal.GetLastWin32Error() != 259) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally { SetupDiDestroyDeviceInfoList(info); }
            return paths;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IoOverlapped { public IntPtr Internal, InternalHigh; public uint Offset, OffsetHigh; public IntPtr Event; }
        [StructLayout(LayoutKind.Sequential)]
        private struct InterfaceData { public int Size; public Guid Guid; public uint Flags; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)]
        private struct DevProperty { public Guid Category; public uint Id; }
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern uint CM_Get_Device_Interface_PropertyW(string path, ref DevProperty key, out uint type, [Out] byte[] value, ref uint size, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern uint CM_Locate_DevNodeW(out uint device, string instance, uint flags);
        [DllImport("cfgmgr32.dll", ExactSpelling = true)] private static extern uint CM_Get_DevNode_PropertyW(uint device, ref DevProperty key, out uint type, [Out] byte[] value, ref uint size, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern SafeFileHandle CreateFile(string file, uint access, uint share, IntPtr security, int mode, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool ReadFile(SafeFileHandle file, IntPtr data, int length, out int count, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool WriteFile(SafeFileHandle file, IntPtr data, int length, out int count, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetOverlappedResult(SafeFileHandle file, IntPtr ov, out int count, bool wait);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CancelIoEx(SafeFileHandle file, IntPtr ov);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr SetupDiGetClassDevs(ref Guid guid, IntPtr enumerator, IntPtr parent, int flags);
        [DllImport("setupapi.dll", SetLastError = true)] private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr dev, ref Guid guid, int index, ref InterfaceData data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref InterfaceData dev, IntPtr detail, int size, out int needed, IntPtr deviceInfo);
        [DllImport("setupapi.dll")] private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("hid.dll")] private static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll")] private static extern bool HidD_GetPreparsedData(SafeFileHandle file, out IntPtr desc);
        [DllImport("hid.dll")] private static extern bool HidD_FreePreparsedData(IntPtr desc);
        [DllImport("hid.dll")] private static extern int HidP_GetCaps(IntPtr desc, [Out] ushort[] caps);
        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool HidD_FlushQueue(SafeFileHandle file);
    }
}
