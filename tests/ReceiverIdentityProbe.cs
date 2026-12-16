using System;
using System.Linq;

namespace X11App
{
    // Compile with Device.cs and InputTrace.cs. Run independently of the GUI only during a controlled hardware check.
    internal static class ReceiverIdentityProbe
    {
        private static int Main(string[] args)
        {
            if (args.Length != 1 || args[0] != "--receiver-version") return 2;
            try
            {
                var candidates = Device.Paths();
                if (candidates.Count != 1 || !Device.IsConfigurationPath(candidates.Single(), X11Connection.Receiver))
                {
                    Console.WriteLine("A single matching receiver configuration collection is required.");
                    return 3;
                }
                using (var device = Device.Connect(candidates[0]))
                {
                    var reading = new Reading();
                    device.ReadFirmware(null, reading);
                    Console.WriteLine("GET 03 firmware={0} prefix_sha256={1}", reading.Firmware ?? "unavailable",
                        reading.VersionPrefixHash ?? "unavailable");
                    return reading.Firmware == null ? 4 : 0;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Receiver version read: " + ex.GetType().Name);
                return 1;
            }
        }
    }
}
