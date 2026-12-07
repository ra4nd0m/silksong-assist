# Builds dist/MapIconExtractor.exe from tools/extract_map_icons.py.
# Requires Python 3.10+ with: pip install unitypy pillow pyinstaller

$ErrorActionPreference = "Stop"
Set-Location (Split-Path $PSScriptRoot -Parent)

python -m PyInstaller `
    --onefile `
    --name MapIconExtractor `
    --collect-all UnityPy `
    --collect-all PIL `
    --collect-all texture2ddecoder `
    --collect-all etcpak `
    --collect-all astc_encoder_py `
    --collect-all lz4 `
    --collect-all brotli `
    --collect-all archspec `
    --distpath dist `
    --workpath build/extractor `
    --specpath build/extractor `
    --noconfirm `
    tools/extract_map_icons.py

Write-Host "built: dist/MapIconExtractor.exe"
