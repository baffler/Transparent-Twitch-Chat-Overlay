# Builds NativeChat and the app, then packages them into the Releases folder.
# Usage: .\publish.ps1 -Version 1.2.0
param(
    [Parameter(Mandatory=$true)]
    [string]$Version
)

$project = Join-Path $PSScriptRoot "TransparentTwitchChatWPF\TransparentTwitchChatWPF.csproj"
$publishDir = Join-Path $PSScriptRoot "publish"
$releasesDir = Join-Path $PSScriptRoot "Releases"

# vpk refuses to pack a version that's already there. Checked first, so the build isn't for nothing.
$package = Join-Path $releasesDir "TransparentTwitchChat-$Version-full.nupkg"
if (Test-Path -LiteralPath $package) {
    Write-Host "Releases already has a $Version package. Delete it or move it to another folder, along with the files built with it (RELEASES, *.json, Setup.exe and Portable.zip), then try again." -ForegroundColor Red
    exit 1
}

Write-Host "Building NativeChat..." -ForegroundColor Cyan
Push-Location (Join-Path $PSScriptRoot "NativeChatClient")
npm.cmd run build
$npmExitCode = $LASTEXITCODE
Pop-Location
if ($npmExitCode -ne 0) { Write-Host "npm build failed." -ForegroundColor Red; exit 1 }

# Everything in this folder gets packaged, so files from an older build can't stay in it.
if (Test-Path -LiteralPath $publishDir) {
    try { Remove-Item -LiteralPath $publishDir -Recurse -Force -ErrorAction Stop }
    catch { Write-Host "Couldn't empty the publish folder: $_" -ForegroundColor Red; exit 1 }
}

Write-Host "Publishing .NET app..." -ForegroundColor Cyan
dotnet publish $project -c Release -r win-x64 --self-contained true -o $publishDir
if ($LASTEXITCODE -ne 0) { Write-Host "dotnet publish failed." -ForegroundColor Red; exit 1 }

Write-Host "Packaging with vpk..." -ForegroundColor Cyan
vpk pack --packId TransparentTwitchChat --packVersion $Version --packDir $publishDir --mainExe TransparentTwitchChatWPF.exe --outputDir $releasesDir
if ($LASTEXITCODE -ne 0) { Write-Host "vpk packaging failed." -ForegroundColor Red; exit 1 }

Write-Host "Done! Packaged version $Version in $releasesDir" -ForegroundColor Green
