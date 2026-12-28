param(
    [switch]$SelfTest,
    [switch]$LoadCheck,
    [string]$Backup = "$env:APPDATA\VibeSkua\Backups\Scripts-before-archive-skill-scanner-20261210-115252",
    [string]$Ownership = "$env:APPDATA\VibeSkua\options\ClassOwnership.json",
    [string]$Assemblies = $(if (Test-Path "$env:LOCALAPPDATA\Nachtua\current\Nachtua.Manager.exe") { "$env:LOCALAPPDATA\Nachtua\current\Assemblies" } else { "$env:LOCALAPPDATA\VibeSkua\current\Assemblies" }),
    [string]$Sdk = "$env:LOCALAPPDATA\Nachtua-dotnet"
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$dotnet = Join-Path $Sdk 'dotnet.exe'
$settings = @('DOTNET_CLI_TELEMETRY_OPTOUT','DOTNET_CLI_HOME','DOTNET_PROCESSOR_COUNT','DOTNET_NOLOGO','DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE')
$old = @{}
foreach ($key in $settings) { $old[$key] = [Environment]::GetEnvironmentVariable($key) }
try {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_NOLOGO = '1'
    $env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
    $env:DOTNET_CLI_HOME = "$PSScriptRoot/obj/home"
    $env:DOTNET_PROCESSOR_COUNT = '2'
    & $dotnet build "$PSScriptRoot/Offline.csproj" --disable-build-servers -v:q -p:ImportDirectoryBuildProps=false -p:ImportDirectoryBuildTargets=false -p:ManagePackageVersionsCentrally=false
    if ($LASTEXITCODE -ne 0) {throw 'Offline harness failed to build'}
    if ($LoadCheck -and $SelfTest) {throw 'Use either -LoadCheck or -SelfTest.'}
    $mode = if ($LoadCheck) {'load'} elseif ($SelfTest) {'controls'} else {'audit'}
    & $dotnet "$PSScriptRoot/bin/Debug/net10.0/Offline.dll" $root $Backup $Ownership $Assemblies $Sdk $mode
    if ($LASTEXITCODE -ne 0) {throw "Offline checks failed ($LASTEXITCODE)"}
} finally {
    foreach ($key in $settings) { [Environment]::SetEnvironmentVariable($key,$old[$key]) }
}
