Add-Type -AssemblyName System.IO.Compression.FileSystem
$p = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates\FFI_Verbale_ServizioDanneggiamento.docx"
$z = [IO.Compression.ZipFile]::OpenRead($p)
$xml = (New-Object IO.StreamReader($z.GetEntry("word/document.xml").Open())).ReadToEnd()
$z.Dispose()
$plain = ([regex]::Replace($xml, "</w:p>", "`n") -replace "<[^>]+>", "") -replace "&lt;","<" -replace "&gt;",">" -replace "&amp;","&"
# show paragraphs containing Toyota or Liotino or parcata or tOggetto
$i = 0
foreach ($line in ($plain -split "`n")) {
    $i++
    if ($line -match "Toyota|Liotino|parcata|tOggetto|tPersona|tOraIspezione|danneggiato|signora") {
        Write-Host ("[$i] " + $line.Trim())
        Write-Host "---"
    }
}
