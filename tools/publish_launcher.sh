#!/bin/zsh
# 런처 빌드 · 배포: Mac(.app, Intel + Apple Silicon) · Windows(.exe 한 파일)를 만들어
# GitHub 릴리스 launcher-v<버전>에 올리고 manifest.json의 launcher를 고쳐 푸시한다.
# 버전은 src/SolarVoyageLauncher/SolarVoyageLauncher.csproj 의 <Version>.
#   tools/publish_launcher.sh            빌드 + 배포
#   tools/publish_launcher.sh --build    빌드만 (out/ 에)
set -euo pipefail
ROOT=${0:A:h:h}
PROJ=$ROOT/src/SolarVoyageLauncher/SolarVoyageLauncher.csproj
OUT=${LAUNCHER_OUT:-/Volumes/samsungSsd/dev/tools/verify/launcher}
REPO=hjkim8342/solarVoyage-launcher
export PATH=/Volumes/samsungSsd/dev/tools/dotnet:$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1
VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' $PROJ)
echo "런처 v$VERSION"
rm -rf $OUT && mkdir -p $OUT

# Windows: 자체 포함 단일 exe
dotnet publish $PROJ -c Release -r win-x64 --self-contained -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true \
  -p:DebugType=none -o $OUT/win >/dev/null
mkdir -p $OUT/win-zip && cp $OUT/win/SolarVoyageLauncher.exe $OUT/win-zip/
(cd $OUT/win-zip && ditto -c -k --norsrc --noextattr . $OUT/SolarVoyageLauncher-Windows.zip)

# macOS: 두 CPU용을 따로 만들어 한 .app에 넣고, 실행 스크립트가 맞는 쪽을 고른다
APP="$OUT/태양계 둘러보기.app"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
for rid in osx-arm64 osx-x64; do
  dotnet publish $PROJ -c Release -r $rid --self-contained -p:DebugType=none -o "$APP/Contents/MacOS/$rid" >/dev/null
done
cat > "$APP/Contents/MacOS/launch" <<'SH'
#!/bin/sh
DIR="$(cd "$(dirname "$0")" && pwd)"
if [ "$(sysctl -n hw.optional.arm64 2>/dev/null)" = "1" ]; then ARCH=osx-arm64; else ARCH=osx-x64; fi
exec "$DIR/$ARCH/SolarVoyageLauncher" "$@"
SH
chmod +x "$APP/Contents/MacOS/launch"
ICONSET=$OUT/icon.iconset && mkdir -p $ICONSET
SRC=$ROOT/src/SolarVoyageLauncher/Assets/icon.png
for s in 16 32 128 256 512; do
  sips -z $s $s $SRC --out $ICONSET/icon_${s}x${s}.png >/dev/null
  sips -z $((s*2)) $((s*2)) $SRC --out $ICONSET/icon_${s}x${s}@2x.png >/dev/null
done
iconutil -c icns $ICONSET -o "$APP/Contents/Resources/icon.icns"
cat > "$APP/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>태양계 둘러보기</string>
  <key>CFBundleDisplayName</key><string>태양계 둘러보기</string>
  <key>CFBundleIdentifier</key><string>com.hjkim.solarvoyage.launcher</string>
  <key>CFBundleVersion</key><string>$VERSION</string>
  <key>CFBundleShortVersionString</key><string>$VERSION</string>
  <key>CFBundleExecutable</key><string>launch</string>
  <key>CFBundleIconFile</key><string>icon</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
PLIST
# 인증서가 없어 임시(ad-hoc) 서명: Apple Silicon에서 실행되려면 최소한 이 서명이 있어야 한다
codesign --force --deep --sign - "$APP"
(cd $OUT && ditto -c -k --keepParent "태양계 둘러보기.app" SolarVoyageLauncher-macOS.zip)
$ROOT/tools/make_dmg.sh "$APP" $OUT/SolarVoyageLauncher-macOS.dmg
ls -l $OUT/*.zip $OUT/*.dmg

[[ "${1:-}" == "--build" ]] && exit 0

TAG=launcher-v$VERSION
BASE=https://github.com/$REPO/releases/download/$TAG
gh release create $TAG --repo $REPO --title "태양계 둘러보기 런처 v$VERSION" \
  --notes "태양계 둘러보기 런처 v$VERSION — 게임 설치 · 업데이트 · 실행. 켜 둔 런처는 스스로 이 버전으로 업데이트합니다." \
  $OUT/SolarVoyageLauncher-macOS.dmg $OUT/SolarVoyageLauncher-macOS.zip $OUT/SolarVoyageLauncher-Windows.zip
python3 $ROOT/tools/manifest.py launcher $VERSION $OUT/SolarVoyageLauncher-macOS.zip $OUT/SolarVoyageLauncher-Windows.zip \
  $BASE/SolarVoyageLauncher-macOS.zip $BASE/SolarVoyageLauncher-Windows.zip \
  $OUT/SolarVoyageLauncher-macOS.dmg $BASE/SolarVoyageLauncher-macOS.dmg
cd $ROOT && git add manifest.json && git commit -q -m "Launcher v$VERSION" && git push -q origin main
echo "배포 완료: $TAG"
