#!/bin/bash
# The game itself. game.sh <build-N>: installs its app, does what steps.txt says, saves pictures and the log.
set -uo pipefail
adb=$ANDROID_HOME/platform-tools/adb; here=$(cd "$(dirname "$0")" && pwd); out=$RUNNER_TEMP/out; mkdir -p "$out"
id=$(gh api "repos/$GITHUB_REPOSITORY/releases?per_page=30" --jq ".[] | select(.tag_name == \"$1\") | .assets[] | select(.name == \"UZDrive.apk\") | .id" | head -1)
gh api "repos/$GITHUB_REPOSITORY/releases/assets/$id" -H 'Accept: application/octet-stream' > /tmp/game.apk; ls -la /tmp/game.apk
"$adb" install --abi arm64-v8a -r /tmp/game.apk || exit 1
"$adb" logcat -c; ("$adb" logcat -v time Unity:V MUSIC:V MediaPlayer:V AndroidRuntime:E PhoneMusic:V DEBUG:V libc:F '*:S' > "$out/game_log.txt" 2> /dev/null < /dev/null &)
"$adb" shell settings put global window_animation_scale 0
"$adb" shell settings put secure immersive_mode_confirmations confirmed
"$adb" shell monkey -p com.birgroup.gtauz -c android.intent.category.LAUNCHER 1 > /dev/null
shot() { "$adb" exec-out screencap -p > /tmp/s.png; ffmpeg -loglevel error -y -i /tmp/s.png -q:v 4 "$out/$1.jpg"; }
# tap on the word of a question of Android's own
word() { "$adb" shell uiautomator dump /sdcard/u.xml > /dev/null 2>&1; "$adb" shell cat /sdcard/u.xml | grep -o "text=\"$1\"[^>]*bounds=\"[^\"]*\"" | head -1 | sed -E 's/.*\[([0-9]+),([0-9]+)\]\[([0-9]+),([0-9]+)\].*/\1 \2 \3 \4/' | awk '{print int(($1+$3)/2), int(($2+$4)/2)}'; }
while read -r what a b c <&3; do
  echo "$(date +%T) $what $a $b $c"
  case "$what" in
    wait) sleep "$a";;
    shot) shot "$a";;
    tap) "$adb" shell input swipe "$a" "$b" "$a" "$b" "${c:-400}";;
    word) p=$(word "$a"); echo "   at $p"; [ -n "$p" ] && "$adb" shell input tap $p;;
    key) "$adb" shell input keyevent "$a";;
    sound) "$adb" shell dumpsys media.audio_flinger | grep -i -A12 "active tracks\|Tracks of" | head -60 >> "$out/game_sound.txt"; "$adb" shell dumpsys audio | grep -i -A8 "Audio Focus stack\|players:" | head -60 >> "$out/game_sound.txt";;
  esac
done 3< <(grep -v '^#\|^$' "$here/steps.txt")
"$adb" shell dumpsys package com.birgroup.gtauz | grep "READ_MEDIA_AUDIO" >> "$out/game_sound.txt"
grep -i "music\|exception\|error\|\[AWAY\|FATAL" "$out/game_log.txt" | tail -40 | cut -c1-200
pkill -f 'adb logcat' || true
