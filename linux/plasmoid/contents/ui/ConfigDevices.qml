import QtQuick
import QtQuick.Controls as QQC2
import QtQuick.Layouts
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

    // Edits by device key: { name, listed, onCard }. They reach the service the same way as in ConfigGeneral.
    property var edits: ({})
    // The list as it was when the page opened, so a poll doesn't rebuild the fields while someone types.
    property var devices: []

    function edit(key, field, value) {
        edits[key] = Object.assign(edits[key] ?? {}, { [field]: value });
        const commands = [];
        for (const [device, e] of Object.entries(edits)) {
            if (e.name !== undefined)
                commands.push(["rename", device, e.name]);
            if (e.listed !== undefined)
                commands.push([e.listed ? "unhide" : "hide", device]);
            if (e.onCard !== undefined)
                commands.push(["card", device, e.onCard ? "on" : "off"]);
        }
        cfg_commands = JSON.stringify(commands);
    }

    Service {
        id: service
        // From the snapshot itself: this runs before the "devices" property derived from it is updated.
        onSnapshotChanged: if (page.devices.length === 0) page.devices = (snapshot?.devices ?? []).map(d => Object.assign({}, d))
    }

    ColumnLayout {
        spacing: Kirigami.Units.largeSpacing

        QQC2.Label {
            visible: service.loaded && page.devices.length === 0
            text: service.running ? "No devices yet." : "The Cells service is not running."
        }

        Repeater {
            model: page.devices

            RowLayout {
                id: line
                required property var modelData
                spacing: Kirigami.Units.largeSpacing

                QQC2.TextField {
                    Layout.fillWidth: true
                    Layout.minimumWidth: Kirigami.Units.gridUnit * 12
                    text: line.modelData.name
                    placeholderText: line.modelData.detected
                    onTextEdited: page.edit(line.modelData.key, "name", text)
                }
                QQC2.CheckBox {
                    text: "In the list"
                    checked: !line.modelData.hidden
                    onToggled: page.edit(line.modelData.key, "listed", checked)
                }
                QQC2.CheckBox {
                    text: "On hover"
                    checked: line.modelData.onCard
                    onToggled: page.edit(line.modelData.key, "onCard", checked)
                }
            }
        }
    }
}
