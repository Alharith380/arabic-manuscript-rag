# End-to-end smoke test for the API over real HTTP.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\smoke_test.ps1
#
# Starts the API against a running Qdrant (docker compose up -d qdrant), sets a dummy API key and
# walks the documented endpoints. OCR cannot succeed without a real key, so the upload is expected
# to end as "Failed" with a reason - which is exactly what this test asserts: image
# pre-processing, persistence, graceful failure, export and clean-up all work.
$ErrorActionPreference = 'Continue'
$root = $PSScriptRoot
$png = Join-Path ([System.IO.Path]::GetTempPath()) 'ocr_rag_smoke_page.png'
$apiLog = Join-Path ([System.IO.Path]::GetTempPath()) 'ocr_rag_smoke_api.log'
$apiErr = Join-Path ([System.IO.Path]::GetTempPath()) 'ocr_rag_smoke_api.err.log'

function Log([string]$m) { Write-Host $m }

function Try-Get([string]$label, [string]$url) {
    try {
        $r = Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 25
        $body = $r.Content
        if ($body.Length -gt 400) { $body = $body.Substring(0, 400) + '...' }
        Log "$label -> $($r.StatusCode) $body"
        return $r
    }
    catch { Log "$label -> ERROR $($_.Exception.Message)"; return $null }
}

# --- a scanner-like synthetic page for the image pre-processing chain ---
Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap 600, 800
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear([System.Drawing.Color]::FromArgb(235, 235, 235))
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(30, 30, 30)), 6
for ($y = 60; $y -lt 740; $y += 40) { $g.DrawLine($pen, 60, $y, 540, $y) }
$g.Dispose()
$bmp.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
Log "synthetic page: $((Get-Item $png).Length) bytes"

# --- start the API against the live Qdrant gRPC endpoint ---
$env:VectorStore__Provider = 'Qdrant'
$env:VectorStore__QdrantUrl = 'http://localhost:6334'
$env:VectorStore__CollectionName = 'manuscript_chunks'
$env:Database__ConnectionString = "Data Source=$root\src\ManuscriptRag.API\manuscripts.db"
$env:Frontend__Path = "$root\frontend"
$exe = "$root\src\ManuscriptRag.API\bin\Debug\net8.0\ManuscriptRag.API.exe"
if (-not (Test-Path $exe)) { Log "missing $exe - run 'dotnet build' first"; exit 1 }

$api = Start-Process -FilePath $exe -ArgumentList '--urls', 'http://localhost:5211' `
    -WorkingDirectory (Split-Path $exe) `
    -RedirectStandardOutput $apiLog -RedirectStandardError $apiErr -PassThru
Log "api pid=$($api.Id)"
Start-Sleep -Seconds 8

$documentId = $null

try {
    $null = Try-Get 'GET /health' 'http://localhost:5211/health'
    $null = Try-Get 'GET / (frontend)' 'http://localhost:5211/'
    $null = Try-Get 'GET /api/settings/stats' 'http://localhost:5211/api/settings/stats'
    $null = Try-Get 'GET /api/documents/00000000-0000-0000-0000-000000000000 (no key yet)' 'http://localhost:5211/api/documents/00000000-0000-0000-0000-000000000000'

    try {
        $r = Invoke-WebRequest 'http://localhost:5211/api/settings/api-key' -Method Post `
            -Body '{"apiKey":"dummy-key-for-smoke-test"}' -ContentType 'application/json' `
            -UseBasicParsing -TimeoutSec 25
        Log "POST /api/settings/api-key -> $($r.StatusCode) $($r.Content)"
    }
    catch { Log "POST /api/settings/api-key -> ERROR $($_.Exception.Message)" }

    # everything except /api/settings/* is gated on a configured key, so check these after setting it
    $null = Try-Get 'GET /api/skills' 'http://localhost:5211/api/skills'
    $null = Try-Get 'GET /api/settings/api-key (after)' 'http://localhost:5211/api/settings/api-key'

    # --- upload: reaches OCR with the dummy key and must end as Failed, with a reason ---
    try {
        Add-Type -AssemblyName System.Net.Http
        $client = New-Object System.Net.Http.HttpClient
        $client.Timeout = [TimeSpan]::FromSeconds(90)
        $mp = New-Object System.Net.Http.MultipartFormDataContent
        $fileContent = New-Object System.Net.Http.ByteArrayContent (, [System.IO.File]::ReadAllBytes($png))
        $fileContent.Headers.ContentType = [System.Net.Http.Headers.MediaTypeHeaderValue]::Parse('image/png')
        $mp.Add($fileContent, 'Image', 'smoke_page.png')
        $resp = $client.PostAsync('http://localhost:5211/api/documents/process', $mp).Result
        $text = $resp.Content.ReadAsStringAsync().Result
        if ($text.Length -gt 400) { $text = $text.Substring(0, 400) + '...' }
        Log "POST /api/documents/process -> $([int]$resp.StatusCode) $text"
    }
    catch { Log "POST /api/documents/process -> ERROR $($_.Exception.Message)" }

    try {
        $list = (Invoke-WebRequest 'http://localhost:5211/api/documents' -UseBasicParsing -TimeoutSec 25).Content | ConvertFrom-Json
        $mine = $list | Where-Object { $_.fileName -eq 'smoke_page.png' } | Select-Object -Last 1

        if (-not $mine) { Log 'FAIL: the uploaded document was not listed' }
        else {
            $documentId = $mine.id
            Log "list: smoke_page.png status=$($mine.status)"
            if ($mine.status -ne 'Failed') { Log 'FAIL: a failed upload must be listed as Failed, never Processing' }

            $detail = (Invoke-WebRequest "http://localhost:5211/api/documents/$documentId" -UseBasicParsing -TimeoutSec 25).Content | ConvertFrom-Json
            Log "detail: status=$($detail.status) failureReason=$($detail.failureReason)"
            if ([string]::IsNullOrWhiteSpace($detail.failureReason)) { Log 'FAIL: a failed upload must record a failure reason' }

            $null = Try-Get 'GET /api/export/knowledge-base?format=markdown' 'http://localhost:5211/api/export/knowledge-base?format=markdown'
            $null = Try-Get 'GET /api/export/knowledge-base?format=json' 'http://localhost:5211/api/export/knowledge-base?format=json'
        }
    }
    catch { Log "documents -> ERROR $($_.Exception.Message)" }

    if ($documentId) {
        try {
            $r = Invoke-WebRequest "http://localhost:5211/api/documents/$documentId" -Method Delete -UseBasicParsing -TimeoutSec 25
            Log "DELETE /api/documents/$documentId -> $($r.StatusCode)"
        }
        catch { Log "DELETE -> ERROR $($_.Exception.Message)" }
    }
}
finally {
    Stop-Process -Id $api.Id -Force
    Remove-Item $png -ErrorAction SilentlyContinue
    Log 'api stopped, temporary files removed'
}
