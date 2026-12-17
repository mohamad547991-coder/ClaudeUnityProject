@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-VoiceServer.ps1" -ConfigureQuest
if errorlevel 1 echo The service could not be started. Follow the message above.
pause
