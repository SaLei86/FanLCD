# Changelog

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
