$ErrorActionPreference = 'Stop'
$voiceRoot = Join-Path (Split-Path $PSScriptRoot -Parent) 'VoiceServer'
Add-Type -AssemblyName System.Speech
$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
try {
    $synth.SelectVoice('Microsoft Naayf')
    $format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
    $synth.SetOutputToWaveFile((Join-Path $voiceRoot '.local/live-question.wav'), $format)
    $synth.Speak('ما اسمك وكم عمرك؟')
    $synth.SetOutputToNull()
} finally { $synth.Dispose() }
$previousKey = $env:OPENAI_API_KEY
$credential = ConvertTo-SecureString ([IO.File]::ReadAllText((Join-Path $voiceRoot '.local/openai-key.dpapi')).Trim())
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($credential)
try {
    $env:OPENAI_API_KEY = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    & (Join-Path $voiceRoot '.venv/Scripts/python.exe') (Join-Path $PSScriptRoot 'Test-LiveArabic.py')
    $testExit = $LASTEXITCODE
} finally {
    $env:OPENAI_API_KEY = $previousKey
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    $credential.Dispose()
}
exit $testExit
