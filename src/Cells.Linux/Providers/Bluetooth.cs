using Cells.Core;
using Tmds.DBus.Protocol;

namespace Cells.Providers;

using Objects = Dictionary<string, Dictionary<string, Dictionary<string, VariantValue>>>;

static class BlueZ
{
    public const string Service = "org.bluez", Device = "org.bluez.Device1", Battery = "org.bluez.Battery1", Adapter = "org.bluez.Adapter1";

    public static Objects Read()
    {
        var bus = Bus.System();
        return Bus.Wait(bus.CallMethodAsync(
            Bus.Message(bus, Service, "/", "GetManagedObjects", "org.freedesktop.DBus.ObjectManager"),
            static (Message m, object? _) =>
            {
                var objects = new Objects();
                var r = m.GetBodyReader();
                var end = r.ReadDictionaryStart();
                while (r.HasNext(end))
                {
                    var path = r.ReadObjectPathAsString();
                    var interfaces = objects[path] = [];
                    var inner = r.ReadDictionaryStart();
                    while (r.HasNext(inner))
                    {
                        var name = r.ReadString();
                        interfaces[name] = r.ReadDictionaryOfStringToVariantValue();
                    }
                }
                return objects;
            }));
    }

    public static string? String(this Dictionary<string, VariantValue> d, string key) =>
        d.TryGetValue(key, out var v) && v.Type == VariantValueType.String ? v.GetString() : null;

    public static bool Flag(this Dictionary<string, VariantValue> d, string key) =>
        d.TryGetValue(key, out var v) && v.Type == VariantValueType.Bool && v.GetBool();
}

// Paired devices whose level BlueZ knows: LE devices through the GATT battery service, headsets through HFP
// when the sound server passes it on.
sealed class Bluetooth : IProvider
{
    public static IReadOnlyList<(string Key, string Name)> ConnectedDevices { get; private set; } = [];

    public string Name => "Bluetooth";

    public void Poll(PollContext ctx)
    {
        ConnectedDevices = [];
        Objects objects;
        try { objects = BlueZ.Read(); }
        catch (Exception ex)
        {
            // No Bluetooth on this machine is not an error.
            ctx.Note("  " + ex.Message);
            Bus.Failed(ex);
            return;
        }

        var connected = new List<(string, string)>();
        foreach (var interfaces in objects.Values)
        {
            if (!interfaces.TryGetValue(BlueZ.Device, out var d) || !d.Flag("Connected")) continue;
            if (d.String("Address")?.ToLowerInvariant() is not { } address) continue;
            var name = d.String("Alias") ?? d.String("Name") ?? address;
            var key = $"bt:{address}";
            connected.Add((key, name));
            // The vendor protocol already read it over the same link.
            if (ctx.IsHandled(address)) continue;
            if (!interfaces.TryGetValue(BlueZ.Battery, out var battery) || !battery.TryGetValue("Percentage", out var level)) continue;
            ctx.Note($"  {name} level={level.GetByte()} icon={d.String("Icon")}");
            ctx.Add(new Reading(key, name, Kinds.Guess(name, KindOf(d.String("Icon"))), level.GetByte()));
        }
        ConnectedDevices = connected;
    }

    static DeviceKind KindOf(string? icon) => icon switch
    {
        "input-mouse" => DeviceKind.Mouse,
        "input-keyboard" => DeviceKind.Keyboard,
        "input-gaming" => DeviceKind.Gamepad,
        "input-tablet" => DeviceKind.Pen,
        "audio-headset" or "audio-headphones" => DeviceKind.Headset,
        "audio-card" => DeviceKind.Speaker,
        "phone" => DeviceKind.Phone,
        "computer" => DeviceKind.Computer,
        _ => DeviceKind.Other,
    };
}

// AirPods and Beats only share their level in adverts. While a pair is connected, a short scan every two
// minutes picks them up; scanning all the time would take air time away from the sound.
sealed class AirPods : IProvider
{
    static readonly TimeSpan Every = TimeSpan.FromMinutes(2), Listen = TimeSpan.FromSeconds(4);
    DateTime scannedAt;
    Reading? last;

    public string Name => "AirPods";

    public void Poll(PollContext ctx)
    {
        var pods = Bluetooth.ConnectedDevices.FirstOrDefault(d => AppleAdvert.Matches(d.Name));
        if (pods.Key == null || ctx.Has(pods.Key))
        {
            last = null;
            scannedAt = default;
            return;
        }
        if (DateTime.Now - scannedAt >= Every)
        {
            scannedAt = DateTime.Now;
            byte[]? data = null;
            try { data = Scan(); }
            catch (Exception ex)
            {
                ctx.Note("  " + ex.Message);
                Bus.Failed(ex);
            }
            ctx.Note($"  {pods.Name} advert={PollContext.Hex(data, 27)}");
            last = data != null ? AppleAdvert.Read(data, pods.Key, pods.Name) : null;
        }
        if (last != null) ctx.Replace(last);
    }

    static byte[]? Scan()
    {
        var adapters = BlueZ.Read().Where(o => o.Value.TryGetValue(BlueZ.Adapter, out var a) && a.Flag("Powered")).Select(o => o.Key).ToList();
        var bus = Bus.System();
        void Call(string adapter, string method, string? signature = null, Bus.Body? body = null) =>
            Bus.Wait(bus.CallMethodAsync(Bus.Message(bus, BlueZ.Service, adapter, method, BlueZ.Adapter, signature, body)));

        var started = new List<string>();
        try
        {
            foreach (var adapter in adapters)
            {
                Call(adapter, "SetDiscoveryFilter", "a{sv}", (ref MessageWriter w) =>
                    w.WriteDictionary(new Dictionary<string, VariantValue> { ["Transport"] = "le", ["DuplicateData"] = true }));
                Call(adapter, "StartDiscovery");
                started.Add(adapter);
            }
            Thread.Sleep(Listen);
            return Strongest(BlueZ.Read());
        }
        finally
        {
            foreach (var adapter in started)
                try { Call(adapter, "StopDiscovery"); }
                catch (Exception ex) { Log.Error(ex); }
        }
    }

    // RSSI is only present for devices heard during the current scan.
    static byte[]? Strongest(Objects objects)
    {
        byte[]? best = null;
        short bestRssi = AppleAdvert.MinRssi;
        foreach (var interfaces in objects.Values)
        {
            if (!interfaces.TryGetValue(BlueZ.Device, out var d) || !d.TryGetValue("RSSI", out var rssi) || rssi.GetInt16() < bestRssi) continue;
            if (!d.TryGetValue("ManufacturerData", out var makers)) continue;
            for (int i = 0; i < makers.Count; i++)
            {
                var (company, value) = makers.GetDictionaryEntry(i);
                if (company.GetUInt16() != AppleAdvert.Company) continue;
                if (value.Type == VariantValueType.Variant) value = value.GetVariantValue();
                var data = value.GetArray<byte>();
                if (data.Length < 9 || data[0] != AppleAdvert.Proximity) continue;
                best = data;
                bestRssi = rssi.GetInt16();
            }
        }
        return best;
    }
}
