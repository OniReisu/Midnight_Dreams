$ErrorActionPreference = 'Stop'
$taskName = 'NachtuaCore - Sync installed core'
$folder = Join-Path $env:LOCALAPPDATA 'NachtuaCoreSync'
$script = Join-Path $folder 'sync.py'
$python = (Get-Command pythonw.exe -CommandType Application | Select-Object -First 1).Source
if (!(Test-Path -LiteralPath $script)) { throw 'Install sync.py first.' }
$arguments = '-I -B "' + $script + '"'
$account = [Security.Principal.WindowsIdentity]::GetCurrent().Name
$old = Get-ScheduledTask -TaskName $taskName -TaskPath '\' -ErrorAction SilentlyContinue
if ($old -and $old.Actions.Arguments -ne $arguments) { throw 'Another task already uses this name.' }
$action = New-ScheduledTaskAction -Execute $python -Argument $arguments -WorkingDirectory $folder
$principal = New-ScheduledTaskPrincipal -UserId $account -LogonType Interactive -RunLevel Limited
$trigger = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(2) -RepetitionInterval (New-TimeSpan -Minutes 2)
$login = New-ScheduledTaskTrigger -AtLogOn -User $account
$settings = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes 8) -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
Register-ScheduledTask -TaskName $taskName -Action $action -Principal $principal -Trigger @($trigger,$login) -Settings $settings -Description 'Merge local Skua core updates into NachtuaCore after validation. No network requests or client restarts.' -Force | Select-Object TaskName,State
Start-ScheduledTask -TaskName $taskName
Start-Sleep -Seconds 3
Get-ScheduledTaskInfo -TaskName $taskName | Select-Object LastRunTime,LastTaskResult,NextRunTime
