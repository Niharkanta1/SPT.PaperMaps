# Draws every sheet of a map in full size with north at the top, and puts them into this mod. Close the game first: it needs several GB of memory.
# -Wait waits while the game runs, before every sheet. Two maps can be drawn at the same time, two sheets of one map cannot.
# Example: .\draw-maps.ps1 factory4,bigmap       -Share copies the sheets that are in output\north into the mod without drawing again.
param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_]+$')][string[]]$Map, [int]$Longest = 5000, [switch]$Share, [switch]$Wait)
$ErrorActionPreference = 'Stop'
function Wait-Game {
    while (Get-Process EscapeFromTarkov -ErrorAction SilentlyContinue) {
        if (-not $Wait) { throw 'The game is running. Close it first, or it will stutter.' }
        Start-Sleep -Seconds 20
    }
}
$tool = "$PSScriptRoot\tool\bin\Release\net10.0-windows\PaperMaps.exe"; $north = "$PSScriptRoot\output\north"
foreach ($name in $Map) {
    $drawn = "$north\output\outrider\$name"
    if (-not $Share) {
        Wait-Game; $clock = [Diagnostics.Stopwatch]::StartNew()
        if (Test-Path -LiteralPath $drawn) { Remove-Item -LiteralPath $drawn -Recurse -Force }
        Push-Location $PSScriptRoot; try { & $tool $name north; if ($LASTEXITCODE -ne 0) { throw "$name could not be turned." } } finally { Pop-Location }
        # The tool reads and writes below the folder it is started in, so it draws from the turned copy.
        Push-Location $north
        try {
            & $tool $name $Longest plain; if ($LASTEXITCODE -ne 0) { throw "$name could not be drawn." }
            foreach ($image in (Get-Content "photos\$name\map.json" -Raw | ConvertFrom-Json).images | Where-Object { $_.walls }) {
                Wait-Game
                & $tool $name $Longest plain ([IO.Path]::GetFileNameWithoutExtension($image.file)); if ($LASTEXITCODE -ne 0) { throw "$($image.file) of $name could not be drawn." }
            }
        }
        finally { Pop-Location }
        Write-Host "$name drawn in $([int]$clock.Elapsed.TotalSeconds) s."
    }

    $info = Get-Content "$drawn\map.json" -Raw | ConvertFrom-Json
    foreach ($image in $info.images) { if (-not (Test-Path -LiteralPath "$drawn\$($image.file)")) { throw "$drawn\$($image.file) is missing." } }
    # The scan of the Labyrinth has no picture from outside worth drawing: its floor stands for it.
    if ($name -eq 'labyrinth') { Copy-Item -LiteralPath "$drawn\floor0.jpg" "$drawn\outside.jpg" -Force }
    New-Item -ItemType Directory -Force -Path "$PSScriptRoot\output\paper-hd\$name" | Out-Null
    Copy-Item "$drawn\*" "$PSScriptRoot\output\paper-hd\$name" -Force
    & "$PSScriptRoot\shrink-maps.ps1" $drawn "$PSScriptRoot\src\PaperMaps.Plugin\maps\$name"
    Write-Host "$name is in the mod."
}
