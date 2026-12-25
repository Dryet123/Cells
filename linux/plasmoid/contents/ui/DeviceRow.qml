import QtQuick
import QtQuick.Window

Item {
    id: row

    required property var device
    required property int index
    property Colors colors
    property real unit: 1
    property int lowLevel: 20
    property bool picking: false
    property bool interactive: false
    property date now: new Date()

    signal clicked()
    signal menuRequested(real x, real y)

    readonly property bool hasLevel: device.level >= 0
    readonly property bool live: device.online && hasLevel
    readonly property bool low: live && !device.charging && device.level <= lowLevel
    readonly property color channel: colors.channel(device.channel)
    readonly property color accent: !live ? colors.faint : low ? colors.low : channel
    readonly property bool dimmed: picking && !device.onCard

    readonly property real pad: 14
    readonly property real textLeft: 50
    readonly property real numberRight: 300 - pad - 12

    height: 56 * unit

    function snap(v) {
        return Math.round(v * Screen.devicePixelRatio) / Screen.devicePixelRatio;
    }

    function ago(ms) {
        const minutes = Math.floor((now.getTime() - ms) / 60000);
        const when = new Date(ms);
        const en = Qt.locale("en_US");
        if (minutes < 1)
            return "NOW";
        if (minutes < 60)
            return minutes + "M AGO";
        if (when.toDateString() === now.toDateString())
            return when.toLocaleString(en, "HH:mm");
        return when.toLocaleString(en, minutes < 7 * 24 * 60 ? "ddd HH:mm" : "d MMM").toUpperCase();
    }

    readonly property string status: {
        const kinds = { Other: "DEVICE", Computer: "THIS PC" };
        const parts = [kinds[device.kind] ?? device.kind.toUpperCase()];
        if (!device.online)
            parts.push(hasLevel ? "LAST " + ago(device.lastSeen) : "OFF");
        else if (device.charging)
            parts.push(device.level >= 100 ? "FULL" : "CHARGING");
        else if (device.level <= lowLevel)
            parts.push("LOW");
        if (device.online && device.detail)
            parts.push(device.detail.toUpperCase());
        return parts.join("   ");
    }

    Accessible.role: Accessible.ListItem
    Accessible.name: device.name + ", " + (hasLevel ? device.level + "%" : "no level") + ", " + status.toLowerCase()

    Rectangle {
        anchors.fill: parent
        color: row.colors.hover
        visible: row.interactive && mouse.containsMouse
    }

    Rectangle {
        x: row.pad * row.unit
        width: parent.width - 2 * x
        height: 1 / Screen.devicePixelRatio
        color: row.colors.rule
        visible: row.index > 0
    }

    Rectangle {
        x: row.snap((row.pad + 21) * row.unit)
        y: row.snap(13.5 * row.unit)
        width: row.snap(8 * row.unit)
        height: width
        visible: row.picking
        color: row.device.onCard ? row.channel : "transparent"
        border.width: row.device.onCard ? 0 : 1
        border.color: row.colors.dim
    }

    Rectangle {
        x: (row.pad + 21.5) * row.unit
        y: 14 * row.unit
        width: 7 * row.unit
        height: width
        radius: width / 2
        visible: !row.picking
        color: row.device.online ? row.channel : row.colors.faint
    }

    Item {
        anchors.fill: parent
        opacity: row.dimmed ? 0.4 : 1

        Label {
            x: row.pad * row.unit
            unit: row.unit
            size: 9.5
            base: 21
            color: row.colors.dim
            text: String(row.device.channel + 1).padStart(2, "0")
        }

        Label {
            id: number
            x: row.numberRight * row.unit - width
            unit: row.unit
            size: 27
            spacing: -0.5
            base: 36
            color: row.live ? (row.low ? row.colors.low : row.colors.ink) : row.colors.faint
            text: row.hasLevel ? row.device.level : "--"
        }

        Label {
            x: (row.numberRight + 2) * row.unit
            unit: row.unit
            size: 9
            base: 21
            font.bold: true
            visible: row.hasLevel
            color: row.live ? row.colors.dim : row.colors.faint
            text: "%"
        }

        Label {
            x: row.textLeft * row.unit
            width: number.x - 10 * row.unit - x
            elide: Text.ElideRight
            unit: row.unit
            size: 10.5
            spacing: 1
            base: 21
            font.bold: true
            color: row.device.online ? row.colors.ink : row.colors.dim
            text: row.device.name.toUpperCase()
        }

        Label {
            x: row.textLeft * row.unit
            width: number.x - 10 * row.unit - x
            elide: Text.ElideRight
            unit: row.unit
            size: 8.5
            spacing: 0.8
            base: 35
            color: row.low ? row.colors.low : row.colors.dim
            text: row.status
        }

        Repeater {
            id: ticks
            model: 40

            readonly property real dpr: Screen.devicePixelRatio
            readonly property real start: Math.round(row.textLeft * row.unit * dpr)
            readonly property real bar: Math.round((300 - row.pad - row.textLeft) * row.unit * dpr)
            readonly property real tick: Math.max(1, Math.round(bar / 40 * 0.42))
            readonly property int filled: row.hasLevel ? Math.round(row.device.level / 100 * 40) : 0

            Rectangle {
                required property int index
                x: Math.round(ticks.start + index * (ticks.bar - ticks.tick) / 39) / ticks.dpr
                y: row.snap(43 * row.unit)
                width: ticks.tick / ticks.dpr
                height: row.snap(6 * row.unit)
                antialiasing: false
                color: index < ticks.filled || index === ticks.filled && blink.on ? row.accent : row.colors.tickOff
            }
        }
    }

    // The next tick blinks while the device charges.
    Timer {
        id: blink
        property bool on: false
        interval: 650
        repeat: true
        running: row.visible && row.live && row.device.charging && row.device.level < 100
        onTriggered: on = !on
        onRunningChanged: if (!running) on = false
    }

    MouseArea {
        id: mouse
        anchors.fill: parent
        hoverEnabled: row.interactive
        acceptedButtons: row.interactive ? Qt.LeftButton | Qt.RightButton : Qt.RightButton
        cursorShape: row.interactive ? Qt.PointingHandCursor : Qt.ArrowCursor
        onClicked: event => event.button === Qt.RightButton ? row.menuRequested(event.x, event.y) : row.clicked()
    }
}
