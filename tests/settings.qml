import QtQuick
import org.kde.kirigami as Kirigami

// Opens the settings pages the way Plasma does, changes something and throws the page away before saving, like the
// OK button: whatever the page wants kept has to be in its cfg_ properties by then. Then it opens the pages again
// to see what stuck. Run by settings.sh.
Kirigami.ApplicationWindow {
    id: window

    readonly property string pages: Qt.application.arguments[Qt.application.arguments.length - 1]
    property Item page: null
    property Item widget: null
    property bool failed: false
    property int step: 0

    width: 700
    height: 500
    visible: true

    function open(name) {
        const component = Qt.createComponent("file://" + pages + "/" + name);
        if (component.status !== Component.Ready) {
            console.log("FAIL " + name + ": " + component.errorString());
            Qt.exit(1);
            return;
        }
        page = component.createObject(window.contentItem, {
            title: "Test", width: 700, height: 500,
            cfg_theme: "dark", cfg_themeDefault: "system", cfg_icon: "logo", cfg_iconDefault: "logo", cfg_iconDevice: "", cfg_iconDeviceDefault: "",
            cfg_commands: "", cfg_commandsDefault: ""
        });
    }

    function find(item, test) {
        if (test(item))
            return item;
        for (const child of item.children ?? []) {
            const hit = find(child, test);
            if (hit)
                return hit;
        }
        return null;
    }

    function control(name) {
        return find(page, i => i.objectName === name);
    }

    function check(what, got, want) {
        const ok = got === want;
        failed = failed || !ok;
        console.log((ok ? "ok " : "FAIL ") + what + ": " + got + (ok ? "" : ", expected " + want));
    }

    function choose(name, text) {
        const box = control(name);
        box.currentIndex = box.find(text);
        box.activated(box.currentIndex);
    }

    function saveAndClose() {
        const commands = page.cfg_commands;
        page.destroy();
        widget.sendAll(JSON.parse(commands));
    }

    Component.onCompleted: widget = Qt.createComponent("file://" + pages + "/Service.qml").createObject(window.contentItem)

    readonly property var steps: [
        () => open("ConfigGeneral.qml"),
        () => {
            check("low alert when first opened", control("low").currentText, "At 20%");
            check("interval when first opened", control("interval").currentText, "Minute");
            choose("low", "At 15%");
            saveAndClose();
        },
        () => open("ConfigGeneral.qml"),
        () => {
            check("low alert after saving", control("low").currentText, "At 15%");
            check("interval nobody touched", control("interval").currentText, "Minute");
            check("full alert nobody touched", control("full").checked, false);
            control("full").toggle();
            control("full").toggled();
            choose("interval", "5 minutes");
            saveAndClose();
        },
        () => open("ConfigGeneral.qml"),
        () => {
            check("low alert kept", control("low").currentText, "At 15%");
            check("full alert after saving", control("full").checked, true);
            check("interval after saving", control("interval").currentText, "5 minutes");
            page.destroy();
        },
        () => open("ConfigDevices.qml"),
        () => {
            const field = find(page, i => i.placeholderText === "Old Mouse");
            check("device listed", field !== null, true);
            if (field) {
                field.text = "It's mine";
                field.textEdited();
            }
            saveAndClose();
        },
        () => open("ConfigDevices.qml"),
        () => {
            check("name after saving", find(page, i => i.placeholderText === "Old Mouse")?.text, "It's mine");
            Qt.exit(failed ? 1 : 0);
        }
    ]

    Timer {
        // Shorter than the time between polls: the values have to be there from the first look at the service.
        interval: 1500
        running: true
        repeat: true
        onTriggered: window.steps[window.step++]()
    }
}
