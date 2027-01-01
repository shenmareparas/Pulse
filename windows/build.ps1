$ErrorActionPreference = "Stop"
Set-Location "$PSScriptRoot/../desktop"
py -3.12 -m venv .venv
if ($LASTEXITCODE) { throw "Python environment failed" }
$python = ".venv/Scripts/python.exe"
& $python -m pip install -r requirements.txt
if ($LASTEXITCODE) { throw "Dependency installation failed" }
& $python -m unittest
if ($LASTEXITCODE) { throw "Report tests failed" }
& $python -m PyInstaller --noconfirm --onefile --name pulse-report --collect-all tzdata --collect-all keyring --add-data "../shared/assets;." pulse.py
if ($LASTEXITCODE) { throw "Helper build failed" }
Set-Location $PSScriptRoot
dotnet publish Pulse.csproj -c Release -r win-x64 --self-contained true -o build/publish
if ($LASTEXITCODE) { throw "WinUI build failed" }
Compress-Archive -Path build/publish/* -DestinationPath build/Pulse-Windows.zip -Force
