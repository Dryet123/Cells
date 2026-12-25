import QtQuick
import org.kde.plasma.plasma5support as P5Support

// Reads the state file of the background service and passes commands to it.
Item {
    id: service

    property var snapshot: null
    property bool loaded: false
    property bool fast: false
    readonly property bool running: snapshot !== null
    readonly property var devices: snapshot ? snapshot.devices : []
    readonly property var visibleDevices: devices.filter(d => !d.hidden)
    readonly property int low: snapshot && snapshot.lowAlert > 0 ? snapshot.lowAlert : 20

    property string lastText: ""
    readonly property string readCommand: "cat \"$XDG_RUNTIME_DIR/cells/state.json\""

    visible: false

    function quote(text) {
        return "'" + String(text).replace(/'/g, "'\\''") + "'";
    }

    function command(args) {
        return [snapshot.exe].concat(args).map(quote).join(" ");
    }

    function send(...args) {
        if (snapshot)
            shell.connectSource(command(args));
    }

    // For the settings dialog: it closes right after saving, so the commands must not depend on it staying alive.
    function sendAll(list) {
        if (snapshot && list.length > 0)
            shell.connectSource("setsid -f sh -c " + quote(list.map(command).join("; ")) + " >/dev/null 2>&1");
    }

    function saveReport() {
        if (snapshot)
            shell.connectSource(command(["scan"]) + " >/dev/null && xdg-open " + quote(snapshot.report));
    }

    function start() {
        shell.connectSource("systemctl --user start cells.service");
    }

    function read() {
        shell.connectSource(readCommand);
    }

    function accept(text) {
        loaded = true;
        if (text === lastText)
            return;
        lastText = text;
        try {
            snapshot = JSON.parse(text);
        } catch (e) {
            snapshot = null;
        }
    }

    P5Support.DataSource {
        id: shell
        engine: "executable"
        onNewData: (source, data) => {
            disconnectSource(source);
            if (source === service.readCommand)
                service.accept(data["stdout"]);
            else
                service.read();
        }
    }

    Timer {
        interval: service.fast ? 2000 : 5000
        running: true
        repeat: true
        triggeredOnStart: true
        onTriggered: service.read()
    }
}
