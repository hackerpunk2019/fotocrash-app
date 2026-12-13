Add-Type -AssemblyName System.IO.Compression.FileSystem
$dir = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates"
foreach ($name in @("FFI_Verbale_DispositivoConsegnato.docx", "FFI_Verbale_ServizioDanneggiamento.docx")) {
    $p = Join-Path $dir $name
    $z = [IO.Compression.ZipFile]::OpenRead($p)
    $xml = (New-Object IO.StreamReader($z.GetEntry("word/document.xml").Open())).ReadToEnd()
    $z.Dispose()
    $plain = [regex]::Replace($xml, "</w:p>", "`n") -replace "<[^>]+>", ""
    Write-Host "=== $name ==="
    Write-Host $plain.Substring(0, [Math]::Min(900, $plain.Length))
    Write-Host "--- placeholders ---"
    [regex]::Matches($plain, "\{<[^>]+>\}") | ForEach-Object { $_.Value } | Sort-Object -Unique | ForEach-Object { Write-Host $_ }
}