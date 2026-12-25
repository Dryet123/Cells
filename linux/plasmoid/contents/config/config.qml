import org.kde.plasma.configuration

ConfigModel {
    ConfigCategory {
        name: "General"
        icon: "configure"
        source: "ConfigGeneral.qml"
    }
    ConfigCategory {
        name: "Devices"
        icon: "input-mouse"
        source: "ConfigDevices.qml"
    }
}
