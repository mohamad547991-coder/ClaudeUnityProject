param(
    [int]$Port=8787,
    [string]$Endpoint,
    [string]$TokenFile,
    [string]$AdbPath,
    [string]$Serial,
    [switch]$Usb
)
$ErrorActionPreference='Stop'
if (!$TokenFile) { $TokenFile=Join-Path (Split-Path $PSScriptRoot -Parent) 'VoiceServer\.local\client-token.txt' }
if (!(Test-Path -LiteralPath $TokenFile)) { throw 'Start the voice service first, then reconnect the headset.' }
$pairToken=[IO.File]::ReadAllText((Resolve-Path -LiteralPath $TokenFile).Path).Trim()
if ($pairToken.Length -lt 16 -or $pairToken.Length -gt 256 -or $pairToken.Contains("`n") -or $pairToken.Contains("`r")) { throw 'Invalid pairing token. Restart voice service setup.' }
if ($Port -lt 1 -or $Port -gt 65535) { throw 'Invalid port.' }
if (!$AdbPath) {
    $adbCandidates=@((Join-Path $env:USERPROFILE 'AndroidSDK-Quest\platform-tools\adb.exe'),(Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe'),'C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe')
    $adbCommand=Get-Command adb.exe -ErrorAction SilentlyContinue
    if ($adbCommand) { $adbCandidates+= $adbCommand.Source }
    $AdbPath=$adbCandidates | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
}
if (!$AdbPath -or !(Test-Path -LiteralPath $AdbPath)) { throw 'Install Meta Quest Developer Hub or Android platform-tools, then pass -AdbPath.' }
$connectedDevices=@(& $AdbPath devices | Where-Object {$_ -match '^\S+\s+device$'} | ForEach-Object {($_ -split '\s+')[0]})
if (!$connectedDevices.Count) { throw 'Connect Quest by USB, enable Developer Mode, and accept USB debugging inside the headset.' }
if (!$Serial) {
    if ($connectedDevices.Count -eq 1) { $Serial=$connectedDevices[0] }
    else { $connectedDevices | ForEach-Object {Write-Host $_};$Serial=Read-Host 'Choose a headset serial from the list above' }
}
if ($Serial -notin $connectedDevices) { throw 'The selected headset is not connected or authorized.' }
$installedPackage=& $AdbPath -s $Serial shell pm path com.curatorstudy.vanishing
if ($LASTEXITCODE -ne 0 -or !($installedPackage -match '^package:')) { throw 'Install the new Quest APK and launch it once before connecting voice.' }
if (!$Endpoint) {
    if ($Usb) { $Endpoint="http://127.0.0.1:$Port" }
    else {
        $lanAddress=Get-NetIPConfiguration | Where-Object {$_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up'} | ForEach-Object {$_.IPv4Address.IPAddress} | Where-Object {$_ -match '^(10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.)'} | Select-Object -First 1
        if (!$lanAddress) { throw 'Join a private Wi-Fi network, or run with -Usb while the USB cable stays connected.' }
        $Endpoint="http://${lanAddress}:$Port"
    }
}
$voiceUri=$null
if (![Uri]::TryCreate($Endpoint,[UriKind]::Absolute,[ref]$voiceUri) -or $voiceUri.UserInfo -or $voiceUri.Query -or $voiceUri.Fragment) { throw 'Invalid voice server URL.' }
$parsedAddress=$null
$isPrivate=$false
if ([Net.IPAddress]::TryParse($voiceUri.Host,[ref]$parsedAddress)) {
    $octets=$parsedAddress.GetAddressBytes()
    $isPrivate=[Net.IPAddress]::IsLoopback($parsedAddress) -or ($octets.Length -eq 4 -and ($octets[0] -eq 10 -or ($octets[0] -eq 192 -and $octets[1] -eq 168) -or ($octets[0] -eq 172 -and $octets[1] -ge 16 -and $octets[1] -le 31)))
}
if ($voiceUri.Scheme -ne 'https' -and !($voiceUri.Scheme -eq 'http' -and $isPrivate)) { throw 'Use HTTPS for an Internet server, or a private LAN HTTP address.' }
if ($Usb) {
    & $AdbPath -s $Serial reverse "tcp:$Port" "tcp:$Port"
    if ($LASTEXITCODE -ne 0) { throw 'USB audio connection could not be prepared.' }
}
$pairFolder=Join-Path (Split-Path $PSScriptRoot -Parent) 'VoiceServer\.local'
New-Item -ItemType Directory -Path $pairFolder -Force | Out-Null
$clientFile=Join-Path $pairFolder 'voice-client.json'
$clientJson=@{endpoint=$Endpoint.TrimEnd('/');token=$pairToken} | ConvertTo-Json -Compress
[IO.File]::WriteAllText($clientFile,$clientJson,(New-Object Text.UTF8Encoding($false)))
$questFolder='/sdcard/Android/data/com.curatorstudy.vanishing/files'
& $AdbPath -s $Serial shell mkdir -p $questFolder
if ($LASTEXITCODE -ne 0) { throw 'Install and launch the APK once before connecting voice.' }
& $AdbPath -s $Serial push $clientFile "$questFolder/voice-client.json" | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not copy voice settings to the headset.' }
& $AdbPath -s $Serial shell am force-stop com.curatorstudy.vanishing
if ($LASTEXITCODE -ne 0) { throw 'Could not restart the Quest app. Reopen it manually.' }
& $AdbPath -s $Serial shell monkey -p com.curatorstudy.vanishing -c android.intent.category.LAUNCHER 1 | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Voice settings copied; reopen the Quest app manually.' }
Write-Host 'Voice settings are ready. In Quest, allow microphone access and press Y to begin.'
if ($Usb) { Write-Host 'Keep the USB cable connected for this connection mode.' }
else { Write-Host 'Keep the computer running and both devices on the same private network. Allow Python through the Windows private-network firewall if prompted.' }
