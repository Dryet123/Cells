using System.Runtime.InteropServices;

namespace Cells.Core;

static partial class SysFs
{
    public static string? Text(string path)
    {
        // Attributes of a device that is asleep or just left fail with an I/O error instead of being absent.
        try { return File.Exists(path) ? File.ReadAllText(path).Trim() : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public static long? Number(string path) => long.TryParse(Text(path), out long v) ? v : null;

    // Binary attributes claim a fixed size and then return less, which File.ReadAllBytes treats as an error.
    public static byte[] Bytes(string path)
    {
        using var file = File.OpenRead(path);
        using var data = new MemoryStream();
        var buffer = new byte[4096];
        for (int n; (n = file.Read(buffer)) > 0;) data.Write(buffer, 0, n);
        return data.ToArray();
    }

    // Links here are relative and often sit behind another link. Directory.ResolveLinkTarget joins them as text
    // and ends up in the wrong place, so this is left to libc.
    public static string? Resolve(string link)
    {
        var real = RealPath(link, 0);
        if (real == 0) return null;
        try { return Marshal.PtrToStringUTF8(real); }
        finally { Free(real); }
    }

    [LibraryImport("libc", EntryPoint = "realpath", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint RealPath(string path, nint resolved);

    [LibraryImport("libc", EntryPoint = "free")]
    private static partial void Free(nint pointer);

    public static Dictionary<string, string> Uevent(string device)
    {
        var values = new Dictionary<string, string>();
        foreach (var line in (Text(Path.Combine(device, "uevent")) ?? "").Split('\n'))
            if (line.IndexOf('=') is > 0 and var at) values[line[..at]] = line[(at + 1)..];
        return values;
    }

    // The nearest parent that is a USB device, not one of its interfaces. Something connected over Bluetooth
    // sits under the USB adapter it came through, which says nothing about the device itself.
    public static string? UsbDevice(string device)
    {
        for (var dir = device; dir is { Length: > 1 }; dir = Path.GetDirectoryName(dir))
        {
            if (Path.GetFileName(dir) == "bluetooth") return null;
            if (File.Exists(Path.Combine(dir, "idVendor"))) return dir;
        }
        return null;
    }
}
