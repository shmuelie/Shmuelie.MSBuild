#Requires -Version 7.4
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$assetsDir = Join-Path $root 'assets'
$packagesDir = Join-Path $assetsDir 'packages'

function Find-BrowserExecutable {
    $candidates = @(
        'msedge', 'chromium', 'google-chrome',
        'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe',
        'C:\Program Files\Microsoft\Edge\Application\msedge.exe',
        'C:\Program Files\Google\Chrome\Application\chrome.exe',
        '/usr/bin/microsoft-edge',
        '/usr/bin/chromium',
        '/usr/bin/chromium-browser',
        '/usr/bin/google-chrome'
    )
    foreach ($candidate in $candidates) {
        $cmd = Get-Command $candidate -ErrorAction SilentlyContinue
        if ($cmd) { return $cmd.Source }
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    throw 'No headless Chromium/Edge browser found to rasterize SVG assets.'
}

$jobs = @(
    @{ Id = 'logo'; InputSvg = (Join-Path $assetsDir 'logo.svg'); OutputPng = (Join-Path $assetsDir 'logo.png'); Width = 256; Height = 256 }
    @{ Id = 'appleTouchIcon'; InputSvg = (Join-Path $assetsDir 'logo.svg'); OutputPng = (Join-Path $assetsDir 'apple-touch-icon.png'); Width = 180; Height = 180 }
    @{ Id = 'favicon16'; InputSvg = (Join-Path $assetsDir 'favicon.svg'); IcoGroup = 'favicon'; Width = 16; Height = 16 }
    @{ Id = 'favicon32'; InputSvg = (Join-Path $assetsDir 'favicon.svg'); IcoGroup = 'favicon'; Width = 32; Height = 32 }
    @{ Id = 'favicon48'; InputSvg = (Join-Path $assetsDir 'favicon.svg'); IcoGroup = 'favicon'; Width = 48; Height = 48 }
    @{ Id = 'social'; InputSvg = (Join-Path $assetsDir 'social-preview.svg'); OutputPng = (Join-Path $assetsDir 'social-preview.png'); Width = 1200; Height = 630 }
)

foreach ($svg in Get-ChildItem -LiteralPath $packagesDir -Filter '*.svg' -File) {
    $id = 'pkg_' + ($svg.BaseName -replace '[^A-Za-z0-9_]', '_')
    $jobs += @{
        Id = $id
        InputSvg = $svg.FullName
        OutputPng = (Join-Path $packagesDir "$($svg.BaseName).png")
        Width = 128
        Height = 128
    }
}

$browser = Find-BrowserExecutable
$tempDir = Join-Path ([IO.Path]::GetTempPath()) ('shmuelie-msbuild-icons-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tempDir | Out-Null
try {
    $imgTags = foreach ($job in $jobs) {
        $svgText = Get-Content -LiteralPath $job.InputSvg -Raw
        $b64 = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($svgText))
        "<img class=`"job`" data-id=`"$($job.Id)`" data-width=`"$($job.Width)`" data-height=`"$($job.Height)`" width=`"$($job.Width)`" height=`"$($job.Height)`" src=`"data:image/svg+xml;base64,$b64`" />"
    }

    $html = @"
<!DOCTYPE html>
<html>
<head><meta charset="utf-8"></head>
<body style="margin:0;background:transparent">
$($imgTags -join "`n")
<pre id="out"></pre>
<script>
window.addEventListener('load', () => {
  const results = {};
  for (const img of document.querySelectorAll('img.job')) {
    const w = parseInt(img.dataset.width, 10);
    const h = parseInt(img.dataset.height, 10);
    const canvas = document.createElement('canvas');
    canvas.width = w;
    canvas.height = h;
    const ctx = canvas.getContext('2d');
    ctx.clearRect(0, 0, w, h);
    ctx.drawImage(img, 0, 0, w, h);
    results[img.dataset.id] = canvas.toDataURL('image/png').split(',')[1];
  }
  document.getElementById('out').textContent = 'ICON_RESULTS_START' + JSON.stringify(results) + 'ICON_RESULTS_END';
});
</script>
</body>
</html>
"@
    $htmlPath = Join-Path $tempDir 'render.html'
    $profileDir = Join-Path $tempDir 'profile'
    New-Item -ItemType Directory -Force -Path $profileDir | Out-Null
    [IO.File]::WriteAllText($htmlPath, $html, [Text.UTF8Encoding]::new($false))

    $dom = & $browser --headless=new --disable-gpu --no-sandbox "--user-data-dir=$profileDir" --virtual-time-budget=5000 --dump-dom ([Uri]::new($htmlPath).AbsoluteUri) 2>$null | Out-String
    if ($LASTEXITCODE -ne 0) { throw "Browser rasterization failed with exit code $LASTEXITCODE." }

    $match = [regex]::Match($dom, 'ICON_RESULTS_START(\{.*?\})ICON_RESULTS_END', [Text.RegularExpressions.RegexOptions]::Singleline)
    if (-not $match.Success) { throw 'Browser did not emit rendered PNG payload.' }
    $decoded = $match.Groups[1].Value | ConvertFrom-Json

    $icoImages = @()
    foreach ($job in $jobs) {
        $pngBytes = [Convert]::FromBase64String($decoded.($job.Id))
        if ($job.ContainsKey('OutputPng')) {
            [IO.File]::WriteAllBytes($job.OutputPng, $pngBytes)
            Write-Host "Rendered $($job.OutputPng) ($($job.Width)x$($job.Height))"
        } elseif ($job.ContainsKey('IcoGroup')) {
            $icoImages += @{ Width = [int]$job.Width; Height = [int]$job.Height; Bytes = $pngBytes }
        }
    }

    if ($icoImages.Count -gt 0) {
        $icoPath = Join-Path $assetsDir 'favicon.ico'
        $ms = [IO.MemoryStream]::new()
        $bw = [IO.BinaryWriter]::new($ms)
        try {
            $bw.Write([uint16]0)
            $bw.Write([uint16]1)
            $bw.Write([uint16]$icoImages.Count)
            $offset = [uint32](6 + (16 * $icoImages.Count))
            foreach ($img in $icoImages) {
                $bw.Write([byte]$img.Width)
                $bw.Write([byte]$img.Height)
                $bw.Write([byte]0)
                $bw.Write([byte]0)
                $bw.Write([uint16]1)
                $bw.Write([uint16]32)
                $bw.Write([uint32]$img.Bytes.Length)
                $bw.Write($offset)
                $offset += [uint32]$img.Bytes.Length
            }
            foreach ($img in $icoImages) {
                $bw.Write($img.Bytes)
            }
            [IO.File]::WriteAllBytes($icoPath, $ms.ToArray())
        } finally {
            $bw.Dispose()
            $ms.Dispose()
        }
        Write-Host "Rendered $icoPath (16/32/48px multi-size ICO)"
    }
} finally {
    Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
}
