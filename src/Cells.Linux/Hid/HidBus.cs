using System.Globalization;
using System.Text.RegularExpressions;
using Cells.Core;

namespace Cells.Hid;

public sealed partial class HidInfo
{
    internal HidCollection Collection { get; init; } = new();
}

// Lists hidraw nodes from sysfs, one entry per top-level collection.
public static partial class HidBus
{
    const string Class = "/sys/class/hidraw";
    static readonly Dictionary<string, List<HidInfo>> cache = [];

    public static List<HidInfo> List()
    {
        var found = new List<(int Number, string Node, string Device)>();
        if (Directory.Exists(Class))
            foreach (var link in Directory.EnumerateFileSystemEntries(Class))
            {
                var node = Path.GetFileName(link);
                if (!int.TryParse(node.AsSpan("hidraw".Length), out int number)) continue;
                // .../<hid device>/hidraw/hidrawN
                if (SysFs.Resolve(link) is { } real && Path.GetDirectoryName(Path.GetDirectoryName(real)) is { } device)
                    found.Add((number, node, device));
            }

        var list = new List<HidInfo>();
        lock (cache)
        {
            foreach (var (_, node, device) in found.OrderBy(f => f.Number))
            {
                if (!cache.TryGetValue(device, out var infos)) cache[device] = infos = Describe("/dev/" + node, device);
                // Checked every time: the permission arrives a moment after the node, or when the udev rule is installed.
                bool open = infos.Count > 0 && Native.Access(infos[0].Path, Native.CanRead | Native.CanWrite) == 0;
                foreach (var info in infos) info.Accessible = open;
                list.AddRange(infos);
            }
            foreach (var gone in cache.Keys.Except(found.Select(f => f.Device)).ToList()) cache.Remove(gone);
        }
        return list;
    }

    static List<HidInfo> Describe(string node, string device)
    {
        try
        {
            // hid-logitech-dj adds a virtual node under the receiver for every paired device. They are reached
            // through the receiver itself, the same way as on Windows.
            if (IsHidDevice(Path.GetFileName(Path.GetDirectoryName(device)) ?? "")) return [];

            var uevent = SysFs.Uevent(device);
            var id = uevent.GetValueOrDefault("HID_ID", "").Split(':');
            if (id.Length != 3) return [];
            var (vid, pid) = (Number(id[1]), Number(id[2]));
            var unique = uevent.GetValueOrDefault("HID_UNIQ", "");
            var name = uevent.GetValueOrDefault("HID_NAME", "");
            bool bluetooth = Number(id[0]) == 5;
            var usb = SysFs.UsbDevice(device);
            var number = SysFs.Text(Path.Combine(Path.GetDirectoryName(device)!, "bInterfaceNumber"));

            return ReportDescriptor.Parse(File.ReadAllBytes(Path.Combine(device, "report_descriptor"))).Select(c => new HidInfo
            {
                Path = node,
                Vid = vid,
                Pid = pid,
                UsagePage = c.UsagePage,
                Usage = c.Usage,
                InLen = c.Longest(ReportType.Input),
                OutLen = c.Longest(ReportType.Output),
                FeatLen = c.Longest(ReportType.Feature),
                Product = usb != null && SysFs.Text(Path.Combine(usb, "product")) is { Length: > 0 } product ? product : name,
                Serial = usb != null ? SysFs.Text(Path.Combine(usb, "serial")) ?? "" : unique.Replace(":", ""),
                Interface = number != null ? Number(number) : -1,
                Bluetooth = bluetooth,
                Group = GroupOf(device),
                Collection = c,
            }).ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            return [];
        }
    }

    // The USB device, or the address of a Bluetooth one, shared by everything that belongs to one physical device.
    public static string GroupOf(string device)
    {
        if (SysFs.UsbDevice(device) is { } usb) return usb;
        var unique = SysFs.Uevent(device).GetValueOrDefault("HID_UNIQ", "").ToLowerInvariant();
        return AddressRx().IsMatch(unique) ? unique : device;
    }

    static ushort Number(string hex) => (ushort)uint.Parse(hex, NumberStyles.HexNumber);

    public static bool IsHidDevice(string name) => DeviceRx().IsMatch(name);

    [GeneratedRegex("^[0-9A-F]{4}:[0-9A-F]{4}:[0-9A-F]{4}\\.[0-9A-F]{4}$")]
    private static partial Regex DeviceRx();

    [GeneratedRegex("^([0-9a-f]{2}:){5}[0-9a-f]{2}$")]
    private static partial Regex AddressRx();
}
