# Puts the 3D model and the realistic pictures of a map into Outrider 3D Replay. Draw them first, see README.md. Example: .\share-maps.ps1 factory4
# The sheets of this mod have north at the top and come from draw-maps.ps1.
param([Parameter(Mandatory)][ValidatePattern('^[a-z0-9_]+$')][string]$Map)
$ErrorActionPreference = 'Stop'
$mod = Join-Path $PSScriptRoot '..\Outrider3dReplay'; $replay = "$mod\maps"
function Copy-Map([string]$From, [string]$To) {
    if (-not (Test-Path "$From\*")) { throw "$From is missing." }
    New-Item -ItemType Directory -Force -Path $To | Out-Null
    Copy-Item "$From\*" $To -Force
}
Copy-Map "$PSScriptRoot\output\model\$Map" "$replay\$Map"
Copy-Item "$PSScriptRoot\output\scan\$Map\*.jpg", "$PSScriptRoot\output\scan\$Map\map.json" "$replay\$Map" -Force
if (Test-Path "$PSScriptRoot\labels\$Map.json") { Copy-Item "$PSScriptRoot\labels\$Map.json" "$replay\$Map\labels.json" -Force }
# The pictures show exactly the area of the model.
$file = "$replay\$Map\model.json"; $model = Get-Content $file -Raw | ConvertFrom-Json
$model.sheet = [ordered]@{ minX = $model.minX; minZ = $model.minZ; width = $model.width; height = $model.height }
[IO.File]::WriteAllText($file, ($model | ConvertTo-Json -Depth 5 -Compress))
dotnet run --project "$mod\src\RaidReplay.Tool" -c Release -v q -- pack-map "$replay\$Map"
if ($LASTEXITCODE -ne 0) { throw 'The heights could not be packed.' }
Write-Host "$Map is in Outrider 3D Replay."
