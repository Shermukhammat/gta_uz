cd /tmp/uzsim/bin; i=0
for q in "cobalt i4_new" "nexia1 i4_old" "nexia2 i4_16v" "matiz i3_small" "onix i3_turbo" "malibu1 i4_big"; do set -- $q; dotnet sim.dll measure sound $1 /tmp/eng/t/banks/$2 /tmp/eng/r/e_$1 > /tmp/eng/r/e_$1.log & i=$((i+1)); [ $((i%3)) = 0 ] && wait; done 2>/dev/null; wait; cat /tmp/eng/r/e_*.log
(python3 /tmp/eng/t/pic.py /tmp/eng/r/e1.jpg /tmp/eng/r/e_nexia2 /tmp/eng/r/e_matiz & python3 /tmp/eng/t/pic.py /tmp/eng/r/e2.jpg /tmp/eng/r/e_onix /tmp/eng/r/e_malibu1 & python3 /tmp/eng/t/pic.py /tmp/eng/r/e3.jpg /tmp/eng/r/e_cobalt /tmp/eng/r/e_nexia1 & wait)
