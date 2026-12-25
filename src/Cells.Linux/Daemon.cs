using System.Runtime.InteropServices;
using System.Text.Json;
using Cells.Core;
using Cells.Providers;
using Tmds.DBus.Protocol;

namespace Cells;

// The background half of the app: polls devices, sends notifications and keeps the state file for the widget.
sealed class Daemon
{
    readonly Settings settings = Settings.Load();
    readonly DeviceMonitor monitor = new();
    readonly Alerts alerts = new();
    // Guards settings and the state file: polls and commands arrive on different threads.
    readonly object gate = new();
    readonly Timer refreshSoon;
    readonly ManualResetEventSlim stop = new();

    Daemon() => refreshSoon = new Timer(_ => monitor.Refresh());

    public static int Run()
    {
        if (Control.Send(["ping"]) != null)
        {
            Console.Error.WriteLine("Cells is already running.");
            return 1;
        }
        new Daemon().Loop();
        return 0;
    }

    void Loop()
    {
        using var term = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Quit);
        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Quit);

        monitor.Interval = TimeSpan.FromSeconds(settings.PollSeconds);
        monitor.Updated += Apply;
        WriteState();
        using var listener = Control.Listen(Handle);
        using var nodes = WatchNodes();
        var signals = new Timer(_ => WatchSignals(), null, TimeSpan.Zero, TimeSpan.FromMinutes(1));
        monitor.Start();
        stop.Wait();

        signals.Dispose();
        monitor.Dispose();
        lock (gate) Control.Clean();
    }

    void Quit(PosixSignalContext c)
    {
        c.Cancel = true;
        stop.Set();
    }

    void RefreshSoon() => refreshSoon.Change(2000, Timeout.Infinite);

    // Receivers and cables show up as hidraw nodes.
    FileSystemWatcher? WatchNodes()
    {
        try
        {
            var watcher = new FileSystemWatcher("/dev", "hidraw*") { NotifyFilter = NotifyFilters.FileName };
            watcher.Created += (_, _) => RefreshSoon();
            watcher.Deleted += (_, _) => RefreshSoon();
            watcher.EnableRaisingEvents = true;
            return watcher;
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            return null;
        }
    }

    DBusConnection? watched;

    // Wake-up from sleep and Bluetooth devices coming and going. Repeated every minute to survive a bus restart.
    void WatchSignals()
    {
        try
        {
            var bus = Bus.System();
            if (bus == watched) return;
            Bus.Wait(bus.AddMatchAsync(
                new MatchRule { Type = MessageType.Signal, Interface = "org.freedesktop.login1.Manager", Member = "PrepareForSleep", Path = "/org/freedesktop/login1" },
                static (Message m, object? _) => m.GetBodyReader().ReadBool(),
                n => { if (n.HasValue && !n.Value) RefreshSoon(); }, false, ObserverFlags.None, null).AsTask());
            Bus.Wait(bus.AddMatchAsync(
                new MatchRule { Type = MessageType.Signal, Sender = BlueZ.Service, Interface = "org.freedesktop.DBus.Properties", Member = "PropertiesChanged", Arg0 = BlueZ.Device },
                static (Message m, object? _) =>
                {
                    var r = m.GetBodyReader();
                    r.ReadString();
                    return r.ReadDictionaryOfStringToVariantValue().ContainsKey("Connected");
                },
                n => { if (n.HasValue && n.Value) RefreshSoon(); }, false, ObserverFlags.None, null).AsTask());
            watched = bus;
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            Bus.Failed(ex);
        }
    }

    void Apply(List<Device> devices)
    {
        lock (gate)
        {
            alerts.Check(devices, settings, Notify);
            WriteState();
        }
    }

    static void Notify(string title, string text)
    {
        try
        {
            var bus = Bus.Session();
            Bus.Wait(bus.CallMethodAsync(Bus.Message(bus, "org.freedesktop.Notifications", "/org/freedesktop/Notifications", "Notify",
                "org.freedesktop.Notifications", "susssasa{sv}i", (ref MessageWriter w) =>
                {
                    w.WriteString("Cells");
                    w.WriteUInt32(0);
                    w.WriteString("cells");
                    w.WriteString(title);
                    w.WriteString(text);
                    w.WriteArray(Array.Empty<string>());
                    w.WriteDictionary(new Dictionary<string, VariantValue>());
                    w.WriteInt32(-1);
                })));
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            Bus.Failed(ex);
        }
    }

    State Snapshot()
    {
        // Channel numbers and colours follow the order devices were first seen in, hidden ones included.
        var devices = monitor.Snapshot().OrderBy(d => d.FirstSeen).Select((d, i) => new StateDevice(d.Key, settings.NameOf(d), d.Name, d.Kind,
            d.Level, d.Charging, d.Detail, d.Online, new DateTimeOffset(d.LastSeen == default ? DateTime.UnixEpoch : d.LastSeen).ToUnixTimeMilliseconds(),
            i, !settings.CardHidden.Contains(d.Key), settings.Hidden.Contains(d.Key))).ToList();
        return new State(AppPaths.Version, Environment.ProcessPath ?? "cells", AppPaths.ScanReport, monitor.LastPoll == default ? null : monitor.LastPoll.ToString("HH:mm"),
            settings.LowAlert, settings.FullAlert, settings.PollSeconds, monitor.Blocked, devices);
    }

    void WriteState()
    {
        try
        {
            var tmp = Control.StateFile + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Snapshot(), StateJson.Default.State));
            File.Move(tmp, Control.StateFile, true);
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    string Handle(string[] args)
    {
        switch (args)
        {
            case ["ping"]:
                return "ok\n";
            case ["refresh"]:
                monitor.Refresh();
                return "";
            // Runs between polls, so two readers never talk to one receiver at once.
            case ["scan"]:
                return monitor.WriteReport();
            case ["forget", var key]:
                monitor.Forget(key);
                return "";
            case ["rename", var key, var name]:
                name = name.Trim();
                return Change(() =>
                {
                    if (name.Length == 0 || monitor.Snapshot().Any(d => d.Key == key && d.Name == name)) settings.Names.Remove(key);
                    else settings.Names[key] = name;
                });
            case ["hide", var key]:
                return Change(() => { if (!settings.Hidden.Contains(key)) settings.Hidden.Add(key); });
            case ["unhide", var key]:
                return Change(() => settings.Hidden.Remove(key));
            case ["card", var key]:
                return Change(() => { if (!settings.CardHidden.Remove(key)) settings.CardHidden.Add(key); });
            case ["card", var key, "on"]:
                return Change(() => settings.CardHidden.Remove(key));
            case ["card", var key, "off"]:
                return Change(() => { if (!settings.CardHidden.Contains(key)) settings.CardHidden.Add(key); });
            case ["low", var text] when int.TryParse(text, out int level) && level is >= 0 and <= 95:
                return Change(() => settings.LowAlert = level);
            case ["full", "on" or "off"]:
                return Change(() => settings.FullAlert = args[1] == "on");
            case ["interval", var text] when int.TryParse(text, out int seconds) && seconds is >= 10 and <= 3600:
                monitor.Interval = TimeSpan.FromSeconds(seconds);
                monitor.Refresh();
                return Change(() => settings.PollSeconds = seconds);
            default:
                return "Unknown command. Run cells --help for the list.\n";
        }
    }

    string Change(Action edit)
    {
        lock (gate)
        {
            edit();
            settings.Save();
            WriteState();
        }
        return "";
    }
}
