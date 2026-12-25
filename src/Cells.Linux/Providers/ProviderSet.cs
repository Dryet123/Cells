namespace Cells.Providers;

static class ProviderSet
{
    // The kernel's own readings come last: they fill in for whatever the vendor protocols didn't cover.
    public static IProvider[] Create() =>
    [
        new SystemBattery(),
        new PlayStation(),
        new Logitech(),
        new Razer(),
        new RazerHeadsets(),
        new SteelSeries(),
        new Corsair(),
        new HyperX(),
        new Glorious(),
        new Mchose(),
        new Compx(),
        new Bluetooth(),
        new AirPods(),
        new KernelBatteries(),
    ];
}
