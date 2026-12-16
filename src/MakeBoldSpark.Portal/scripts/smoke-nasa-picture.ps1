<#
.SYNOPSIS
  Post-deployment check for the NASA Astronomy Picture of the Day page.

.DESCRIPTION
  Requests /asyncspark/nasapicture and fails unless the page answers 200, shows a NASA picture
  (so the host can reach NASA) and does not show the "could not load" state. Run it from the
  production host after each deployment.

.EXAMPLE
  pwsh ./smoke-nasa-picture.ps1 -BaseUrl https://web.makeboldspark.com
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BaseUrl,
    [int]$TimeoutSec = 30
)

$ErrorActionPreference = 'Stop'
$url = $BaseUrl.TrimEnd('/') + '/asyncspark/nasapicture'

try {
    $response = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec $TimeoutSec -MaximumRedirection 5
}
catch {
    Write-Error "FAIL: could not load $url - $($_.Exception.Message)"
    exit 1
}

$html = $response.Content
$failures = @()

if ($response.StatusCode -ne 200) { $failures += "status was $($response.StatusCode), expected 200" }
if ($html -notmatch 'id="main-heading"') { $failures += 'page content (main heading) not found' }
if ($html -match 'We could not load this picture') { $failures += 'page loaded but NASA data was unavailable (main picture shows the error state)' }
if ($html -notmatch 'https://science\.nasa\.gov/image-article/') { $failures += 'no NASA article link found, so no picture was loaded from NASA' }
if ($html -match 'Recent pictures are unavailable') { $failures += 'recent pictures gallery was unavailable' }

if ($failures.Count -gt 0) {
    $failures | ForEach-Object { Write-Host "FAIL: $_" -ForegroundColor Red }
    exit 1
}

Write-Host "OK: $url answered 200 with a NASA picture." -ForegroundColor Green
exit 0
