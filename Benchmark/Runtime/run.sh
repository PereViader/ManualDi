#!/bin/bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
INPUT_CSV="${1:-$SCRIPT_DIR/data.csv}"
OUTPUT_PNG="${2:-$SCRIPT_DIR/chart.png}"

if ! python -c "import pandas, matplotlib, numpy" >/dev/null 2>&1; then
    pip install pandas matplotlib numpy --user
fi
python "$SCRIPT_DIR/generate-graph.py" --input "$INPUT_CSV" --output "$OUTPUT_PNG"
