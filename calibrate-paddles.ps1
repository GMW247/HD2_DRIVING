$env:Path += ";C:\Program Files\dotnet"
dotnet run --project "$PSScriptRoot\src\WheelBridge" -- calibrate-paddles
