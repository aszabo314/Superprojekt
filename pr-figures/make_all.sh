#!/bin/sh
# Regenerate every figure. Pass --quick for 60 % drafts in out/_draft.
cd "$(dirname "$0")"
PY=.venv/bin/python
[ -f cache/study_dems_raw.npz ] || $PY src/prep.py
for s in fig1 fig1c fig3 fig4 fig5 fig6 fig7 rejected teaser; do
    echo "== $s"; $PY src/$s.py "$@" 2>&1 | grep -v Warning
done
for e in six five four_real four_staged; do
    echo "== rejected ($e)"; $PY src/rejected.py --set=$e "$@" 2>&1 | grep -v Warning
done
echo "== rejected (chosen set)"; $PY src/rejected.py --final "$@" 2>&1 | grep -v Warning
[ "$1" = "--quick" ] || { echo "== pin figure"; $PY src/pinfig.py preview build layout vertical 2>&1 | grep -v Warning; }
[ "$1" = "--quick" ] || $PY src/gallery.py
