#!/usr/bin/env bash
# Puts the widget on the desktop of a real Plasma, opens its settings dialog, changes two things and presses OK.
# Needs Plasma 6, no screen, and a user other than root.
#   tests/plasma.sh path/to/cells-linux [folder for screenshots]
set -euo pipefail

if [ "${1:-}" != --inside ]; then
    package=$(realpath "$1")
    export SHOTS=${2:-} PACKAGE=$package
    home=$(mktemp -d)
    export HOME=$home XDG_RUNTIME_DIR=$home/run XDG_DATA_HOME=$home/data XDG_CONFIG_HOME=$home/config XDG_CACHE_HOME=$home/cache
    export LANG=C.UTF-8 QT_QUICK_BACKEND=software QT_FORCE_STDERR_LOGGING=1 KWIN_COMPOSE=Q KWIN_WAYLAND_NO_PERMISSION_CHECKS=1
    mkdir -pm700 "$XDG_RUNTIME_DIR" "$XDG_DATA_HOME/cells" "$XDG_CONFIG_HOME" "$XDG_CACHE_HOME"
    cat > "$XDG_DATA_HOME/cells/devices.json" <<'EOF'
[{ "Key": "test:headset", "Name": "Barracuda X", "Kind": 3, "Level": 44, "FirstSeen": "2026-01-01T00:00:00", "LastSeen": "2026-01-01T00:00:00" },
 { "Key": "test:mouse", "Name": "Wireless mouse", "Kind": 1, "Level": 100, "FirstSeen": "2026-01-02T00:00:00", "LastSeen": "2026-01-01T00:00:00" }]
EOF

    # A copy of the widget whose settings page works the controls by itself.
    cp -r "$package/plasmoid" "$home/plasmoid"
    page=$home/plasmoid/contents/ui/ConfigGeneral.qml
    sed -i '$d' "$page"
    cat >> "$page" <<'EOF'
    Timer {
        interval: 6000
        running: true
        onTriggered: {
            function find(item, test) {
                if (test(item))
                    return item;
                for (const child of item.children) {
                    const hit = find(child, test);
                    if (hit)
                        return hit;
                }
                return null;
            }
            let top = page;
            while (top.parent)
                top = top.parent;
            console.log("robot: low is " + low.currentText + ", interval is " + interval.currentText);
            page.cfg_theme = "dark";
            low.currentIndex = 1;
            low.activated(1);
            const ok = find(top, i => i.text === "OK" && i.clicked !== undefined);
            console.log("robot: pressing " + ok);
            ok.clicked();
        }
    }
}
EOF
    kpackagetool6 --type Plasma/Applet --install "$home/plasmoid" >/dev/null

    result=0
    timeout 100 dbus-run-session -- kwin_wayland --virtual --width 1100 --height 760 --no-lockscreen --no-global-shortcuts \
        --exit-with-session "$(realpath "$0") --inside" >"$home/log" 2>&1 || true
    grep -E '^(ok|FAIL)' "$home/log" || result=1
    if grep -q '^FAIL' "$home/log" || [ "$(grep -c '^ok' "$home/log")" != 4 ]; then result=1; fi
    summary=$(grep -E '^(ok|FAIL)|robot|dryet123|cells' "$home/log" || true)
    [ $result = 0 ] || summary+=$'\n---\n'$(tail -c 3000 "$home/log")
    echo "$summary"
    if [ -n "${GITHUB_ACTIONS:-}" ]; then
        level=notice
        [ $result = 0 ] || level=error
        text=$(tail -c 6000 <<<"$summary")
        text=${text//'%'/%25}
        echo "::$level::plasma $result%0A${text//$'\n'/%0A}"
    fi
    exit $result
fi

# Inside the Wayland session.
export QT_QPA_PLATFORM=wayland
# Services started over D-Bus, like the activity manager, have to find the screen too.
dbus-update-activation-environment WAYLAND_DISPLAY QT_QPA_PLATFORM
"$PACKAGE/cells" daemon &
plasmashell --no-respawn &

script() {
    gdbus call --session --dest org.kde.plasmashell --object-path /PlasmaShell --method org.kde.PlasmaShell.evaluateScript "$1"
}
shot() {
    if [ -n "$SHOTS" ]; then spectacle --background --nonotify --fullscreen --output "$SHOTS/$1.png" || true; fi
}
check() {
    if grep -qF -- "$2" "$3"; then echo "ok $1"; else echo "FAIL $1: no $2"; fi
}

gdbus wait --session --timeout 40 org.kde.plasmashell
sleep 6
script 'const w = desktops()[0].addWidget("io.github.dryet123.cells", 60, 60, 340, 200); panels().forEach(p => p.addWidget("io.github.dryet123.cells"));'
sleep 5
shot desktop
script 'desktops()[0].widgets("io.github.dryet123.cells")[0].showConfigurationInterface();'
sleep 4
shot settings
sleep 9
shot after

state=$XDG_RUNTIME_DIR/cells/state.json
config=$XDG_CONFIG_HOME/plasma-org.kde.plasma.desktop-appletsrc
check "the service got the change" '"lowAlert":10' "$state"
check "the interval was left alone" '"pollSeconds":60' "$state"
check "Plasma kept the theme" 'theme=dark' "$config"
if grep -q '^commands=.' "$config"; then echo "FAIL the widget left the commands in its config"; else echo "ok the widget cleared the commands"; fi
