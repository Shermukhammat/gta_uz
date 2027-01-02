#!/bin/bash
# Runs inside the Unity image on GitHub: unity.sh <jobs>, for example "scene test apk". Results go to /out.
# Without jobs it only tries the sign-in.
#   scene  makes the game scene again (UZ Drive > 1. Rebuild game scene)     cars  car prefabs and showroom
#   shots  pictures of the cars (Tools/ci/cars.json)
#   test   edit mode tests                                                   apk   the app
#   play   play mode tests: traffic, people and crashes with the real physics; play2 = those of planes, races and the night (together they take more than 25 minutes)
#   hybrid films the GENERATOR button of a hybrid car, standing and driving (Tools/ci/hybrid.json), with sound
#   probe  how many seconds each part of a picture of the city takes here (Tools/ci/probe.json, [PROBE] lines in the log)
#   doors  films getting out of and into every car (Tools/ci/doors.json)
#   crash  films a crash with airbags from the seat and one without, where the driver flies out (Tools/ci/crash.json)
#   ends   films the end scenes: down on foot, caught on foot, down in a car (Tools/ci/ends.json)
#   town   films the doors of hospital, police station, kiosk and pharmacy (Tools/ci/town.json)
#   garage films the page with the cars, the desk at home, a repair shop and a car park (Tools/ci/garage.json)
#   hangar films the player's own hangar: buying it, parking a car, flying a jet out and rolling it in again (Tools/ci/hangar.json)
#   climb  films the hero who climbs into the four fighters and out again, roof and ladder (Tools/ci/climb.json; the three plane films are written by Tools/ci/planes.py)
#   jets   films the fuel truck in the hangar, hard turns, the seat that flies out and a landing on the belly (Tools/ci/jets.json), with sound
#   hover  films the F-35 that goes straight up at the base and comes straight down onto a crossing in the town (Tools/ci/hover.json), with sound
#   planes films all six planes: take-off, wheels folding, the landing button, the Boeings from the terminal to the runway and back (Tools/ci/planes.json), with sound
#   day    the same streets from sunrise to deep night, airport, hangar, stations and home with their lamps, a drive into the night (Tools/ci/day.json)
#   phone  films the phone of the hero and the radio: every page, a car that is brought, a taxi ride (Tools/ci/phone.json)
#   race   films a whole street race from the ring of light to the prize, and the start of the longest one (Tools/ci/race.json), with sound
#   races  the other three races to their end with racing drivers, nearly without pictures: [PLAY] and [RACE] lines in the log (Tools/ci/races.json)
#   trap   films a Tesla that locks its thief in and drives him to the police, his kicks and the roll onto the street (Tools/ci/trap.json), with sound
#   crime  films owners who defend their cars, a witness who phones, locked cars, a patrol that reads plates, the thieves' garage (Tools/ci/crime.json), with sound;
#          both are written by Tools/ci/crime.py
#   fuel   films a pump, a charging place, the tow truck and the page of a repair shop (Tools/ci/fuel.json), with sound
#   arrest films an arrest from the grip to the back seat, one who frees himself, two drivers who hold on, and an arrest out of the car (Tools/ci/arrest.json, written by arrest.py), with sound
#   sound  five cars start, pull and roll on the runway, only for the ears: play.wav (Tools/ci/sound.json)
#   tour   plays the scene with scripted input and saves pictures (Tools/ci/tour.json, see Scripts/Dev/PlayCapture.cs)
OUT=/out; P=/repo/Game; mkdir -p $OUT $P/Logs; cd /repo
CLIENT=$(find /opt/unity -type f -name Unity.Licensing.Client | head -1)
mkdir -p /usr/share/unity3d/config 2>/dev/null

# Takes the account out of a log before anybody can read it. Without python the log is emptied instead.
who=$UNITY_EMAIL; key=$UNITY_PASSWORD
hide() {
  WHO=$who KEY=$key python3 -c '
import os, sys
p = sys.argv[1]; s = open(p, errors="replace").read()
for name in ("KEY", "WHO"):
    if os.environ.get(name): s = s.replace(os.environ[name], "***")
open(p, "w").write(s)' "$1" 2>/dev/null || {
    if [ -n "$who" ] && grep -qF -e "$who" -e "$key" "$1"; then echo "(not shown: the account is in this log)" > "$1"; fi; }
}

back() { "$CLIENT" --return-ulf > /dev/null 2>&1; }              # give the licence seat back, also after an error
trap back EXIT
ok=; for i in 1 2 3 4 5 6; do
  "$CLIENT" --activate-all --include-personal --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" > /tmp/lic.txt 2>&1; code=$?
  hide /tmp/lic.txt; echo "try $i: exit $code"; tail -8 /tmp/lic.txt
  [ $code = 0 ] && { ok=1; break; }
  grep -qiE 'invalid|incorrect|credential|unauthori|two.factor|2fa|terms' /tmp/lic.txt && break      # trying again does not help
  sleep $((i * 10))
done
[ -n "$ok" ] || { echo "the Unity sign-in did not work" | tee $OUT/status.txt; cp /tmp/lic.txt $OUT/sign-in.log; exit 3; }
echo "the Unity sign-in works"
unset UNITY_EMAIL UNITY_PASSWORD                                  # Unity itself does not need them

# The key that signs the app: repository secrets APP_KEY (the keystore as base64 text) and APP_KEY_PASSWORD. Every version signed with it installs
# over the one before. Without them the app keeps the test signature of this one run, and the old app has to be deleted first.
[ -n "$APP_KEY" ] && (umask 077; printf %s "$APP_KEY" | tr -d ' \r\n\t' | base64 -d > /tmp/app.keystore; printf %s "$APP_KEY_PASSWORD" > /tmp/app.pass)
unset APP_KEY APP_KEY_PASSWORD
sign() {                                                          # sign <apk>
  [ -s /tmp/app.keystore ] || { echo "signature: test key of this run (no APP_KEY secret)" | tee -a $OUT/status.txt; return 0; }
  local player=${PLAYER:-/opt/unity/Editor/Data/PlaybackEngines/AndroidPlayer}
  local tool=$(ls $player/SDK/build-tools/*/lib/apksigner.jar | sort -V | tail -1) java=$player/OpenJDK/bin/java
  "$java" -jar "$tool" sign --ks /tmp/app.keystore --ks-key-alias uzdrive --ks-pass file:/tmp/app.pass --min-sdk-version 26 --in "$1" --out "$1.signed" > /tmp/sign.txt 2>&1 \
    && "$java" -jar "$tool" verify --min-sdk-version 26 "$1.signed" > /dev/null 2>&1 && mv "$1.signed" "$1" && rm -f "$1.signed.idsig" \
    && { echo "signature: the app's own key" | tee -a $OUT/status.txt; return 0; }
  rm -f "$1.signed"*; echo "signature: the key in APP_KEY did not work, test key of this run ($(grep -v JAVA_TOOL /tmp/sign.txt | head -1 | cut -c1-160))" | tee -a $OUT/status.txt
}

run() {                                                           # run <most minutes> <log name> <arguments of Unity>
  local most=$1 log=$2; shift 2; local t=$SECONDS
  echo "== $log"
  timeout -k 40 ${most}m xvfb-run -a -s "-screen 0 2436x1080x24" /opt/unity/Editor/Unity -batchmode -projectPath $P -buildTarget Android -logFile $P/Logs/$log.log "$@" > /dev/null 2>&1
  local code=$?
  hide $P/Logs/$log.log; cp $P/Logs/$log.log $OUT/ 2>/dev/null
  grep -E 'error CS[0-9]+|Shader error|Exception:|^\[[A-Za-z]+\] |^\s+at .*Assets/|Aborting batchmode|No valid Unity Editor license' $P/Logs/$log.log \
    | grep -vE '^\[(Licensing|UnityMemory|Package Manager|Subsystems|Collab|ScriptCompilation|usbmuxd|Performance|MODES|Physics::Module)' | awk '!seen[$0]++' | head -80
  pkill -9 -f /opt/unity/Editor/Unity 2>/dev/null                 # nothing of this run stays behind
  echo "== $log: exit $code, $(( (SECONDS - t) / 60 )) min"; echo "$log $code $(( SECONDS - t )) s" >> $OUT/status.txt      # 124 = stopped after its most minutes
  return $code
}

# The app. Its last step, Gradle, fetches its tools from Google and others, and sometimes one of them does not answer for a moment (build 26). Then it is
# tried again; Unity's own part is finished by then and takes only a minute. What was fetched stays in the Library folder, which is kept from run to run.
ask() { python3 -c '
import sys, time, urllib.request
for u in sys.argv[1:]:
    t = time.time()
    try: r = urllib.request.urlopen(urllib.request.Request(u, headers={"User-Agent": "gradle"}), timeout=20).status
    except Exception as e: r = e
    print("  %s: %s (%.1f s)" % (u.split("/")[2], r, time.time() - t))' "$@"; }
app() {
  export GRADLE_USER_HOME=$P/Library/GradleHome; mkdir -p $GRADLE_USER_HOME
  local i plugin=com/android/application/com.android.application.gradle.plugin/9.1.1/com.android.application.gradle.plugin-9.1.1.pom
  for i in 1 2 3 4; do
    run 60 apk -quit -executeMethod GameBuilder.BuildApk && return 0
    grep -qE 'could not resolve plugin artifact|Could not (GET|HEAD|resolve|download)|Temporary failure in name resolution|Connection (reset|refused|timed out)|Read timed out' $P/Logs/apk.log || return 1
    cp $OUT/apk.log $OUT/apk_try$i.log
    { echo "apk: Gradle could not fetch its tools (try $i)"; ask https://dl.google.com/dl/android/maven2/$plugin https://plugins.gradle.org/m2/$plugin https://repo.maven.apache.org/maven2/; } 2>&1 | tee -a $OUT/status.txt
    sleep $((i * 30))
  done
  return 1
}

# The test classes in these folders of Tests/PlayMode, as Unity wants to have them.
names() { for d in "$@"; do ls $P/Assets/Tests/PlayMode/$d/*Tests.cs; done | xargs -n1 basename | sed 's/\.cs$//' | paste -sd';'; }

bad=0
for job in "$@"; do
  case $job in
    cars)  run 45 cars -quit -executeMethod ShowroomBuilder.BuildEverything || { bad=1; echo "stopped: the cars are not right" >> $OUT/status.txt; break; } ;;
    shots) run 30 shots -executeMethod CarShots.Run -shots /repo/Tools/ci/cars.json || bad=1 ;;
    scene) run 45 scene -quit -executeMethod GameBuilder.BuildScene || { bad=1; echo "stopped: no scene" >> $OUT/status.txt; break; } ;;
    test)  run 30 test -runTests -testPlatform EditMode -testResults $OUT/tests.xml || bad=1 ;;
    play)  run 35 play -runTests -testPlatform PlayMode -testFilter "$(names Life)" -testResults $OUT/play.xml || bad=1 ;;
    play2) run 35 play2 -runTests -testPlatform PlayMode -testFilter "$(names Planes Races World)" -testResults $OUT/play2.xml || bad=1 ;;
    hybrid) run 25 hybrid -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/hybrid.json || bad=1 ;;
    arrest) run 25 arrest -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/arrest.json || bad=1 ;;
    probe) run 40 probe -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/probe.json || bad=1 ;;
    tour)  run 25 tour -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/tour.json || bad=1 ;;
    doors) run 40 doors -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/doors.json || bad=1 ;;
    crash) run 25 crash -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/crash.json || bad=1 ;;
    ends)  run 20 ends -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/ends.json || bad=1 ;;
    town)  run 20 town -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/town.json || bad=1 ;;
    trap)  run 25 trap -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/trap.json || bad=1 ;;
    crime) run 25 crime -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/crime.json || bad=1 ;;
    fuel)  run 25 fuel -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/fuel.json || bad=1 ;;
    sound) run 20 sound -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/sound.json || bad=1 ;;
    garage) run 25 garage -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/garage.json || bad=1 ;;
    hangar) run 25 hangar -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/hangar.json || bad=1 ;;
    planes) run 25 planes -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/planes.json || bad=1 ;;
    climb) run 25 climb -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/climb.json || bad=1 ;;
    jets) run 25 jets -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/jets.json || bad=1 ;;
    hover) run 25 hover -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/hover.json || bad=1 ;;
    drive) run 25 drive -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/drive.json || bad=1 ;;
    newcars) run 25 newcars -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/newcars.json || bad=1 ;;
    inside) run 25 inside -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/inside.json || bad=1 ;;
    day)   run 25 day -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/day.json || bad=1 ;;
    race)  run 30 race -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/race.json || bad=1 ;;
    races) run 30 races -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/races.json || bad=1 ;;
    phone) run 25 phone -executeMethod PlayCaptureMenu.Run -capture /repo/Tools/ci/phone.json || bad=1 ;;
    apk)   app && cp $P/Builds/UZDrive.apk $OUT/ && sign $OUT/UZDrive.apk || bad=1 ;;
    *)     echo "unknown job $job" ;;
  esac
done
chmod -R a+rwX $OUT $P/Library 2>/dev/null
exit $bad
