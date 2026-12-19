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
    & "$src/scripts/build.ps1"
    Copy-Item "$src/build_win/golx.exe" .
    Copy-Item "$src/LICENSE" golx-LICENSE.txt
}
if (!(Test-Path golx.exe)) { throw 'Missing golx.exe' }
dotnet publish GolDesktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o bin/app
if ($LASTEXITCODE) { throw 'Publish failed' }
Copy-Item glider.rle bin/app/
Compress-Archive -Path bin/app/GolDesktop.exe,bin/app/golx.exe,bin/app/example.json,bin/app/golx-LICENSE.txt,bin/app/glider.rle -DestinationPath bin/GolDesktop-win-x64.zip -Force
