#!/usr/bin/env bash
# Checks the widget's settings pages against a running service. Needs Plasma 6 installed, but no session.
#   tests/settings.sh path/to/cells-linux
set -euo pipefail
package=$(realpath "$1")
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)

home=$(mktemp -d)
export HOME=$home XDG_RUNTIME_DIR=$home/run XDG_DATA_HOME=$home/data XDG_CONFIG_HOME=$home/config
export QT_QPA_PLATFORM=offscreen QT_QUICK_BACKEND=software QT_FORCE_STDERR_LOGGING=1
mkdir -pm700 "$XDG_RUNTIME_DIR" "$XDG_DATA_HOME/cells" "$XDG_CONFIG_HOME"
cat > "$XDG_DATA_HOME/cells/devices.json" <<'EOF'
[{ "Key": "test:mouse", "Name": "Old Mouse", "Kind": 1, "Level": 40,
   "FirstSeen": "2026-01-01T00:00:00", "LastSeen": "2026-01-01T00:00:00" }]
EOF

"$package/cells" daemon &
daemon=$!
trap 'kill $daemon 2>/dev/null || true' EXIT
sleep 3

qml=$(command -v qml6 || echo /usr/lib/qt6/bin/qml)
result=0
output=$(timeout 60 dbus-run-session -- "$qml" "$here/settings.qml" -- "$package/plasmoid/contents/ui" 2>&1) || result=$?
output=$(grep -E '^qml|\.qml|QProcess' <<<"$output" || true)

# The service has to come back with the same settings.
kill $daemon
wait $daemon || true
"$package/cells" daemon &
daemon=$!
sleep 3
state=$(cat "$XDG_RUNTIME_DIR/cells/state.json")
for want in '"lowAlert":15' '"fullAlert":true' '"pollSeconds":300' '"name":"It\u0027s mine"'; do
    if grep -qF -- "$want" <<<"$state"; then
        output+=$'\n'"ok after a restart: $want"
    else
        output+=$'\n'"FAIL after a restart: $want"
        result=1
    fi
done

echo "$output"
if [ -n "${GITHUB_ACTIONS:-}" ]; then
    level=notice
    [ $result = 0 ] || level=error
    text=$(tail -c 6000 <<<"$output")
    text=${text//'%'/%25}
    echo "::$level::exit $result%0A${text//$'\n'/%0A}"
fi
exit $result
