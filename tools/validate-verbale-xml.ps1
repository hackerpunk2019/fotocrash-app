$ErrorActionPreference = "Continue"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dir = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates"
foreach ($f in @("FFI_Verbale_ServizioDanneggiamento.docx", "FFI_Verbale_DispositivoConsegnato.docx")) {
    $p = Join-Path $dir $f
    $z = [IO.Compression.ZipFile]::OpenRead($p)
    $xml = (New-Object IO.StreamReader($z.GetEntry("word/document.xml").Open())).ReadToEnd()
    $z.Dispose()
    Write-Host "=== $f len=$($xml.Length) ==="
    try {
        $d = New-Object Xml.XmlDocument
        $d.LoadXml($xml)
        Write-Host "XML OK"
    } catch {
        Write-Host "XML FAIL: $($_.Exception.Message)"
        # find position if mentioned
        if ($_.Exception.Message -match 'position (\d+)') {
            $pos = [int]$Matches[1]
            $start = [Math]::Max(0, $pos - 80)
            Write-Host "Context:"
            Write-Host $xml.Substring($start, [Math]::Min(200, $xml.Length - $start))
        }
    }
    $raw = ([regex]::Matches($xml, '\{<')).Count
    $esc = ([regex]::Matches($xml, '\{&lt;')).Count
    Write-Host "raw '{<' count=$raw  escaped count=$esc"
}
