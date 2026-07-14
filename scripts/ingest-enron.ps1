# Ingests corpus/enron/ into a matter via the running API.
# Usage: ./scripts/ingest-enron.ps1 [-ApiBase http://localhost:5210] [-MatterName "Enron Investigation"]
param(
	[string]$ApiBase = 'http://localhost:5210',
	[string]$MatterName = 'Enron Investigation'
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$corpusDir = Join-Path $repoRoot 'corpus/enron'

$files = Get-ChildItem $corpusDir -File | Sort-Object Name
if ($files.Count -eq 0) { throw "corpus/enron is empty - run scripts/get-enron-sample.ps1 first." }

$matter = Invoke-RestMethod -Uri "$ApiBase/matters" -Method Post -ContentType 'application/json' `
	-Body (@{ name = $MatterName } | ConvertTo-Json)
Write-Host "Matter: $($matter.id) ($MatterName)"

$totalChunks = 0
foreach ($file in $files) {
	$body = @{
		sourceRef = $file.Name
		# ReadAllText, NOT Get-Content -Raw: PowerShell decorates Get-Content's
		# string with provider metadata, which ConvertTo-Json serialises as an
		# object instead of a string.
		content = [IO.File]::ReadAllText($file.FullName)
	} | ConvertTo-Json -Depth 3
	# UTF-8 bytes explicitly: PS 5.1 otherwise sends string bodies as
	# Latin-1, corrupting any non-ASCII character in the email.
	$result = Invoke-RestMethod -Uri "$ApiBase/matters/$($matter.id)/documents" -Method Post `
		-ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($body))
	$totalChunks += $result.chunkCount
	Write-Host "  $($file.Name): $($result.chunkCount) chunks$(if ($result.skipped) { ' (skipped - already ingested)' })"
}

Write-Host "Ingested $($files.Count) documents, $totalChunks chunks total."
Write-Host "Matter id for /ask calls: $($matter.id)"
