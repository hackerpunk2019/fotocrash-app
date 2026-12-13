Add-Type -AssemblyName System.IO.Compression.FileSystem
$p = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates\FFI_Verbale_ServizioDanneggiamento.docx"
$z = [IO.Compression.ZipFile]::OpenRead($p)
$xml = (New-Object IO.StreamReader($z.GetEntry("word/document.xml").Open())).ReadToEnd()
$z.Dispose()
$i = $xml.IndexOf("tElencoDanni")
if ($i -lt 0) { Write-Host "NO tElencoDanni"; exit }
Write-Host $xml.Substring([Math]::Max(0,$i-800), 1600)
Write-Host "---- fonts sample ----"
[regex]::Matches($xml, 'w:rFonts[^/]*/>') | Select-Object -First 15 | ForEach-Object { $_.Value }
[regex]::Matches($xml, 'w:sz w:val="\d+"') | ForEach-Object { $_.Value } | Group-Object | Sort-Object Count -Descending | Select-Object -First 10 | ForEach-Object { "$($_.Name) x$($_.Count)" }