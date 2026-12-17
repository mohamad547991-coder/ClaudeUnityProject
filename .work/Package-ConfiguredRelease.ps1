$ErrorActionPreference = 'Stop'
$voiceRoot = Join-Path (Split-Path $PSScriptRoot -Parent) 'VoiceServer'
$previousKey = $env:OPENAI_API_KEY
$credential = ConvertTo-SecureString ([IO.File]::ReadAllText((Join-Path $voiceRoot '.local/openai-key.dpapi')).Trim())
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($credential)
try {
    $env:OPENAI_API_KEY = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    & (Join-Path $voiceRoot '.venv/Scripts/python.exe') (Join-Path $PSScriptRoot 'Package-Arabic-Release.py')
    $packageExit = $LASTEXITCODE
} finally {
    $env:OPENAI_API_KEY = $previousKey
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    $credential.Dispose()
}
exit $packageExit
