using System.Text.Json;
using Cells;
using Cells.Core;

const string help = """
    Cells shows the battery level of wireless devices.

      cells                      list devices
      cells refresh              check them now
      cells scan                 write a device report and print it
      cells rename KEY NAME      show another name, empty to go back
      cells hide KEY             leave a device out of the list, "unhide" to undo
      cells card KEY             show or hide a device in the hover card
      cells forget KEY           drop a device that is gone
      cells low PERCENT          low battery notification, 0 to turn it off
      cells full on|off          notification when a device is charged
      cells interval SECONDS     how often to check, 10 to 3600
      cells daemon               the background service itself

    """;

switch (args)
{
    case ["daemon"]:
        return Daemon.Run();
    case ["--help" or "-h" or "help"]:
        Console.Write(help);
        return 0;
    case ["--version"]:
        Console.WriteLine(AppPaths.Version);
        return 0;
    case ["scan"]:
        Console.Write(File.ReadAllText(Control.Send(args) ?? Scan.WriteReport()));
        Console.WriteLine($"\nSaved to {AppPaths.ScanReport}");
        return 0;
    case []:
        if (Control.Send(["ping"]) == null) return NotRunning();
        List();
        return 0;
    default:
        if (Control.Send(args) is not { } reply) return NotRunning();
        Console.Write(reply);
        return reply.Length == 0 ? 0 : 1;
}

static int NotRunning()
{
    Console.Error.WriteLine("The Cells service is not running. Start it with: systemctl --user start cells");
    return 1;
}

static void List()
{
    var state = JsonSerializer.Deserialize(File.ReadAllText(Control.StateFile), StateJson.Default.State)!;
    foreach (var d in state.Devices.Where(d => !d.Hidden))
    {
        var level = d.Level < 0 ? "--" : d.Level + "%";
        var status = !d.Online ? "off" : d.Charging ? "charging" : d.Detail ?? "";
        Console.WriteLine($"{level,5}  {d.Name,-28} {status,-20} {d.Key}");
    }
    if (state.Devices.Count == 0) Console.WriteLine("No devices yet.");
    if (state.Blocked > 0) Console.WriteLine($"\nNo permission to read {state.Blocked} more. Install the udev rule: see Linux in the README.");
}
