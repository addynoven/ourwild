#!/usr/bin/env bash
# Makes the libraries in Assets/Plugins/DataChannel/ again: libdatachannel (docs/adventure-direct.md).
# Heavy: run it through the run-workers when-free.sh on a PC that has other things to do.
#   tools/native/datachannel.sh            needs docker, cmake, the Android NDK, curl, unzip
#   KEEP=1 keeps the build folder, WORK= moves it, ANDROID_NDK= picks another NDK (r27 is Unity 6000.7's).
# Linux is built inside Ubuntu 20.04 so it starts on older distributions too; Android with the NDK;
# Windows is the release's own DLL (it has OpenSSL and libsrtp inside and needs only the Visual C++
# runtime, which Unity's Windows player needs anyway).
set -euo pipefail

VERSION=v0.25.1
COMMIT=a4baabcb729bad013abf4770aa0863d17a014f4e
MBEDTLS=3.6.8
MBEDTLS_SHA=bc54b818e87f49c0b3281dd85d24adaede0e63b4e822e3fbd49c005a38b9595b
WINDOWS_SHA=561b77285cc2f248182611131fbeb5f7811ee881e39a80ef74e741ffc4e15d7b
IMAGE=ubuntu:20.04

# Without media and WebSocket; usrsctp, libjuice and plog are linked in, and so is Mbed TLS.
FLAGS=(-DCMAKE_BUILD_TYPE=Release -DUSE_MBEDTLS=ON -DNO_MEDIA=ON -DNO_WEBSOCKET=ON -DNO_TESTS=ON
    -DNO_EXAMPLES=ON -DBUILD_SHARED_DEPS_LIBS=OFF)
MBED_FLAGS=(-DCMAKE_BUILD_TYPE=Release -DENABLE_TESTING=OFF -DENABLE_PROGRAMS=OFF
    -DCMAKE_POSITION_INDEPENDENT_CODE=ON)

# Runs inside the container (build folder at /work).
if [ "${1:-}" = --in-linux ]; then
    export DEBIAN_FRONTEND=noninteractive
    apt-get update -qq
    apt-get install -y -qq g++ cmake make >/dev/null
    cmake -S /work/mbed/mbedtls-$MBEDTLS -B /work/linux/mbed "${MBED_FLAGS[@]}" -DCMAKE_INSTALL_PREFIX=/work/linux/prefix
    cmake --build /work/linux/mbed -j4 --target install
    cmake -S /work/src -B /work/linux/rtc "${FLAGS[@]}" -DCMAKE_PREFIX_PATH=/work/linux/prefix \
        -DCMAKE_SHARED_LINKER_FLAGS="-static-libstdc++ -static-libgcc -Wl,--exclude-libs,ALL"
    cmake --build /work/linux/rtc -j4 --target datachannel
    strip --strip-unneeded -o /work/linux/libdatachannel.so "$(readlink -f /work/linux/rtc/libdatachannel.so)"
    chown -R "$HOST_IDS" /work/linux
    exit 0
fi

project=$(cd "$(dirname "$(readlink -f "$0")")/../.." && pwd)
out="$project/Assets/Plugins/DataChannel"
WORK=${WORK:-/storage/tmp-wildbrush/rtc-build}
NDK=${ANDROID_NDK:-$HOME/Android/Sdk/ndk/27.1.12297006}
mkdir -p "$WORK/mbed" "$WORK/win" "$out/Linux" "$out/Windows" "$out/Android"

if [ ! -d "$WORK/src" ]; then
    git clone -q --depth 1 --branch $VERSION https://github.com/paullouisageneau/libdatachannel "$WORK/src"
    git -C "$WORK/src" submodule update -q --init --depth 1 deps/plog deps/usrsctp deps/libjuice
fi
[ "$(git -C "$WORK/src" rev-parse HEAD)" = $COMMIT ] || { echo "libdatachannel is not $COMMIT" >&2; exit 1; }

[ -f "$WORK/mbed/mbedtls.tar.bz2" ] || curl -sSLfo "$WORK/mbed/mbedtls.tar.bz2" \
    https://github.com/Mbed-TLS/mbedtls/releases/download/mbedtls-$MBEDTLS/mbedtls-$MBEDTLS.tar.bz2
echo "$MBEDTLS_SHA  $WORK/mbed/mbedtls.tar.bz2" | sha256sum -c --quiet
rm -rf "$WORK/mbed/mbedtls-$MBEDTLS"
tar -C "$WORK/mbed" -xf "$WORK/mbed/mbedtls.tar.bz2"
# Peers call it from several threads; libdatachannel also asks for the SRTP names of DTLS.
for option in MBEDTLS_THREADING_C MBEDTLS_THREADING_PTHREAD MBEDTLS_SSL_DTLS_SRTP; do
    sed -i "s|^//#define $option\$|#define $option|" "$WORK/mbed/mbedtls-$MBEDTLS/include/mbedtls/mbedtls_config.h"
    grep -q "^#define $option\$" "$WORK/mbed/mbedtls-$MBEDTLS/include/mbedtls/mbedtls_config.h"
done

echo "== Linux x86_64 ($IMAGE)"
rm -rf "$WORK/linux"
mkdir -p "$WORK/linux"
docker run --rm --cpus=4 --cpu-shares=256 -e HOST_IDS="$(id -u):$(id -g)" \
    -v "$WORK:/work" -v "$project/tools/native/datachannel.sh:/datachannel.sh:ro" $IMAGE bash /datachannel.sh --in-linux
cp "$WORK/linux/libdatachannel.so" "$out/Linux/libdatachannel.so"

echo "== Android arm64-v8a"
rm -rf "$WORK/android"
android=(-DCMAKE_TOOLCHAIN_FILE="$NDK/build/cmake/android.toolchain.cmake" -DANDROID_ABI=arm64-v8a
    -DANDROID_PLATFORM=android-29 -DANDROID_STL=c++_static)
cmake -S "$WORK/mbed/mbedtls-$MBEDTLS" -B "$WORK/android/mbed" "${android[@]}" "${MBED_FLAGS[@]}" \
    -DCMAKE_INSTALL_PREFIX="$WORK/android/prefix"
cmake --build "$WORK/android/mbed" -j4 --target install
cmake -S "$WORK/src" -B "$WORK/android/rtc" "${android[@]}" "${FLAGS[@]}" \
    -DCMAKE_PREFIX_PATH="$WORK/android/prefix" -DCMAKE_FIND_ROOT_PATH="$WORK/android/prefix" \
    -DCMAKE_SHARED_LINKER_FLAGS="-Wl,-z,max-page-size=16384 -Wl,--exclude-libs,ALL"
cmake --build "$WORK/android/rtc" -j4 --target datachannel
"$NDK"/toolchains/llvm/prebuilt/linux-x86_64/bin/llvm-strip --strip-unneeded \
    -o "$out/Android/libdatachannel.so" "$WORK/android/rtc/libdatachannel.so"

echo "== Windows x64 (the release's own DLL)"
zip="$WORK/win/w.zip"
[ -f "$zip" ] || curl -sSLfo "$zip" \
    https://github.com/paullouisageneau/libdatachannel/releases/download/$VERSION/libdatachannel-$VERSION-windows-x64.zip
echo "$WINDOWS_SHA  $zip" | sha256sum -c --quiet
unzip -o -q -j "$zip" "*/bin/datachannel.dll" -d "$out/Windows"

chmod 644 "$out"/Linux/*.so "$out"/Android/*.so "$out"/Windows/*.dll
ls -l "$out"/*/
[ "${KEEP:-}" = 1 ] || rm -rf "$WORK"
