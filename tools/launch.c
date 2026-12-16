// .app의 실행 파일: 이 맥의 CPU에 맞는 런처를 켠다.
// 셸 스크립트로 하면 macOS가 앱을 「실행 불가」로 등록해 앱 메뉴(Launchpad 자리)에 나타나지 않는다.
#include <limits.h>
#include <mach-o/dyld.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

int main(int argc, char **argv) {
    char raw[PATH_MAX], path[PATH_MAX], target[PATH_MAX];
    uint32_t size = sizeof raw;
    if (_NSGetExecutablePath(raw, &size) != 0 || !realpath(raw, path))
        return 1;
    *strrchr(path, '/') = 0;
#if defined(__arm64__)
    const char *arch = "osx-arm64";
#else
    const char *arch = "osx-x64";
#endif
    if (snprintf(target, sizeof target, "%s/%s/SolarVoyageLauncher", path, arch) >= (int)sizeof target)
        return 1;
    argv[0] = target;
    execv(target, argv);
    perror(target);
    return 1;
}
