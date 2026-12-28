$ErrorActionPreference = 'Stop'
$to = Join-Path $env:LOCALAPPDATA 'Programs\Islet'
$exe = Join-Path $to 'Islet.exe'
$old = Get-Process Islet -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }
if ($old) { $old | Stop-Process; $old | Wait-Process -Timeout 5 }
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'Islet' -ErrorAction SilentlyContinue
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'Islet.lnk'
if (Test-Path $link) { Remove-Item $link }
if (Test-Path $exe) { Remove-Item $to -Recurse -Force }
"Islet is removed. Settings stay in $env:APPDATA\Islet"
