$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$root = Join-Path $env:LOCALAPPDATA 'YMH219\SesAtlas'
New-Item -ItemType Directory -Force -Path $root | Out-Null
$stage = Join-Path ([IO.Path]::GetTempPath()) ('sesatlas-' + [guid]::NewGuid())
New-Item -ItemType Directory -Path $stage | Out-Null

function Download($url, $file) {
    Write-Host "Indiriliyor: $([IO.Path]::GetFileName($file))"
    & curl.exe --fail --location --retry 3 --silent --show-error --output $file $url
    if ($LASTEXITCODE -ne 0) { throw "Indirme basarisiz: $url" }
}

function Install-Archive($url, $folder, $check) {
    if (Test-Path (Join-Path $root "$folder\$check")) { return }
    $zip = Join-Path $stage "$folder.zip"
    Download $url $zip
    Expand-Archive -LiteralPath $zip -DestinationPath $stage
    if (!(Test-Path (Join-Path $stage "$folder\$check"))) { throw "Arsiv eksik: $folder" }
    Move-Item -LiteralPath (Join-Path $stage $folder) -Destination $root
}

try {
    Install-Archive 'https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip' 'piper' 'piper.exe'
    foreach ($model in 'vosk-model-small-tr-0.3','vosk-model-small-en-us-0.15') {
        Install-Archive "https://alphacephei.com/vosk/models/$model.zip" $model $(if ($model -like "*-tr-*") { "final.mdl" } else { "am\final.mdl" })
    }
    $source = 'https://huggingface.co/rhasspy/piper-voices/resolve/5ec43b186ef915a195d3ddbcfd9916e76c503c3f'
    foreach ($voice in 'tr/tr_TR/dfki/medium/tr_TR-dfki-medium','en/en_US/lessac/medium/en_US-lessac-medium','en/en_US/amy/medium/en_US-amy-medium') {
        foreach ($suffix in '.onnx','.onnx.json') {
            $name = (Split-Path $voice -Leaf) + $suffix
            $target = Join-Path $root $name
            if (!(Test-Path $target)) {
                $part = Join-Path $stage $name
                Download "$source/$voice$suffix" $part
                Move-Item -LiteralPath $part -Destination $target
            }
        }
    }
    Write-Host "Ses Atlas hazir: $root"
} finally {
    $absolute = [IO.Path]::GetFullPath($stage)
    if ((Split-Path $absolute -Parent) -eq [IO.Path]::GetTempPath().TrimEnd('\') -and (Split-Path $absolute -Leaf) -like 'sesatlas-*') {
        Remove-Item -LiteralPath $absolute -Recurse -Force
    }
}
