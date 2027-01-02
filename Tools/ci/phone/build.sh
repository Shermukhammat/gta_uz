#!/bin/bash
# Makes the small test app without Gradle. build.sh <PhoneMusic.java> <out.apk>
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd); java=$(realpath "$1"); out=$(realpath -m "$2")
tools=$(ls -d "$ANDROID_HOME"/build-tools/3[4-9]* | sort -V | tail -1); jar=$(ls -d "$ANDROID_HOME"/platforms/android-3[5-9]*/android.jar | sort -V | tail -1)
w=$(mktemp -d); mkdir "$w/c"
"$tools/aapt2" link -o "$w/a.apk" --manifest "$here/AndroidManifest.xml" -I "$jar"
javac -nowarn -source 11 -target 11 -classpath "$jar" -d "$w/c" "$java" "$here/TestActivity.java" 2>&1 | grep -v "^warning\|^[0-9]* warning\|^Note" || true
"$tools/d8" --min-api 26 --lib "$jar" --output "$w" $(find "$w/c" -name '*.class')
(cd "$w" && zip -q a.apk classes.dex)
"$tools/zipalign" -f 4 "$w/a.apk" "$w/b.apk"
[ -f "$here/test.keystore" ] || keytool -genkeypair -keystore "${RUNNER_TEMP:-/tmp}/test.keystore" -storepass android -keypass android -alias t -keyalg RSA -validity 99 -dname "CN=Test" 2>/dev/null || true
"$tools/apksigner" sign --ks "${RUNNER_TEMP:-/tmp}/test.keystore" --ks-pass pass:android --out "$out" "$w/b.apk"
ls -la "$out"
