#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "$0")/../.." && pwd)
out=${1:-"$root/artifacts/linux"}
mkdir -p "$out"
out=$(cd "$out" && pwd)
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
app="$work/SaveGuard.AppDir"
mkdir -p "$app/usr/bin"
if [[ -n ${PUBLISH_DIR:-} ]]; then
    cp -a "$PUBLISH_DIR/." "$app/usr/bin/"
else
    dotnet publish "$root/src/SaveGuard.Avalonia" -c Release -r linux-x64 --self-contained true \
        -p:DebugType=none -o "$app/usr/bin"
fi
chmod +x "$app/usr/bin/SaveGuard.Avalonia"
cp "$root/src/SaveGuard.Avalonia/Resources/Icons/save-shield-logo.svg" "$app/saveguard.svg"
ln -s saveguard.svg "$app/.DirIcon"
cat > "$app/AppRun" <<'EOF'
#!/bin/sh
exec "$(dirname "$(readlink -f "$0")")/usr/bin/SaveGuard.Avalonia" "$@"
EOF
chmod +x "$app/AppRun"
cat > "$app/saveguard.desktop" <<'EOF'
[Desktop Entry]
Type=Application
Name=SaveGuard
Exec=SaveGuard.Avalonia
Icon=saveguard
Categories=Game;Utility;
Terminal=false
EOF
# AppImage/type2-runtime fedfad5, x86_64. Verify the runtime before prepending it.
runtime=${APPIMAGE_RUNTIME:-"$work/runtime"}
if [[ -z ${APPIMAGE_RUNTIME:-} ]]; then
    curl -fsSL --retry 3 -H 'Accept: application/octet-stream' \
        https://api.github.com/repos/AppImage/type2-runtime/releases/assets/657374641 -o "$runtime"
fi
echo "617aa77314d57c8b8e4fae9c3f0b35af7b30d5529cb69e98f64f92510ed98a46  $runtime" | sha256sum -c -
mksquashfs "$app" "$work/files.squashfs" -noappend -all-root -comp gzip -no-progress -quiet
name=SaveGuard-linux-x86_64.AppImage
cat "$runtime" "$work/files.squashfs" > "$work/$name"
chmod +x "$work/$name"
mv "$work/$name" "$out/"
(cd "$out" && sha256sum "$name" > "$name.sha256")
echo "$out/$name"
