param([string]$Check = "$PSScriptRoot/Run.ps1")
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $Check)) {throw 'Missing offline runner'}
& $Check -SelfTest
if ($LASTEXITCODE -ne 0) {throw "Harness negative controls failed ($LASTEXITCODE)"}
