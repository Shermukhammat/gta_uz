#!/bin/bash
# The plugin alone. music.sh <PhoneMusic.java> <name>: every check as one line in out/music_<name>.txt
set -uo pipefail
adb=$ANDROID_HOME/platform-tools/adb; here=$(cd "$(dirname "$0")" && pwd); out=$RUNNER_TEMP/out; mkdir -p "$out"
"$here/build.sh" "$1" "/tmp/$2.apk" || exit 1
"$adb" uninstall com.birgroup.musictest > /dev/null 2>&1; "$adb" install -r "/tmp/$2.apk"
"$adb" shell pm grant com.birgroup.musictest android.permission.READ_MEDIA_AUDIO
"$adb" logcat -c; "$adb" shell am start -n com.birgroup.musictest/.TestActivity
back=
for i in $(seq 150); do
  "$adb" logcat -d -s MUSIC:I > "$out/music_$2.txt"
  grep -q "MUSIC *: done" "$out/music_$2.txt" && break
  if [ -z "$back" ] && grep -q "asked for in the background" "$out/music_$2.txt"; then back=1; sleep 1; "$adb" shell am start -n com.birgroup.musictest/.TestActivity; fi
  sleep 1
done
"$adb" logcat -d | grep -i "mediaplayer\|audiofocus\|AudioEffect\|Equalizer\|AndroidRuntime" | tail -60 > "$out/music_$2_log.txt"
cat "$out/music_$2.txt"
