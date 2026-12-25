namespace Cells.Hid;

// One HID top-level collection. A physical device usually exposes several; Group ties them together.
public sealed partial class HidInfo
{
    public required string Path { get; init; }
    public ushort Vid { get; init; }
    public ushort Pid { get; init; }
    public ushort UsagePage { get; init; }
    public ushort Usage { get; init; }
    public int InLen { get; init; }
    public int OutLen { get; init; }
    public int FeatLen { get; init; }
    public string Product { get; init; } = "";
    public string Serial { get; init; } = "";
    public int Interface { get; init; } = -1;
    public string Group { get; init; } = "";
    public bool Bluetooth { get; init; }
    public bool Accessible { get; set; } = true;

    public bool IsVendor => UsagePage >= 0xFF00;

    public override string ToString() =>
        $"{Vid:X4}:{Pid:X4} mi{Interface:00} {UsagePage:X4}:{Usage:X4} in{InLen} out{OutLen} feat{FeatLen} \"{Product}\"{(Bluetooth ? " bt" : "")}";
}
