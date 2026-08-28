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

Using the `BrakeBridge.exe` you set up in "Installation" above.
**You don't need to turn on the wireless controller yet** — when to turn it on matters,
see "Recommended startup order for everyday play" below.

1. Connect your side brake via USB.
2. Launch `BrakeBridge.exe` (if you haven't installed the ViGEmBus driver yet, do
   that first — see step 3 under "Installation").

3. Under "Handbrake Settings" (サイドブレーキ設定):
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

4. Under "Controller Settings" (コントローラー設定):
   - **Real wireless controller**: usually "コントローラー1" (Controller 1). If your
     wireless controller doesn't actually support XInput, select it by name from the
     list instead (entries ending in "(DirectInput)"). **Only if you pick it this way**,
     you'll need to briefly turn the controller on and connect it so it appears in the
     list (you can turn it back off once selected).
   - **Handbrake target**: which button/axis on the virtual controller the side brake
     signal should be merged into (default: left stick click / LS). Pick a button the
     game isn't already using.

5. Click **"ブリッジを開始"** (Start Bridge).
   - If the ViGEmBus driver isn't found, an error message will appear — check the
     driver installation.

6. Optional behavior settings:
   - **Run at Windows startup**: automatically launches BrakeBridge on boot.
   - **Start minimized to tray**: starts minimized in the system tray.
   - **Auto-start bridge on launch**: starts the bridge automatically on launch.

   Enabling all three lets BrakeBridge run continuously in the background whenever
   your PC is on.

   To minimize to the tray, use the minimize button in the top-right corner, or the
   "Start minimized to tray" setting above. Closing the window with the × button fully
   exits the app.

### Recommended startup order for everyday play

Once you've done the one-time controller binding (see item 3 under "Lessons learned
from a real setup" below), you don't need to turn on the wireless controller for normal
play at all. This is all you need:

1. **Start BrakeBridge and click "Start Bridge."**
2. **Connect the side brake via USB** (it works continuously once plugged in).
3. **Launch Assetto Corsa Rally and play.**

Only turn on the wireless controller if you also want to use it as a regular gamepad.
In that case, **always turn it on after launching the game.** If you turn it on before
launching the game, the game's automatic ("AUTOMATIC") device detection can end up
selecting the real controller instead of the virtual one, so the side brake signal
never reaches the game.

## Assetto Corsa Rally setup

**When doing the initial binding, don't turn on your wireless controller until after
the game is running.** The game's automatic ("AUTOMATIC") device detection just picks
whatever devices are connected — if the real controller is already on, Windows will
show both "the real wireless controller" and "BrakeBridge's virtual controller" at the
same time, and the game can end up selecting the real one by mistake (in which case the
side brake signal never reaches the game at all). Leaving the controller off means only
the virtual controller is visible to Windows, so the game recognizes BrakeBridge's
virtual pad automatically.

In the game's control settings:

1. Open Assetto Corsa Rally's control settings screen (**keep the wireless controller
   turned off at this point**).
2. Turn on the wireless Xbox controller. Since only the virtual controller exists in
   Windows at the moment you power it on, the game automatically recognizes
   BrakeBridge's virtual pad as the device to use.
3. Bind the action you want (e.g. Handbrake) to the button you configured in
   BrakeBridge (e.g. Left Stick Click).
4. From then on, always use the **same virtual pad** for sticks and other buttons too
   (all real-controller input is also forwarded to the virtual pad, so normal play
   works fine using only the virtual pad).

**If you get the order wrong and the game's "AUTOMATIC" detection picks the real controller instead**

If you turn on the wireless controller before following the order above, the game can
end up selecting the real controller by mistake. If that happens, fix it with these
steps:

1. Turn off the real wireless controller (or unplug its USB cable). This leaves only
   BrakeBridge's virtual controller visible to Windows.
2. **Quit Assetto Corsa Rally and relaunch it** (just reopening the binding screen
   without restarting the game can leave it stuck with the device it detected earlier —
   always restart the game itself).
3. With the real controller still off, redo the controller binding/setup in the game.
4. Once it's bound, turn the real controller back on. Most games remember the specific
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

**Assigning to a stick direction (e.g. "Right Stick Right (Analog)") is recommended**,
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

### 3. One-time controller recognition & binding steps

These steps get the game to recognize and bind the virtual controller correctly.
**You only need to do this once, during initial setup. Once it's bound, you don't need
to turn on the wireless controller for regular play afterward** (see why below).

**Steps:**

1. Start BrakeBridge and click "Start Bridge".
2. Launch Assetto Corsa Rally.
3. Open the game's controller settings screen, *then* turn on the wireless Xbox
   controller. (**Don't turn it on before launching the game** — turning it on after
   the game has started lets the game correctly recognize BrakeBridge's virtual
   controller.)
4. While pressing physical buttons on the real controller, select the controller and
   bind buttons in the game.
5. Once bound, operate the side brake and confirm the bound button (e.g. Handbrake)
   responds correctly.

**Once this is set up, you don't need to turn on the wireless controller again.** The
game works fine using only the side brake signal via the virtual controller — just
starting BrakeBridge, clicking "Start Bridge," and connecting the side brake is enough
(see "Recommended startup order for everyday play" above for details).

## Troubleshooting

| Symptom | Fix |
|---|---|
| "ViGEmBus driver not found" error | Run the [ViGEmBus installer](https://github.com/nefarius/ViGEmBus/releases) and reboot |
| Side brake doesn't show up in the device list | Click "更新" (Refresh). If it still doesn't appear, check Windows' "Game Controllers" settings (`joy.cpl`) to confirm the device is recognized |
| "Current value" never moves | You may have the wrong axis/button selected — try a different one |
| Game's automatic detection picks the real controller and the side brake has no effect | Relaunch in this order: BrakeBridge → the game → turn on the controller (see "Recommended startup order for everyday play"). If it's already misdetected: ① turn off / disconnect the real controller → ② quit and relaunch the game → ③ redo the binding with the controller still off → ④ turn the real controller back on (see "Assetto Corsa Rally setup" above) |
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
