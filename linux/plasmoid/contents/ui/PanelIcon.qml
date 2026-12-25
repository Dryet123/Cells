import QtQuick
import QtQuick.Window

// The app logo, or a level as pixel digits over a short bar (see UI/TrayGlyph.cs).
Item {
    id: icon

    property bool showLevel: false
    property var device: null
    property int lowLevel: 20

    readonly property bool live: device !== null && device.online && device.level >= 0
    readonly property bool low: live && !device.charging && device.level <= lowLevel

    // 3x5 display font; the 1 is a single column so "100" still fits a small icon.
    readonly property var font: ({
        "0": ["111", "101", "101", "101", "111"],
        "1": ["1", "1", "1", "1", "1"],
        "2": ["111", "001", "111", "100", "111"],
        "3": ["111", "001", "111", "001", "111"],
        "4": ["101", "101", "111", "001", "001"],
        "5": ["111", "100", "111", "001", "111"],
        "6": ["111", "100", "111", "101", "111"],
        "7": ["111", "001", "001", "001", "001"],
        "8": ["111", "101", "111", "101", "111"],
        "9": ["111", "101", "111", "001", "111"],
        "-": ["000", "000", "111", "000", "000"]
    })

    // Everything is laid out in device pixels and only then converted, so the digits stay sharp.
    readonly property var blocks: {
        const size = Math.floor(square.width * Screen.devicePixelRatio);
        const cell = Math.max(1, Math.floor(size / 8));
        const glyphs = Array.from(live ? String(device.level) : "--").map(c => font[c]);
        const gap = glyphs.length >= 3 ? 1 : cell;
        const width = glyphs.reduce((sum, g) => sum + g[0].length * cell, 0) + gap * (glyphs.length - 1);
        const barGap = Math.max(1, Math.floor(cell / 2));
        const top = Math.floor((size - (6 * cell + barGap)) / 2);
        const ink = !live ? "#787872" : low ? "#ff4f33" : "#e8e8e3";
        const result = [];
        let x = Math.floor((size - width) / 2);
        for (const glyph of glyphs) {
            glyph.forEach((line, row) => {
                for (let col = 0; col < line.length; col++)
                    if (line[col] === "1")
                        result.push({ x: x + col * cell, y: top + row * cell, w: cell, h: cell, color: ink });
            });
            x += glyph[0].length * cell + gap;
        }
        const margin = Math.max(1, Math.floor(cell / 2));
        const barWidth = size - 2 * margin;
        const barTop = top + 5 * cell + barGap;
        result.push({ x: margin, y: barTop, w: barWidth, h: cell, color: "#3a3a37" });
        if (live && device.level > 0)
            result.push({
                x: margin, y: barTop, w: Math.max(1, Math.round(barWidth * device.level / 100)), h: cell,
                color: device.charging ? "#10a765" : low ? "#ff4f33" : "#ff5a1f"
            });
        return result;
    }

    Image {
        anchors.centerIn: parent
        width: square.width
        height: width
        visible: !icon.showLevel
        source: "../images/cells.svg"
        sourceSize: Qt.size(width * Screen.devicePixelRatio, height * Screen.devicePixelRatio)
    }

    Rectangle {
        id: square
        anchors.centerIn: parent
        width: Math.floor(Math.min(icon.width, icon.height))
        height: width
        visible: icon.showLevel
        color: "#141414"

        Repeater {
            model: icon.showLevel ? icon.blocks : []

            Rectangle {
                required property var modelData
                x: modelData.x / Screen.devicePixelRatio
                y: modelData.y / Screen.devicePixelRatio
                width: modelData.w / Screen.devicePixelRatio
                height: modelData.h / Screen.devicePixelRatio
                color: modelData.color
                antialiasing: false
            }
        }
    }
}
