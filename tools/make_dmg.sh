#!/bin/zsh
# 사람이 내려받는 macOS용 디스크 이미지: 앱과 응용 프로그램 폴더가 나란히 있어 끌어다 놓는다.
# 다운로드 폴더에서 앱을 바로 열면 macOS가 임시 위치에서 실행하는데 (AppTranslocation), 그 자리가 안 풀리면
# 같은 곳에 다시 받은 앱이 오류 -47로 열리지 않는다. Finder로 옮긴 앱은 그 자리에서 바로 실행된다.
# (런처가 스스로 업데이트할 때는 zip을 쓴다)
#   tools/make_dmg.sh <앱.app> <나올 파일.dmg>
set -euo pipefail
STAGE=$(mktemp -d)
trap 'rm -rf "$STAGE"' EXIT
ditto "$1" "$STAGE/${1:t}"
ln -s /Applications "$STAGE/Applications"
hdiutil create -quiet -ov -volname "태양계 둘러보기" -srcfolder "$STAGE" -fs HFS+ -format UDZO "$2"
