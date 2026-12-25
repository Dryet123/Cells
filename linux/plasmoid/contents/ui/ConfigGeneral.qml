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
    property string cfg_commands
    property string cfg_commandsDefault

    // Alerts and the interval belong to the service, which every Cells widget shares. Changes travel to it through
    // the widget: Plasma closes this dialog before saving, and anything started from here would die with it.
    property var edits: ({})

    function edit(command, value) {
        edits[command] = value;
        cfg_commands = JSON.stringify(Object.keys(edits).map(c => [c, edits[c]]));
    }

    // Goes by the snapshot itself: this runs before properties derived from it, like service.running, are updated.
    function load() {
        const s = service.snapshot;
        if (!s)
            return;
        icon.offer(s.devices.filter(d => !d.hidden));
        if (edits.low === undefined)
            low.show(s.lowAlert);
        if (edits.full === undefined)
            full.checked = s.fullAlert;
        if (edits.interval === undefined)
            interval.show(s.pollSeconds);
    }

    component Choice: QQC2.ComboBox {
        property var values: []
        property var label: value => String(value)

        model: values.map(label)

        // A value set from the command line may not be among the presets.
        function show(value) {
            if (!values.includes(value))
                values = values.concat(value).sort((a, b) => a - b);
            currentIndex = values.indexOf(value);
        }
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
            // Values are "logo", "lowest" or "device:<key>".
            property var choices: [
                { text: "App logo", value: "logo" },
                { text: "Lowest charge", value: "lowest" }
            ]

            Kirigami.FormData.label: "Panel icon:"
            textRole: "text"
            valueRole: "value"
            model: choices
            Component.onCompleted: pick()
            onActivated: {
                const value = currentValue;
                const device = value.startsWith("device:");
                page.cfg_iconDevice = device ? value.slice(7) : "";
                page.cfg_icon = device ? "device" : value;
            }

            function pick() {
                currentIndex = indexOfValue(page.cfg_icon === "device" ? "device:" + page.cfg_iconDevice : page.cfg_icon);
            }

            // Leaves the list alone while it says the same, so a poll doesn't disturb an open popup.
            function offer(devices) {
                const next = choices.slice(0, 2).concat(devices.map(d => ({ text: d.name, value: "device:" + d.key })));
                if (JSON.stringify(next) === JSON.stringify(choices))
                    return;
                choices = next;
                pick();
            }
        }

        Item {
            Kirigami.FormData.isSection: true
        }

        Choice {
            id: low
            objectName: "low"
            enabled: service.running
            Kirigami.FormData.label: "Low battery alert:"
            values: [0, 10, 15, 20, 30]
            label: value => value === 0 ? "Off" : "At " + value + "%"
            onActivated: index => page.edit("low", values[index])
        }

        QQC2.CheckBox {
            id: full
            objectName: "full"
            enabled: service.running
            text: "Notify when charged"
            onToggled: page.edit("full", checked ? "on" : "off")
        }

        Choice {
            id: interval
            objectName: "interval"
            enabled: service.running
            Kirigami.FormData.label: "Check every:"
            values: [10, 30, 60, 120, 300, 600, 900, 1800]
            label: value => value === 60 ? "Minute" : value % 60 === 0 ? value / 60 + " minutes" : value + " seconds"
            onActivated: index => page.edit("interval", values[index])
        }

        QQC2.Label {
            visible: service.loaded && !service.running
            text: "The Cells service is not running."
        }
    }
}
