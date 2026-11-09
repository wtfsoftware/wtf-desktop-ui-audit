# Parse coverage.opencover.xml to find low-coverage files in WinFormsLayoutInspector.dll
$doc = New-Object System.Xml.XmlDocument
$doc.Load("tests/WinFormsLayoutInspector.Tests/coverage/coverage.opencover.xml")

$ns = New-Object System.Xml.XmlNamespaceManager($doc.NameTable)
$ns.AddNamespace("ns", $doc.DocumentElement.NamespaceURI)

$files = @{}
$doc.SelectNodes("//ns:File", $ns) | ForEach-Object {
    $uid = $_.getAttribute("uid")
    $path = $_.getAttribute("fullPath")
    if ($path -match "src\\WinFormsLayoutInspector\\") {
        $files[$uid] = @{ Path = $path; Name = [System.IO.Path]::GetFileName($path) }
    }
}

$classes = $doc.SelectNodes("//ns:Class", $ns)
$summary = @{}
foreach ($class in $classes) {
    $fileRef = $class.SelectSingleNode("ns:FileRef", $ns)
    if ($fileRef) {
        $uid = $fileRef.getAttribute("uid")
        $sum = $class.SelectSingleNode("ns:Summary", $ns)
        if ($sum -and $files.ContainsKey($uid)) {
            $total = [int]($sum.getAttribute("numSequencePoints") -or 0)
            $hit = [int]($sum.getAttribute("visitedSequencePoints") -or 0)
            if (-not $summary.ContainsKey($uid)) {
                $summary[$uid] = @{ Total = 0; Hit = 0 }
            }
            $summary[$uid].Total += $total
            $summary[$uid].Hit += $hit
        }
    }
}

$results = @()
$summary.GetEnumerator() | Sort-Object { [math]::Round($_.Value.Hit / [math]::Max($_.Value.Total, 1) * 100, 1) } | ForEach-Object {
    $pct = [math]::Round($_.Value.Hit / [math]::Max($_.Value.Total, 1) * 100, 1)
    $results += [PSCustomObject]@{ File=$files[$_.Key].Name; Hit=$_.Value.Hit; Total=$_.Value.Total; Pct=$pct }
}

$results | Where-Object { $_.Pct -lt 75 } | Sort-Object Pct | Select-Object -First 25 | Format-Table -AutoSize
