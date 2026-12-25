using Cells.Core;
using Cells.Hid;

namespace Cells.Providers;

// An entry of /sys/class/power_supply.
sealed class PowerSupply(string dir)
{
    public static IEnumerable<PowerSupply> Batteries(bool peripheral)
    {
        const string root = "/sys/class/power_supply";
        if (!Directory.Exists(root)) yield break;
        foreach (var dir in Directory.EnumerateFileSystemEntries(root).Order(StringComparer.Ordinal))
        {
            var supply = new PowerSupply(dir);
            if (supply.Text("type") == "Battery" && supply.Text("scope") == "Device" == peripheral) yield return supply;
        }
    }

    public string Name => Path.GetFileName(dir);
    public string? Text(string attribute) => SysFs.Text(Path.Combine(dir, attribute));
    public long? Number(string attribute) => SysFs.Number(Path.Combine(dir, attribute));
    public string? Device => SysFs.Resolve(Path.Combine(dir, "device"));

    public string Status => Text("status") ?? "Unknown";
    public bool Charging => Status is "Charging" or "Full";

    // Controllers without a fuel gauge only report a rough step.
    public (int Pct, bool Rough)? Level()
    {
        if (Number("capacity") is >= 0 and <= 100 and var exact) return ((int)exact, false);
        return Text("capacity_level") switch
        {
            "Critical" => (5, true),
            "Low" => (30, true),
            "Normal" => (65, true),
            "High" => (85, true),
            "Full" => (100, true),
            _ => null,
        };
    }
}

// Laptop battery. Machines with two packs are shown as one.
sealed class SystemBattery : IProvider
{
    public string Name => "System battery";

    public void Poll(PollContext ctx)
    {
        double left = 0, full = 0, rate = 0;
        var levels = new List<int>();
        bool charging = false, discharging = false;
        foreach (var b in PowerSupply.Batteries(peripheral: false))
        {
            if (b.Number("present") == 0 || b.Level() is not { } level) continue;
            ctx.Note($"  {b.Name} {level.Pct}% {b.Status}");
            levels.Add(level.Pct);
            charging |= b.Status == "Charging";
            discharging |= b.Status == "Discharging";
            var energy = b.Number("energy_now") is { } ? "energy" : "charge";
            left += b.Number(energy + "_now") ?? 0;
            full += b.Number(energy + "_full") ?? 0;
            rate += Math.Abs(b.Number(energy == "energy" ? "power_now" : "current_now") ?? 0);
        }
        if (levels.Count == 0) return;

        int pct = levels.Count > 1 && full > 0 ? (int)Math.Round(100 * left / full) : (int)Math.Round(levels.Average());
        string? detail = null;
        if (discharging && rate > 0 && left > 0)
        {
            var time = TimeSpan.FromHours(left / rate);
            if (time < TimeSpan.FromDays(2)) detail = $"{(int)time.TotalHours}h {time.Minutes:00}m left";
        }
        // Held at a charge limit the battery reports "Not charging" while the machine runs from the wall.
        ctx.Add(new Reading("system", "This PC", DeviceKind.Computer, pct, charging || !discharging, detail));
    }
}

// Peripherals the kernel reads by itself: HID battery strength, Xbox pads (xone, xpadneo), Nintendo pads, Wacom,
// and the Logitech and PlayStation drivers when the vendor protocol has no access to the device.
sealed class KernelBatteries : IProvider
{
    public string Name => "Kernel";

    public void Poll(PollContext ctx)
    {
        var covered = new HashSet<string>();
        foreach (var b in PowerSupply.Batteries(peripheral: true))
        {
            var device = b.Device;
            var group = device != null ? HidBus.GroupOf(device) : b.Name;
            if (ctx.IsHandled(group)) continue;
            var members = ctx.Hid.Where(h => h.Group == group).ToList();
            // Pens report a stale level, and touch screens invent one for a pen that isn't there.
            if (members.Any(h => h.UsagePage == 0x0D)) continue;

            var level = b.Level();
            bool online = level != null && b.Number("online") != 0 && b.Number("present") != 0;
            ctx.Note($"  {b.Name} {b.Text("model_name")} {level?.Pct}% {b.Status} online={online}");
            var name = NameOf(b, members);
            var fallback = members.Any(h => h is { UsagePage: 1, Usage: 6 }) ? DeviceKind.Keyboard
                : members.Any(h => h is { UsagePage: 1, Usage: 2 }) ? DeviceKind.Mouse
                : members.Any(h => h is { UsagePage: 1, Usage: 4 or 5 }) ? DeviceKind.Gamepad
                : DeviceKind.Other;
            bool bluetooth = members.Any(h => h.Bluetooth);
            var serial = b.Text("serial_number");
            var key = bluetooth ? $"bt:{group}" : $"kernel:{(serial is { Length: > 0 } ? serial : name).ToLowerInvariant()}";
            if (online) covered.Add(group);
            ctx.Add(new Reading(key, name, Kinds.Guess(name, fallback), online ? level!.Value.Pct : -1, online && b.Charging,
                level?.Rough == true ? "Approximate" : null));
        }

        foreach (var h in ctx.Hid)
            if (ctx.IsClaimed(h) && !ctx.IsHandled(h.Group) && !covered.Contains(h.Group)) ctx.Blocked.Add(h.Group);
    }

    static string NameOf(PowerSupply b, List<HidInfo> members)
    {
        // Drivers often put an address or a serial number where the model belongs.
        var model = b.Text("model_name") ?? "";
        if (model.Length > 0 && !model.Contains(':')) return model;
        return Curves.Clean(members.FirstOrDefault()?.Product ?? "", "Wireless device");
    }
}
