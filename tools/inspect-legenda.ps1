Add-Type -AssemblyName System.IO.Compression.FileSystem
$p = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates\FFI_Legenda.docx"
$z = [IO.Compression.ZipFile]::OpenRead($p)
$xml = (New-Object IO.StreamReader($z.GetEntry("word/document.xml").Open())).ReadToEnd()
$z.Dispose()
$plain = ([regex]::Replace($xml, "</w:p>", "`n") -replace "<[^>]+>", "") -replace "&lt;", "<" -replace "&gt;", ">" -replace "&amp;", "&"
Write-Host $plain
Write-Host "---"
[regex]::Matches($plain, "(?i)allegat\w*|effige|tLegenda|Foto") | ForEach-Object { $_.Value } | Sort-Object -Unique