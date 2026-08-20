# Publishes a self-contained Windows x64 folder and zips it for distribution.
# Recipients unzip and run ROMerator.exe — no .NET install required.
# Usage: .\scripts\publish-portable.ps1

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot "src\ROMerator.Desktop\ROMerator.Desktop.csproj"
$publishDir = Join-Path $repoRoot "artifacts\portable\ROMerator"
$zipPath = Join-Path $repoRoot "artifacts\ROMerator-win-x64.zip"

if (Test-Path $publishDir) {
    Remove-Item $publishDir -Recurse -Force
}
if (Test-Path $zipPath) {
    Remove-Item $zipPath -Force
}

New-Item -ItemType Directory -Path $publishDir -Force | Out-Null

Write-Host "Publishing self-contained win-x64 build..."
dotnet publish $project `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    -p:PublishProfile=Portable `
    -p:PublishDir=$publishDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

Get-ChildItem $publishDir -Filter *.pdb -ErrorAction SilentlyContinue | Remove-Item -Force

$exePath = Join-Path $publishDir "ROMerator.exe"
if (-not (Test-Path $exePath)) {
    throw "Publish succeeded but ROMerator.exe was not found at $exePath."
}

Write-Host "Creating zip..."
Add-Type -AssemblyName System.IO.Compression.FileSystem
$attempts = 0
while ($true) {
    $attempts++
    try {
        [System.IO.Compression.ZipFile]::CreateFromDirectory(
            $publishDir,
            $zipPath,
            [System.IO.Compression.CompressionLevel]::Optimal,
            $true)
        break
    }
    catch [System.IO.IOException] {
        if ($attempts -ge 5) { throw }
        Start-Sleep -Seconds 2
    }
}

$folderSize = (Get-ChildItem $publishDir -Recurse -File | Measure-Object -Property Length -Sum).Sum
$zipSize = (Get-Item $zipPath).Length

Write-Host ""
Write-Host "Portable folder: $publishDir"
Write-Host "Zip:            $zipPath"
Write-Host ("Folder size:    {0:N1} MB" -f ($folderSize / 1MB))
Write-Host ("Zip size:       {0:N1} MB" -f ($zipSize / 1MB))
Write-Host "Run:            $exePath"
