$ErrorActionPreference = "Stop"

$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectPath = Join-Path $scriptRoot "src\PitchDrop.Desktop\PitchDrop.Desktop.csproj"
$outputDir = Join-Path $scriptRoot "publish\win-x64"

Write-Host "Publicando PitchDrop (win-x64 self-contained) en '$outputDir'..."
dotnet publish $projectPath `
    -c Release `
    -r win-x64 `
    --self-contained `
    -p:PublishReadyToRun=true `
    -o $outputDir

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Publicación completada correctamente en: $outputDir"
