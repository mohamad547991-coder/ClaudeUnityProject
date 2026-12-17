param(
    [string]$LinesPath = 'Assets/Resources/Dialogue/lines.json',
    [string]$OutputDirectory = '.work/ArabicVoiceSetup/WindowsFallback',
    [string]$VoiceName = 'Microsoft Naayf'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech
$linesFile = (Resolve-Path -LiteralPath $LinesPath).Path
$linesDocument = Get-Content -LiteralPath $linesFile -Raw -Encoding UTF8 | ConvertFrom-Json
if (-not $linesDocument.lines -or $linesDocument.lines.Count -eq 0) {
    throw 'The dialogue JSON must contain a non-empty lines array.'
}
if (-not ($linesDocument.lines | Where-Object { $_.text -match '[\u0600-\u06ff]' })) {
    throw 'The dialogue file does not contain Arabic text. Refusing to replace voice clips with the wrong language.'
}

$outputPath = if ([IO.Path]::IsPathRooted($OutputDirectory)) { [IO.Path]::GetFullPath($OutputDirectory) } else { [IO.Path]::GetFullPath((Join-Path (Get-Location) $OutputDirectory)) }
New-Item -ItemType Directory -Path $outputPath -Force | Out-Null
$voiceSynth = New-Object System.Speech.Synthesis.SpeechSynthesizer
$generated = @()
try {
    $installedVoice = $voiceSynth.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Name -eq $VoiceName } | Select-Object -First 1
    if (-not $installedVoice) {
        throw "The installed Arabic Windows voice '$VoiceName' was not found. Install Arabic (Saudi Arabia) speech in Windows, or pass -VoiceName for another installed Arabic voice."
    }
    if (-not $installedVoice.VoiceInfo.Culture.Name.StartsWith('ar')) {
        throw "'$VoiceName' is not an Arabic voice."
    }
    $voiceSynth.SelectVoice($VoiceName)
    $voiceSynth.Volume = 100
    $format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(22050, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
    foreach ($line in $linesDocument.lines) {
        if ($line.id -notmatch '^[a-z][a-z0-9_]*$') {
            throw "Unsafe or unsupported dialogue clip ID: $($line.id)"
        }
        if ([string]::IsNullOrWhiteSpace($line.text)) {
            throw "Dialogue clip '$($line.id)' has no text."
        }
        $spokenText = if ($line.PSObject.Properties.Name -contains 'speech' -and -not [string]::IsNullOrWhiteSpace($line.speech)) { [string]$line.speech } else { [string]$line.text }
        # Keep the fictional names consistent with Arabic pronunciation.
        $spokenText = $spokenText.Replace('إلياس كورفين', 'إِلْيَاس كُورْفِين').Replace('فوس', 'فُوس')
        $escapedText = [System.Security.SecurityElement]::Escape($spokenText)
        $rate = '-3%'
        $pitch = '-2%'
        if ($line.id -match '^(distress|welfare_hurt|fear|feelings_distressed)') { $rate = '-8%'; $pitch = '+2%' }
        elseif ($line.id -match '^(calm|thank|greeting)') { $rate = '-6%'; $pitch = '-3%' }
        $ssml = '<speak version="1.0" xmlns="http://www.w3.org/2001/10/synthesis" xml:lang="ar-SA"><prosody rate="' + $rate + '" pitch="' + $pitch + '">' + $escapedText + '</prosody><break time="120ms"/></speak>'
        $clipPath = Join-Path $outputPath ($line.id + '.wav')
        $voiceSynth.SetOutputToWaveFile($clipPath, $format)
        $voiceSynth.SpeakSsml($ssml)
        $voiceSynth.SetOutputToNull()
        $generated += [pscustomobject]@{ id = $line.id; bytes = (Get-Item -LiteralPath $clipPath).Length; text = $line.text; voice = $VoiceName; sha256 = (Get-FileHash -LiteralPath $clipPath -Algorithm SHA256).Hash.ToLowerInvariant() }
        Write-Output "Generated Arabic clip: $($line.id)"
    }
}
finally {
    $voiceSynth.Dispose()
}

$manifestPath = Join-Path $outputPath 'voice-manifest.json'
@{ engine = 'Windows System.Speech'; voice = $VoiceName; locale = 'ar-SA'; sampleRate = 22050; channels = 1; bits = 16; input = $linesFile; syntheticVoice = $true; clips = $generated } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
Write-Output "Generated $($generated.Count) Arabic fallback clips in $outputPath"
