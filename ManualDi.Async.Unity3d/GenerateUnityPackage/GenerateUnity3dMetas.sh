#!/bin/bash
set -euo pipefail

# Generate a deterministic lowercase 32-hex-char GUID from the asset path
generate_guid() {
    local path="$1"
    if command -v sha256sum >/dev/null 2>&1; then
        printf '%s' "$path" | sha256sum | cut -c1-32 | tr '[:upper:]' '[:lower:]'
    elif command -v shasum >/dev/null 2>&1; then
        printf '%s' "$path" | shasum -a 256 | cut -c1-32 | tr '[:upper:]' '[:lower:]'
    elif command -v openssl >/dev/null 2>&1; then
        printf '%s' "$path" | openssl dgst -sha256 | awk '{print $NF}' | cut -c1-32 | tr '[:upper:]' '[:lower:]'
    else
        echo "Error: no SHA-256 tool (sha256sum, shasum, or openssl) found" >&2
        return 1
    fi
}

# Function to generate a .meta file for .cs files
generate_cs_meta() {
    local path="$1"
    local guid
    guid=$(generate_guid "$path")
    cat <<EOF >"$path.meta"
fileFormatVersion: 2
guid: $guid
MonoImporter:
  externalObjects: {}
  serializedVersion: 2
  defaultReferences: []
  executionOrder: 0
  icon: {instanceID: 0}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
EOF
}

# Function to generate a .meta file for other files (non-.cs)
generate_text_meta() {
    local path="$1"
    local guid
    guid=$(generate_guid "$path")
    cat <<EOF >"$path.meta"
fileFormatVersion: 2
guid: $guid
TextScriptImporter:
  externalObjects: {}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
EOF
}

# Function to generate a .meta file for folders
generate_folder_meta() {
    local path="$1"
    local guid
    guid=$(generate_guid "$path")
    cat <<EOF >"$path.meta"
fileFormatVersion: 2
guid: $guid
folderAsset: yes
DefaultImporter:
  externalObjects: {}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
EOF
}

# Traverse the directory structure and generate .meta files
traverse_and_generate() {
    local dir="$1"
    for item in "$dir"/*; do
        [ -e "$item" ] || continue
        # Skip if the item is a .meta file
        case "$item" in
            *.meta) continue ;;
        esac

        # Check for directories and skip those ending with ~
        if [ -d "$item" ]; then
            case "$item" in
                *~) continue ;;
            esac
            if [ ! -f "$item.meta" ]; then
                echo "Generating .meta for directory: $item"
                generate_folder_meta "$item"
            fi
            traverse_and_generate "$item"  # Recursive call for subdirectories
            continue
        fi

        # Check if a .meta file already exists, skip if it does
        if [ -f "$item.meta" ]; then
            continue
        fi

        # Generate .meta for .cs files
        case "$item" in
            *.cs)
                echo "Generating .meta for script: $item"
                generate_cs_meta "$item"
                continue
                ;;
        esac

        # Generate .meta for non-.cs files
        echo "Generating .meta for other file: $item"
        generate_text_meta "$item"  
    done
}

echo "Start generating metas"
traverse_and_generate "ManualDi.Async.Unity3d.Package"
echo "Meta files generation complete."
