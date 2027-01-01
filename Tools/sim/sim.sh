#!/bin/bash
# sim.sh            all driving tests, in parallel        sim.sh Slalom Bench -v      only these, with their notes
# sim.sh measure    what a player feels, in numbers       sim.sh measure spark damas  only these cars
# sim.sh look 17 22 the colours of these hours for Tools/shade/city.js
# sim.sh ui <folder> home phone.bank/stars2 drive/21/narrow   screens of the game with these options (ScreenPages.cs), then: python3 Tools/ui/look.py <folder>
# sim.sh film Tools/ci/planes.json [all]   what the planes do at each picture of this film (Film.cs); all = every second. The path counts from the repository.
# sim.sh climb <folder> jet=f22 who=bolta way=in|out   getting into a fighter as a film for Tools/pose/jet.py (ClimbFilm.cs)
# sim.sh street [Filter] [-v]   the life on the street with the real people, doors, police and hero (the others know only stubs of them)
# sim.sh fill <folder> who=aziza car=nexia2 fuel=petrol|propane|plug   one filling as a film for Tools/pose/fill.py (FillFilm.cs)
here=$(cd "$(dirname "$0")" && pwd); export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
w=uzsim; more=; [ "$1" = street ] && { w=uzstreet; more=-p:Street=1; shift; }
# Into a file: the compiler servers stay alive and would keep a pipe open.
dotnet build "$here/sim.csproj" $more -c Release -nologo -v q -clp:NoSummary > /tmp/${w}_build.log 2>&1 < /dev/null
if grep -q 'error' /tmp/${w}_build.log; then grep 'error' /tmp/${w}_build.log | sed 's/\[.*//' | sort -u | head -40; exit 2; fi
cd /tmp/$w/bin || exit 2
[ "$1" = film ] && set -- film "$here/../../$2" "${@:3}"
case "$1" in measure|look|lamps|windows|ui|film|fill|climb) exec dotnet sim.dll "$@";; esac
n=$(nproc); for i in $(seq 0 $((n - 1))); do dotnet sim.dll "$@" -part $i/$n > /tmp/$w/out_$i.txt 2>&1 & done; wait
for i in $(seq 0 $((n - 1))); do grep -v '^tests ' /tmp/$w/out_$i.txt; done
awk '/^tests /{gsub(/[:,]/,""); p+=$4; f+=$6; s+=$8} END{print "passed " p ", failed " f ", skipped " s; exit f>0}' /tmp/$w/out_*.txt
