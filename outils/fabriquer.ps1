# fabriquer.ps1 — fabrique le paquet toolbox.mdlc sous Windows (ailleurs :
# outils/fabriquer.sh). Un .mdlc est un zip : module.json à sa racine et,
# sous bin/, les DEUX bibliothèques du module (Toolbox.Marabook.dll,
# Toolbox.Core.dll). Avalonia, SkiaSharp et Marabook viennent de l'application.
#
#   powershell -ExecutionPolicy Bypass -File outils\fabriquer.ps1 [-Out <dossier>]
#
# Le module se compile CONTRE Marabook.dll : MARABOOK_DLL, ou le dépôt voisin
# ..\marabook bâti en Release (dotnet build dotnet\Marabook.App -c Release).
param([string]$Out = "")
$ErrorActionPreference = 'Stop'
$racine = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
if ($Out -eq "") { $Out = Join-Path $racine 'sortie' }
New-Item -ItemType Directory -Force -Path $Out | Out-Null

$version = ([IO.File]::ReadAllText((Join-Path $racine 'VERSION'))).Trim()
$manifeste = Join-Path $racine 'module.json'
$json = Get-Content -Raw -Encoding UTF8 $manifeste | ConvertFrom-Json
# La version du manifeste suit VERSION.
if ($json.version -ne $version) { throw "module.json ne porte pas la version $version (VERSION) : corrigez l'un ou l'autre." }

& dotnet build (Join-Path $racine 'src\Toolbox.Marabook\Toolbox.Marabook.csproj') -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "La compilation du module a échoué." }
$bin = Join-Path $racine 'src\Toolbox.Marabook\bin\Release\net8.0'
$dlls = @('Toolbox.Marabook.dll', 'Toolbox.Core.dll')
foreach ($dll in $dlls) { if (-not (Test-Path (Join-Path $bin $dll))) { throw "$dll introuvable dans $bin" } }

$mdlc = Join-Path $Out 'toolbox.mdlc'
if (Test-Path $mdlc) { Remove-Item $mdlc -Force }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::Open($mdlc, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    $null = [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $manifeste, 'module.json')
    foreach ($dll in $dlls) { $null = [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $bin $dll), "bin/$dll") }
}
finally { $zip.Dispose() }
Write-Host "$mdlc ($version)"
