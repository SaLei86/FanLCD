# Changelog

## 1.4.1 (2026-12-04)

* With an inner ring on, the title moves down a little so it doesn't run into the ring (more so when the ring glows).
* The note under Extra rings wraps instead of being cut off.

## 1.4.0 (2026-12-04)

* **Units fill in by themselves** from the sensor (°C, %, W, V, A, RPM, MHz, GB…), for the main value and every extra line. Tick **own** next to a unit to type your own instead.
* **Extra rings styled like the main ring:** each inner / outer ring now has warn / crit colours with its own levels, blocks, flat ends, glow and rainbow.
* Memory sizes from the built-in library (`ram.used`, `gpu.vram`) show in GB instead of bytes.

## 1.3.6 (2026-12-04)

* Settings window opens right away: the full sensor list (which reads all hardware) loads in the background after the window shows.
* Clicking the tray icon again while the window is still opening no longer opens a second (or third) settings window; a minimised window is restored.

## 1.3.5 (2026-12-04)

* Corsair AXi PSUs (test): works with the **WinUSB** driver on the Corsair Link dongle (install it with Zadig). FanLCD then talks to the dongle with Windows' own USB support, no Corsair or Silicon Labs software needed. Note: with WinUSB, HWiNFO and iCUE can't read the PSU any more; roll the driver back in Device Manager to undo.

## 1.3.4 (2026-12-04)

* Corsair AXi PSUs (test): fixed FanLCD blocking its own access to the dongle (it held the device open while opening its send and receive pipes).

## 1.3.3 (2026-12-04)

* Corsair AXi PSUs (test): talks to Corsair's dongle driver through its send and receive pipes (the driver doesn't accept reads and writes on the device itself: "Incorrect function"). When another program holds the dongle, the log says so.

## 1.3.2 (2026-12-04)

* Corsair AXi PSUs (test): tries each of the dongle driver's connection paths instead of trusting the registry's "active" flag, which isn't always readable; logs why a path didn't open.

## 1.3.1 (2026-12-04)

* Corsair AXi PSUs (test): also works with Corsair's own dongle driver (SiUSBXpress) when there's no COM port and no `SiUSBXp.dll`, by opening the driver directly. The dongle is now recognised as connected correctly.
* The outer ring sits right at the edge of the round screen.

## 1.3.0 (2026-12-04)

* **Corsair AXi PSUs without HWiNFO (test):** with *PSU* ticked under App settings → Sensors, FanLCD reads Corsair AX760i / AX860i / AX1200i / AX1500i through the Corsair Link USB dongle: power in / out, efficiency, input voltage and current, temperature and fan. They appear in the sensor list as *Built-in / Corsair AX… / …*, and `psu.in` / `psu.power` / `psu.eff` use them. Works when Windows shows the dongle as a COM port or `SiUSBXp.dll` is installed.
* New shortcut `psu.eff` (PSU efficiency, also from HWiNFO).
* **System check → Corsair PSU:** shows which Corsair PSU (any family: HXi, RMi, AXi) is connected, its driver and COM port, and whether FanLCD can read it. The same goes into the log at start.

## 1.2.7 (2026-12-04)

* Update: right after a release is published, GitHub's download servers can answer "404 Not Found" for a minute or so. FanLCD now waits and tries again (every 5 s, up to 2 minutes) instead of failing.

## 1.2.6 (2026-12-04)

* Update window: **Update now** really turns on when the setup arrives. It used to ask GitHub's API again, which can answer from a cache without the files for a while; now it uses the download links directly.

## 1.2.5 (2026-12-04)

* **Clearer sensor lists:** shortcuts say what they are and where they read from right now, e.g. `cpu.power (Auto: CPU power W → Built-in: AMD Ryzen 9 7950X3D / Package = 71.4)`; built-in sensors are labelled *Built-in* with their live value, like the HWiNFO ones. The list is wider so the text fits.
* App settings → Sensors shows **what the built-in library found** (CPU, GPU, motherboard, drives, PSU, controllers), so it's visible when e.g. no supported PSU is present.
* `ram.load` / `ram.used` from the built-in library read physical memory, not virtual memory.

## 1.2.4 (2026-12-04)

* Settings: after changing the sensor sources and pressing **Save & apply**, the sensor lists show the new sources right away (unticked HWiNFO sensors no longer linger until the window is reopened).

## 1.2.3 (2026-12-04)

* Update window: when a release is so new that its setup isn't attached yet, FanLCD looks again every 5 seconds and turns **Update now** on by itself as soon as the setup is ready.

## 1.2.2 (2026-12-04)

* **Tidier header:** status as two short lines with a dot (HWiNFO, FanControl). **Red only when a program is installed but not running or not working** (HWiNFO shared memory off); a program you don't have or don't use isn't flagged. Click a red line for the system check.
* App settings → Sensors: options and notes wrap instead of running off the card.

## 1.2.1 (2026-12-04)

* **App settings** moved out of the tabs to a **wrench button** in the header (next to *System check*): startup, updates, sensor sources, tools and about apply to FanLCD as a whole, the tabs are for the selected screen. *← Back to screen settings* or clicking a screen returns.

## 1.2.0 (2026-12-04)

* **Sensor sources** (Settings → App → Sensors): use HWiNFO, the built-in library (LibreHardwareMonitor) or **both at once**; each reading comes from whichever source has it, HWiNFO first unless you choose the built-in one first. Replaces the old single "Sensors from" choice; old settings carry over.
* **Choose what the built-in library reads:** CPU, GPU, memory, motherboard, drives, PSU (Corsair HXi / RMi over USB) and fan controllers.
* `psu.power` / `psu.in` also work from the built-in library for supported Corsair PSUs.
* **Extra rings:** optional thinner rings for more readings, e.g. fan or pump RPM next to a temperature: one inside the main ring, one along the screen edge, either or both (Content → Extra rings: sensor, range, colour each).
* Settings window: no more trails of the rounded cards when resizing.
* The settings header shows **HWiNFO not running / shared memory off in red** (bold, with a tip on how to fix it; click for the system check).

## 1.1.4 (2026-11-29)

* Colour picker remembers its **custom colours** between uses, and colours you pick are added there automatically.

## 1.1.3 (2026-11-29)

* Update window: **Later** (and Esc) now closes it.
* Disabled main buttons look disabled (grey), e.g. *Update now* before the setup is attached.

## 1.1.2 (2026-11-29)

* Ring colours that don't apply while *rainbow ring* is ticked are now shown dimmed and striped.
* Update window sizes itself to its text, so no buttons are cut off; it says when the setup isn't attached to a new release yet.

## 1.1.1 (2026-11-29)

* First release that can be installed from FanLCD's own updater (Settings → App → Check for updates now). Same features as 1.1.0.
* README: antivirus and firewall note (startup task flags, socket error 10013).

## 1.1.0 (2026-11-29)

* **Update check:** about once a day FanLCD asks GitHub for the latest release and shows a tray note when there is a newer one. *Check for updates* (tray menu or Settings → App) checks right away; *Check for updates automatically* (Settings → App) turns the daily check off.
* **Save as new theme…**: start from any theme, change it, and save it as your own custom theme (first free slot) instead of over the original.
* **One click on the tray icon** opens the settings (was a double click).
* **New App tab** in the settings: start with Windows, updates, system check, Lian Li check, sensor list, log folder, settings file, about, uninstall, exit. The tray menu is now short: settings, identify, system check, updates, support, exit.
* **Update from the app:** *Update now* downloads the setup, checks it against the release's SHA-256 checksum, installs it with your current options and starts FanLCD again. Settings and themes are kept. Portable copies get a link to the release page instead.
* **Extra lines** use the free space down to the ring ends: bigger text, evenly spread for 1, 2 or 3 lines.
* **Bold text where you want it:** a **B** tick box next to the title, the unit, and each extra line's title and unit; *bold values* (Sizes & position) makes the extra-line values bold.
* **Move each extra line on its own** (Sizes & position → Position → Line 2 / 3 / 4), e.g. one line above the value and the others at the bottom.

## 1.0.0 (2026-11-28)

First public release. Tested on one PC (3 × TL Wireless LCD, Windows 11, HWiNFO 8.26, FanControl v287); see the README.

* Gauges, clock, picture, GIF and test modes for Lian Li TL Wireless LCD fan screens (SL Wireless LCD detected, untested).
* Sensors from HWiNFO shared memory and/or the built-in LibreHardwareMonitor library; PSU (Corsair AXi), VRM/MOS aliases.
* Up to three extra lines per gauge with automatic layout; per-element sizes and positions; optional title.
* 11 built-in themes, 8 custom slots, save/restore/rename/import/export; ring styles (blocks, scale marks, flat ends).
* Screen position names and rotation; Identify screens.
* Setup program (Inno Setup) with options: Start menu shortcut, desktop shortcut, start with Windows, run after setup; uninstaller; portable zip.
* "No fan screens found" window with the usual reasons; rescans every 10 s. Starting FanLCD again opens the settings of the running copy.
* System check window (fan screens, Lian Li software, HWiNFO + shared memory, FanControl) with start/fix buttons; startup heads-up.
* Detects L-Connect and Lian Li services at start and offers to close them (and stop them starting with Windows).
* Modern settings window (light/dark following Windows) with live round preview.
