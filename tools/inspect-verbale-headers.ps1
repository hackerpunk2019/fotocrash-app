Add-Type -AssemblyName System.IO.Compression.FileSystem
$dir = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates"
foreach ($name in @("FFI_Verbale_DispositivoConsegnato.docx","FFI_Verbale_ServizioDanneggiamento.docx","FFI_Frontespizio.docx")) {
    $p = Join-Path $dir $name
    $z = [IO.Compression.ZipFile]::OpenRead($p)
    Write-Host "==== $name ===="
    foreach ($e in $z.Entries) {
        if ($e.FullName -match 'header|document\.xml|header\d') {
            Write-Host " entry: $($e.FullName) size=$($e.Length)"
        }
    }
    $doc = (New-Object IO.StreamReader($z.GetEntry("word/document.xml").Open())).ReadToEnd()
    $hasLogo = $doc.Contains("HeaderLogo") -or $doc.Contains("drawing") -or $doc.Contains("pict")
    Write-Host " body HeaderLogo=$($doc.Contains('HeaderLogo')) drawing=$($doc.Contains('w:drawing'))"
    $headers = $z.Entries | Where-Object { $_.FullName -like 'word/header*.xml' }
    foreach ($h in $headers) {
        $hx = (New-Object IO.StreamReader($h.Open())).ReadToEnd()
        $plain = ([regex]::Replace($hx, "</w:p>", "`n") -replace "<[^>]+>", "") -replace "&lt;","<" -replace "&gt;",">"
        Write-Host " HEADER $($h.FullName):"
        Write-Host $plain.Substring(0, [Math]::Min(500, $plain.Length))
    }
    $z.Dispose()
}