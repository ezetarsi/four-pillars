# Compila la version de Windows en Builds/Windows. Cerrar antes el editor si tiene este proyecto abierto.
# Uso: powershell -ExecutionPolicy Bypass -File Tools/build.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$version = ((Get-Content "$root\ProjectSettings\ProjectVersion.txt")[0] -split ': ')[1]
$unity = if ($env:UNITY_EDITOR) { $env:UNITY_EDITOR } else { "$env:ProgramFiles\Unity\Hub\Editor\$version\Editor\Unity.exe" }
if (-not (Test-Path $unity)) { throw "No encuentro Unity $version. Si esta en otra carpeta, poner la ruta de Unity.exe en UNITY_EDITOR." }
$log = "$root\TestResults\build.log"
New-Item -ItemType Directory -Force "$root\TestResults" | Out-Null
$p = Start-Process $unity -PassThru -Wait -ArgumentList "-batchmode -quit -projectPath `"$root`" -buildTarget Win64 -executeMethod FourPillars.EditorTools.WindowsBuild.Build -logFile `"$log`""
if ($p.ExitCode -ne 0) { "No se pudo compilar. Ver $log"; exit 1 }
"Listo: $root\Builds\Windows\Four Pillars.exe"
