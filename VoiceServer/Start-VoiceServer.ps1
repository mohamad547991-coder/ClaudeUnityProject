param(
    [int]$Port = 8787,
    [switch]$ConfigureQuest,
    [switch]$SkipDependencies
)
$ErrorActionPreference = 'Stop'
$voiceRoot = $PSScriptRoot
$localFolder = Join-Path $voiceRoot '.local'
$voicePython = Join-Path $voiceRoot '.venv\Scripts\python.exe'
$voiceScript = Join-Path $voiceRoot 'voice_server.py'
if ($Port -lt 1 -or $Port -gt 65535) { throw 'Choose a port between 1 and 65535.' }
New-Item -ItemType Directory -Force -Path $localFolder | Out-Null
if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) {
    throw "Port $Port is already in use. Stop the previous voice server or choose another port."
}
if (!(Test-Path -LiteralPath $voicePython)) {
    $systemPython = (Get-Command python.exe -ErrorAction SilentlyContinue).Source
    if (!$systemPython) { throw 'Install Python 3.10 or newer, then run this launcher again.' }
    & $systemPython -m venv (Join-Path $voiceRoot '.venv')
    if ($LASTEXITCODE -ne 0) { throw 'Could not prepare Python. Install Python 3.10 or newer.' }
}
if (!$SkipDependencies) {
    Write-Host 'Preparing the voice service...'
    & $voicePython -m pip install --disable-pip-version-check -q -r (Join-Path $voiceRoot 'requirements.txt')
    if ($LASTEXITCODE -ne 0) { throw 'Could not install the voice service. Check your Internet connection.' }
}
$previousKey = $env:OPENAI_API_KEY
$serverProcess = $null
try {
    if ([string]::IsNullOrWhiteSpace($env:OPENAI_API_KEY)) {
        $secureKey = $null
        $savedCredential = Join-Path $localFolder 'openai-key.dpapi'
        if (Test-Path -LiteralPath $savedCredential) {
            try {
                $secureKey = ConvertTo-SecureString ([IO.File]::ReadAllText($savedCredential).Trim())
                Write-Host 'Using the encrypted local credential for this Windows account.'
            } catch {
                Write-Warning 'The saved credential could not be opened on this account. Enter a key locally.'
            }
        }
        if ($null -eq $secureKey) {
            $secureKey = Read-Host 'OpenAI API key (hidden; this entry will not be saved)' -AsSecureString
        }
        $keyPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureKey)
        try { $env:OPENAI_API_KEY = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($keyPointer) }
        finally {
            [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($keyPointer)
            $secureKey.Dispose()
        }
    }
    if ([string]::IsNullOrWhiteSpace($env:OPENAI_API_KEY)) { throw 'A local OpenAI API key is required.' }
    $serverArguments = @(('"' + $voiceScript + '"'), '--port', [string]$Port)
    $serverProcess = Start-Process -FilePath $voicePython -ArgumentList $serverArguments -WorkingDirectory $voiceRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $localFolder 'startup.log') -RedirectStandardError (Join-Path $localFolder 'startup-error.log')
    $env:OPENAI_API_KEY = $previousKey
    $health = $null
    for ($attempt = 0; $attempt -lt 25; $attempt++) {
        if ($serverProcess.HasExited) { throw 'The voice service could not start. Inspect .local/startup-error.log.' }
        try {
            $health = Invoke-RestMethod -Uri "http://127.0.0.1:$Port/health" -TimeoutSec 2
            if ($health.protocol -eq 1 -and $health.ready) { break }
        } catch { }
        Start-Sleep -Milliseconds 300
    }
    if (!$health -or !$health.ready) { throw 'The voice service did not become ready. Inspect .local/startup-error.log.' }
    [IO.File]::WriteAllText((Join-Path $localFolder 'server.pid'), [string]$serverProcess.Id)
    Write-Host "Arabic voice service is running on port $Port. Keep this computer on and connected."
    Write-Host 'The voice is AI-generated. API usage is charged to your OpenAI account.'
    Write-Host 'Configuration is loaded; live access and account billing are checked on the first voice request.'
    if ($ConfigureQuest) {
        $connectScript = Join-Path (Split-Path $voiceRoot -Parent) 'Tools\Connect-Quest-Voice.ps1'
        if (Test-Path -LiteralPath $connectScript) {
            try {
                & $connectScript -Port $Port -TokenFile (Join-Path $localFolder 'client-token.txt')
            } catch {
                Write-Warning $_.Exception.Message
                Write-Host 'The voice server is still running. Connect the headset, then run Tools\Connect-Quest-Voice.ps1 again.'
            }
        } else {
            Write-Host 'Run the included Quest voice connection helper after installing the APK.'
        }
    }
} catch {
    if ($serverProcess -and !$serverProcess.HasExited) { Stop-Process -Id $serverProcess.Id -ErrorAction SilentlyContinue }
    throw
} finally {
    $env:OPENAI_API_KEY = $previousKey
}
