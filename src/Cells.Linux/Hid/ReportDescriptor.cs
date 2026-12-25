namespace Cells.Hid;

enum ReportType { Input, Output, Feature }

// A top-level collection and the size of its reports in bytes, without the report id.
sealed class HidCollection
{
    public ushort UsagePage { get; init; }
    public ushort Usage { get; init; }
    // Whether the interface puts a report id in front of its reports.
    public bool Numbered { get; set; }
    public Dictionary<(ReportType Type, byte Id), int> Reports { get; } = [];

    public int Size(ReportType type, byte id) => Reports.GetValueOrDefault((type, id), -1);

    // Windows counts the report id byte even when the device doesn't send one; the protocols rely on that.
    public int Longest(ReportType type) => Reports.Where(r => r.Key.Type == type).Select(r => r.Value + 1).DefaultIfEmpty(0).Max();
}

// hidraw gives one node per interface, while Windows splits an interface into its top-level collections.
// This does the same split, so providers can look for a collection by usage on both systems.
static class ReportDescriptor
{
    struct Globals
    {
        public ushort Page;
        public int Size, Count;
        public byte Id;
    }

    public static List<HidCollection> Parse(ReadOnlySpan<byte> d)
    {
        var collections = new List<HidCollection>();
        var bits = new Dictionary<(ReportType, byte), long>();
        var stack = new Stack<Globals>();
        var g = new Globals();
        HidCollection? current = null;
        uint? usage = null;
        bool longUsage = false, numbered = false;
        int depth = 0;

        for (int i = 0; i < d.Length;)
        {
            byte prefix = d[i++];
            if (prefix == 0xFE)
            {
                if (i >= d.Length) break;
                i += 2 + d[i];
                continue;
            }
            int size = (prefix & 3) == 3 ? 4 : prefix & 3;
            if (i + size > d.Length) break;
            uint value = 0;
            for (int b = 0; b < size; b++) value |= (uint)d[i + b] << (8 * b);
            i += size;

            switch (prefix & 0xFC)
            {
                case 0x04: g.Page = (ushort)value; break;
                case 0x74: g.Size = (int)value; break;
                case 0x94: g.Count = (int)value; break;
                case 0x84:
                    g.Id = (byte)value;
                    numbered = true;
                    break;
                case 0xA4: stack.Push(g); break;
                case 0xB4: if (stack.Count > 0) g = stack.Pop(); break;

                case 0x08 when usage == null:
                    usage = value;
                    longUsage = size == 4;
                    break;

                case 0xA0:
                    if (depth++ == 0)
                    {
                        current = new HidCollection
                        {
                            UsagePage = longUsage ? (ushort)(usage!.Value >> 16) : g.Page,
                            Usage = (ushort)(usage ?? 0),
                        };
                        collections.Add(current);
                        bits.Clear();
                    }
                    usage = null;
                    longUsage = false;
                    break;

                case 0xC0:
                    if (depth > 0 && --depth == 0 && current != null)
                    {
                        foreach (var (key, count) in bits) current.Reports[key] = (int)((count + 7) / 8);
                        current = null;
                    }
                    usage = null;
                    longUsage = false;
                    break;

                case 0x80: Field(ReportType.Input); break;
                case 0x90: Field(ReportType.Output); break;
                case 0xB0: Field(ReportType.Feature); break;
            }

            void Field(ReportType type)
            {
                var key = (type, g.Id);
                bits[key] = bits.GetValueOrDefault(key) + (long)g.Size * g.Count;
                usage = null;
                longUsage = false;
            }
        }

        foreach (var c in collections) c.Numbered = numbered;
        return collections;
    }
}
