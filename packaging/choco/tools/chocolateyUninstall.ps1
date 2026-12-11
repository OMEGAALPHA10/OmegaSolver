$ErrorActionPreference = 'SilentlyContinue'
Get-Process -Name 'OmegaSolver' | Stop-Process -Force
$uninstaller = Get-ChildItem "$env:ProgramFiles","${env:ProgramFiles(x86)}","$env:LOCALAPPDATA\Programs" -Recurse -Filter 'unins*.exe' -ErrorAction SilentlyContinue |
  Where-Object { $_.FullName -match 'OmegaSolver' } | Select-Object -First 1
if ($uninstaller) { & $uninstaller.FullName /VERYSILENT /NORESTART | Out-Null }
