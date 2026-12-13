Add-Type -AssemblyName System.IO.Compression.FileSystem
$p = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates\FFI_Verbale_ServizioDanneggiamento.docx"
$z = [IO.Compression.ZipFile]::OpenRead($p)
$xml = (New-Object IO.StreamReader($z.GetEntry("word/document.xml").Open())).ReadToEnd()
$z.Dispose()
# Line 2 position 2781 - find line starts
$lines = $xml -split "`n"
Write-Host "Lines: $($lines.Count)"
Write-Host "Line1 len: $($lines[0].Length)"
if ($lines.Count -gt 1) {
    Write-Host "Line2 len: $($lines[1].Length)"
    $pos = 2781 - 1
    $start = [Math]::Max(0, $pos - 100)
    Write-Host "Around pos 2781:"
    Write-Host $lines[1].Substring($start, [Math]::Min(250, $lines[1].Length - $start))
}
