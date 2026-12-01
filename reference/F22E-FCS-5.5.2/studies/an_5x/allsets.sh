#!/bin/bash
# allsets.sh <tag> [Name=value...] : battery CG0 (on/off), prel/prelon/grel/grelon, suite, then sets.py summary -> runs/sum_<tag>.txt
tag=$1; shift; cd /home/claude/w/runs
T=/home/claude/w/tools
python3 $T/bat.py ${tag}_on_0.0 MassTarget=29200 FuelFrac=1 MisStab=0.85 CgAftShift=0.0 DisableTVC=false "$@" >/dev/null 2>&1
python3 $T/bat.py ${tag}_off_0.0 MassTarget=29200 FuelFrac=1 MisStab=0.85 CgAftShift=0.0 DisableTVC=true "$@" >/dev/null 2>&1
python3 $T/prel.py prel_$tag DisableTVC=true "$@" > prel_$tag.txt 2>/dev/null
python3 $T/prel.py prelon_$tag DisableTVC=false "$@" > prelon_$tag.txt 2>/dev/null
python3 $T/grel.py grel_$tag DisableTVC=true "$@" > grel_$tag.txt 2>/dev/null
python3 $T/grel.py grelon_$tag DisableTVC=false "$@" > grelon_$tag.txt 2>/dev/null
(cd /home/claude/w/f22 && bash bench.sh suite s_$tag "$@" >/dev/null 2>&1)
python3 -W ignore /home/claude/w/an/sets.py $tag > /home/claude/w/runs/sum_$tag.txt 2>&1
echo done >> /home/claude/w/runs/sum_$tag.txt
