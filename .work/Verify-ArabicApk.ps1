$ErrorActionPreference='Stop'
$editorAndroid='C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Data/PlaybackEngines/AndroidPlayer'
$verifyJava=Join-Path $editorAndroid 'OpenJDK/bin/java.exe'
$signatureTool=Join-Path $editorAndroid 'SDK/build-tools/36.0.0/lib/apksigner.jar'
$verifyAapt=Join-Path $editorAndroid 'SDK/build-tools/36.0.0/aapt.exe'
$verifyApk=(Resolve-Path -LiteralPath 'Builds/SecurityInvestigation_Quest3S.apk').Path
$signatureOutput=& $verifyJava -jar $signatureTool verify --verbose $verifyApk 2>&1
if($LASTEXITCODE -ne 0) {throw 'APK signature validation failed'}
$badgingOutput=& $verifyAapt dump badging $verifyApk 2>&1
if($LASTEXITCODE -ne 0) {throw 'APK metadata validation failed'}
$manifestOutput=& $verifyAapt dump xmltree $verifyApk AndroidManifest.xml 2>&1
if($LASTEXITCODE -ne 0) {throw 'APK manifest validation failed'}
$allVerified=@($signatureOutput)+@($badgingOutput)+@($manifestOutput)
$allVerified | Set-Content -LiteralPath '.work/ArabicAPKVerification.txt' -Encoding utf8
$signatureOutput | Select-Object -First 7
$badgingOutput | Where-Object {$_ -match '^package:|^sdkVersion:|^targetSdkVersion:|RECORD_AUDIO|INTERNET|^native-code:'}
$manifestOutput | Where-Object {$_ -match 'quest3s|usesCleartextTraffic'}
