@echo off
cd /d "%~dp0"
if not exist app\WheelBridge.exe (
  echo Building WheelBridge...
  "C:\Program Files\dotnet\dotnet.exe" publish src\WheelBridge -c Release -o app
)
start "" app\WheelBridge.exe gui
