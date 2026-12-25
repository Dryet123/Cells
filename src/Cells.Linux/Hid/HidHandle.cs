using System.Runtime.InteropServices;

namespace Cells.Hid;

// Open HID collection on top of its hidraw node, with the same contract as the Windows one: requests start
// with the report id (0x00 when the device has none), replies carry the id only if the device sends it.
public sealed class HidHandle : IDisposable
{
    public HidInfo Info { get; }
    readonly byte[] buffer = new byte[4096];
    int fd;

    HidHandle(HidInfo info, int fd)
    {
        Info = info;
        this.fd = fd;
    }

    public static HidHandle? Open(HidInfo info, bool io = true)
    {
        int fd = Native.Open(info.Path, Native.ReadWrite | Native.NonBlock | Native.CloseOnExec);
        return fd >= 0 ? new HidHandle(info, fd) : null;
    }

    // Sized for the report being sent; a report the descriptor doesn't mention gets the collection's longest one.
    byte[] Fit(ReportType type, byte[] data, int longest)
    {
        int size = Info.Collection.Size(type, data[0]);
        var report = new byte[size >= 0 ? size + 1 : longest];
        Array.Copy(data, report, Math.Min(data.Length, report.Length));
        return report;
    }

    public bool Write(params byte[] data)
    {
        if (Info.OutLen == 0) return false;
        var report = Fit(ReportType.Output, data, Info.OutLen);
        return Native.Write(fd, report, report.Length) >= 0 || Native.SetOutput(fd, report) >= 0;
    }

    public bool SetFeature(params byte[] data) =>
        Info.FeatLen != 0 && Native.SetFeature(fd, Fit(ReportType.Feature, data, Info.FeatLen)) >= 0;

    public byte[]? GetFeature(byte reportId) => Get(ReportType.Feature, reportId, Info.FeatLen, Native.GetFeature);

    public byte[]? GetInput(byte reportId) => Get(ReportType.Input, reportId, Info.InLen, Native.GetInput);

    byte[]? Get(ReportType type, byte reportId, int longest, Func<int, byte[], int> read)
    {
        if (longest == 0) return null;
        var report = Fit(type, [reportId], longest);
        if (read(fd, report) < 0) return null;
        if (report.Length < longest) Array.Resize(ref report, longest);
        return report;
    }

    public byte[]? Read(int timeoutMs) => ReadAny([this], timeoutMs, (_, _) => true)?.Data;

    public byte[]? ReadUntil(int timeoutMs, Func<byte[], bool> match) => ReadAny([this], timeoutMs, (_, r) => match(r))?.Data;

    public byte[]? Exchange(byte[] request, int timeoutMs, Func<byte[], bool> match) => Write(request) ? ReadUntil(timeoutMs, match) : null;

    // Skips reports that were already queued, so a reply can't be confused with older traffic.
    public void Drain()
    {
        for (int i = 0; i < 64 && Read(12) != null; i++) { }
    }

    // One queued report, or null when there is none or it belongs to another collection of the interface.
    byte[]? Take()
    {
        int n = (int)Native.Read(fd, buffer, buffer.Length);
        if (n < 0 && Marshal.GetLastPInvokeError() is not (Native.TryAgain or Native.Interrupted)) Close();
        if (n <= 0) return null;
        var c = Info.Collection;
        if (c.Numbered && c.Size(ReportType.Input, buffer[0]) < 0) return null;
        // Windows pads short reports to the collection's longest one.
        var report = new byte[Math.Max(n, c.Numbered ? Info.InLen : Info.InLen - 1)];
        Array.Copy(buffer, report, n);
        return report;
    }

    public static (HidHandle From, byte[] Data)? ReadAny(IReadOnlyList<HidHandle> handles, int timeoutMs, Func<HidHandle, byte[], bool> match)
    {
        long deadline = Environment.TickCount64 + timeoutMs;
        while (true)
        {
            var open = handles.Where(h => h.fd >= 0 && h.Info.InLen > 0).ToArray();
            int left = (int)(deadline - Environment.TickCount64);
            if (open.Length == 0 || left <= 0) return null;
            var polled = open.Select(h => new Native.PollFd { Fd = h.fd, Events = Native.PollIn }).ToArray();
            int ready = Native.Poll(polled, (nuint)polled.Length, left);
            if (ready == 0) return null;
            if (ready < 0)
            {
                if (Marshal.GetLastPInvokeError() == Native.Interrupted) continue;
                return null;
            }
            for (int i = 0; i < open.Length; i++)
            {
                if (polled[i].Returned == 0) continue;
                // An unplugged device only signals an error and would keep poll() spinning.
                if ((polled[i].Returned & Native.PollIn) == 0) open[i].Close();
                else if (open[i].Take() is { } data && match(open[i], data)) return (open[i], data);
            }
        }
    }

    void Close()
    {
        if (fd >= 0) Native.Close(fd);
        fd = -1;
    }

    public void Dispose() => Close();
}
