namespace Cells.Core;

// Decides when a low or full battery is worth a notification. Each one is sent once per discharge.
public sealed class Alerts
{
    readonly HashSet<string> low = [], full = [];

    public void Check(IEnumerable<Device> devices, Settings settings, Action<string, string> notify)
    {
        foreach (var d in devices.Where(d => d.Online && d.HasLevel && !settings.Hidden.Contains(d.Key)))
        {
            var name = settings.NameOf(d);
            if (settings.LowAlert > 0 && !d.Charging && d.Level <= settings.LowAlert)
            {
                if (low.Add(d.Key)) notify($"{name} is low", $"{d.Level}% left. Time to charge it.");
            }
            else if (d.Charging || d.Level > settings.LowAlert + 5) low.Remove(d.Key);

            if (settings.FullAlert && d.Charging && d.Level >= 100)
            {
                if (full.Add(d.Key)) notify($"{name} is charged", "It can be unplugged.");
            }
            else if (!d.Charging || d.Level < 95) full.Remove(d.Key);
        }
    }
}
