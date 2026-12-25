using Cells.Core;

namespace Cells.Providers;

// Apple "proximity pairing" advert (type 07 under company id 004C), as sent by AirPods and Beats.
static class AppleAdvert
{
    public const ushort Company = 0x004C;
    public const byte Proximity = 0x07;
    public const short MinRssi = -65;
    static readonly string[] Names = ["airpods", "beats", "powerbeats"];

    public static bool Matches(string name) => Names.Any(n => name.Contains(n, StringComparison.OrdinalIgnoreCase));

    public static Reading? Read(byte[] data, string key, string name)
    {
        bool flip = (data[5] & 0x20) == 0;
        int hi = data[6] >> 4, lo = data[6] & 0x0F, chargingBits = data[7] >> 4, box = data[7] & 0x0F;
        int left = flip ? hi : lo, right = flip ? lo : hi;
        bool leftCharging = (chargingBits & (flip ? 2 : 1)) != 0, rightCharging = (chargingBits & (flip ? 1 : 2)) != 0;

        static string Part(string label, int v) => v <= 10 ? $"{label} {v * 10}" : "";
        var buds = new[] { left, right }.Where(v => v <= 10).ToList();
        if (buds.Count == 0) return null;
        var detail = string.Join("  ", new[] { Part("L", left), Part("R", right), Part("Case", box) }.Where(s => s.Length > 0));
        return new Reading(key, name, DeviceKind.Earbuds, buds.Min() * 10, leftCharging || rightCharging, detail);
    }
}
