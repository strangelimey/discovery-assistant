# Fetches a small slice of the real Enron email corpus (CMU's canonical
# dataset, public record from the FERC investigation) into corpus/enron/.
# The tarball is cached in %TEMP%; the extracted slice is gitignored -
# corpus data lives outside the repo, this script IS the provenance.
param(
	[int]$EmailCount = 40,
	# Kenneth Lay's sent mail - recognisable, self-contained, and small.
	[string]$MaildirPath = 'maildir/lay-k/_sent'
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$corpusDir = Join-Path $repoRoot 'corpus/enron'
$tarball = Join-Path $env:TEMP 'enron_mail_20150507.tar.gz'

if ((Test-Path $corpusDir) -and (Get-ChildItem $corpusDir -File -ErrorAction SilentlyContinue).Count -ge $EmailCount) {
	Write-Host "corpus/enron already has $((Get-ChildItem $corpusDir -File).Count) emails - nothing to do."
	return
}

if (-not (Test-Path $tarball) -or (Get-Item $tarball).Length -lt 400MB) {
	Write-Host 'Downloading Enron dataset (423 MB, one-time)...'
	curl.exe -sSL -o $tarball 'https://www.cs.cmu.edu/~enron/enron_mail_20150507.tar.gz'
}

$extractDir = Join-Path $env:TEMP 'enron_extract'
New-Item -ItemType Directory -Force $extractDir | Out-Null

Write-Host "Extracting $MaildirPath..."
tar -xzf $tarball -C $extractDir $MaildirPath

New-Item -ItemType Directory -Force $corpusDir | Out-Null
$source = Join-Path $extractDir $MaildirPath.Replace('/', [IO.Path]::DirectorySeparatorChar)

# Maildir files end in a bare dot ("1.") which Win32 path APIs strip,
# making them unopenable by normal means; the \\?\ prefix bypasses Win32
# path normalisation so .NET can read them for the renamed copy.
Get-ChildItem $source -File |
	Sort-Object { [int]$_.BaseName } |
	Select-Object -First $EmailCount |
	ForEach-Object {
		$destination = Join-Path $corpusDir "$($_.BaseName).txt"
		[IO.File]::Copy("\\?\$($_.FullName)", $destination, $true)
	}

Write-Host "Done: $((Get-ChildItem $corpusDir -File).Count) emails in corpus/enron/"
