# Compila el proyecto y corre los tests. Cerrar antes el editor si tiene este proyecto abierto.
# Uso: powershell -ExecutionPolicy Bypass -File Tools/check.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$version = ((Get-Content "$root\ProjectSettings\ProjectVersion.txt")[0] -split ': ')[1]
$unity = if ($env:UNITY_EDITOR) { $env:UNITY_EDITOR } else { "$env:ProgramFiles\Unity\Hub\Editor\$version\Editor\Unity.exe" }
if (-not (Test-Path $unity)) { throw "No encuentro Unity $version. Si esta en otra carpeta, poner la ruta de Unity.exe en UNITY_EDITOR." }
$out = "$root\TestResults"
New-Item -ItemType Directory -Force $out | Out-Null
$failed = $false
foreach ($mode in 'EditMode', 'PlayMode') {
    $xml = "$out\$mode.xml"
    if (Test-Path $xml) { Remove-Item $xml }
    $p = Start-Process $unity -PassThru -Wait -ArgumentList "-batchmode -projectPath `"$root`" -runTests -testPlatform $mode -testResults `"$xml`" -logFile `"$out\$mode.log`""
    if (Test-Path $xml) {
        $run = ([xml](Get-Content $xml)).'test-run'
        "${mode}: $($run.passed) pasan, $($run.failed) fallan"
    } else { "${mode}: no corrio. Ver TestResults\$mode.log" }
    if ($p.ExitCode -ne 0) { $failed = $true }
}
if ($failed) { exit 1 }
