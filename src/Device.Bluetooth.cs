using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace X11App
{
    public sealed class BluetoothHidCollection
    {
        public int page, usage, inputBytes, outputBytes, featureBytes;
    }

    internal sealed partial class Device
    {
        // Inspect only the descriptors of siblings of the already identified, paired X11.
        // These observations never add a candidate to Device.Paths or grant write access.
        internal static BluetoothHidCollection[] BluetoothCollections(ulong address)
        {
            if (address == 0) return null;
            Guid hid;
            HidD_GetHidGuid(out hid);
            uint size;
            if (CM_Get_Device_Interface_List_SizeW(out size, ref hid, null, 0) != 0 || size == 0 || size > 1024 * 1024)
                return null;
            var paths = new byte[size * 2];
            if (CM_Get_Device_Interface_ListW(ref hid, null, paths, size, 0) != 0) return null;
            var result = new List<BluetoothHidCollection>();
            foreach (string path in Encoding.Unicode.GetString(paths).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!path.StartsWith(@"\\?\hid#{00001812-0000-1000-8000-00805f9b34fb}", StringComparison.OrdinalIgnoreCase)) continue;
                ulong parent;
                int? ignored;
                if (!TryResolveLeParent(path, out parent, out ignored)) return null;
                if (parent != address) continue;
                using (var file = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    IntPtr desc;
                    if (file.IsInvalid || !HidD_GetPreparsedData(file, out desc)) return null;
                    try
                    {
                        var caps = new ushort[32];
                        if (HidP_GetCaps(desc, caps) != 0x110000) return null;
                        result.Add(new BluetoothHidCollection { page = caps[1], usage = caps[0], inputBytes = caps[2],
                            outputBytes = caps[3], featureBytes = caps[4] });
                    }
                    finally { HidD_FreePreparsedData(desc); }
                }
            }
            return result.Exists(item => item.page == 1 && item.usage == 2) ? result.ToArray() : null;
        }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern uint CM_Get_Device_Interface_List_SizeW(out uint size, ref Guid guid, string instance, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern uint CM_Get_Device_Interface_ListW(ref Guid guid, string instance, [Out] byte[] paths, uint size, uint flags);
    }
}
