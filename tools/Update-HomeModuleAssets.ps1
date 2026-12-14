$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName PresentationCore

$src = 'c:\Users\ultim\Documents\Progetti\FotoCrashApp\src\FotoCrash.App\Assets'
$root = 'c:\Users\ultim\Documents\Progetti\FotoCrashApp\Assets'
$logoJpg = 'C:\Users\ultim\.cursor\projects\c-Users-ultim-Documents-Progetti-FotoCrashApp\assets\photocrash-logo.jpg'
$thief = 'C:\Users\ultim\.cursor\projects\c-Users-ultim-Documents-Progetti-FotoCrashApp\assets\thief-steal-home-illustration-127960395-323c14cc-732d-4435-a2af-6685595e83bc.webp'

# Keep current brand as sinistri module art (before overwrite)
Copy-Item -Force (Join-Path $src 'app-brand.png') (Join-Path $src 'module-sinistri.png')

# Convert generated PhotoCrash logo to PNG brand
$img = [System.Drawing.Image]::FromFile($logoJpg)
try {
    $img.Save((Join-Path $src 'app-brand.png'), [System.Drawing.Imaging.ImageFormat]::Png)
}
finally {
    $img.Dispose()
}

# Convert thief webp to PNG for reati module
$uri = New-Object System.Uri((Resolve-Path $thief).Path)
$decoder = [System.Windows.Media.Imaging.BitmapDecoder]::Create(
    $uri,
    [System.Windows.Media.Imaging.BitmapCreateOptions]::PreservePixelFormat,
    [System.Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
$frame = $decoder.Frames[0]
$enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
$enc.Frames.Add($frame)
$outReati = Join-Path $src 'module-reati.png'
$fs = [System.IO.File]::Open($outReati, [System.IO.FileMode]::Create)
try {
    $enc.Save($fs)
}
finally {
    $fs.Close()
}

New-Item -ItemType Directory -Force -Path $root | Out-Null
Copy-Item -Force (Join-Path $src 'app-brand.png') (Join-Path $root 'app-brand.png')
Copy-Item -Force (Join-Path $src 'module-sinistri.png') (Join-Path $root 'module-sinistri.png')
Copy-Item -Force (Join-Path $src 'module-reati.png') (Join-Path $root 'module-reati.png')

Get-ChildItem $src -Include 'module-*.png', 'app-brand.png' -File | Select-Object Name, Length | Format-Table -AutoSize
Write-Host 'OK assets aggiornati'
