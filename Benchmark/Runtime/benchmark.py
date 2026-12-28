#!/usr/bin/env python3
"""Unified runtime benchmark runner, chart generator, and README markdown generator."""

import argparse
import contextlib
import csv
import importlib.util
import os
import platform
import re
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path

SCRIPT_DIR = Path(__file__).resolve().parent
REPO_ROOT = SCRIPT_DIR.parent.parent

DEFAULT_DOTNET_PROJECT = SCRIPT_DIR / "Project" / "ManualDi.Runtime.Benchmark.csproj"
DEFAULT_DOTNET_ARTIFACTS = REPO_ROOT / "BenchmarkDotNet.Artifacts"
DEFAULT_DOTNET_CSV = (
    DEFAULT_DOTNET_ARTIFACTS
    / "results"
    / "ManualDi.Runtime.Benchmark.Benchmark-report.csv"
)
DEFAULT_UNITY_CSV = SCRIPT_DIR / "data.csv"
DEFAULT_CHART_PATH = SCRIPT_DIR / "chart.svg"
DEFAULT_README_PATH = REPO_ROOT / "README.md"
SYNC_UNITY_PROJECT = REPO_ROOT / "ManualDi.Sync.Unity3d"
ASYNC_UNITY_PROJECT = REPO_ROOT / "ManualDi.Async.Unity3d"

DOTNET_COLUMNS = [
    ("Method", False),
    ("Mean [ns]", True),
    ("Error [ns]", True),
    ("StdDev [ns]", True),
    ("Gen0", True),
    ("Gen1", True),
    ("Allocated [KB]", True),
]

UNITY_COLUMN_ORDER = [
    "ManualDi.Sync",
    "ManualDi.Async",
    "Reflex",
    "VContainer",
    "Zenject",
]

UNITY_PERF_REGEX = re.compile(
    r"\.GC\(\).*?Median:\s*(\d+),.*?Histogram.*?Median:\s*(\d+),",
    re.DOTALL,
)


def default_unity_platform() -> str:
    system = platform.system()
    if system == "Darwin":
        return "StandaloneOSX"
    if system == "Linux":
        return "StandaloneLinux64"
    return "StandaloneWindows64"


def read_unity_editor_version(project_path: Path) -> str | None:
    version_file = project_path / "ProjectSettings" / "ProjectVersion.txt"
    if not version_file.is_file():
        return None
    for line in version_file.read_text(encoding="utf-8").splitlines():
        match = re.match(r"^m_EditorVersion:\s*(\S+)", line.strip())
        if match:
            return match.group(1)
    return None


def find_unity_executable(explicit_path: str | None) -> Path:
    if explicit_path:
        path = Path(explicit_path)
        if path.is_file():
            return path
        raise FileNotFoundError(f"Unity executable not found at '{explicit_path}'.")

    env_path = os.environ.get("UNITY_PATH")
    if env_path:
        path = Path(env_path)
        if path.is_file():
            return path
        raise FileNotFoundError(
            f"Unity executable from UNITY_PATH not found at '{env_path}'."
        )

    version = read_unity_editor_version(SYNC_UNITY_PROJECT) or read_unity_editor_version(
        ASYNC_UNITY_PROJECT
    )
    if not version:
        raise FileNotFoundError(
            "Could not determine Unity editor version from ProjectVersion.txt. "
            "Pass --unity-path or set UNITY_PATH."
        )

    system = platform.system()
    candidates: list[Path] = []
    if system == "Windows":
        candidates.append(
            Path(r"C:\Program Files\Unity\Hub\Editor") / version / "Editor" / "Unity.exe"
        )
    elif system == "Darwin":
        candidates.append(
            Path("/Applications/Unity/Hub/Editor")
            / version
            / "Unity.app"
            / "Contents"
            / "MacOS"
            / "Unity"
        )
    else:
        candidates.append(
            Path.home() / "Unity" / "Hub" / "Editor" / version / "Editor" / "Unity"
        )

    for candidate in candidates:
        if candidate.is_file():
            return candidate

    checked = ", ".join(str(c) for c in candidates)
    raise FileNotFoundError(
        f"Unity {version} executable not found (checked: {checked}). "
        "Pass --unity-path or set UNITY_PATH."
    )


def apply_extenject_unity6_fix(project_path: Path) -> bool:
    """Apply the idempotent Extenject reflection baking fix matching FixZenjectNotBuilding.cs."""
    package_cache = project_path / "Library" / "PackageCache"
    if not package_cache.is_dir():
        return False

    matches = sorted(
        package_cache.glob(
            "com.svermeulen.extenject*/OptionalExtras/ReflectionBaking/Unity/UnityAssemblyResolver.cs"
        )
    )
    if not matches:
        return False

    target = matches[0]
    lines = target.read_text(encoding="utf-8").splitlines()
    fix_marker = "                // @pere.viader fix"
    if any(
        fix_marker in line or "string.IsNullOrEmpty(assemblies[i].Location)" in line
        for line in lines
    ):
        return False

    anchor = "_appDomainAssemblyLocations[assemblies[i].FullName] = assemblies[i].Location;"
    anchor_index = next((i for i, line in enumerate(lines) if anchor in line), -1)
    if anchor_index < 0:
        raise RuntimeError(f"Could not find expected anchor line in '{target}'.")

    patch = [
        fix_marker,
        "                if (string.IsNullOrEmpty(assemblies[i].Location))",
        "                {",
        "                    continue;",
        "                }",
    ]
    lines[anchor_index:anchor_index] = patch
    target.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"Applied Extenject fix to '{target}'.", file=sys.stderr)
    return True


def run_dotnet_benchmark(artifacts_dir: Path, extra_args: list[str]) -> None:
    cmd = [
        "dotnet",
        "run",
        "-c",
        "Release",
        "--project",
        str(DEFAULT_DOTNET_PROJECT),
        "--",
        "--artifacts",
        str(artifacts_dir),
        *extra_args,
    ]
    print(f"Running .NET benchmark: {' '.join(cmd)}", file=sys.stderr)
    subprocess.run(cmd, cwd=str(REPO_ROOT), check=True)


def run_unity_tests(
    unity_exe: Path,
    project_path: Path,
    test_platform: str,
    test_filter: str,
    results_xml: Path,
    log_file: Path,
) -> None:
    apply_extenject_unity6_fix(project_path)
    # Note: Do NOT pass -quit alongside -runTests; Unity exits automatically when PlayMode tests finish.
    cmd = [
        str(unity_exe),
        "-batchmode",
        "-projectPath",
        str(project_path),
        "-runTests",
        "-testPlatform",
        test_platform,
        "-testFilter",
        test_filter,
        "-testResults",
        str(results_xml),
        "-logFile",
        str(log_file),
    ]
    print(f"Running Unity tests for {project_path.name}: {' '.join(cmd)}", file=sys.stderr)
    result = subprocess.run(cmd, cwd=str(REPO_ROOT))
    if (result.returncode != 0 and not results_xml.is_file()) or not results_xml.is_file():
        if log_file.is_file():
            tail = log_file.read_text(encoding="utf-8", errors="replace").splitlines()[-60:]
            print(f"--- Last {len(tail)} lines of {log_file} ---", file=sys.stderr)
            print("\n".join(tail), file=sys.stderr)
            print("--- End Unity log tail ---", file=sys.stderr)
        if result.returncode != 0 and not results_xml.is_file():
            raise RuntimeError(
                f"Unity test run failed for '{project_path.name}' (exit {result.returncode}). "
                f"See log at '{log_file}'."
            )
        raise FileNotFoundError(
            f"Unity test results XML was not created at '{results_xml}'. "
            f"See log at '{log_file}'."
        )


def parse_unity_xml(xml_path: Path, mapping: dict[str, str]) -> dict[str, tuple[int, int]]:
    """Parse Unity NUnit v3 XML test results into {container_name: (time_median, gc_median)}."""
    tree = ET.parse(xml_path)
    root = tree.getroot()
    results: dict[str, tuple[int, int]] = {}

    for test_case in root.iter("test-case"):
        full_name = test_case.attrib.get("fullname", "")
        for suffix, container_name in mapping.items():
            if full_name.endswith(suffix):
                output_el = test_case.find("output")
                output_text = output_el.text if output_el is not None and output_el.text else ""
                match = UNITY_PERF_REGEX.search(output_text)
                if not match:
                    raise ValueError(
                        f"Could not parse GC/Histogram medians from test '{full_name}' "
                        f"in '{xml_path}'."
                    )
                gc_median = int(match.group(1))
                runtime_median = int(match.group(2))
                results[container_name] = (runtime_median, gc_median)
                break

    missing = [name for name in mapping.values() if name not in results]
    if missing:
        raise ValueError(
            f"Missing expected Unity benchmark results in '{xml_path}': {', '.join(missing)}"
        )
    return results


def find_bash_executable() -> str:
    bash = shutil.which("bash")
    # Avoid WSL bash on Windows when Git Bash is installed
    if platform.system() == "Windows":
        git_bash = Path(r"C:\Program Files\Git\bin\bash.exe")
        if git_bash.is_file():
            return str(git_bash)
    if bash:
        return bash
    raise FileNotFoundError(
        "bash executable not found. Install Git Bash or pass --skip-setup after running setup.sh."
    )


def run_setup_sh() -> None:
    setup_script = REPO_ROOT / "setup.sh"
    if not setup_script.is_file():
        raise FileNotFoundError(f"setup.sh not found at '{setup_script}'.")
    bash_exe = find_bash_executable()
    cmd = [bash_exe, "setup.sh"]
    print(f"Syncing Unity packages via: {' '.join(cmd)}", file=sys.stderr)
    subprocess.run(cmd, cwd=str(REPO_ROOT), check=True)


def run_unity_benchmarks(
    unity_exe: Path,
    test_platform: str,
    unity_csv_path: Path,
    skip_setup: bool = False,
) -> None:
    if not skip_setup:
        run_setup_sh()

    with tempfile.TemporaryDirectory(prefix="manualdi-unity-bench-") as tmp_dir:
        tmp = Path(tmp_dir)
        sync_xml = tmp / "sync-results.xml"
        sync_log = tmp / "sync-unity.log"
        async_xml = tmp / "async-results.xml"
        async_log = tmp / "async-unity.log"

        run_unity_tests(
            unity_exe=unity_exe,
            project_path=SYNC_UNITY_PROJECT,
            test_platform=test_platform,
            test_filter="ManualDi.Sync.Unity3d.Tests.ContainerPerformanceTest",
            results_xml=sync_xml,
            log_file=sync_log,
        )
        run_unity_tests(
            unity_exe=unity_exe,
            project_path=ASYNC_UNITY_PROJECT,
            test_platform=test_platform,
            test_filter="ManualDi.Async.Unity3d.Tests.ContainerPerformanceTest.ManualDi",
            results_xml=async_xml,
            log_file=async_log,
        )

        sync_results = parse_unity_xml(
            sync_xml,
            {
                ".ContainerPerformanceTest.ManualDi": "ManualDi.Sync",
                ".ContainerPerformanceTest.Reflex": "Reflex",
                ".ContainerPerformanceTest.VContainer": "VContainer",
                ".ContainerPerformanceTest.Zenject": "Zenject",
            },
        )
        async_results = parse_unity_xml(
            async_xml,
            {
                ".ContainerPerformanceTest.ManualDi": "ManualDi.Async",
            },
        )

        merged = {**sync_results, **async_results}
        unity_csv_path.parent.mkdir(parents=True, exist_ok=True)
        with unity_csv_path.open("w", encoding="utf-8", newline="") as f:
            writer = csv.writer(f)
            writer.writerow(["Container", "Time", "GC"])
            for container in UNITY_COLUMN_ORDER:
                time_val, gc_val = merged[container]
                writer.writerow([container, time_val, gc_val])
        print(f"Updated Unity benchmark CSV: '{unity_csv_path}'", file=sys.stderr)


def load_dotnet_csv(csv_path: Path) -> list[dict[str, str]]:
    text = csv_path.read_text(encoding="utf-8-sig")
    lines = [line for line in text.splitlines() if line.strip()]
    if not lines:
        raise ValueError(f"BenchmarkDotNet CSV '{csv_path}' is empty.")

    delimiter = ";" if ";" in lines[0] else ","
    reader = csv.DictReader(lines, delimiter=delimiter)
    rows = []
    for row in reader:
        cleaned = {
            (k.strip() if k else ""): (v.strip().strip('"') if v else "")
            for k, v in row.items()
        }
        if cleaned.get("Method"):
            rows.append(cleaned)
    return rows


def format_dotnet_table(rows: list[dict[str, str]]) -> str:
    columns = [
        (header, right_align)
        for header, right_align in DOTNET_COLUMNS
        if any(header in row for row in rows)
    ]
    if not columns or not any(h == "Method" for h, _ in columns):
        raise ValueError("BenchmarkDotNet CSV is missing required 'Method' column.")

    widths: dict[str, int] = {}
    for header, right_align in columns:
        max_len = len(header)
        for row in rows:
            val = row.get(header, "")
            if len(val) > max_len:
                max_len = len(val)
        widths[header] = max_len

    def format_row(values: list[str]) -> str:
        cells = []
        for (header, right_align), val in zip(columns, values):
            w = widths[header]
            cells.append(f" {val:>{w}} " if right_align else f" {val:<{w}} ")
        return "|" + "|".join(cells) + "|"

    header_line = format_row([header for header, _ in columns])
    sep_cells = []
    for header, right_align in columns:
        w = widths[header]
        if right_align:
            sep_cells.append("-" * (w + 1) + ":")
        else:
            sep_cells.append("-" * (w + 2))
    sep_line = "|" + "|".join(sep_cells) + "|"
    data_lines = [
        format_row([row.get(header, "") for header, _ in columns]) for row in rows
    ]

    return "\n".join(["```", header_line, sep_line, *data_lines, "```"])


def load_unity_csv(csv_path: Path) -> list[tuple[str, float, float]]:
    with csv_path.open("r", encoding="utf-8-sig", newline="") as f:
        reader = csv.DictReader(f)
        if not reader.fieldnames or not {"Container", "Time", "GC"}.issubset(
            set(reader.fieldnames)
        ):
            raise ValueError(
                f"Unity CSV '{csv_path}' must contain 'Container', 'Time', and 'GC' columns."
            )
        rows = []
        for row in reader:
            rows.append((row["Container"].strip(), float(row["Time"]), float(row["GC"])))
    if not rows:
        raise ValueError(f"Unity CSV '{csv_path}' has no data rows.")
    return rows


def normalize_ratio(value: float, max_value: float) -> str:
    if max_value == 0:
        return "0"
    if value == max_value:
        return "1"
    return f"{value / max_value:.2f}"


def format_unity_rows(rows: list[tuple[str, float, float]]) -> tuple[str, str, str]:
    max_time = max(r[1] for r in rows)
    max_gc = max(r[2] for r in rows)
    containers = [r[0] for r in rows]
    runtime_vals = [normalize_ratio(r[1], max_time) for r in rows]
    memory_vals = [normalize_ratio(r[2], max_gc) for r in rows]

    header_preview = "|                                 |" + "|".join(containers) + "|"
    runtime_row = "| Runtime (lower is better)       |" + "|".join(runtime_vals) + "|"
    memory_row = "| Memory (lower is better)        |" + "|".join(memory_vals) + "|"
    return header_preview, runtime_row, memory_row


def generate_chart(unity_csv_path: Path, chart_path: Path) -> None:
    graph_script = SCRIPT_DIR / "generate-graph.py"
    spec = importlib.util.spec_from_file_location("generate_graph_module", graph_script)
    if spec is None or spec.loader is None:
        raise ImportError(f"Could not load graph script at '{graph_script}'.")
    module = importlib.util.module_from_spec(spec)
    try:
        spec.loader.exec_module(module)
    except ModuleNotFoundError as exc:
        raise RuntimeError(
            f"Missing Python dependency '{exc.name}' required for chart generation. "
            "Install with: pip install pandas matplotlib numpy (or re-run with --no-chart)."
        ) from exc

    chart_path.parent.mkdir(parents=True, exist_ok=True)
    with contextlib.redirect_stdout(sys.stderr):
        ok = module.generate_graph(str(unity_csv_path), str(chart_path))
    if not ok:
        raise RuntimeError(f"Failed to generate chart at '{chart_path}'.")


def update_readme(
    readme_path: Path,
    dotnet_table: str | None,
    runtime_row: str,
    memory_row: str,
) -> None:
    content = readme_path.read_text(encoding="utf-8")
    updated = content

    if dotnet_table is not None:
        pattern = re.compile(
            r"(BenchmarkDotNet[^\n]*\r?\n\r?\n)```[\s\S]*?```",
            re.MULTILINE,
        )
        updated, count = pattern.subn(
            lambda m: m.group(1) + dotnet_table,
            updated,
            count=1,
        )
        if count != 1:
            raise ValueError(
                f"Could not locate BenchmarkDotNet table block in '{readme_path}'."
            )

    runtime_pattern = re.compile(r"^\| *Runtime \(lower is better\) *\|.*$", re.MULTILINE)
    updated, rt_count = runtime_pattern.subn(runtime_row, updated, count=1)
    if rt_count != 1:
        raise ValueError(
            f"Could not locate 'Runtime (lower is better)' row in '{readme_path}'."
        )

    memory_pattern = re.compile(r"^\| *Memory \(lower is better\) *\|.*$", re.MULTILINE)
    updated, mem_count = memory_pattern.subn(memory_row, updated, count=1)
    if mem_count != 1:
        raise ValueError(
            f"Could not locate 'Memory (lower is better)' row in '{readme_path}'."
        )

    readme_path.write_text(updated, encoding="utf-8")
    print(f"Updated '{readme_path}'.", file=sys.stderr)


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description=(
            "Run ManualDi runtime benchmarks (optional), generate the Unity3D chart, "
            "and emit ready-to-paste README markdown."
        )
    )
    parser.add_argument(
        "--run-dotnet",
        action="store_true",
        help="Run the merged pure .NET BenchmarkDotNet project.",
    )
    parser.add_argument(
        "--run-unity",
        action="store_true",
        help="Run Unity standalone benchmarks (Sync + Async) and update data.csv.",
    )
    parser.add_argument(
        "--skip-setup",
        action="store_true",
        help="Skip running setup.sh before Unity benchmarks.",
    )
    parser.add_argument(
        "--all",
        action="store_true",
        help="Run both .NET and Unity benchmarks before generating outputs.",
    )
    parser.add_argument(
        "--no-chart",
        action="store_true",
        help="Skip generating Benchmark/Runtime/chart.svg.",
    )
    parser.add_argument(
        "--update-readme",
        action="store_true",
        help="Update BenchmarkDotNet table and Unity3D Runtime/Memory rows in README.md in-place.",
    )
    parser.add_argument(
        "--output-md",
        type=Path,
        default=None,
        help="Write generated markdown to this file in addition to stdout.",
    )
    parser.add_argument(
        "--unity-path",
        type=str,
        default=None,
        help="Path to the Unity editor executable (auto-detected if omitted).",
    )
    parser.add_argument(
        "--unity-platform",
        type=str,
        default=default_unity_platform(),
        help="Unity -testPlatform value (default: OS standalone platform).",
    )
    parser.add_argument(
        "--dotnet-csv",
        type=Path,
        default=DEFAULT_DOTNET_CSV,
        help=f"Path to BenchmarkDotNet CSV report (default: {DEFAULT_DOTNET_CSV}).",
    )
    parser.add_argument(
        "--unity-csv",
        type=Path,
        default=DEFAULT_UNITY_CSV,
        help=f"Path to Unity CSV data file (default: {DEFAULT_UNITY_CSV}).",
    )
    parser.add_argument(
        "--chart",
        type=Path,
        default=DEFAULT_CHART_PATH,
        help=f"Path to output chart image (default: {DEFAULT_CHART_PATH}).",
    )
    parser.add_argument(
        "--readme",
        type=Path,
        default=DEFAULT_README_PATH,
        help=f"Path to README.md (default: {DEFAULT_README_PATH}).",
    )
    parser.add_argument(
        "--dotnet-args",
        nargs=argparse.REMAINDER,
        default=[],
        help="Extra arguments forwarded to BenchmarkDotNet (must be last).",
    )
    return parser


def main(argv: list[str] | None = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)

    run_dotnet = args.run_dotnet or args.all
    run_unity = args.run_unity or args.all

    if run_dotnet:
        run_dotnet_benchmark(DEFAULT_DOTNET_ARTIFACTS, args.dotnet_args)

    if run_unity:
        unity_exe = find_unity_executable(args.unity_path)
        run_unity_benchmarks(
            unity_exe=unity_exe,
            test_platform=args.unity_platform,
            unity_csv_path=args.unity_csv,
            skip_setup=args.skip_setup,
        )

    dotnet_table: str | None = None
    if args.dotnet_csv.is_file():
        dotnet_rows = load_dotnet_csv(args.dotnet_csv)
        dotnet_table = format_dotnet_table(dotnet_rows)
    elif run_dotnet:
        raise FileNotFoundError(
            f"Expected BenchmarkDotNet CSV report not found at '{args.dotnet_csv}'."
        )
    else:
        print(
            f"Warning: BenchmarkDotNet CSV not found at '{args.dotnet_csv}'. "
            "Skipping .NET table (pass --run-dotnet to generate it).",
            file=sys.stderr,
        )

    unity_rows = load_unity_csv(args.unity_csv)
    unity_header, runtime_row, memory_row = format_unity_rows(unity_rows)

    if not args.no_chart:
        generate_chart(args.unity_csv, args.chart)

    sections: list[str] = []
    if dotnet_table is not None:
        sections.append("## BenchmarkDotNet (.NET)\n\n" + dotnet_table)
    sections.append(
        "## Unity3D (normalized, lower is better)\n\n"
        + "\n".join([unity_header, runtime_row, memory_row])
    )
    markdown_output = "\n\n".join(sections) + "\n"

    print(markdown_output, end="")
    if args.output_md is not None:
        args.output_md.parent.mkdir(parents=True, exist_ok=True)
        args.output_md.write_text(markdown_output, encoding="utf-8")

    if args.update_readme:
        update_readme(args.readme, dotnet_table, runtime_row, memory_row)

    return 0


if __name__ == "__main__":
    sys.exit(main())
