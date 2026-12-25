using Cells.Core;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Storage.Streams;

namespace Cells.Providers;

// AirPods and Beats don't share their level with Windows, but broadcast it in Apple "proximity pairing"
// adverts. Anyone's buds can be heard, so this only listens while a pair is connected to this PC and
// takes the strongest nearby signal.
sealed class AirPods : IProvider
{
    BluetoothLEAdvertisementWatcher? watcher;
    byte[]? last;
    short lastRssi;
    DateTime lastAt;
    readonly object gate = new();

    public string Name => "AirPods";

    public void Poll(PollContext ctx)
    {
        var pods = Bluetooth.ConnectedDevices.FirstOrDefault(d => AppleAdvert.Matches(d.Name));
        if (pods.Key == null)
        {
            Stop();
            return;
        }
        Start();

        byte[]? data;
        lock (gate) data = DateTime.Now - lastAt < TimeSpan.FromMinutes(2) ? last : null;
        ctx.Note($"  {pods.Name} advert={PollContext.Hex(data, 27)}");
        if (data == null) return;

        if (AppleAdvert.Read(data, pods.Key, pods.Name) is { } reading) ctx.Replace(reading);
    }

    void Start()
    {
        if (watcher != null) return;
        try
        {
            watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Passive };
            watcher.Received += OnReceived;
            watcher.Start();
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            watcher = null;
        }
    }

    void Stop()
    {
        if (watcher == null) return;
        try { watcher.Stop(); }
        catch (Exception) { }
        watcher.Received -= OnReceived;
        watcher = null;
    }

    void OnReceived(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementReceivedEventArgs args)
    {
        if (args.RawSignalStrengthInDBm < AppleAdvert.MinRssi) return;
        foreach (var m in args.Advertisement.ManufacturerData)
        {
            if (m.CompanyId != AppleAdvert.Company || m.Data.Length < 9) continue;
            var data = new byte[m.Data.Length];
            DataReader.FromBuffer(m.Data).ReadBytes(data);
            if (data[0] != AppleAdvert.Proximity) continue;
            lock (gate)
            {
                bool fresh = DateTime.Now - lastAt > TimeSpan.FromSeconds(10);
                if (!fresh && args.RawSignalStrengthInDBm < lastRssi) continue;
                last = data;
                lastRssi = args.RawSignalStrengthInDBm;
                lastAt = DateTime.Now;
            }
        }
    }
}
