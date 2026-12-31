cd /tmp/uzsim/bin; B=/tmp/eng/t/banks
one() { P=$B/$2; [ $2 = ev ] && P=ev; dotnet sim.dll measure sound $1 $P /tmp/eng/r/x_$1$4 $3; }
(one cobalt i4_new short; one nexia2 i4_16v short) & (one nexia1 i4_old short; one tico i3_small short) & (one malibu2 i4_big short; one tesla ev short) & (one nexia2 i4_16v seat _seat; one onix i3_turbo short) & wait
