#!/bin/bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

# Default configuration (overridable via environment variables or CLI flags)
CSV_FILE="${CSV_FILE:-compilation-times.csv}"
PNG_FILE="${PNG_FILE:-compilation-times.png}"
COUNTS_RAW="${COUNTS:-0 100 250 500 1000}"
ITERATIONS="${ITERATIONS:-3}"
GENERATE_PLOT=true
PROJECT_FILE="Project/Project.csproj"
GENERATED_DIR="Project/Generated"

usage() {
    cat <<EOF
Usage: $(basename "$0") [options]

Options:
  -c, --counts "<list>"    Space- or comma-separated class counts (default: "$COUNTS_RAW")
  -n, --iterations <num>   Build iterations per configuration (default: $ITERATIONS)
      --csv <path>         Output CSV file path (default: "$CSV_FILE")
      --png <path>         Output PNG graph path (default: "$PNG_FILE")
      --no-plot            Skip generating the PNG graph
  -h, --help               Show this help message
EOF
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        -c|--counts)
            [[ $# -ge 2 ]] || { echo "Error: $1 requires a value" >&2; exit 1; }
            COUNTS_RAW="$2"
            shift 2
            ;;
        -n|--iterations)
            [[ $# -ge 2 ]] || { echo "Error: $1 requires a value" >&2; exit 1; }
            ITERATIONS="$2"
            shift 2
            ;;
        --csv)
            [[ $# -ge 2 ]] || { echo "Error: $1 requires a value" >&2; exit 1; }
            CSV_FILE="$2"
            shift 2
            ;;
        --png)
            [[ $# -ge 2 ]] || { echo "Error: $1 requires a value" >&2; exit 1; }
            PNG_FILE="$2"
            shift 2
            ;;
        --no-plot)
            GENERATE_PLOT=false
            shift
            ;;
        -h|--help)
            usage
            exit 0
            ;;
        *)
            echo "Error: Unknown option: $1" >&2
            usage >&2
            exit 1
            ;;
    esac
done

if ! [[ "$ITERATIONS" =~ ^[1-9][0-9]*$ ]]; then
    echo "Error: ITERATIONS must be a positive integer, got '$ITERATIONS'" >&2
    exit 1
fi

COUNTS_NORMALIZED="${COUNTS_RAW//,/ }"
IFS=' ' read -r -a COUNTS <<< "$COUNTS_NORMALIZED" || true
if [ "${#COUNTS[@]}" -eq 0 ]; then
    echo "Error: COUNTS must contain at least one non-negative integer" >&2
    exit 1
fi

for count in "${COUNTS[@]}"; do
    if ! [[ "$count" =~ ^[0-9]+$ ]]; then
        echo "Error: Each count must be a non-negative integer, got '$count'" >&2
        exit 1
    fi
done

find_python() {
    local cmd
    for cmd in python python3; do
        if command -v "$cmd" > /dev/null 2>&1 && "$cmd" -c "import sys" > /dev/null 2>&1; then
            echo "$cmd"
            return 0
        fi
    done
    return 1
}

PYTHON_BIN="$(find_python || true)"

now_ms() {
    local ts
    ts=$(date +%s%3N 2>/dev/null || true)
    if [[ "$ts" =~ ^[0-9]+$ ]]; then
        echo "$ts"
    elif [ -n "$PYTHON_BIN" ]; then
        "$PYTHON_BIN" -c "import time; print(int(time.monotonic() * 1000))"
    else
        echo "$(($(date +%s) * 1000))"
    fi
}

cleanup() {
    rm -rf "$GENERATED_DIR"
}
trap cleanup EXIT

warmup_builds() {
    echo "Restoring and warming up build configurations..."
    rm -rf "$GENERATED_DIR"
    mkdir -p "$GENERATED_DIR"

    dotnet restore "$PROJECT_FILE" --nologo --verbosity quiet > /dev/null
    dotnet build "$PROJECT_FILE" --no-restore --nologo --verbosity quiet > /dev/null
    dotnet build "$PROJECT_FILE" -c MANUALDI_SYNC --no-restore --nologo --verbosity quiet > /dev/null
    dotnet build "$PROJECT_FILE" -c MANUALDI_ASYNC --no-restore --nologo --verbosity quiet > /dev/null
}

# Helper function to measure build time
measure_build_time() {
    local project_file="$1"
    local configuration="$2"
    local total_time=0
    local config_args=()

    if [ -n "$configuration" ]; then
        config_args=(-c "$configuration")
    fi

    for ((j=1; j<=ITERATIONS; j++)); do
        # Clean only the target project's build artifacts
        dotnet clean "$project_file" ${config_args[@]+"${config_args[@]}"} -p:BuildProjectReferences=false --verbosity quiet --nologo > /dev/null

        local start end duration
        start=$(now_ms)

        # Build without re-restoring or rebuilding dependencies
        dotnet build "$project_file" ${config_args[@]+"${config_args[@]}"} --no-restore --no-dependencies --no-incremental --nologo --verbosity quiet > /dev/null

        end=$(now_ms)

        duration=$((end - start))
        total_time=$((total_time + duration))
    done

    # Return average
    echo $((total_time / ITERATIONS))
}

# Helper function to generate classes
generate_classes() {
    local variant="$1"
    local count="$2"

    rm -rf "$GENERATED_DIR"
    mkdir -p "$GENERATED_DIR"

    if [ "$count" -le 0 ]; then
        return 0
    fi

    echo "Generating $count classes for $variant..."

    local header=""
    local attr=""
    case "$variant" in
        Baseline)
            ;;
        ManualDi.Sync)
            header=$'using ManualDi.Sync;\n\n'
            attr=$'    [ManualDi]\n'
            ;;
        ManualDi.Async)
            header=$'using ManualDi.Async;\n\n'
            attr=$'    [ManualDi]\n'
            ;;
        *)
            echo "Error: Unknown variant: $variant" >&2
            exit 1
            ;;
    esac

    for ((i=0; i<count; i++)); do
        if [ "$i" -eq 0 ]; then
            printf '%snamespace ManualDi.Benchmark.Generated\n{\n%s    public class Class0\n    {\n        public void Initialize() { }\n    }\n}\n' \
                "$header" "$attr" > "$GENERATED_DIR/Class0.cs"
        else
            local prev=$((i - 1))
            printf '%snamespace ManualDi.Benchmark.Generated\n{\n%s    public class Class%d\n    {\n        public Class%d(Class%d dep) { }\n        public void Inject(Class%d dep) { }\n        public void Initialize() { }\n    }\n}\n' \
                "$header" "$attr" "$i" "$i" "$prev" "$prev" > "$GENERATED_DIR/Class$i.cs"
        fi
    done
}

echo "======================================"
echo "Starting Benchmark Suite"
echo "Counts: ${COUNTS[*]} | Iterations: $ITERATIONS"
echo "======================================"

warmup_builds

# Initialize CSV
echo "Classes,Baseline,ManualDi.Sync,ManualDi.Async" > "$CSV_FILE"

for count in "${COUNTS[@]}"; do
    echo "--------------------------------------------------"
    echo "Processing for $count classes..."

    generate_classes "Baseline" "$count"
    echo "  [Baseline] Measuring Standard Build..."
    std=$(measure_build_time "$PROJECT_FILE" "")
    echo "    -> Avg: ${std} ms"

    generate_classes "ManualDi.Sync" "$count"
    echo "  [ManualDi.Sync] Measuring ManualDi.Sync Build..."
    sync=$(measure_build_time "$PROJECT_FILE" "MANUALDI_SYNC")
    echo "    -> Avg: ${sync} ms"

    generate_classes "ManualDi.Async" "$count"
    echo "  [ManualDi.Async] Measuring ManualDi.Async Build..."
    async=$(measure_build_time "$PROJECT_FILE" "MANUALDI_ASYNC")
    echo "    -> Avg: ${async} ms"

    # Log to CSV
    echo "$count,$std,$sync,$async" >> "$CSV_FILE"
done

echo "======================================"
echo "Benchmark complete. Results saved to $CSV_FILE"

if [ "$GENERATE_PLOT" = true ]; then
    if [ -z "$PYTHON_BIN" ]; then
        echo "Error: Python interpreter not found; cannot generate graph. Re-run with --no-plot to skip plotting." >&2
        exit 1
    fi
    echo "Generating graph..."
    "$PYTHON_BIN" "plot-compilation-times.py" -i "$CSV_FILE" -o "$PNG_FILE"
fi
