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

    // Edits by device key: { name, listed, onCard }, sent when the dialog is applied.
    property var edits: ({})
    // The list as it was when the page opened, so a poll doesn't rebuild the fields while someone types.
    property var devices: []
    signal configurationChanged()

    function edit(key, field, value) {
        edits[key] = Object.assign(edits[key] ?? {}, { [field]: value });
        configurationChanged();
    }

    function saveConfig() {
        const commands = [];
        for (const d of devices) {
            const e = edits[d.key] ?? {};
            if (e.name !== undefined && e.name !== d.name)
                commands.push(["rename", d.key, e.name]);
            if (e.listed !== undefined && e.listed === d.hidden)
                commands.push([e.listed ? "unhide" : "hide", d.key]);
            if (e.onCard !== undefined && e.onCard !== d.onCard)
                commands.push(["card", d.key]);
        }
        // What was just saved is the new starting point for the next Apply.
        for (const d of devices) {
            const e = edits[d.key] ?? {};
            if (e.name !== undefined) d.name = e.name;
            if (e.listed !== undefined) d.hidden = !e.listed;
            if (e.onCard !== undefined) d.onCard = e.onCard;
        }
        edits = {};
        service.sendAll(commands);
    }

    Service {
        id: service
        onSnapshotChanged: if (page.devices.length === 0) page.devices = devices.map(d => Object.assign({}, d))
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
