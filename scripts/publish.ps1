[CmdletBinding()]
param(
	[string]$OutputDir = 'publish',
	[switch]$NoCompression
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'src\OledSaver.App\OledSaver.App.csproj'
$resolvedOutputDir = if ([System.IO.Path]::IsPathRooted($OutputDir)) {
	$OutputDir
}
else {
	Join-Path $repoRoot $OutputDir
}

if (-not (Test-Path -LiteralPath $project)) {
	throw "App project not found: $project"
}

$running = @(Get-Process -Name 'OledSaver' -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
	$pids = ($running | Select-Object -ExpandProperty Id) -join ', '
	throw "OledSaver is currently running (PID(s): $pids). Close the app before publishing because the output file may be locked."
}

Push-Location $repoRoot
try {
	New-Item -ItemType Directory -Force -Path $resolvedOutputDir | Out-Null

	$msbuildArgs = @(
		'-c', 'Release',
		'-r', 'win-x64',
		'--self-contained', 'true',
		'-o', $resolvedOutputDir,
		'/p:PublishSingleFile=true',
		'/p:IncludeNativeLibrariesForSelfExtract=true',
		'/p:DebugType=none',
		'/p:DebugSymbols=false'
	)

	if ($NoCompression) {
		$msbuildArgs += '/p:EnableCompressionInSingleFile=false'
	}

	Write-Host "Publishing OLED Saver to $resolvedOutputDir..." -ForegroundColor Cyan
	& dotnet publish $project @msbuildArgs
	if ($LASTEXITCODE -ne 0) {
		throw "dotnet publish failed with exit code $LASTEXITCODE."
	}

	$exePath = Join-Path $resolvedOutputDir 'OledSaver.exe'
	if (-not (Test-Path -LiteralPath $exePath)) {
		throw "Publish completed, but expected output was not found: $exePath"
	}

	$file = Get-Item -LiteralPath $exePath
	$hash = Get-FileHash -LiteralPath $exePath -Algorithm SHA256
	$sizeMb = [Math]::Round($file.Length / 1MB, 2)

	Write-Host "Publish succeeded." -ForegroundColor Green
	Write-Host ("Output: {0}" -f $file.FullName)
	Write-Host ("Size:   {0} MB ({1:N0} bytes)" -f $sizeMb, $file.Length)
	Write-Host ("SHA256: {0}" -f $hash.Hash)
}
finally {
	Pop-Location
}
