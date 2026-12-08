@echo off
cd /d "%~dp0"
set PATH=%PATH%;C:\Program Files\dotnet
dotnet run --project src\WheelBridge -- capture
echo.
pause
