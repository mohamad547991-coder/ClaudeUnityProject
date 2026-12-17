$ErrorActionPreference='Stop'
try {
    $callingThread=[Environment]::GetEnvironmentVariable('CODEX_THREAD_ID')
    if ($callingThread -ne '01a11108-8db2-77b2-9ec5-e4e60419b804') { throw 'Wrong calling thread' }
    $sessionFolder=Join-Path $env:USERPROFILE '.codex\sessions'
    $sessionPath=(& rg --files $sessionFolder | Where-Object {$_ -like ('*'+$callingThread+'.jsonl')} | Select-Object -First 1)
    if (!$sessionPath) { throw 'Calling session not found' }
    $providedKey=$null
    foreach($recordLine in Get-Content -LiteralPath $sessionPath -Tail 250 -Encoding UTF8) {
        if (!$recordLine.Contains('sk-proj-') -or !$recordLine.Contains('قم بوضع المفتاح')) { continue }
        try { $record=$recordLine | ConvertFrom-Json } catch { continue }
        $userText=$null
        if ($record.type -eq 'response_item' -and $record.payload.role -eq 'user') {
            $userText=($record.payload.content | Where-Object {$_.type -eq 'input_text' -or $_.type -eq 'text'} | ForEach-Object {$_.text}) -join "`n"
        } elseif ($record.type -eq 'event_msg' -and $record.payload.type -eq 'user_message') {
            $userText=$record.payload.message
        }
        if ($userText -and $userText.Contains('قم بوضع المفتاح')) {
            $keyMatch=[Regex]::Match($userText,'sk-proj-[A-Za-z0-9_-]{60,}')
            if ($keyMatch.Success) { $providedKey=$keyMatch.Value }
        }
    }
    if (!$providedKey) { throw 'Provided credential unavailable' }
    $credentialRoot=Join-Path (Split-Path $PSScriptRoot -Parent) 'VoiceServer\.local'
    New-Item -ItemType Directory -Path $credentialRoot -Force | Out-Null
    $credentialFile=Join-Path $credentialRoot 'openai-key.dpapi'
    $secureProvided=ConvertTo-SecureString $providedKey -AsPlainText -Force
    try {
        $ciphertext=ConvertFrom-SecureString $secureProvided
        [IO.File]::WriteAllText($credentialFile,$ciphertext,[Text.Encoding]::ASCII)
    } finally { $secureProvided.Dispose() }
    $loadedCredential=ConvertTo-SecureString ([IO.File]::ReadAllText($credentialFile).Trim())
    $credentialPointer=[Runtime.InteropServices.Marshal]::SecureStringToBSTR($loadedCredential)
    try {
        if ([Runtime.InteropServices.Marshal]::PtrToStringBSTR($credentialPointer) -cne $providedKey) { throw 'Credential round trip failed' }
    } finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($credentialPointer);$loadedCredential.Dispose() }
    $providedKey=$null;$keyMatch=$null;$userText=$null;$record=$null;$recordLine=$null
    Write-Output 'Encrypted local credential saved and verified. No credential value was printed.'
} catch {
    Write-Output 'Local credential setup could not complete. No credential value was printed.'
    exit 1
}
