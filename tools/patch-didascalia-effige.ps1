$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$dir = Join-Path $PSScriptRoot "..\src\FotoCrash.App\Assets\Templates" | Resolve-Path
$files = Get-ChildItem $dir -Filter "*Fascicolo*IMGPag.docx" | ForEach-Object { $_.Name }

function Update-DocxEntry([string]$path, [string]$entryName, [scriptblock]$mutator) {
    $tmp = Join-Path $env:TEMP ("fc_cap_patch_" + [guid]::NewGuid().ToString("N") + ".docx")
    Copy-Item $path $tmp -Force
    $stream = [IO.File]::Open($tmp, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    try {
        $zip = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Update)
        try {
            $entry = $zip.GetEntry($entryName)
            if ($null -eq $entry) { throw "Missing $entryName in $(Split-Path $path -Leaf)" }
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

function Patch-CaptionXml([string]$xml) {
    $new = $xml.Replace("FOTO NR. {&lt;", "Effige {&lt;")

    $spacingSnippet = '<w:spacing w:before="400" w:after="100" w:line="276" w:lineRule="auto"/>'

    # Paragraphs that contain tDidascalia placeholder(s)
    $new = [regex]::Replace($new, '(<w:p(?: [^>]*)?>)(?:(?!</w:p>).)*?tDidascalia(?:(?!</w:p>).)*?</w:p>', {
        param($m)
        $block = $m.Value
        if ($block -match '<w:pPr>(.*?)</w:pPr>') {
            $inner = $Matches[1]
            if ($inner -notmatch 'w:spacing') {
                $inner = $spacingSnippet + $inner
            }
            elseif ($inner -notmatch 'w:before="([4-9]\d{2,}|\d{4,})"') {
                $inner = $inner -replace 'w:spacing([^/]*/>)', { param($s) $s.Value -replace 'w:before="\d+"', 'w:before="400"' }
                if ($inner -notmatch 'w:before=') { $inner = $spacingSnippet + $inner }
            }
            if ($inner -notmatch 'w:jc') { $inner += '<w:jc w:val="center"/>' }
            return $block -replace '<w:pPr>.*?</w:pPr>', "<w:pPr>$inner</w:pPr>"
        }
        $open = [regex]::Match($block, '^<w:p[^>]*>').Value
        $rest = $block.Substring($open.Length)
        return "$open<w:pPr>$spacingSnippet<w:jc w:val=""center""/></w:pPr>$rest"
    })

    # Small gap below the image before caption line
    $new = [regex]::Replace($new, '(<w:p(?: [^>]*)?>)(?:(?!</w:p>).)*?\{&lt;Foto\d(?:(?!</w:p>).)*?</w:p>', {
        param($m)
        $block = $m.Value
        if ($block -notmatch '<w:pPr>') {
            $open = [regex]::Match($block, '^<w:p[^>]*>').Value
            $rest = $block.Substring($open.Length)
            return "$open<w:pPr><w:spacing w:after=""120""/><w:jc w:val=""center""/></w:pPr>$rest"
        }
        if ($block -match '<w:pPr>(.*?)</w:pPr>') {
            $inner = $Matches[1]
            if ($inner -notmatch 'w:spacing') {
                $inner = '<w:spacing w:after="120"/>' + $inner
            }
            elseif ($inner -notmatch 'w:after=') {
                $inner = '<w:spacing w:after="120"/>' + $inner
            }
            return $block -replace '<w:pPr>.*?</w:pPr>', "<w:pPr>$inner</w:pPr>"
        }
        return $block
    })

    return $new
}

foreach ($f in $files) {
    $path = Join-Path $dir $f
    Update-DocxEntry $path "word/document.xml" { param($xml) Patch-CaptionXml $xml }
}

Write-Host "Done."