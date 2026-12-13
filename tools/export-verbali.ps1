$ErrorActionPreference = "Stop"
$srcDir = "c:\Users\ultim\Documents\Progetti\FotoCrashApp"
$outDir = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$files = @(
    @{ In = "verbale_acquisizione_immagini_dispositivo_consegnato.doc"; Out = "FFI_Verbale_DispositivoConsegnato.docx" },
    @{ In = "Relazione_servizio_danneggiamento.doc"; Out = "FFI_Verbale_ServizioDanneggiamento.docx" }
)

$word = New-Object -ComObject Word.Application
$word.Visible = $false
$word.DisplayAlerts = 0
$missing = [Type]::Missing
try {
    foreach ($f in $files) {
        $inPath = [string](Join-Path $srcDir $f.In)
        $outPath = [string](Join-Path $outDir $f.Out)
        $txtPath = [string](Join-Path $outDir ($f.Out -replace '\.docx$', '.txt'))
        if (-not (Test-Path $inPath)) { Write-Warning "Missing $inPath"; continue }
        if (Test-Path $outPath) { Remove-Item $outPath -Force }
        Write-Host "Opening $inPath"
        $doc = $word.Documents.Open($inPath, $false, $true)
        # positional SaveAs2 without [ref]
        $doc.SaveAs2($outPath, 16)
        $text = [string]$doc.Content.Text
        [IO.File]::WriteAllText($txtPath, $text, [Text.UTF8Encoding]::new($false))
        $doc.Close($false)
        Write-Host "OK $($f.Out) len=$($text.Length)"
    }
}
finally {
    $word.Quit()
    [System.Runtime.Interopservices.Marshal]::ReleaseComObject($word) | Out-Null
    [GC]::Collect()
    [GC]::WaitForPendingFinalizers()
}
