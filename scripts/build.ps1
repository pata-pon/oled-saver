[CmdletBinding()]
param(
	[ValidateSet('Debug', 'Release')]
	[string]$Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot 'OledSaver.slnx'

if (-not (Test-Path -LiteralPath $solution)) {
	throw "Solution not found: $solution"
}

Push-Location $repoRoot
try {
	Write-Host "Building OLED Saver ($Configuration)..." -ForegroundColor Cyan
	& dotnet build $solution -c $Configuration
	if ($LASTEXITCODE -ne 0) {
		throw "dotnet build failed with exit code $LASTEXITCODE."
	}

	Write-Host "Build succeeded." -ForegroundColor Green
}
finally {
	Pop-Location
}
