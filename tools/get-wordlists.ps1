# TrackpadKeys: https://github.com/AlterJuice/TrackpadKeys
# Copyright (c) 2026 AlterJuice. Created 2026-12-11.
# SPDX-License-Identifier: MIT
#
# Downloads word-frequency lists for swipe typing and word correction into ..\words\<lang>.txt.
# The lists are NOT part of this repository. Source: hermitdave/FrequencyWords
# (https://github.com/hermitdave/FrequencyWords), built from OpenSubtitles; its content is CC BY-SA 4.0.
#
#   powershell -ExecutionPolicy Bypass -File tools\get-wordlists.ps1            # English
#   powershell -ExecutionPolicy Bypass -File tools\get-wordlists.ps1 en uk de   # several languages
param([string[]] $Languages = @('en'))

$dir = Join-Path $PSScriptRoot '..\words'
New-Item -ItemType Directory -Force $dir | Out-Null
foreach ($lang in $Languages) {
    $url = "https://raw.githubusercontent.com/hermitdave/FrequencyWords/master/content/2018/$lang/${lang}_50k.txt"
    $out = Join-Path $dir "$lang.txt"
    Write-Host "Downloading $lang ..."
    Invoke-WebRequest -UseBasicParsing $url -OutFile $out
    Write-Host "  -> $out"
}
Write-Host 'Done. Rebuild (dotnet build) so the lists are copied next to TrackpadKeys.exe, or copy the words folder there.'
