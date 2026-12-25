import QtQuick
import QtQuick.Layouts
import org.kde.kirigami as Kirigami
import org.kde.plasma.core as PlasmaCore
import org.kde.plasma.extras as PlasmaExtras
import org.kde.plasma.plasmoid

PlasmoidItem {
    id: root

    readonly property bool inPanel: Plasmoid.formFactor === PlasmaCore.Types.Horizontal || Plasmoid.formFactor === PlasmaCore.Types.Vertical
    readonly property var cardDevices: service.visibleDevices.filter(d => d.onCard)
    readonly property string stamp: service.snapshot?.lastPoll ?? ""

    // Whatever the panel icon stands for: the chosen device, or the lowest one that is on.
    readonly property var iconDevice: {
        if (Plasmoid.configuration.icon === "device")
            return service.visibleDevices.find(d => d.key === Plasmoid.configuration.iconDevice) ?? null;
        return service.visibleDevices.filter(d => d.online && d.level >= 0)
            .reduce((lowest, d) => lowest === null || d.level < lowest.level ? d : lowest, null);
    }

    readonly property string emptyTitle: !service.loaded || service.running ? "NO DEVICES YET" : "SERVICE IS NOT RUNNING"
    readonly property string emptyHint: !service.loaded || service.running ? "PLUG IN A RECEIVER OR PAIR OVER BLUETOOTH" : "CLICK HERE TO START IT"

    Plasmoid.backgroundHints: PlasmaCore.Types.NoBackground
    preferredRepresentation: inPanel ? compactRepresentation : fullRepresentation

    toolTipMainText: "Cells"
    toolTipSubText: cardDevices.map(d => d.name + " " + (d.level >= 0 ? d.level + "%" : "off")).join("\n")
    toolTipItem: DeviceList {
        Layout.preferredWidth: implicitWidth
        Layout.preferredHeight: implicitHeight
        width: implicitWidth
        colors: theme
        rows: root.cardDevices
        lowLevel: service.low
        stamp: root.stamp
        emptyTitle: service.visibleDevices.length > 0 ? "NOTHING PICKED" : root.emptyTitle
        emptyHint: service.visibleDevices.length > 0 ? "CLICK THE ICON TO CHOOSE DEVICES" : root.emptyHint
    }

    Service {
        id: service
        fast: root.expanded
        onSnapshotChanged: Qt.callLater(root.sendCommands)
    }

    // What the settings dialog left for the service.
    readonly property string commands: Plasmoid.configuration.commands
    onCommandsChanged: Qt.callLater(sendCommands)
    Component.onCompleted: Qt.callLater(sendCommands)

    function sendCommands() {
        if (!commands || !service.snapshot)
            return;
        const list = JSON.parse(commands);
        Plasmoid.configuration.commands = "";
        service.sendAll(list);
    }

    Colors {
        id: theme
        dark: Plasmoid.configuration.theme === "dark"
            || Plasmoid.configuration.theme === "system" && Kirigami.ColorUtils.brightnessForColor(Kirigami.Theme.backgroundColor) === Kirigami.ColorUtils.Dark
    }

    Plasmoid.contextualActions: [
        PlasmaCore.Action {
            text: "Refresh now"
            icon.name: "view-refresh"
            enabled: service.running
            onTriggered: service.send("refresh")
        },
        PlasmaCore.Action {
            text: "Save device report"
            icon.name: "document-save"
            enabled: service.running
            onTriggered: service.saveReport()
        }
    ]

    compactRepresentation: MouseArea {
        property bool wasExpanded: false

        Layout.minimumWidth: Plasmoid.formFactor === PlasmaCore.Types.Horizontal ? height : 0
        Layout.minimumHeight: Plasmoid.formFactor === PlasmaCore.Types.Vertical ? width : 0
        activeFocusOnTab: true
        Accessible.role: Accessible.Button
        Accessible.name: "Cells"
        Accessible.description: root.toolTipSubText
        onPressed: wasExpanded = root.expanded
        onClicked: root.expanded = !wasExpanded
        Keys.onReturnPressed: root.expanded = !root.expanded
        Keys.onSpacePressed: root.expanded = !root.expanded

        PanelIcon {
            anchors.centerIn: parent
            // The same size the icons around it get.
            width: Math.min(Math.min(parent.width, parent.height), Kirigami.Units.iconSizes.roundedIconSize(Math.min(parent.width, parent.height)))
            height: width
            showLevel: Plasmoid.configuration.icon !== "logo"
            device: root.iconDevice
            lowLevel: service.low
        }
    }

    fullRepresentation: Item {
        id: full

        Layout.minimumWidth: root.inPanel ? 300 : 200
        Layout.minimumHeight: root.inPanel ? list.units : 200 * list.units / 300
        Layout.preferredWidth: root.inPanel ? 300 : 302
        Layout.preferredHeight: list.units + (root.inPanel ? 0 : 2)
        Layout.maximumWidth: root.inPanel ? 300 : -1
        Layout.maximumHeight: root.inPanel ? list.units : -1

        Rectangle {
            visible: !root.inPanel
            anchors.fill: list
            anchors.margins: -1
            color: theme.ink
        }

        DeviceList {
            id: list
            // On the desktop the list grows with the widget until it runs out of width or height.
            width: root.inPanel ? parent.width : Math.min(parent.width - 2, (parent.height - 2) * 300 / units)
            x: (parent.width - width) / 2
            y: root.inPanel ? 0 : 1
            colors: theme
            rows: service.visibleDevices
            lowLevel: service.low
            stamp: root.stamp
            picking: root.inPanel
            emptyTitle: root.emptyTitle
            emptyHint: root.emptyHint
            footer: {
                const blocked = service.snapshot?.blocked ?? 0;
                if (blocked > 0)
                    return "NO ACCESS TO " + blocked + " MORE, ADD THE UDEV RULE";
                return root.inPanel && rows.length > 0 ? "CLICK A DEVICE TO SHOW OR HIDE IT ON HOVER" : "";
            }
            onRowClicked: device => service.send("card", device.key, device.onCard ? "off" : "on")
            onRowMenu: (device, item, x, y) => {
                menu.device = device;
                menu.visualParent = item;
                menu.open(x, y);
            }
            onEmptyClicked: if (service.loaded && !service.running) service.start()
        }

        PlasmaExtras.Menu {
            id: menu
            property var device: null
            readonly property bool inIcon: device !== null && Plasmoid.configuration.icon === "device" && Plasmoid.configuration.iconDevice === device.key

            PlasmaExtras.MenuItem {
                text: "Show on hover"
                visible: root.inPanel
                checkable: true
                checked: menu.device?.onCard ?? false
                onClicked: service.send("card", menu.device.key, menu.device.onCard ? "off" : "on")
            }
            PlasmaExtras.MenuItem {
                text: "Show level in panel icon"
                visible: root.inPanel
                checkable: true
                checked: menu.inIcon
                onClicked: {
                    const on = menu.inIcon;
                    Plasmoid.configuration.iconDevice = on ? "" : menu.device.key;
                    Plasmoid.configuration.icon = on ? "logo" : "device";
                }
            }
            PlasmaExtras.MenuItem {
                text: "Hide"
                onClicked: service.send("hide", menu.device.key)
            }
            PlasmaExtras.MenuItem {
                text: "Forget"
                visible: menu.device !== null && !menu.device.online
                onClicked: service.send("forget", menu.device.key)
            }
            PlasmaExtras.MenuItem {
                separator: true
            }
            PlasmaExtras.MenuItem {
                text: "Rename and settings..."
                onClicked: Plasmoid.internalAction("configure").trigger()
            }
        }
    }
}
