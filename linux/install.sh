#!/usr/bin/env bash
# Installs Cells for the current user: the service, the Plasma widget and, with sudo, the udev rule.
# Works from an unpacked release or from the repository after publish-linux.sh.
#   --no-udev     skip the rule, nothing is asked for a password
#   --uninstall   remove everything, settings included only with --purge
set -euo pipefail

here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
id=io.github.dryet123.cells
bin=$HOME/.local/bin/cells
data=${XDG_DATA_HOME:-$HOME/.local/share}
config=${XDG_CONFIG_HOME:-$HOME/.config}
unit=$config/systemd/user/cells.service
icon=$data/icons/hicolor/scalable/apps/cells.svg
rule=/etc/udev/rules.d/70-cells.rules

udev=yes uninstall=no purge=no
for arg in "$@"; do
    case $arg in
        --no-udev) udev=no ;;
        --uninstall) uninstall=yes ;;
        --purge) purge=yes ;;
        *) echo "Unknown option: $arg" >&2; exit 2 ;;
    esac
done

if [ "$(id -u)" = 0 ]; then
    echo "Run this as your own user, without sudo." >&2
    exit 1
fi

if [ "$uninstall" = yes ]; then
    systemctl --user disable --now cells.service 2>/dev/null || true
    kpackagetool6 --type Plasma/Applet --remove "$id" || true
    rm -f "$bin" "$unit" "$icon"
    systemctl --user daemon-reload || true
    if [ -e "$rule" ] && [ "$udev" = yes ]; then
        echo "Removing $rule"
        sudo rm -f "$rule"
        sudo udevadm control --reload
    fi
    [ "$purge" = yes ] && rm -rf "$data/cells"
    echo "Cells is removed."
    exit 0
fi

if ! command -v kpackagetool6 >/dev/null; then
    echo "kpackagetool6 is missing. Cells needs KDE Plasma 6." >&2
    exit 1
fi
if [ ! -f "$here/cells" ]; then
    echo "The cells binary is not next to this script. Take a release archive, or run publish-linux.sh first." >&2
    exit 1
fi

# The running copy is replaced by a rename, so the service can be restarted when everything is in place.
install -Dm755 "$here/cells" "$bin.new"
mv -f "$bin.new" "$bin"
install -Dm644 "$here/cells.service" "$unit"
install -Dm644 "$here/plasmoid/contents/images/cells.svg" "$icon"

if [ -d "$data/plasma/plasmoids/$id" ]; then
    kpackagetool6 --type Plasma/Applet --upgrade "$here/plasmoid"
else
    kpackagetool6 --type Plasma/Applet --install "$here/plasmoid"
fi

if [ "$udev" = yes ] && ! cmp -s "$here/70-cells.rules" "$rule"; then
    echo "The udev rule lets Cells read wireless receivers without root. sudo is needed to put it in $rule"
    if sudo install -Dm644 "$here/70-cells.rules" "$rule"; then
        sudo udevadm control --reload
        sudo udevadm trigger --subsystem-match=hidraw --action=change
    else
        echo "Skipped. Without it only Bluetooth devices and what the kernel reads itself will show up." >&2
    fi
fi

systemctl --user daemon-reload
systemctl --user enable cells.service
systemctl --user restart cells.service

echo
echo "Done. Add the widget: right-click the panel or the desktop, Add Widgets, Cells."
echo "After an update, log out and in once so Plasma loads the new widget."
