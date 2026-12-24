param([switch]$ReuseEngine)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$revision = 'bd6344feb268264ce9bf8090512e958d4580bb93'
if (!$ReuseEngine) {
    $src = "obj/gol-search-$revision"
    if (!(Test-Path "$src/.git")) {
        git clone https://github.com/JDK8u341/gol-search.git $src
        if ($LASTEXITCODE) { throw 'Clone failed' }
    }
    git -C $src checkout --detach $revision
    if ($LASTEXITCODE) { throw 'Checkout failed' }
    $linkConfig = (Join-Path $PSScriptRoot 'windows-clang.cmake').Replace('\', '/')
    & "$src/scripts/build.ps1" -ExtraCmakeArgs @(
        '-DGOLX_ENABLE_CUDA=ON',
        "-DCMAKE_PROJECT_gol_search_INCLUDE=`"$linkConfig`""
    )
    Copy-Item "$src/build_win/golx.exe" .
    Copy-Item "$src/LICENSE" golx-LICENSE.txt
}
if (!(Test-Path golx.exe)) { throw 'Missing golx.exe' }
$previous = $env:GOL_DESKTOP_PROGRESS
try {
    $env:GOL_DESKTOP_PROGRESS = '1'
    $probe = & ./golx.exe rule-info --rule B3/S23 2>&1
    if ($LASTEXITCODE -or !($probe -match '^@golx rule 3 ') -or !($probe -match '^@lut [01]{512}$')) {
        throw 'Rebuild golx with official progress support.'
    }
} finally {
    $env:GOL_DESKTOP_PROGRESS = $previous
}
if (!(& ./golx.exe gun --help | Select-String -SimpleMatch '--backend')) { throw 'Missing gun backend support' }
$out = 'bin/v0.5.1'
dotnet publish GolDesktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $out
if ($LASTEXITCODE) { throw 'Publish failed' }
Copy-Item LICENSE $out/LICENSE
Compress-Archive -Path $out/LICENSE,$out/GolDesktop.exe,$out/golx.exe,$out/example.json,$out/golx-LICENSE.txt,$out/glider.rle,$out/gosper.rle,$out/gun-core.rle,$out/block.rle -DestinationPath bin/GolDesktop-win-x64.zip -Force
