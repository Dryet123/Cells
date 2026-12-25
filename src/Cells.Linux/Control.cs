using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Cells.Core;

namespace Cells;

// Commands go to the running daemon over a socket in the user's runtime folder: one line with a JSON array
// of arguments, answered with plain text.
static class Control
{
    // A copy with its own data folder keeps its socket and state there, apart from the real one.
    public static string RuntimeDir { get; } = Init();
    public static string StateFile => Path.Combine(RuntimeDir, "state.json");
    static string SocketFile => Path.Combine(RuntimeDir, "control.sock");

    static string Init()
    {
        var runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        var dir = AppPaths.IsCustom || string.IsNullOrEmpty(runtime) ? Path.Combine(AppPaths.DataDir, "run") : Path.Combine(runtime, "cells");
        Directory.CreateDirectory(dir);
        return dir;
    }

    // Null when no daemon is running.
    public static string? Send(string[] args)
    {
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try { socket.Connect(new UnixDomainSocketEndPoint(SocketFile)); }
        catch (SocketException) { return null; }
        using var stream = new NetworkStream(socket);
        stream.Write(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(args, StateJson.Default.StringArray) + "\n"));
        return new StreamReader(stream).ReadToEnd();
    }

    public static Socket Listen(Func<string[], string> handle)
    {
        // The caller has checked that nobody answers, so a leftover socket file belongs to a dead daemon.
        File.Delete(SocketFile);
        var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(SocketFile));
        File.SetUnixFileMode(SocketFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        listener.Listen(8);
        new Thread(() =>
        {
            while (true)
            {
                Socket client;
                try { client = listener.Accept(); }
                catch (Exception ex) when (ex is SocketException or ObjectDisposedException) { return; }
                ThreadPool.QueueUserWorkItem(_ => Serve(client, handle));
            }
        }) { IsBackground = true, Name = "Cells control" }.Start();
        return listener;
    }

    static void Serve(Socket client, Func<string[], string> handle)
    {
        try
        {
            using var stream = new NetworkStream(client, ownsSocket: true);
            client.ReceiveTimeout = 2000;
            var line = new StreamReader(stream).ReadLine();
            var args = line != null ? JsonSerializer.Deserialize(line, StateJson.Default.StringArray) : null;
            if (args is not { Length: > 0 }) return;
            stream.Write(Encoding.UTF8.GetBytes(handle(args)));
        }
        catch (Exception ex) when (ex is IOException or JsonException) { }
        catch (Exception ex) { Log.Error(ex); }
    }

    public static void Clean()
    {
        File.Delete(StateFile);
        File.Delete(SocketFile);
    }
}
