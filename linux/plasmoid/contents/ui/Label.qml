import QtQuick
import QtQuick.Window

// Text placed by its baseline and sized in list units, like the drawing code of the Windows app.
Text {
    property real unit: 1
    property real size: 10
    property real spacing: 0
    property real base: 0

    y: base * unit - baselineOffset
    textFormat: Text.PlainText
    font.family: "Arial"
    // pixelSize only takes whole numbers, which is too coarse for text this small.
    font.pointSize: Math.max(1, size * unit * 72 / (Screen.logicalPixelDensity * 25.4))
    font.letterSpacing: spacing * unit
}
