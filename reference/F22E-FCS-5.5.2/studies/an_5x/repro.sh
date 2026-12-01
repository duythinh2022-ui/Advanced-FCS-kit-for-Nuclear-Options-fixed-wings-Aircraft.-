#!/bin/bash
# repro.sh <tag> [Name=value...] : prel/prelon/grel/grelon only, then the repro lines of sets.py
tag=$1; shift; cd /home/claude/w/runs; T=/home/claude/w/tools
python3 $T/prel.py prel_$tag DisableTVC=true "$@" > prel_$tag.txt 2>/dev/null
python3 $T/prel.py prelon_$tag DisableTVC=false "$@" > prelon_$tag.txt 2>/dev/null
python3 $T/grel.py grel_$tag DisableTVC=true "$@" > grel_$tag.txt 2>/dev/null
python3 $T/grel.py grelon_$tag DisableTVC=false "$@" > grelon_$tag.txt 2>/dev/null
python3 -W ignore /home/claude/w/an/sets.py $tag 2>/dev/null | grep -E "^(prel|prelon|grel|grelon) "
