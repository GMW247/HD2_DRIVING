# WheelBridge

Drive Helldivers 2 vehicles with a racing wheel. WheelBridge reads your wheel through DirectInput and presents it to the game as a virtual Xbox 360 controller. It does not modify game files or touch the game process.

Status: personal project, tested on one wheel (`V900GEN2`). Other DirectInput wheels should work after calibration.

## Requirements

- Windows 10 or 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (`winget install Microsoft.DotNet.SDK.8`)
- [ViGEmBus driver](https://github.com/nefarius/ViGEmBus/releases) (`winget install ViGEm.ViGEmBus`)

## Quick start

1. Plug in the wheel.
2. Create your profile (one time). From the repo folder in PowerShell:
   ```powershell
   Set-ExecutionPolicy -Scope Process Bypass
   .\calibrate.ps1
   ```
   Follow the prompts: center, full left, full right, throttle, brake, then buttons. This writes `profile.json`.
   If your wheel has digital paddles you want for throttle/brake, also run `.\calibrate-paddles.ps1` (right = throttle, left = brake).
   If you have a `V900GEN2`, you can instead copy `profiles\V900GEN2.example.json` to `profile.json`.
3. Double-click `WheelBridge.bat`. The window opens and the virtual controller starts. The first launch builds the app into `app\`.
4. Start Helldivers 2 and drive. Adjust the sliders while playing. Changes apply immediately and are saved to `profile.json`.

## Default mapping

| Wheel | Xbox controller |
|---|---|
| Steering | Left stick X |
| Throttle (pedal or right paddle) | Right trigger |
| Brake (pedal or left paddle) | Left trigger |
| Wheel buttons | A, B, X, Y, etc. (chosen during calibration) |
| Wheel hat | D-pad |

Set `"PedalMode": "LeftStickY"` in `profile.json` to put throttle minus brake on left stick Y instead of the triggers.

## Settings (window sliders / `profile.json`)

| Setting | Meaning |
|---|---|
| Wheel turn for full lock (`SteeringRange`) | Fraction of wheel travel that gives full stick. Lower = less turning needed. |
| Center deadzone (`SteeringDeadzone`) | Wheel movement near center that is ignored. |
| Response curve (`SteeringCurve`) | 1.0 = linear. Higher = gentler near center. |
| Press time (`ButtonPedalRampSeconds`) | Digital paddles only: seconds to reach full while held. 0 = instant. |
| Release time (`ButtonPedalReleaseSeconds`) | Digital paddles only: seconds to fall to zero after release. |

## Scripts

| File | What it does |
|---|---|
| `WheelBridge.bat` | Opens the GUI (builds `app\` on first run). |
| `rebuild.bat` | Rebuilds `app\` after code changes. Close the GUI first. |
| `calibrate.ps1` | Full calibration wizard. Writes `profile.json`. |
| `calibrate-paddles.ps1` | Rebinds throttle/brake to wheel paddles. Keeps the rest of the profile. |
| `run.ps1` / `run.bat` | Console version of the bridge. `[` / `]` adjust steering, `S` saves. |
| `watch.ps1 <index>` | Shows live raw values for a device. |
| `capture.bat` / `capture.ps1` | Timed capture of all axes and buttons to `paddle-capture.txt`, for troubleshooting. |

Command line (from `src\WheelBridge`): `dotnet run -- list | watch [i] | calibrate | calibrate-paddles | capture | run | gui`.

## Troubleshooting

- **Game ignores the wheel:** check `joy.cpl` for "Xbox 360 Controller for Windows" while WheelBridge is running. If it is missing, ViGEmBus is not installed.
- **Game reacts to both the real wheel and the virtual pad:** hide the real wheel from the game with [HidHide](https://github.com/nefarius/HidHide).
- **`rebuild.bat` fails with "file is locked":** close the WheelBridge window first.
- **Paddles are on/off:** many wheels report paddles as buttons only. Pressure control needs analog pedals or an analog paddle mode.

## Anti-cheat note

Helldivers 2 uses anti-cheat. WheelBridge uses a standard virtual controller driver and does not inject into the game, but no guarantee is made that it will never be flagged. Use at your own risk.

## Project layout

```
src/WheelBridge/   C# source (.NET 8, WinForms)
profiles/          Example profiles
docs/DESIGN.md     Design document
docs/WORKLOG.md    Development log
```

## Credits

- [ViGEmBus](https://github.com/nefarius/ViGEmBus) and [Nefarius.ViGEm.Client](https://github.com/nefarius/ViGEm.NET) by Nefarius
- [Vortice.DirectInput](https://github.com/amerkoleci/Vortice.Windows)

## License

MIT. See [LICENSE](LICENSE).
