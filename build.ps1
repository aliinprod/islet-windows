# Tests the core, builds the app into .\app and checks that no test commands got in. Then run install.ps1.
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 1; $env:DOTNET_NOLOGO = 1
Push-Location $PSScriptRoot
try {
    dotnet run --project tests/Island.Tests | Select-Object -Last 5
    if ($LASTEXITCODE -ne 0) { throw 'Some tests failed.' }
    dotnet publish src/Island.App -c Release -o app -p:DebugType=none -v q
    if ($LASTEXITCODE -ne 0) { throw 'The app does not build.' }
    $text = [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes("$PSScriptRoot\app\Islet.dll"))
    if ($text.Contains(('--alone'.ToCharArray() -join "`0"))) { throw 'This is a test build. Remove -p:Probe=true.' }
    $v = (Get-Item app\Islet.exe).VersionInfo.FileVersion
    "Built:     app\Islet.exe $v, $([math]::Round((Get-ChildItem app -Recurse -File | Measure-Object Length -Sum).Sum / 1MB, 1)) MB"
}
finally { Pop-Location }
