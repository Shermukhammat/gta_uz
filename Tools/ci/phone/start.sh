#!/bin/bash
# Starts a pretend Android phone on GitHub's machine and puts some songs on it.
set -euo pipefail
echo 'KERNEL=="kvm", GROUP="kvm", MODE="0666", OPTIONS+="static_node=kvm"' | sudo tee /etc/udev/rules.d/99-kvm4all.rules > /dev/null
sudo udevadm control --reload-rules; sudo udevadm trigger --name-match=kvm
sm=$(ls "$ANDROID_HOME"/cmdline-tools/*/bin/sdkmanager | tail -1); av=$(dirname "$sm")/avdmanager
image="system-images;android-36;google_apis;x86_64"
(yes || true) | "$sm" --install emulator platform-tools "$image" > /tmp/sdk.txt 2>&1 || tail -5 /tmp/sdk.txt
export ANDROID_AVD_HOME=$HOME/.android/avd; mkdir -p "$ANDROID_AVD_HOME"
echo no | "$av" create avd -n phone -k "$image" --force > /dev/null
ini=$ANDROID_AVD_HOME/phone.avd/config.ini; ls -la "$ini"
cat >> "$ini" <<'I'
hw.lcd.width=720
hw.lcd.height=1600
hw.lcd.density=280
hw.ramSize=6144
hw.cpu.ncore=4
disk.dataPartition.size=6G
hw.keyboard=yes
I
nohup "$ANDROID_HOME/emulator/emulator" -avd phone -no-window -gpu swiftshader_indirect -no-snapshot -no-boot-anim -no-audio -no-metrics > /tmp/emulator.txt 2>&1 &
adb=$ANDROID_HOME/platform-tools/adb
timeout 300 "$adb" wait-for-device
for i in $(seq 150); do [ "$("$adb" shell getprop sys.boot_completed 2>/dev/null | tr -d '\r')" = 1 ] && break; sleep 2; done
"$adb" shell getprop ro.build.version.release; "$adb" shell getprop ro.product.cpu.abilist
which ffmpeg > /dev/null || { sudo apt-get update -qq; sudo apt-get install -y -qq ffmpeg > /dev/null; }
mkdir -p /tmp/songs; cd /tmp/songs
s() { ffmpeg -loglevel error -y -f lavfi -i "sine=frequency=$1:duration=$2" "${@:4}" "$3"; }
s 440 60 "Tong_otguncha_-_Anhor.mp3"
s 330 45 "Yulduz.mp3" -metadata title="Yo‘l qo‘shig‘i" -metadata artist="Yulduz"
s 550 40 "voice note.m4a"
s 660 35 "Registon.ogg" -c:a libvorbis
sleep 5
"$adb" shell mkdir -p /sdcard/Music/Telegram
"$adb" push /tmp/songs/Tong* /tmp/songs/Yulduz.mp3 /sdcard/Music/Telegram/ ; "$adb" push "/tmp/songs/voice note.m4a" /tmp/songs/Registon.ogg /sdcard/Download/
"$adb" shell content call --method scan_volume --uri content://media --arg external_primary > /dev/null || true
"$adb" shell content query --uri content://media/external/audio/media --projection _id:title:duration:is_music:_data
