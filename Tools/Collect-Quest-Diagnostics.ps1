param([string]$AdbPath = '', [string]$Serial = '')
$ErrorActionPreference = 'Stop'
if (!$AdbPath) {
    $adbCommand = Get-Command adb -ErrorAction SilentlyContinue
    if ($adbCommand) { $AdbPath = $adbCommand.Source }
    else {
        $candidates = @(
            (Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe'),
            (Join-Path $env:USERPROFILE 'AndroidSDK-Quest\platform-tools\adb.exe'),
            'C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe'
        )
        $AdbPath = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    }
}
if (!$AdbPath -or !(Test-Path -LiteralPath $AdbPath)) { throw 'ADB not found. Pass -AdbPath with the full adb.exe path.' }
$devices = @(& $AdbPath devices)
if ($LASTEXITCODE -ne 0) { throw 'Could not list devices.' }
$ready = @($devices | Where-Object { $_ -match '^\S+\s+device$' } | ForEach-Object { ($_ -split '\s+')[0] })
if (!$Serial) {
    if ($ready.Count -ne 1) { throw 'Connect one headset and accept USB debugging. With multiple devices, pass -Serial.' }
    $Serial = $ready[0]
}
if ($Serial -notin $ready) { throw 'The selected headset is not connected and authorized.' }
$app = 'com.curatorstudy.vanishing'
$appPidText = (@(& $AdbPath -s $Serial shell pidof $app) -join '').Trim()
if ($appPidText -notmatch '^\d+$') { throw 'Open Security Investigation VR on the headset, reproduce the issue, then run this helper while the app is still running.' }
$stamp = [DateTime]::UtcNow.ToString('yyyyMMdd_HHmmss',[Globalization.CultureInfo]::InvariantCulture)
$output = Join-Path $PSScriptRoot ('Diagnostics\' + $stamp)
New-Item -ItemType Directory -Path $output -Force | Out-Null
& $AdbPath -s $Serial logcat -d --pid=$appPidText -v threadtime | Set-Content -LiteralPath (Join-Path $output 'AppLog.txt') -Encoding UTF8
if ($LASTEXITCODE -ne 0) { throw 'Could not read application log.' }
& $AdbPath -s $Serial shell dumpsys package $app | Select-String -Pattern 'versionCode=|versionName=|RECORD_AUDIO|granted=' | ForEach-Object { $_.Line } | Set-Content -LiteralPath (Join-Path $output 'AppPermissions.txt') -Encoding UTF8
$model = @(& $AdbPath -s $Serial shell getprop ro.product.model) -join ''
$android = @(& $AdbPath -s $Serial shell getprop ro.build.version.release) -join ''
@("UTC: $stamp", "Model: $model", "Android: $android", "Application: $app", 'No new audio recording was made. Logs were read only for the running application process.') | Set-Content -LiteralPath (Join-Path $output 'Device.txt') -Encoding UTF8
Write-Host ('Saved application diagnostics: ' + $output) -ForegroundColor Green
