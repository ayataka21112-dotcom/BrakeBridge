# BrakeBridge

If this app helped you, [☕ support development on Ko-fi](https://ko-fi.com/takasanlife)

Source code and the latest downloads: [GitHub repository](https://github.com/ayataka21112-dotcom/BrakeBridge)

A Windows tool that merges the signal from a USB side brake (handbrake) device into
**any button/trigger of a wireless Xbox controller**, and exposes both as a single
virtual Xbox 360 controller to the game.

For games like Assetto Corsa Rally that don't reliably recognize multiple input
devices at once (or don't recognize a standalone handbrake device at all), BrakeBridge
disguises "pulling the handbrake" as "pressing a specific button on the wireless
controller," so the game only ever sees one connected controller.

## How it works

```
[USB side brake] --(DirectInput)-->  ┐
                                      ├─> BrakeBridge ─(ViGEmBus)─> [Virtual Xbox 360 controller] --> Game
[Wireless Xbox controller] --(XInput)-->  ┘
```

- All inputs from the real wireless controller (sticks, d-pad, every button, triggers)
  are copied straight through to the virtual controller.
- In addition, the button (or left/right trigger) you choose is combined as
  "real controller button **OR** side brake signal." In other words, pulling the side
  brake and physically pressing that button are both treated as the same input.
- The game only ever sees **one virtual Xbox 360 controller**, so it never runs into
  problems recognizing multiple simultaneous devices.

## Requirements

1. **Windows 10 / 11 (64-bit)**
2. **[ViGEmBus driver](https://github.com/nefarius/ViGEmBus/releases)**
   The kernel driver used to create the virtual controller. Download and run the
   latest `ViGEmBusSetup_x64.msi` (requires administrator rights; a reboot afterward
   may be needed).
3. **[.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)**
   Not required if you publish a self-contained exe via `build_and_publish.ps1`.
4. A USB side brake / handbrake device (any device recognized by Windows as a
   DirectInput game controller should generally work).
5. A wireless Xbox controller (official Microsoft, or any XInput-compatible
   2.4GHz/Bluetooth controller).

## Installation

### Option A: Download and run (recommended — most people should use this)

You don't need to build anything yourself. Grab a prebuilt zip from either:

- [GitHub Releases](https://github.com/ayataka21112-dotcom/BrakeBridge/releases/latest)
  (a file like `BrakeBridge-vX.X.X-win-x64.zip`)
- [OverTake.gg listing](https://www.overtake.gg/downloads/brakebridge-free-open-source-handbrake-to-controller-bridge-for-assetto-corsa-rally.86103/)

**Steps:**

1. To get it from GitHub, either:
   - Go directly to the [Releases page](https://github.com/ayataka21112-dotcom/BrakeBridge/releases/latest) (easiest), or
   - Open the [repository homepage](https://github.com/ayataka21112-dotcom/BrakeBridge) and click the
     latest version (e.g. "BrakeBridge v1.0.0") under the **"Releases"** box on the right side of the page.
2. On the release page, scroll down to the **"Assets"** section and click the file
   named something like `BrakeBridge-vX.X.X-win-x64.zip` to download it.
   (If using OverTake.gg instead, download the attached file from the listing page.)
3. Right-click the downloaded zip → "Extract All" and unzip it anywhere (e.g. your
   Desktop).
4. **Install the ViGEmBus driver** (first time only — download
   `ViGEmBusSetup_x64.msi` from [here](https://github.com/nefarius/ViGEmBus/releases)
   and run it; requires administrator rights; a reboot afterward may be needed).
5. Double-click **`BrakeBridge.exe`** inside the extracted folder to launch it.

   - Windows SmartScreen may show a warning like "Windows protected your PC" the
     first time. This is normal for small free/open-source tools without a paid
     code-signing certificate. Click "More info", then "Run anyway". If you'd like
     to verify the app first, the full [source code is on GitHub](https://github.com/ayataka21112-dotcom/BrakeBridge).

That's it — installation is done. Continue to "Usage" below.

### Option B: Build from source (developers / optional)

For anyone who wants to modify the app or compile it themselves instead of trusting
a prebuilt binary. Most people don't need this — Option A above is enough.

This repository contains source code only (Windows-only).

**B-1: PowerShell script (recommended)**

1. Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on your
   Windows PC.
2. Right-click `scripts\build_and_publish.ps1` → "Run with PowerShell", or run the
   following from a PowerShell prompt in the `BrakeBridge` folder:

   ```powershell
   .\scripts\build_and_publish.ps1
   ```

3. `publish\BrakeBridge.exe` will be produced (a standalone executable).

**B-2: Visual Studio**

1. Open `BrakeBridge.sln` in Visual Studio 2022 (17.8+).
2. Build with configuration `Release` / `x64`.
3. `BrakeBridge\bin\Release\net8.0-windows\BrakeBridge.exe` will be produced.

## Usage

Using the `BrakeBridge.exe` you set up in "Installation" above:

1. Turn on your wireless Xbox controller and connect it to your PC.
2. Connect your side brake via USB.
3. Launch `BrakeBridge.exe` (if you haven't installed the ViGEmBus driver yet, do
   that first — see step 3 under "Installation").

4. Under "Handbrake Settings" (サイドブレーキ設定):
   - **Device**: select your side brake device (press "更新"/Refresh if it doesn't
     appear).
   - **Axis/Button**: choose `[軸]` (Axis) if the side brake is read as an analog
     pull amount, or `[ボタン]` (Button) if it's a simple on/off switch. If you're not
     sure, pull the brake and see which option makes the live "現在値" (current value)
     indicator move.
   - **Threshold**: for axis mode, the percentage of pull above which the button is
     considered "pressed" (default 50%).
   - **Invert input**: check this if the raw value decreases as you pull the brake.
   - **Current value**: shows a live bar and ON/OFF indicator so you can verify the
     device responds correctly while operating the brake.

5. Under "Controller Settings" (コントローラー設定):
   - **Real wireless controller**: usually "コントローラー1" (Controller 1).
   - **Handbrake target**: which button/axis on the virtual controller the side brake
     signal should be merged into (default: left stick click / LS). Pick a button the
     game isn't already using.

6. Click **"ブリッジを開始"** (Start Bridge).
   - If the ViGEmBus driver isn't found, an error message will appear — check the
     driver installation.

7. Optional behavior settings:
   - **Run at Windows startup**: automatically launches BrakeBridge on boot.
   - **Start minimized to tray**: starts minimized in the system tray.
   - **Auto-start bridge on launch**: starts the bridge automatically on launch.

   Enabling all three lets BrakeBridge run continuously in the background whenever
   your PC is on.

   To minimize to the tray, use the minimize button in the top-right corner, or the
   "Start minimized to tray" setting above. Closing the window with the × button fully
   exits the app.

## Assetto Corsa Rally setup

While BrakeBridge is running, Windows sees **two** Xbox controllers at once: your real
wireless controller, and the virtual Xbox 360 controller BrakeBridge creates.

In the game's control settings:

1. Open Assetto Corsa Rally's control settings screen.
2. Among the two "Xbox Controller" entries, select the one that reacts when you pull
   the side brake (i.e. BrakeBridge's virtual pad).
   - To tell them apart: operate the side brake while the game is in "waiting for
     input" mode for a binding — whichever device reacts is the virtual pad.
3. Bind the action you want (e.g. Handbrake) to the button you configured in
   BrakeBridge (e.g. Left Stick Click).
4. From then on, always use the **same virtual pad** for sticks and other buttons too
   (all real-controller input is also forwarded to the virtual pad, so normal play
   works fine using only the virtual pad).

**Tip**: the XInput slot number Windows assigns can depend on connection order. If
detection isn't working, try: ① turn on and connect the wireless controller first,
then ② launch BrakeBridge afterward.

**Important: if the game's "AUTOMATIC" device detection picks the real controller instead**

Since Windows sees both the real wireless controller and BrakeBridge's virtual
controller at the same time, a game's automatic device detection can sometimes end up
selecting the real controller instead of the virtual one (in which case the side brake
signal never reaches the game at all). If this happens:

1. Turn off the real wireless controller (or unplug its USB cable). This leaves only
   BrakeBridge's virtual controller visible to Windows.
2. Redo the controller binding/setup in the game while only the virtual controller is
   present.
3. Once it's bound, turn the real controller back on. Most games remember the specific
   device they were bound to, so they'll keep using the virtual controller even after
   the real one reconnects.

## Lessons learned from a real setup (worth reading if you have a generic/DIY brake)

This app exists because a **generic (unbranded/DIY-style) USB side brake wasn't
recognized correctly by Assetto Corsa Rally**. If you're using a similar device, the
notes below cover the exact snags encountered during real-world setup.

### 1. Prefer a stick direction over triggers (LT/RT) as the target

Some "generic" Xbox-compatible wireless controllers (non-first-party clones) have
**triggers (LT/RT) that don't actually support analog input**. If that's the case,
assigning the side brake to "LT (Analog)" won't respond gradually — it behaves as an
on/off switch at best.

**Assigning to a stick direction (e.g. "Left Stick Down (Analog)") is recommended**,
since sticks reliably support analog input even when the triggers on a given
controller don't.

### 2. Find the correct axis/button for your side brake by testing, not by name

A generic/DIY side brake may list an entry that looks plausible by name (e.g. "[Axis]
Rudder") while that axis actually stays at a fixed value and never changes — the real
input is coming from a *different* axis. (In the case this app was built around, the
correct axis turned out to be "[Axis] Y Rotation", not "[Axis] Rudder".)

Try each candidate axis one at a time while operating the side brake, and watch the
"Current value" display — pick whichever axis actually moves. If the raw value never
changes, that's not the right one.

### 3. In-game setup order: select & save the controller first, *then* click "Start Bridge"

Assetto Corsa Rally's "choose which controller to use" screen sometimes only reacts to
a **discrete button press**, not to analog stick movement. If your side brake is
already assigned to a stick direction at that point, the virtual controller may never
get recognized/selected.

**Recommended order:**

1. Temporarily set BrakeBridge's "Handbrake target" to a plain button (e.g. "LB (Left
   Shoulder)") and click "Start Bridge".
2. On the game's "choose your controller" screen, press a button to select and save
   the virtual controller (any button works — this step only teaches the game which
   device to use; it has no effect on actual gameplay).
3. Once the controller is selected, click "Stop Bridge", switch "Handbrake target"
   back to the stick direction you actually want (e.g. "Left Stick Down"), and click
   "Start Bridge" again.
4. In the game's "Handbrake" binding, operate the side brake again so the game learns
   that specific axis.

Following this order lets the virtual controller get recognized smoothly, with the
analog input reflected correctly afterward.

## Troubleshooting

| Symptom | Fix |
|---|---|
| "ViGEmBus driver not found" error | Run the [ViGEmBus installer](https://github.com/nefarius/ViGEmBus/releases) and reboot |
| Side brake doesn't show up in the device list | Click "更新" (Refresh). If it still doesn't appear, check Windows' "Game Controllers" settings (`joy.cpl`) to confirm the device is recognized |
| "Current value" never moves | You may have the wrong axis/button selected — try a different one |
| Not sure which controller is the virtual one in-game | Operate the side brake while the game is waiting for a control binding; whichever device reacts is the virtual pad |
| Game's automatic detection picks the real controller and the side brake has no effect | Temporarily turn off / disconnect the real controller, redo the binding in-game, then reconnect the real controller (see "Assetto Corsa Rally setup" above) |
| Button stays stuck on / doesn't respond | Review the "Threshold" and "Invert input" settings; use the live "Current value" display to fine-tune |
| Real controller's buttons/sticks don't show up in BrakeBridge's "Virtual controller output" panel at all | Your wireless controller may not actually support XInput. Under "Real wireless controller," try selecting the device by name from the list instead (entries ending in "(DirectInput)") rather than an XInput slot |

## Technical notes

- The virtual controller is created using [ViGEmBus](https://github.com/nefarius/ViGEmBus) / [ViGEm.NET (Nefarius.ViGEm.Client)](https://github.com/nefarius/ViGEm.NET).
- The side brake is read via `SharpDX.DirectInput`. The wireless controller is
  normally read via `SharpDX.XInput`, but for generic/clone controllers that don't
  actually support XInput, you can instead select the device directly by name under
  "Real wireless controller" — this switches to reading it via `SharpDX.DirectInput`.
- Since the raw axis range of a side brake varies by device, BrakeBridge automatically
  normalizes it to 0–100% using the minimum/maximum values observed while running
  (so it's a good idea to pull the brake fully once right after starting).
- Settings are stored in `%AppData%\BrakeBridge\config.json`.

## Known limitations

- Windows only (assumes the PC/Steam version of Assetto Corsa Rally).
- The virtual controller emulates an Xbox 360 controller, so the game must accept
  Xbox 360 / XInput controller input.
- XInput supports at most 4 devices simultaneously; the real controller + virtual
  controller use 2 of those slots.

## Disclaimer

This app uses a kernel-mode driver (ViGEmBus) to create a virtual game controller.
Use it at your own risk. The author is not responsible for any direct or indirect
damages (including but not limited to game malfunction, data loss, or any other harm)
arising from the use of this app. This software is provided "AS IS", without warranty
of any kind.

## Trademark notice

This is an unofficial, fan-made tool with no affiliation, endorsement, or sponsorship
from "Assetto Corsa Rally" or its developer/publisher, nor from "Xbox" or Microsoft.
All such names are trademarks of their respective owners. Any mention of them in this
README or within the app is solely to describe compatibility with the corresponding
game/hardware.

## Support development

BrakeBridge is free. If it helped you, consider supporting development with a coffee
on [Ko-fi](https://ko-fi.com/takasanlife) — entirely optional, but appreciated.

## Source code

[github.com/ayataka21112-dotcom/BrakeBridge](https://github.com/ayataka21112-dotcom/BrakeBridge)

## License

BrakeBridge itself is released under the [MIT License](LICENSE). Feel free to use,
modify, and redistribute it.

BrakeBridge is built using the following open-source software. Full copyright notices
and license text for each are included in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

- [ViGEmBus](https://github.com/nefarius/ViGEmBus) (BSD 3-Clause License)
- [Nefarius.ViGEm.Client (ViGEm.NET)](https://github.com/nefarius/ViGEm.NET) (MIT License)
- [SharpDX](https://github.com/sharpdx/SharpDX) (MIT License)
