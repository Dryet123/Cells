import QtQuick

// The same colours as Theme in UI/Palette.cs.
QtObject {
    property bool dark: false

    readonly property color body: dark ? "#161616" : "#e8e8e3"
    readonly property color hover: dark ? "#222221" : "#dcdcd6"
    readonly property color ink: dark ? "#edede8" : "#141414"
    readonly property color dim: dark ? "#8a8a84" : "#7a7a74"
    readonly property color faint: dark ? "#4c4c49" : "#b3b3ac"
    readonly property color rule: dark ? "#2a2a28" : "#d0d0c9"
    readonly property color tickOff: dark ? "#2e2e2c" : "#cacac3"
    readonly property color low: dark ? "#ff4f33" : "#e5341d"

    function channel(index) {
        return ["#ff5a1f", "#2563eb", "#10a765", ink, "#e9b10b", "#8e8e88"][index % 6];
    }
}
