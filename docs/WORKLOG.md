# Work Log

Development history, oldest first. Records what was built, why, and what was learned.

## Decisions
- Language: C# on .NET 8.
- Wheel input: DirectInput via `Vortice.DirectInput`.
- Output: virtual Xbox 360 controller via ViGEmBus and `Nefarius.ViGEm.Client`.
- Settings: JSON profile (`profile.json`), created by a calibration wizard.
- UI: console commands first, then a WinForms tuning window.

## Log

### 1. Design
- Wrote `docs/DESIGN.md`: goal, scope, architecture, control mapping, tech choices, milestones, risks, testing, open questions.

### 2. Environment
- Requirements: .NET 8 SDK and the ViGEmBus driver (both installable with `winget`).

### 3. Project scaffold
- Created `src/WheelBridge` (console app) with `Vortice.DirectInput` and `Nefarius.ViGEm.Client`.
- Commands `list` (enumerate DirectInput game controllers) and `watch [index]` (live axes, POV, buttons).

### 4. Calibration wizard and virtual controller output
- `Pad.cs`: opens all DirectInput game controllers and reads 8 axes, 128 buttons, POV0. Skips Xbox 360 devices so it does not read its own output.
- `Profile.cs`: profile model (steering/throttle/brake bindings, button bindings, pedal mode, deadzone, curve, D-pad device).
- `Mapper.cs`: pure conversion functions for steering, pedals, D-pad, and Xbox value ranges.
- `Calibrator.cs`: wizard that detects axes by watching which one moves (center, full left, full right, throttle, brake, then buttons).
- `Runner.cs`: main loop (about 2 ms tick, 1 ms timer resolution) that writes to the virtual pad.
- Default mapping: steering to left stick X, throttle to right trigger, brake to left trigger. `PedalMode: LeftStickY` combines pedals on one stick axis.
- Fixed a crash when console output is redirected.

### 5. Launcher scripts
- Added `calibrate.ps1`, `run.ps1`, `watch.ps1` at the repo root, so commands work without changing into `src\WheelBridge`.

### 6. First calibration (V900GEN2)
- Steering: axis X, center 32767, full left 0, full right 65535.
- Foot pedals: throttle on Z, brake on RZ (0 to 65535).
- Buttons 0 to 3 mapped to A, B, X, Y. D-pad from the wheel's POV hat.
- Confirmed working in game with steering on left stick X and pedals on the triggers.

### 7. Paddles as throttle and brake
- Goal: use the wheel's paddles (right = accelerate, left = brake) instead of the foot pedals.
- `PedalBinding` gained an optional `Button` field for digital inputs. `ButtonPedalRampSeconds` smooths digital inputs.
- New command `calibrate-paddles` rebinds only throttle and brake and backs up the previous profile.

### 8. Paddle diagnosis
- The first paddle calibration bound both paddles to the same axis.
- Added `capture` (`Capture.cs`, `capture.ps1`, `capture.bat`): timed phases that record min/max of every axis and the pressed buttons to `paddle-capture.txt`.
- Findings on V900GEN2: the paddles are digital buttons (right = 14, left = 13) and no axis moves.
- Root cause: DirectInput reports 32767 on every axis until the device sends its first report, then the real resting value. The wizard saw that jump and treated it as paddle movement.
- Fix: `calibrate-paddles` checks for a newly pressed button before checking axes.

### 9. Steering sensitivity
- Problem: the vehicle turned too little for the amount of wheel rotation, because full stick required full wheel lock.
- Added `SteeringRange`: the fraction of center-to-full-lock travel that gives full stick. Applied before deadzone and curve.
- Console `run` keys: `]` more sensitive, `[` less sensitive, `S` save.

### 10. Tuning GUI
- Project targets `net8.0-windows` with WinForms. `gui` command opens `MainForm.cs` and hides the console window.
- Window: Start/Stop, status, live bars (steering, throttle, brake), sliders for steering range, deadzone, response curve, and paddle timing. Changes apply immediately and save to `profile.json`.
- `Runner.Run` takes a cancellation token, a `LiveState` for display, a log callback, and a console flag, so the console and GUI share the same loop.
- The app is published once to `app\`. `WheelBridge.bat` launches it and `rebuild.bat` republishes after code changes.
- Fixed clipped labels on high-DPI displays by using an auto-size grid with sizes scaled by `DeviceDpi / 96`.

### 11. Gradual paddle throttle/brake
- Digital paddles can only be pressed or released, so a gradient has to come from time. Hold to climb, release to fall.
- `ButtonPedalRampSeconds` (press time) and `ButtonPedalReleaseSeconds` (release time), each 0 to 3 s in the GUI.
- Pressure-based control needs an analog input, such as the foot pedals or a wheel mode that reports the paddles as axes.

### 12. Repository preparation
- `.gitignore` excludes build output, personal `profile.json`, backups, and diagnostic captures.
- `.gitattributes` keeps CRLF for `.cs`, `.csproj`, `.bat`, `.ps1`.
- `profiles/V900GEN2.example.json`: tuned example profile.
- `README.md`: requirements, quick start, mapping, settings, scripts, troubleshooting, anti-cheat note.
