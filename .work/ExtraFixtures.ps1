Add-Type -AssemblyName System.Speech
$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
$voice = $synth.GetInstalledVoices() | Where-Object { $_.VoiceInfo.Name -eq 'Microsoft Zira Desktop' } | Select-Object -First 1
if ($voice) { $synth.SelectVoice($voice.VoiceInfo.Name) }
$format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
$questions = [ordered]@{ feelings='How do you feel?'; water='Do you need water?'; break='Do you want a break?'; greeting='Can you hear me?'; repeat='Say that again.' }
$directory = Join-Path (Get-Location) '.work/ExtraVoiceFixtures'
New-Item -ItemType Directory -Path $directory -Force | Out-Null
foreach ($entry in $questions.GetEnumerator()) {
    $synth.SetOutputToWaveFile((Join-Path $directory ($entry.Key + '.wav')), $format)
    $synth.Speak($entry.Value)
    $synth.SetOutputToNull()
}
$synth.Dispose()
Write-Output 'Five independent speech fixtures generated.'
