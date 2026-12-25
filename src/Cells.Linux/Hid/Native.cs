using System.Runtime.InteropServices;

namespace Cells.Hid;

static partial class Native
{
    public const int ReadOnly = 0, ReadWrite = 2, NonBlock = 0x800, CloseOnExec = 0x80000;
    public const int CanRead = 4, CanWrite = 2;
    public const short PollIn = 1;
    public const int Interrupted = 4, TryAgain = 11;

    [StructLayout(LayoutKind.Sequential)]
    public struct PollFd
    {
        public int Fd;
        public short Events, Returned;
    }

    [LibraryImport("libc", EntryPoint = "open", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int Open(string path, int flags);

    [LibraryImport("libc", EntryPoint = "close")]
    public static partial int Close(int fd);

    [LibraryImport("libc", EntryPoint = "access", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int Access(string path, int mode);

    [LibraryImport("libc", EntryPoint = "read", SetLastError = true)]
    public static partial nint Read(int fd, [Out] byte[] buffer, nint count);

    [LibraryImport("libc", EntryPoint = "write", SetLastError = true)]
    public static partial nint Write(int fd, byte[] buffer, nint count);

    [LibraryImport("libc", EntryPoint = "poll", SetLastError = true)]
    public static partial int Poll([In, Out] PollFd[] fds, nuint count, int timeout);

    [LibraryImport("libc", EntryPoint = "ioctl", SetLastError = true)]
    private static partial int Ioctl(int fd, nuint request, [In, Out] byte[] data);

    // _IOC(_IOC_READ | _IOC_WRITE, 'H', number, length) from linux/hidraw.h; returns the length or -1.
    static int Hidraw(int fd, uint number, byte[] data) => Ioctl(fd, 3u << 30 | (uint)data.Length << 16 | 'H' << 8 | number, data);

    public static int SetFeature(int fd, byte[] data) => Hidraw(fd, 0x06, data);
    public static int GetFeature(int fd, byte[] data) => Hidraw(fd, 0x07, data);
    public static int GetInput(int fd, byte[] data) => Hidraw(fd, 0x0A, data);
    public static int SetOutput(int fd, byte[] data) => Hidraw(fd, 0x0B, data);
}
