# Design: Wheel-to-Gamepad Translator for Helldivers 2

Status: v0.4 (M1-M3 working, basic tuning GUI added, see WORKLOG)
Work log: see [WORKLOG.md](WORKLOG.md)

## 1. Goal

Let a player drive vehicles in Helldivers 2 with a racing wheel and pedals. A background program reads the wheel and presents a virtual Xbox controller to the game. The game sees a normal gamepad, so no game files or memory are touched.

## 2. Scope

Current focus: C# and a working input translation, with a small tuning window. Installer and polish (M5) are deferred.

In scope:
- Read steering, throttle, brake, clutch (optional), buttons, shifters, and D-pad from a physical wheel.
- Emit a virtual XInput (Xbox 360) controller.
- Configurable mapping, deadzones, curves, and steering range.
- Per-profile settings saved to a file.
- Simple UI or tray app to start/stop, pick a profile, and show live input.

Out of scope (for now):
- Force feedback (the game provides none for vehicles through a gamepad).
- Modifying game files, injecting into the game process, or reading its memory.
- Mouse/keyboard emulation.
- Automatic switching on entering a vehicle (possible later, see section 9).

## 3. Assumptions (to confirm)

1. Windows 10/11 PC.
2. Developed and tested on a `V900GEN2` wheel. Design assumes any DirectInput/HID wheel (Logitech, Thrustmaster, Fanatec, etc.).
3. The game is played with the Xbox/XInput controller scheme on Steam.
4. The user will install a virtual gamepad driver.

## 4. Key facts the design depends on

- Helldivers 2 reads gamepads through XInput-style input. A wheel is not an XInput device, so the game won't use it directly. This is the reason for the translator.
- Vehicle controls on gamepad (which stick/trigger steers, accelerates, brakes, fires, exits) must be checked in-game. See open question Q2. The mapping in section 6 is a placeholder until then.
- Anti-cheat: Helldivers 2 uses GameGuard (nProtect). Virtual input drivers and overlays can trigger flags in some games. This project avoids injecting into the game, but the risk of a virtual driver being flagged is not zero. Must be tested and disclosed to users. See R1.

## 5. Architecture

```
 [Wheel/Pedals] --HID/DirectInput--> [Input Reader]
                                          |
                                   raw axes/buttons
                                          v
                                  [Mapping Engine]  <-- profile (JSON/TOML)
                          (calibration, deadzone, curve, combine axes)
                                          |
                                   gamepad state
                                          v
                                  [Virtual Pad Output] --ViGEm--> [Virtual Xbox 360 pad] --> Helldivers 2
                                          ^
                              [UI / Tray / CLI] (status, profile select, calibration)
```

Components:

| Component | Responsibility |
|---|---|
| Input Reader | Enumerate devices, poll the wheel at 250-1000 Hz, normalize raw values to -1..1 or 0..1. |
| Mapping Engine | Apply calibration, steering range, deadzone, response curve, pedal combining. Produce a gamepad report. Pure logic, no I/O, unit-testable. |
| Virtual Pad Output | Create the virtual controller and submit reports. |
| Profile Store | Load/save profiles. |
| UI / CLI | Select device and profile, calibrate, show live values, start/stop. |

Data flow runs on one fixed-rate loop (target 250 Hz or higher): poll, map, submit. Target added latency under 5 ms.

## 6. Control mapping (placeholder, verify in game)

| Wheel input | Gamepad output | Notes |
|---|---|---|
| Steering angle | Left stick X | Configurable lock-to-lock (e.g. 900 to 270 deg), center deadzone, curve. |
| Throttle pedal | Right trigger or left stick Y up | Depends on how vehicles read input. |
| Brake pedal | Left trigger or left stick Y down | Same. |
| Clutch pedal | Unassigned or a button | Optional. |
| Paddle shifters | Bumpers or face buttons | Free to remap. |
| Wheel face buttons | Any gamepad button | Enter/exit vehicle, stratagem menu, etc. |
| Wheel D-pad | D-pad | Stratagem input. |

Special concern: if the game maps both throttle and brake to one stick axis, the engine must combine two pedals into one axis (`throttle - brake`). Needs a per-profile "combine" option.

## 7. Technology choices

Proposed, open to change:

| Concern | Proposal | Alternatives |
|---|---|---|
| Language | C# on .NET 8 | Python (faster to prototype, `vgamepad` + `pygame`), Rust |
| Wheel input | SDL2 (via SDL2-CS) or DirectInput | `Windows.Gaming.Input.RacingWheel`, raw HID |
| Virtual pad | ViGEmBus + `Nefarius.ViGEm.Client` | vJoy (not XInput, so the game won't see it as a standard pad), other drivers |
| Config | JSON | TOML |
| UI | WPF or WinForms tray app, plus CLI | Console only for MVP |

Note: ViGEmBus is no longer actively developed (retired by its author in 2023) but still works on current Windows. Check current status before committing, and note the maintenance risk.

## 8. Milestones

1. **M0 Research.** Confirm wheel model, in-game vehicle controls, ViGEm status. Decide language.
2. **M1 Proof of concept.** Console app: read wheel, print values. Create virtual pad, test with a gamepad tester.
3. **M2 Passthrough.** Steering to left stick X, pedals to triggers. Test in Helldivers 2 vehicle.
4. **M3 Mapping engine.** Calibration, deadzone, curves, combining, button mapping, JSON profiles, unit tests.
5. **M4 UI.** Device picker, live view, calibration wizard, profile switching.
6. **M5 Polish.** Hotkey toggle, hide the physical wheel from the game if it conflicts (see R2), installer or README, anti-cheat testing notes.

## 9. Possible later features

- Auto-enable profile when the Helldivers 2 window is focused.
- Separate profile for on-foot play (wheel buttons only) versus driving.
- Speed-sensitive steering reduction.

## 10. Risks

| ID | Risk | Mitigation |
|---|---|---|
| R1 | Anti-cheat flags the virtual driver. | Use only an external virtual pad, no injection. Test on a throwaway or low-risk account first. Document the risk. |
| R2 | The game reads both the real wheel and the virtual pad and gets conflicting input. | Hide the physical device from the game (HidHide) or run the game with the wheel's own input ignored. |
| R3 | Game vehicle controls on gamepad don't allow smooth analog steering or throttle. | Verify in M0. If digital only, add threshold/pulse emulation. |
| R4 | ViGEmBus is unmaintained. | Pin a known good version. Keep output behind an interface so another backend can be swapped in. |
| R5 | Wheel axis quirks (combined pedals axis, inverted axes, 16-bit versus 10-bit). | Per-device calibration and inversion options. |

## 11. Testing

- Unit tests for the Mapping Engine (pure function of input state and profile).
- Manual test with a gamepad tester (e.g. Windows "Set up USB game controllers" or a browser gamepad tester) for the virtual pad.
- In-game test on a vehicle, checking steering linearity, full-lock, pedal response, and button mapping.
- Latency check: compare physical input timestamp to virtual report submission.

## 12. Open questions

- Q1. (Answered) Tested wheel: V900GEN2. Paddles are digital buttons (13 = left, 14 = right).
- Q2. In Helldivers 2 on a gamepad, which inputs control vehicle steering, throttle, brake, and exit? (We will verify in game.)
- Q3. (Answered) C#.
- Q4. (Answered) Console app plus config file, then a WinForms tuning window.
- Q5. (Answered) Shared as an open repository.
