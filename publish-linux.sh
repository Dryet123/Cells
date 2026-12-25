#!/usr/bin/env bash
# Builds the Linux version into publish/linux, ready for its install.sh.
# --aot compiles to native code: a much smaller program that needs clang and zlib headers to build.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"

out=publish/linux
version=1.0.0
mode=(-p:PublishSingleFile=true -p:PublishTrimmed=true)
for arg in "$@"; do
    case $arg in
        --aot) mode=(-p:PublishAot=true -p:StripSymbols=true) ;;
        --version=*) version=${arg#*=} ;;
        *) echo "Unknown option: $arg" >&2; exit 2 ;;
    esac
done
case $(uname -m) in
    x86_64) rid=linux-x64 ;;
    aarch64) rid=linux-arm64 ;;
    *) echo "Unsupported machine: $(uname -m)" >&2; exit 1 ;;
esac

rm -rf "$out" publish/build
dotnet publish src/Cells.Linux -c Release -r "$rid" --self-contained true "${mode[@]}" \
    -p:DebugType=none -p:Version="$version" -o publish/build
mkdir -p "$out"
cp publish/build/cells "$out/"
cp -r linux/. "$out/"
sed -i "s/\"Version\": \"[^\"]*\"/\"Version\": \"$version\"/" "$out/plasmoid/metadata.json"
chmod +x "$out/cells" "$out/install.sh"
rm -rf publish/build
echo "Built $out. Install it with: $out/install.sh"
