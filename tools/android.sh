#!/usr/bin/env bash
# The Android app: Unity exports a Gradle project, safe-gradle builds it. Unity never runs Gradle here.
#   tools/android.sh [apk|aab]     a test-signed APK (default) or a bundle
# SKIP_EXPORT=1 in front builds the last export again, without Unity.
# The bundle for Play is signed with the owner's upload key, which this script never makes or reads.
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")/.."
what="${1:-apk}"
unity=/storage/unity/editors/6000.7.1f1/Editor
player="$unity/Data/PlaybackEngines/AndroidPlayer"
project="$PWD/Builds/android"

# SKIP_EXPORT=1 builds the project exported before (after a refusal for heat or memory).
[ -n "${SKIP_EXPORT:-}" ] || flock /tmp/unity-one.lock "$unity/Unity" -batchmode -quit -job-worker-count 4 -projectPath . -buildTarget Android \
  -executeMethod Wildbrush.Editor.BuildAndroid.Export -androidFolder "$project" $([ "$what" = apk ] && echo -speedTest) -logFile Logs/android-export.log < /dev/null

# The export has no wrapper; safe-gradle wants one. This one starts the Gradle that came with Unity.
launcher=$(echo "$player"/Tools/gradle/lib/gradle-launcher-*.jar)
[ -f "$launcher" ] || { echo "no Gradle in Unity's Android module" >&2; exit 1; }
printf '#!/usr/bin/env bash\nexec "$JAVA_HOME/bin/java" -classpath "%s" org.gradle.launcher.GradleMain "$@"\n' "$launcher" > "$project/gradlew"
chmod +x "$project/gradlew"

task=":launcher:assembleRelease"
[ "$what" = aab ] && task=":launcher:bundleRelease"
cd "$project"
SAFE_JAVA_HOME="$player/OpenJDK" safe-gradle "$task" < /dev/null
find launcher/build/outputs -name '*.apk' -o -name '*.aab' | xargs ls -l
