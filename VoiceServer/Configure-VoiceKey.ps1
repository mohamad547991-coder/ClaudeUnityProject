$ErrorActionPreference = 'Stop'
$localFolder = Join-Path $PSScriptRoot '.local'
$credentialPath = Join-Path $localFolder 'openai-key.dpapi'
$secureKey = Read-Host 'OpenAI API key (hidden; encrypted for this Windows account)' -AsSecureString
try {
    if ($secureKey.Length -eq 0) { throw 'No key entered. The existing credential was not changed.' }
    $ciphertext = ConvertFrom-SecureString $secureKey
    New-Item -ItemType Directory -Force -Path $localFolder | Out-Null
    [IO.File]::WriteAllText($credentialPath, $ciphertext, [Text.Encoding]::ASCII)
    Write-Host 'The key is saved encrypted for this Windows account on this computer.'
    Write-Host 'Restart the voice service to use it. The key is excluded from transfer packages.'
} finally { $secureKey.Dispose() }
