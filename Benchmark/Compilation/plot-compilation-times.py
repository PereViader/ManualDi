import argparse
import os
import sys
import matplotlib.pyplot as plt
import pandas as pd


def generate_graph(csv_path, output_path):
    """
    Generates a line graph from compilation time data.

    Args:
        csv_path (str): The path to the input CSV file.
        output_path (str): The path to save the output PNG image.

    Returns:
        bool: True if the graph was generated successfully, False otherwise.
    """
    # --- 1. Data Loading and Validation ---
    if not os.path.exists(csv_path):
        print(f"Error: Input file not found at '{csv_path}'", file=sys.stderr)
        return False

    required_cols = ['Classes', 'Baseline', 'ManualDi.Sync', 'ManualDi.Async']
    try:
        df = pd.read_csv(csv_path)
        if not set(required_cols).issubset(df.columns):
            print(f"Error: CSV file must contain columns: {set(required_cols)}", file=sys.stderr)
            return False
        if df.empty:
            print("Error: CSV file contains no data rows.", file=sys.stderr)
            return False
        for col in required_cols:
            df[col] = pd.to_numeric(df[col], errors='raise')
        if df[required_cols].isna().any().any():
            print("Error: CSV file contains missing values.", file=sys.stderr)
            return False
    except Exception as e:
        print(f"Error reading or parsing the CSV file: {e}", file=sys.stderr)
        return False

    df = df.sort_values('Classes')

    # --- 2. Plotting Logic ---
    fig, ax = plt.subplots(figsize=(10, 6))

    # Define styles for the 3 lines
    lines = [
        {'col': 'ManualDi.Sync',  'label': 'Sync ManualDi',    'color': 'tab:blue',   'marker': 'o'},
        {'col': 'ManualDi.Async', 'label': 'Async ManualDi',   'color': 'tab:red',    'marker': '^'},
        {'col': 'Baseline',       'label': 'Baseline (No DI)', 'color': 'tab:gray',   'marker': 'x'}
    ]

    try:
        for line_cfg in lines:
            ax.plot(df['Classes'], df[line_cfg['col']],
                    marker=line_cfg['marker'],
                    linestyle='-',
                    color=line_cfg['color'],
                    linewidth=2,
                    markersize=8,
                    label=line_cfg['label'])

            # Add labels for each point
            for _, row in df.iterrows():
                ax.annotate(f"{int(round(row[line_cfg['col']]))}",
                            (row['Classes'], row[line_cfg['col']]),
                            fontsize=9, ha='left', va='bottom',
                            textcoords="offset points", xytext=(5, 5),
                            color=line_cfg['color'])

        # --- 3. Customization ---
        ax.set_title('Compilation Time vs Number of Classes', fontsize=16)
        ax.set_xlabel('Number of Generated Classes', fontsize=12)
        ax.set_ylabel('Compilation Time (ms)', fontsize=12)
        ax.grid(True, linestyle='--', alpha=0.7)
        ax.legend()

        fig.tight_layout()

        # --- 4. Save the Output ---
        fig.savefig(output_path, bbox_inches='tight')
        print(f"Graph successfully generated and saved to '{output_path}'")
        return True
    except Exception as e:
        print(f"Error saving the graph: {e}", file=sys.stderr)
        return False
    finally:
        plt.close(fig)


def main():
    parser = argparse.ArgumentParser(
        description="Generate a compilation time graph from a CSV file."
    )
    parser.add_argument(
        '-i', '--input',
        type=str,
        default='compilation-times.csv',
        help="Path to the input CSV file."
    )
    parser.add_argument(
        '-o', '--output',
        type=str,
        default='compilation-times.png',
        help="Path for the output PNG image."
    )

    args = parser.parse_args()
    if not generate_graph(args.input, args.output):
        sys.exit(1)


if __name__ == "__main__":
    main()
