# Puts drawn maps into Paper Maps and Outrider 3D Replay. Draw them first, see README.md. Example: .\share-maps.ps1 factory4 D:\large
param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_]+$')][string]$Map, [string]$Large = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
$mod = Join-Path $PSScriptRoot '..\Outrider3dReplay'; $replay = "$mod\maps"
function Copy-Map([string]$From, [string]$To) {
    if (-not (Test-Path "$From\*")) { throw "$From is missing." }
    New-Item -ItemType Directory -Force -Path $To | Out-Null
    Copy-Item "$From\*" $To -Force
}
# The drawings themselves are for the addon with large maps, see build-hd.ps1.
Copy-Map "$Large\output\outrider\$Map" "$PSScriptRoot\output\paper-hd\$Map"
# The full size stays in output\paper-full, the mod gets smaller sheets.
Copy-Map "$Large\output\paper\$Map" "$PSScriptRoot\output\paper-full\$Map"
& "$PSScriptRoot\shrink-maps.ps1" "$PSScriptRoot\output\paper-full\$Map" "$PSScriptRoot\src\PaperMaps.Plugin\maps\$Map"
Copy-Map "$PSScriptRoot\output\model\$Map" "$replay\$Map"
Copy-Item "$PSScriptRoot\output\scan\$Map\*.jpg", "$PSScriptRoot\output\scan\$Map\map.json" "$replay\$Map" -Force
if (Test-Path "$PSScriptRoot\labels\$Map.json") { Copy-Item "$PSScriptRoot\labels\$Map.json" "$replay\$Map\labels.json" -Force }
# The pictures show exactly the area of the model.
$file = "$replay\$Map\model.json"; $model = Get-Content $file -Raw | ConvertFrom-Json
$model.sheet = [ordered]@{ minX = $model.minX; minZ = $model.minZ; width = $model.width; height = $model.height }
[IO.File]::WriteAllText($file, ($model | ConvertTo-Json -Depth 5 -Compress))
dotnet run --project "$mod\src\RaidReplay.Tool" -c Release -v q -- pack-map "$replay\$Map"
if ($LASTEXITCODE -ne 0) { throw 'The heights could not be packed.' }
Write-Host "$Map is in both mods."
