# .\deploy.ps1            test and build; copies nothing
# .\deploy.ps1 -Install   the same, then copy into the game
# .\deploy.ps1 -Remove    remove the mod from the game
param([switch]$Install, [switch]$Remove, [string]$GamePath = 'F:\SPT-5.0')
$ErrorActionPreference = 'Stop'
$target = Join-Path $GamePath 'BepInEx\plugins\PaperMaps'
$server = Join-Path $GamePath 'SPT_Runtime\user\mods\PaperMaps'
$source = Join-Path $PSScriptRoot 'src\PaperMaps.Plugin'
if (($Install -or $Remove) -and (Get-Process -Name 'SPT.Server', 'EscapeFromTarkov' -ErrorAction SilentlyContinue)) { throw 'The game or SPT.Server is running. Close them first.' }
if ($Remove) {
    foreach ($folder in $target, $server) { if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force; Write-Host "Removed $folder" } }
    return
}
dotnet test (Join-Path $PSScriptRoot 'src\PaperMaps.Tests') -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'A test failed.' }
dotnet build $source -c Release --nologo -v q "-p:SptPath=$GamePath"
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }
dotnet build (Join-Path $PSScriptRoot 'src\PaperMaps.Server') -c Release --nologo -v q "-p:SptPath=$GamePath"
if ($LASTEXITCODE -ne 0) { throw 'The build of the server part failed.' }
if (-not $Install) { Write-Host 'All checks passed. Nothing was copied. Use -Install to copy.'; return }
New-Item -ItemType Directory -Force -Path $target | Out-Null
Copy-Item (Join-Path $source 'bin\Release\net10.0\PaperMaps.dll') $target -Force
Copy-Item (Join-Path $source 'maps'), (Join-Path $PSScriptRoot 'labels'), (Join-Path $PSScriptRoot 'languages') $target -Recurse -Force
New-Item -ItemType Directory -Force -Path $server | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'src\PaperMaps.Server\bin\Release\net10.0\PaperMaps.Server.dll') $server -Force
Write-Host "Installed to $target and $server"
