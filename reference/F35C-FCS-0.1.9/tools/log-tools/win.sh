#!/bin/bash
# win.sh <log> <tag> <T0> <T1> <len> [Name=value...] : game-equivalent replays over consecutive windows (1 s lead-in each), in parallel
L=$1; tag=$2; T0=$3; T1=$4; len=$5; shift 5
t=$T0; n=0
while (( $(echo "$t < $T1" | bc -l) )); do
  n=$((n+1)); a=$(echo "$t - 1" | bc -l); b=$(echo "$t + $len" | bc -l)
  ( ./rp.sh $L $a $b ${tag}_w$n "$@" >/dev/null 2>&1 ) &
  if (( n % 4 == 0 )); then wait; fi
  t=$b
done; wait; echo $n > n_$tag.txt
