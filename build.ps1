param([switch]$ReuseEngine)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$revision = '5a036dde3bb1bae8dd73f77b81a2aef115d157d4'
if (!$ReuseEngine) {
    $src = "obj/gol-search-$revision"
    if (!(Test-Path "$src/.git")) {
        git clone https://github.com/JDK8u341/gol-search.git $src
        if ($LASTEXITCODE) { throw 'Clone failed' }
    }
    git -C $src checkout --detach $revision
    if ($LASTEXITCODE) { throw 'Checkout failed' }
    $patch = Join-Path $PSScriptRoot 'progress.patch'
    git -C $src apply --reverse --check $patch 2>$null
    if ($LASTEXITCODE) {
        git -C $src apply $patch
        if ($LASTEXITCODE) { throw 'Cannot apply desktop progress patch' }
    }
    & "$src/scripts/build.ps1"
    Copy-Item "$src/build_win/golx.exe" .
    Copy-Item "$src/LICENSE" golx-LICENSE.txt
}
if (!(Test-Path golx.exe)) { throw 'Missing golx.exe' }
$previous = $env:GOL_DESKTOP_PROGRESS
try {
    $env:GOL_DESKTOP_PROGRESS = '1'
    $probe = & ./golx.exe rule-info --rule B3/S23 2>&1
    if ($LASTEXITCODE -or !($probe -match '^@golx rule 3 ') -or !($probe -match '^@lut [01]{512}$')) {
        throw 'Rebuild golx with the desktop progress patch.'
    }
} finally {
    $env:GOL_DESKTOP_PROGRESS = $previous
}
$out = 'bin/v0.2.0'
dotnet publish GolDesktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $out
if ($LASTEXITCODE) { throw 'Publish failed' }
Copy-Item glider.rle $out/
Compress-Archive -Path $out/GolDesktop.exe,$out/golx.exe,$out/example.json,$out/golx-LICENSE.txt,$out/glider.rle -DestinationPath bin/GolDesktop-win-x64.zip -Force
