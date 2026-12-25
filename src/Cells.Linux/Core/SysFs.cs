namespace Cells.Core;

static class SysFs
{
    public static string? Text(string path)
    {
        // Attributes of a device that is asleep or just left fail with an I/O error instead of being absent.
        try { return File.Exists(path) ? File.ReadAllText(path).Trim() : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public static long? Number(string path) => long.TryParse(Text(path), out long v) ? v : null;

    public static string? Resolve(string link)
    {
        try { return Directory.ResolveLinkTarget(link, returnFinalTarget: true)?.FullName; }
        catch (IOException) { return null; }
    }

    public static Dictionary<string, string> Uevent(string device)
    {
        var values = new Dictionary<string, string>();
        foreach (var line in (Text(Path.Combine(device, "uevent")) ?? "").Split('\n'))
            if (line.IndexOf('=') is > 0 and var at) values[line[..at]] = line[(at + 1)..];
        return values;
    }

    // The nearest parent that is a USB device, not one of its interfaces.
    public static string? UsbDevice(string device)
    {
        for (var dir = device; dir is { Length: > 1 }; dir = Path.GetDirectoryName(dir))
            if (File.Exists(Path.Combine(dir, "idVendor"))) return dir;
        return null;
    }
}
