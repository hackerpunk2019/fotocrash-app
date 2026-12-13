$ErrorActionPreference = "Stop"
$srcDir = "c:\Users\ultim\Documents\Progetti\FotoCrashApp"
$outDir = "c:\Users\ultim\Documents\Progetti\FotoCrash\src\FotoCrash.App\Assets\Templates"
$tmpDir = Join-Path $env:TEMP "fc_verbali_convert"
New-Item -ItemType Directory -Force -Path $tmpDir | Out-Null

Get-Process WINWORD -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 3

$word = New-Object -ComObject Word.Application
$word.Visible = $false
$word.DisplayAlerts = 0
try {
    foreach ($pair in @(
        @("verbale_acquisizione_immagini_dispositivo_consegnato.doc", "FFI_Verbale_DispositivoConsegnato.docx"),
        @("Relazione_servizio_danneggiamento.doc", "FFI_Verbale_ServizioDanneggiamento.docx")
    )) {
        $inPath = [string](Join-Path $srcDir $pair[0])
        $tmpOut = [string](Join-Path $tmpDir $pair[1])
        $finalOut = [string](Join-Path $outDir $pair[1])
        if (Test-Path $tmpOut) { Remove-Item $tmpOut -Force }
        Write-Host "Open $inPath"
        $doc = $word.Documents.Open($inPath, $false, $true)
        Write-Host "SaveAs2 $tmpOut"
        $doc.SaveAs2($tmpOut, 16)
        Write-Host "Close"
        $doc.Close($false)
        Copy-Item $tmpOut $finalOut -Force
        Write-Host "OK $finalOut size=$((Get-Item $finalOut).Length)"
    }
}
finally {
    $word.Quit()
    [Runtime.InteropServices.Marshal]::ReleaseComObject($word) | Out-Null
    [GC]::Collect(); [GC]::WaitForPendingFinalizers()
}
Write-Host "Convert done."
