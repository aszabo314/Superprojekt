#!/bin/sh
# Regenerate every figure. Pass --quick for 60 % drafts in out/_draft.
cd "$(dirname "$0")"
PY=.venv/bin/python
[ -f cache/study_dems_raw.npz ] || $PY src/prep.py
for s in fig1 fig1c fig3 fig4 fig5 fig6 teaser; do
    echo "== $s"; $PY src/$s.py "$@" 2>&1 | grep -v Warning
done
[ "$1" = "--quick" ] || $PY src/gallery.py
