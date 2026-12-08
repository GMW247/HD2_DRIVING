$env:Path += ";C:\Program Files\dotnet"
dotnet run --project "$PSScriptRoot\src\WheelBridge" -- watch $args
