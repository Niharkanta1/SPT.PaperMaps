# Makes the sheets of the mod smaller: longest side 3600 px, sides that can be divided by four. Smaller pictures are only copied.
# Example: .\shrink-maps.ps1 output\paper-full\woods src\PaperMaps.Plugin\maps\woods
param([Parameter(Mandatory)][string]$From, [Parameter(Mandatory)][string]$To, [int]$Longest = 3600, [int]$Quality = 65)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$From = (Resolve-Path -LiteralPath $From).Path
New-Item -ItemType Directory -Force -Path $To | Out-Null
$To = (Resolve-Path -LiteralPath $To).Path
if ($From -eq $To) { throw 'Read the large sheets from another folder, or they are lost.' }
$jpeg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$settings = New-Object Drawing.Imaging.EncoderParameters 1
$settings.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]$Quality)
$edge = New-Object Drawing.Imaging.ImageAttributes; $edge.SetWrapMode('TileFlipXY')
foreach ($file in Get-ChildItem -LiteralPath $From -File) {
    $target = Join-Path $To $file.Name
    if ($file.Extension -ne '.jpg') { Copy-Item -LiteralPath $file.FullName $target -Force; continue }
    $large = [Drawing.Image]::FromFile($file.FullName)
    try {
        $share = $Longest / [Math]::Max($large.Width, $large.Height)
        if ($share -ge 1) { Copy-Item -LiteralPath $file.FullName $target -Force; continue }
        $wide = 4 * [int][Math]::Round($large.Width * $share / 4); $high = 4 * [int][Math]::Round($large.Height * $share / 4)
        $small = New-Object Drawing.Bitmap $wide, $high, ([Drawing.Imaging.PixelFormat]::Format24bppRgb)
        $draw = [Drawing.Graphics]::FromImage($small)
        $draw.InterpolationMode = 'HighQualityBicubic'; $draw.PixelOffsetMode = 'HighQuality'
        $draw.DrawImage($large, (New-Object Drawing.Rectangle 0, 0, $wide, $high), 0, 0, $large.Width, $large.Height, [Drawing.GraphicsUnit]::Pixel, $edge)
        $draw.Dispose(); $small.Save($target, $jpeg, $settings); $small.Dispose()
    }
    finally { $large.Dispose() }
}
