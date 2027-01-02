$ErrorActionPreference = "Stop"

# Locate a suitable Python executable (prefer 3.12 via py launcher, fall back to py -3 or python)
function Find-Python {
    if (Get-Command py -ErrorAction SilentlyContinue) {
        & py -3.12 -c "import sys" 2>$null
        if ($LASTEXITCODE -eq 0) { return @("py", "-3.12") }
        & py -3 -c "import sys" 2>$null
        if ($LASTEXITCODE -eq 0) { return @("py", "-3") }
    }
    if (Get-Command python -ErrorAction SilentlyContinue) {
        return @("python")
    }
    throw "Python 3.11+ not found. Install Python and ensure it is on PATH or registered with the py launcher."
}

$pyCmd = Find-Python
Set-Location "$PSScriptRoot/../desktop"
if (-not (Test-Path ".venv/Scripts/python.exe")) {
    if ($pyCmd.Length -gt 1) {
        & $pyCmd[0] $pyCmd[1] -m venv .venv
    } else {
        & $pyCmd[0] -m venv .venv
    }
    if ($LASTEXITCODE) { throw "Python environment failed" }
}
$python = ".venv/Scripts/python.exe"
& $python -m pip install -r requirements.txt
if ($LASTEXITCODE) { throw "Dependency installation failed" }
& $python -m unittest
if ($LASTEXITCODE) { throw "Report tests failed" }
& $python -m PyInstaller --noconfirm --onefile --name pulse-report --collect-all tzdata --collect-all keyring --add-data "../shared/assets;." pulse.py
if ($LASTEXITCODE) { throw "Helper build failed" }

Set-Location $PSScriptRoot
dotnet test Pulse.Tests/Pulse.Tests.csproj -c Release
if ($LASTEXITCODE) { throw "C# core tests failed" }
dotnet publish Pulse.csproj -c Release -r win-x64 --self-contained true -o build/publish
if ($LASTEXITCODE) { throw "WinUI build failed" }
Compress-Archive -Path build/publish/* -DestinationPath build/Pulse-Windows.zip -Force
