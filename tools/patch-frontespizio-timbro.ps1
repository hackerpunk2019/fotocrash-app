$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$dir = Join-Path $PSScriptRoot "..\src\FotoCrash.App\Assets\Templates" | Resolve-Path
$files = @("FFD_Frontespizio.docx", "FFI_Frontespizio.docx")

# Current oversized block (spacers + large before) OR original tight CTE
$oversizedPattern = '(?s)<w:p><w:pPr><w:spacing w:before="0" w:after="0" w:line="480" w:lineRule="auto"/><w:jc w:val="center"/></w:pPr></w:p>(?:<w:p><w:pPr><w:spacing w:before="0" w:after="0" w:line="480" w:lineRule="auto"/><w:jc w:val="center"/></w:pPr></w:p>){3}<w:p w:rsidRPr="00831E05"><w:pPr><w:spacing w:before="3600" w:after="200"/><w:jc w:val="center" /><w:rPr><w:b /><w:sz w:val="24" /><w:szCs w:val="24" /></w:rPr></w:pPr><w:r w:rsidRPr="00831E05"><w:rPr><w:b /><w:sz w:val="24" /><w:szCs w:val="24" /></w:rPr><w:t>\{&lt;CTE&gt;\}</w:t></w:r></w:p>'

$originalCte = '<w:p w:rsidRPr="00831E05"><w:pPr><w:jc w:val="center" /><w:rPr><w:b /><w:sz w:val="24" /><w:szCs w:val="24" /></w:rPr></w:pPr><w:r w:rsidRPr="00831E05"><w:rPr><w:b /><w:sz w:val="24" /><w:szCs w:val="24" /></w:rPr><w:t>{&lt;CTE&gt;}</w:t></w:r></w:p>'

# Modest push: ~1.1 cm before (~620 twips) — still clearly on page 1
$modestCte = '<w:p w:rsidRPr="00831E05"><w:pPr><w:spacing w:before="900" w:after="120"/><w:jc w:val="center" /><w:rPr><w:b /><w:sz w:val="24" /><w:szCs w:val="24" /></w:rPr></w:pPr><w:r w:rsidRPr="00831E05"><w:rPr><w:b /><w:sz w:val="24" /><w:szCs w:val="24" /></w:rPr><w:t>{&lt;CTE&gt;}</w:t></w:r></w:p>'

function Update-DocxEntry([string]$path, [string]$entryName, [scriptblock]$mutator) {
    $tmp = Join-Path $env:TEMP ("fc_front_patch_" + [guid]::NewGuid().ToString("N") + ".docx")
    Copy-Item $path $tmp -Force
    $stream = [IO.File]::Open($tmp, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    try {
        $zip = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Update)
        try {
            $entry = $zip.GetEntry($entryName)
            if ($null -eq $entry) { throw "Missing $entryName" }
            $reader = New-Object IO.StreamReader($entry.Open())
            $xml = $reader.ReadToEnd()
            $reader.Dispose()
            $newXml = & $mutator $xml
            if ($newXml -eq $xml) {
                Write-Host "NO CHANGE: $(Split-Path $path -Leaf)"
                return
            }
            $entry.Delete()
            $created = $zip.CreateEntry($entryName, [IO.Compression.CompressionLevel]::Optimal)
            $writer = New-Object IO.StreamWriter($created.Open(), (New-Object Text.UTF8Encoding $false))
            $writer.Write($newXml)
            $writer.Dispose()
            Write-Host "PATCHED: $(Split-Path $path -Leaf)"
        }
        finally { $zip.Dispose() }
    }
    finally { $stream.Dispose() }
    Copy-Item $tmp $path -Force
    Remove-Item $tmp -Force
}

foreach ($f in $files) {
    $path = Join-Path $dir $f
    Update-DocxEntry $path "word/document.xml" {
        param($xml)
        if ($xml -match $oversizedPattern) {
            return [regex]::Replace($xml, $oversizedPattern, [System.Text.RegularExpressions.MatchEvaluator]{ param($m) $modestCte })
        }
        if ($xml.Contains('w:spacing w:before="3600"')) {
            return $xml.Replace('w:spacing w:before="3600" w:after="200"', 'w:spacing w:before="900" w:after="120"').Replace(
                '<w:p><w:pPr><w:spacing w:before="0" w:after="0" w:line="480" w:lineRule="auto"/><w:jc w:val="center"/></w:pPr></w:p>',
                ''
            )
        }
        if ($xml.Contains($originalCte)) {
            return $xml.Replace($originalCte, $modestCte)
        }
        if ($xml.Contains('w:spacing w:before="900"')) {
            Write-Host "Already modest"
            return $xml
        }
        throw "CTE pattern not found in $f"
    }
}

Write-Host "Done."
