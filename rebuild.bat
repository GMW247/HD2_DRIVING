@echo off
cd /d "%~dp0"
"C:\Program Files\dotnet\dotnet.exe" publish src\WheelBridge -c Release -o app
pause
