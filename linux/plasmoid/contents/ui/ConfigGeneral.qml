import QtQuick
import QtQuick.Controls as QQC2
import org.kde.kcmutils as KCM
import org.kde.kirigami as Kirigami

KCM.SimpleKCM {
    id: page

    property string cfg_theme
    property string cfg_themeDefault
    property string cfg_icon
    property string cfg_iconDefault
    property string cfg_iconDevice
    property string cfg_iconDeviceDefault

    // Alerts and the interval belong to the service, which every Cells widget shares.
    property bool edited: false
    signal configurationChanged()

    function touch() {
        edited = true;
        configurationChanged();
    }

    function saveConfig() {
        if (!edited)
            return;
        edited = false;
        service.sendAll([["low", low.currentValue], ["full", full.checked ? "on" : "off"], ["interval", interval.currentValue]]);
    }

    function load() {
        if (edited || !service.running)
            return;
        low.currentIndex = low.indexOfValue(service.snapshot.lowAlert);
        full.checked = service.snapshot.fullAlert;
        interval.currentIndex = interval.indexOfValue(service.snapshot.pollSeconds);
    }

    Service {
        id: service
        onSnapshotChanged: page.load()
    }

    Kirigami.FormLayout {
        QQC2.ComboBox {
            Kirigami.FormData.label: "Theme:"
            textRole: "text"
            valueRole: "value"
            model: [
                { text: "Follow Plasma", value: "system" },
                { text: "Light", value: "light" },
                { text: "Dark", value: "dark" }
            ]
            Component.onCompleted: currentIndex = indexOfValue(page.cfg_theme)
            onActivated: page.cfg_theme = currentValue
        }

        QQC2.ComboBox {
            id: icon
            Kirigami.FormData.label: "Panel icon:"
            textRole: "text"
            valueRole: "value"
            // Values are "logo", "lowest" or "device:<key>".
            model: [
                { text: "App logo", value: "logo" },
                { text: "Lowest charge", value: "lowest" }
            ].concat(service.visibleDevices.map(d => ({ text: d.name, value: "device:" + d.key })))
            onModelChanged: pick()
            Component.onCompleted: pick()
            onActivated: {
                const device = currentValue.startsWith("device:");
                page.cfg_iconDevice = device ? currentValue.slice(7) : "";
                page.cfg_icon = device ? "device" : currentValue;
            }

            function pick() {
                currentIndex = indexOfValue(page.cfg_icon === "device" ? "device:" + page.cfg_iconDevice : page.cfg_icon);
            }
        }

        Item {
            Kirigami.FormData.isSection: true
        }

        QQC2.ComboBox {
            id: low
            Kirigami.FormData.label: "Low battery alert:"
            enabled: service.running
            textRole: "text"
            valueRole: "value"
            model: [0, 10, 15, 20, 30].map(v => ({ text: v === 0 ? "Off" : "At " + v + "%", value: v }))
            onActivated: page.touch()
        }

        QQC2.CheckBox {
            id: full
            enabled: service.running
            text: "Notify when charged"
            onToggled: page.touch()
        }

        QQC2.ComboBox {
            id: interval
            Kirigami.FormData.label: "Check every:"
            enabled: service.running
            textRole: "text"
            valueRole: "value"
            model: [10, 30, 60, 120, 300, 600, 900, 1800].map(v => ({
                text: v < 60 ? v + " seconds" : v === 60 ? "Minute" : v / 60 + " minutes",
                value: v
            }))
            onActivated: page.touch()
        }

        QQC2.Label {
            visible: service.loaded && !service.running
            text: "The Cells service is not running."
        }
    }
}
