import QtQuick
import QtQuick.Window

// The flat list shared by the desktop widget, the panel popup and the hover card. 300 units wide, scaled to fit.
Rectangle {
    id: list

    property Colors colors
    property var rows: []
    property int lowLevel: 20
    property string stamp: ""
    property string footer: ""
    property string emptyTitle: "NO DEVICES YET"
    property string emptyHint: "PLUG IN A RECEIVER OR PAIR OVER BLUETOOTH"
    property bool picking: false
    property date now: new Date()

    signal rowClicked(var device)
    signal rowMenu(var device, Item item, real x, real y)
    signal emptyClicked()

    readonly property real units: 36 + (rows.length > 0 ? rows.length * 56 : 66) + (footer.length > 0 ? 30 : 0)
    readonly property real unit: width / 300

    implicitWidth: 300
    implicitHeight: units
    height: units * unit
    color: colors.body

    // "Last seen" labels age even when nothing changes.
    Timer {
        interval: 30000
        running: list.visible
        repeat: true
        triggeredOnStart: true
        onTriggered: list.now = new Date()
    }

    Label {
        x: 14 * list.unit
        unit: list.unit
        size: 10.5
        spacing: 2.4
        base: 23
        font.bold: true
        color: list.colors.ink
        text: "CELLS"
    }

    Label {
        x: 286 * list.unit - width
        unit: list.unit
        size: 9
        spacing: 1.2
        base: 23
        color: list.colors.dim
        text: list.stamp
    }

    Rectangle {
        y: 36 * list.unit - height
        width: parent.width
        height: 1 / Screen.devicePixelRatio
        color: list.colors.ink
    }

    Item {
        y: 36 * list.unit
        width: parent.width
        height: 66 * list.unit
        visible: list.rows.length === 0

        Label {
            x: 14 * list.unit
            unit: list.unit
            size: 10
            spacing: 1
            base: 27
            font.bold: true
            color: list.colors.ink
            text: list.emptyTitle
        }

        Label {
            x: 14 * list.unit
            unit: list.unit
            size: 8.5
            spacing: 0.8
            base: 44
            color: list.colors.dim
            text: list.emptyHint
        }

        TapHandler {
            onTapped: list.emptyClicked()
        }
    }

    Column {
        y: 36 * list.unit
        width: parent.width

        Repeater {
            model: list.rows

            DeviceRow {
                id: entry
                required property var modelData
                device: modelData
                width: list.width
                colors: list.colors
                unit: list.unit
                lowLevel: list.lowLevel
                picking: list.picking
                interactive: list.picking
                now: list.now
                onClicked: list.rowClicked(device)
                onMenuRequested: (x, y) => list.rowMenu(device, entry, x, y)
            }
        }
    }

    Item {
        y: (list.units - 30) * list.unit
        width: parent.width
        height: 30 * list.unit
        visible: list.footer.length > 0

        Rectangle {
            width: parent.width
            height: 1 / Screen.devicePixelRatio
            color: list.colors.rule
        }

        Label {
            x: 14 * list.unit
            width: 272 * list.unit
            elide: Text.ElideRight
            unit: list.unit
            size: 8.5
            spacing: 0.9
            base: 19
            color: list.colors.dim
            text: list.footer
        }
    }
}
