<#
.SYNOPSIS
    Builds the AWSAthena External Library and produces AWSAthena.zip
    ready for upload to the OutSystems Developer Cloud (ODC) Portal.

.DESCRIPTION
    1. Restores NuGet packages.
    2. Publishes the AWSAthena project targeting net10.0 in Release mode.
    3. Removes development-only artefacts (.xml, .pdb) from staging.
    4. Copies resources\icon.png into staging.
    5. Packages the staging output into AWSAthena.zip.

    ODC requires net10.0. .NET 8 is deprecated on the ODC platform (OS-ELG-50024).

.PARAMETER SolutionRoot
    Root directory of the AWSAthena solution.
    Defaults to C:\Componente\AWSAthena.

.EXAMPLE
    .\build-and-package.ps1
    .\build-and-package.ps1 -SolutionRoot "C:\Componente\AWSAthena"
#>

[CmdletBinding()]
param(
    [string]$SolutionRoot = "C:\Componente\AWSAthena"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$projectFile = Join-Path $SolutionRoot "src\AWSAthena.csproj"
$publishDir  = Join-Path $SolutionRoot "publish"
$outputZip   = Join-Path $SolutionRoot "AWSAthena.zip"
$iconFile    = Join-Path $SolutionRoot "resources\icon.png"

Write-Host "=== AWSAthena Build and Package (net10.0) ===" -ForegroundColor Cyan
Write-Host "Solution root : $SolutionRoot"
Write-Host "Target TFM    : net10.0"
Write-Host "Output zip    : $outputZip"
Write-Host ""

if (Test-Path $publishDir) {
    Write-Host "Cleaning previous publish directory..." -ForegroundColor Yellow
    Remove-Item -Recurse -Force $publishDir
}
if (Test-Path $outputZip) {
    Write-Host "Removing previous $outputZip..." -ForegroundColor Yellow
    Remove-Item -Force $outputZip
}

Write-Host "Restoring NuGet packages..." -ForegroundColor Cyan
dotnet restore $projectFile
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

Write-Host "Publishing AWSAthena (Release, net10.0)..." -ForegroundColor Cyan
dotnet publish $projectFile `
    --configuration Release `
    --framework net10.0 `
    --output $publishDir `
    --no-restore
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

Write-Host "Removing development-only files (.xml, .pdb)..." -ForegroundColor Cyan
Get-ChildItem $publishDir -Include "*.xml","*.pdb" -Recurse | ForEach-Object {
    Write-Host "  Removing: $($_.Name)"
    Remove-Item -Force $_.FullName
}

if (Test-Path $iconFile) {
    Write-Host "Copying icon.png into publish directory..." -ForegroundColor Cyan
    Copy-Item -Force $iconFile $publishDir
} else {
    Write-Warning "resources\icon.png not found - skipping."
}

Write-Host ""
Write-Host "Staging folder contents:" -ForegroundColor Cyan
Get-ChildItem $publishDir | Select-Object Name, @{N="Size KB";E={[math]::Round($_.Length/1024,1)}} | Format-Table -AutoSize

Write-Host "Creating $outputZip..." -ForegroundColor Cyan
Compress-Archive -Path "$publishDir\*" -DestinationPath $outputZip -Force

$zipBytes = (Get-Item $outputZip).Length
$zipMB = [math]::Round($zipBytes / 1048576, 2)
Write-Host ""
Write-Host "=== SUCCESS ===" -ForegroundColor Green
Write-Host "Package ready: $outputZip"
Write-Host "ZIP size     : $zipMB MB"
Write-Host ""
Write-Host "Upload AWSAthena.zip via ODC Portal - External Libraries - Upload."
Write-Host "Set icon via library detail page - Change Icon - resources\icon.png"
