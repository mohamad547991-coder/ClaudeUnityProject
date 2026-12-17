$ErrorActionPreference = 'Stop'
$pidFile = Join-Path $PSScriptRoot '.local\server.pid'
if (!(Test-Path -LiteralPath $pidFile)) { Write-Host 'No saved voice server process was found.'; exit 0 }
$voiceProcessId = 0
if (![int]::TryParse(([IO.File]::ReadAllText($pidFile)).Trim(), [ref]$voiceProcessId)) { throw 'The saved process number is invalid.' }
$voiceProcess = Get-CimInstance Win32_Process -Filter "ProcessId = $voiceProcessId" -ErrorAction SilentlyContinue
$expectedScript = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'voice_server.py'))
if (!$voiceProcess) { Write-Host 'The voice service has already stopped.'; exit 0 }
if (!$voiceProcess.CommandLine -or $voiceProcess.CommandLine.IndexOf($expectedScript, [StringComparison]::OrdinalIgnoreCase) -lt 0) {
    throw 'The saved process now belongs to another program. It was not stopped.'
}
Stop-Process -Id $voiceProcessId
Write-Host 'The voice service has stopped.'
