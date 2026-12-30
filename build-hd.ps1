# Makes the addon with the large maps: dist\PaperMaps-HD and dist\PaperMaps-HD-<version>.zip. It holds only pictures and goes over an
# installed Paper Maps. The drawings come from output\paper-hd, which share-maps.ps1 fills.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing, System.IO.Compression, System.IO.Compression.FileSystem
$version = ([xml](Get-Content "$PSScriptRoot\src\Directory.Build.props" -Raw)).SelectSingleNode('//*[local-name()="Version"]').InnerText
$from = "$PSScriptRoot\output\paper-hd"; $normal = "$PSScriptRoot\src\PaperMaps.Plugin\maps"
$package = "$PSScriptRoot\dist\PaperMaps-HD"; $zip = "$PSScriptRoot\dist\PaperMaps-HD-$version.zip"; $maps = "$package\BepInEx\plugins\PaperMaps\maps"
if (Test-Path -LiteralPath $package) { Remove-Item -LiteralPath $package -Recurse -Force }
$jpeg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$settings = New-Object Drawing.Imaging.EncoderParameters 1
$settings.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]82)
foreach ($folder in Get-ChildItem -LiteralPath $normal -Directory) {
    $to = (New-Item -ItemType Directory -Force -Path "$maps\$($folder.Name)").FullName
    # The normal mod decides which files there are, so that both always fit together.
    foreach ($file in Get-ChildItem -LiteralPath $folder.FullName -File) {
        $large = Join-Path "$from\$($folder.Name)" $file.Name
        if (-not (Test-Path -LiteralPath $large)) { throw "$large is missing." }
        if ($file.Extension -ne '.jpg') {
            if ((Get-FileHash $large).Hash -ne (Get-FileHash $file.FullName).Hash) { throw "$large belongs to another drawing than the map of the mod." }
            Copy-Item -LiteralPath $large $to; continue
        }
        $picture = [Drawing.Bitmap]::FromFile($large)
        try {
            # The game can only pack pictures whose sides can be divided by four. Others would need six times the memory.
            $wide = $picture.Width -band -bnot 3; $high = $picture.Height -band -bnot 3
            if ($wide -eq $picture.Width -and $high -eq $picture.Height) { Copy-Item -LiteralPath $large $to; continue }
            $cut = $picture.Clone((New-Object Drawing.Rectangle 0, 0, $wide, $high), [Drawing.Imaging.PixelFormat]::Format24bppRgb)
            $cut.Save((Join-Path $to $file.Name), $jpeg, $settings); $cut.Dispose()
        }
        finally { $picture.Dispose() }
    }
}
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip }
# Written file by file: Windows PowerShell would store the paths with backslashes, which some programs cannot unpack.
$archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    foreach ($file in Get-ChildItem -LiteralPath $package -Recurse -File) {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $file.FullName.Substring($package.Length + 1).Replace('\', '/'), 'Fastest')
    }
}
finally { $archive.Dispose() }
Write-Host "Created $zip, $([Math]::Round((Get-Item $zip).Length / 1MB)) MB"
