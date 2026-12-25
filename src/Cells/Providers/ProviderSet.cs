namespace Cells.Providers;

static class ProviderSet
{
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
        new XboxPads(),
        new GenericHid(),
    ];
}
