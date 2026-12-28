$ErrorActionPreference = 'Stop'
$from = Join-Path $PSScriptRoot 'app'
$to = Join-Path $env:LOCALAPPDATA 'Programs\Islet'
$exe = Join-Path $to 'Islet.exe'
if (-not (Test-Path (Join-Path $from 'Islet.exe'))) { throw "Build is missing: $from" }
if ((Test-Path $to) -and -not (Test-Path (Join-Path $to 'uninstall.ps1'))) { throw "Another folder is already here: $to" }
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'Islet.lnk'
$shell = New-Object -ComObject WScript.Shell
if ((Test-Path $link) -and $shell.CreateShortcut($link).TargetPath -ne $exe) { throw "Another Islet shortcut is already here: $link" }
$old = Get-Process Islet -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }
if ($old) {
    Start-Process (Join-Path $from 'Islet.exe') '--quit' -Wait
    $old | Wait-Process -Timeout 4 -ErrorAction SilentlyContinue
    $old | Where-Object { -not $_.HasExited } | ForEach-Object { "It didn't quit by itself: process $($_.Id)"; $_ | Stop-Process; $_ | Wait-Process -Timeout 5 }
}
New-Item -ItemType Directory -Force $to | Out-Null
for ($i = 1; ; $i++) {
    try { Copy-Item (Join-Path $from '*') $to -Recurse -Force; break }
    catch [System.IO.IOException] { if ($i -ge 20) { throw }; Start-Sleep -Milliseconds 250 }
}
Copy-Item (Join-Path $PSScriptRoot 'uninstall.ps1') $to -Force
$s = $shell.CreateShortcut($link)
$s.TargetPath = $exe; $s.WorkingDirectory = $to; $s.Description = 'Islet'; $s.Save()
"Installed: $exe"
"Shortcut:  $link"
Start-Process explorer.exe "`"$link`""
for ($i = 0; $i -lt 40; $i++) {
    Start-Sleep -Milliseconds 250
    $new = Get-Process Islet -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }
    if ($new) { "Running:   process $($new.Id)"; break }
}
if (-not $new) { throw "Islet is installed but didn't start: $exe" }
