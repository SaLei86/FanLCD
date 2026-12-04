<p align="center">
  <img src="docs/images/icon.png" width="96" alt="FanLCD icon">
</p>

<h1 align="center">FanLCD</h1>

<p align="center">
  <b>A free L-Connect alternative for the screens of Lian Li TL / SL Wireless LCD fans: live hardware gauges,
  as a lightweight companion app for FanControl and HWiNFO.</b><br>
  Up to four readings per screen, any sensor HWiNFO knows, themes, pictures and GIFs. Set up once, then forget it.
</p>

<p align="center">
  <img src="docs/images/hero.png" alt="Three fan screens showing CPU, GPU and power gauges">
</p>

<p align="center">
  Free and open source. <b>If FanLCD works for you and you like it, you can buy me a coffee</b> ☕<br><br>
  <a href="https://ko-fi.com/salei18509"><img src="https://ko-fi.com/img/githubbutton_sm.svg" alt="Support me on Ko-fi"></a>
</p>

**Moving from L-Connect to FanControl?** Once L-Connect is closed, the LCD screens on Lian Li UNI FAN TL / SL Wireless LCD fans
stop showing your readings, because nothing else drives them. FanLCD fills that gap. FanControl (with the FanControl.LianLi plugin) controls
the fan speeds and FanLCD runs the screens, so you don't need L-Connect running at all. [Quick start](#quick-start)

> [!WARNING]
> **Please read before using FanLCD**
> * **Unofficial.** FanLCD is a free community project. It is **not** made, endorsed or supported by Lian Li.
> * **AI-generated.** The code was written almost entirely by an AI assistant (Anthropic's Claude), directed and tested by one
>   person. It has not been professionally reviewed.
> * **Reverse-engineered USB protocol.** FanLCD talks to the screens the way community projects worked out, not with an official
>   interface. It only sends pictures and display settings (brightness, frame rate) and never firmware, but **there is no guarantee**.
> * **Tested on one PC only** ([details](#tested-setup-and-versions)). Other fans, receivers, firmware or Windows versions may behave differently.
> * **Runs as administrator** (needed for the USB screens and CPU sensors). Download it only from this repository's [Releases](../../releases).
>
> You use FanLCD **at your own risk**. It is provided "as is", without warranty ([LICENSE](LICENSE)).

> [!CAUTION]
> **L-Connect and all Lian Li services must be closed.** L-Connect 3 and its background services hold the fan screens;
> FanLCD can't use them at the same time. **Closing the L-Connect window is not enough**: stop its services too (watcher first).
> FanLCD checks this at every start and offers to do it for you. See [Quick start](#quick-start) step 1.

---

## Contents

1. [Quick start](#quick-start)
2. [What FanLCD is, and what it isn't](#what-fanlcd-is-and-what-it-isnt)
3. [Why switch from L-Connect](#why-switch-from-l-connect)
4. [A real setup](#a-real-setup)
5. [Download and install](#download-and-install)
6. [First setup](#first-setup)
7. [HWiNFO sensors (recommended)](#hwinfo-sensors-recommended)
8. [What a screen can show](#what-a-screen-can-show)
9. [Themes, ring styles and sizes](#themes-ring-styles-and-sizes)
10. [Screens, positions and rotation](#screens-positions-and-rotation)
11. [Running next to FanControl and L-Connect](#running-next-to-fancontrol-and-l-connect)
12. [Good to know](#good-to-know)
13. [Troubleshooting](#troubleshooting)
14. [Uninstall](#uninstall)
15. [Tested setup and versions](#tested-setup-and-versions)
16. [Building from source](#building-from-source)
17. [Support FanLCD](#support-fanlcd)
18. [Credits](#credits)
19. [Legal notes and licences](#legal-notes-and-licences)

---

## Quick start

1. **Close L-Connect and stop it from starting with Windows.** Otherwise it comes back after every reboot and fights FanLCD for the screens.
   * **Just closing the L-Connect window or tray icon is not enough.** Its two background services keep running and can
     restart it. Stop the services first, then close the app:
     * **Easiest:** let FanLCD do it. At start it shows the Lian Li check → **Close them now** (tick *Also stop the services
       from starting with Windows*). It stops the services in the right order, then closes L-Connect.
     * **By hand:** in the Windows **Services** app (`services.msc`) stop *L-Connect-Service-Watcher* first, then *L-Connect-Service*,
       and set both to Startup type *Manual*. Then exit L-Connect (tray icon → Exit).
   * Turn off autostart: disable **L-Connect** in Task Manager (`Ctrl+Shift+Esc`) → **Startup apps**, and its own
     *start with Windows* option if your version has one.
   * **Keep L-Connect installed, just don't let it start on its own** (recommended rather than uninstalling). That way it's still there
     for pairing fans or firmware updates: start it by hand when needed, then close it again.
     (On the tested PC, L-Connect never offered a fan firmware update by itself; the fans had to be updated manually.)
2. Download **`FanLCD-Setup-<version>.exe`** from the latest [release](../../releases/latest) and run it.
   Windows will probably warn "Windows protected your PC": click **More info → Run anyway** ([why](#why-windows-warns-about-fanlcd-smartscreen)).
3. Click **Install**. FanLCD starts and opens its settings.
4. Click **Identify screens** to see which screen is which, then pick what each screen shows and a theme. Click **Save & apply**.
5. *(Recommended, installed separately, not part of FanLCD)* Install [HWiNFO](https://www.hwinfo.com/) and turn on **Shared Memory Support** ([how](#hwinfo-sensors-recommended)),
   and [FanControl](https://getfancontrol.com/) with the [FanControl.LianLi](https://github.com/lewisgibson/FanControl.LianLi)
   plugin for fan speeds ([how](#what-fanlcd-is-and-what-it-isnt)).

That's it. FanLCD starts with Windows and runs quietly in the tray.

---

## What FanLCD is, and what it isn't

FanLCD is a **lightweight companion app**: it only draws on the fan screens. It does **not** control fan speeds or lighting.
The idea is to replace L-Connect with specialised tools:

> [!IMPORTANT]
> **FanLCD only adds the fan-screen (LCD) part.** FanControl, the FanControl.LianLi plugin, the FanControl.HWInfo plugin and
> HWiNFO are **separate projects by other authors. They are not included in FanLCD and must be downloaded and installed
> separately** from their own pages (linked below), under their own licences. FanLCD works without them (built-in sensors,
> no fan-speed control), but the full setup needs them.

| Job | Tool | Notes |
| --- | --- | --- |
| **Fan speeds** (curves, quiet/boost) | [FanControl](https://getfancontrol.com/) + the [FanControl.LianLi](https://github.com/lewisgibson/FanControl.LianLi) plugin | Very flexible fan control (curves from any sensor, mixing, hysteresis). Lian Li fans only show up in FanControl with this plugin. |
| **Lighting** | the plugin's *Lighting* or *Argb* build, or your motherboard's RGB software | Depends on the build and on how the fans are connected. |
| **Sensors** (temperatures, power, PSU, VRM …) | [HWiNFO](https://www.hwinfo.com/) | One HWiNFO with *Shared Memory Support* feeds both FanLCD and FanControl (through FanControl's HWiNFO plugin). |
| **Fan screens** | **FanLCD** | Gauges, clock, pictures, GIFs. |

**Fan speed (RPM) control for Lian Li fans: the FanControl plugin**

Lian Li fans only appear in FanControl with a plugin. The tested PC uses
**[FanControl.LianLi](https://github.com/lewisgibson/FanControl.LianLi) by Lewis Gibson** (MIT), version 1.1.44.
It puts Lian Li fans, AIO pumps and STRIMER cables on FanControl curves, shows their RPM, and can keep your L-Connect lighting
without L-Connect running. It covers wireless fans (TL / SL / SL-INF / CL Wireless) as well as wired hubs.

1. Download it from the plugin's [releases](https://github.com/lewisgibson/FanControl.LianLi/releases). The plugin offers three builds:
   * **Lighting**: keeps the lighting you set up in L-Connect (most people; used on the tested PC; shows as *"Lian Li Uni (Lighting)"* in FanControl);
   * **Argb**: your motherboard's RGB software controls the fan lighting;
   * **standard**: OpenRGB, SignalRGB or another tool controls the lighting.
2. Install it with FanControl's *Install plugin* button (or copy it into FanControl's `Plugins` folder) and restart FanControl.
   It needs a recent FanControl; check the plugin's README for the minimum version and the supported devices.
3. Stop L-Connect's services and close L-Connect while FanControl and the plugin run (see [Quick start](#quick-start) step 1).

For older wired UNI hubs there is also [FanControl.LianLi by EightB1ts](https://github.com/EightB1ts/FanControl.LianLi).

---

## Why switch from L-Connect

The comparison below is limited to features that can be checked. It describes **L-Connect 3 v2.1.29** as installed on the
tested PC in November 2026, and Lian Li's published L-Connect 3 manual. L-Connect is updated regularly, so details may have changed since.

| | **FanLCD + FanControl + HWiNFO** | **L-Connect 3** (v2.1.29) |
| --- | --- | --- |
| Readings on one fan screen | **Up to 4** (big value + 3 lines), freely chosen | Built-in sensor styles; fewer readings per screen (as observed on the tested setup) |
| Data you can show | **Any reading HWiNFO knows** (500+ on the tested PC: per-core, VRM/MOS, drives, PSU power and efficiency …) plus a built-in sensor library | For the TL LCD, the manual describes "CPU/GPU information and fan speed setting display" ([L-Connect 3 manual](https://lian-li.com/l-connect3/l-connect3-manual-2/)) |
| Look of the gauges | 11 themes + 8 custom slots, ring styles, every element resizable and movable, import/export | L-Connect templates and sensor styles |
| Fan-speed control | FanControl: curves from any sensor, mixing, hysteresis, many fan brands in one app | L-Connect fan profiles for Lian Li devices |
| What runs in the background | FanLCD: one small tray program, no service. Plus FanControl and HWiNFO if you use them | L-Connect app (with an embedded Chromium web engine, CefSharp) plus two services (*L-Connect-Service*, *L-Connect-Service-Watcher*) on the tested PC |
| Source code | Open source (MIT) | Closed source |
| Price | Free | Free |

**What L-Connect does that FanLCD doesn't.** Keep L-Connect installed for these, but close it after use:
* **Pairing / binding** wireless fans to the receiver, and **firmware updates** for fans, receivers and controllers.
* **Lighting effects** across Lian Li devices.
* Other Lian Li devices (HydroShift, Strimer, Universal Screen …) and **official support** from Lian Li.

**What you gain by switching**
* **Much more on the fan screens**: more readings, more sensors, your own look.
* **Better fan control**: FanControl can base curves on any sensor and mix them (e.g. the maximum of CPU and GPU temperature).
* **One sensor source for everything**: HWiNFO feeds both FanLCD and FanControl.
* **Fewer Lian Li background processes.** Whether your system uses less memory overall depends on what you run instead (FanControl and HWiNFO also use some).
  Check Task Manager on your own PC. FanLCD itself is a single tray process with no browser engine and no service.

---

## A real setup

<p align="center"><img src="docs/images/real-setup.jpg" width="300" alt="Three Lian Li TL Wireless LCD fans showing CPU, GPU and PSU power gauges"></p>

Three TL Wireless LCD fans on the tested PC: FanLCD with FanControl (Lian Li plugin) and HWiNFO, L-Connect closed.

| Screen | Shows |
| --- | --- |
| Top | CPU temperature (`cpu.temp`) with CPU load, blocks with scale marks |
| Middle | GPU temperature (`gpu.temp`) with GPU load |
| Bottom | **Four readings on one screen:** total PSU output power (`psu.power`, via HWiNFO), title hidden, with CPU power, GPU power and PSU efficiency (`hwinfo:Corsair AX1200i\|PSU Efficiency`) below |

> [!NOTE]
> **The bottom screen depends on this PC's power supply.** Total power and efficiency come from a **Corsair AX1200i**, a PSU with
> a USB monitoring link that HWiNFO can read. **Most power supplies report nothing to the PC**, so you won't have those readings
> unless your PSU has such a link and HWiNFO supports it (e.g. Corsair AXi/HXi). Without one you can still show CPU power and
> GPU power; their sum is a rough estimate of system load, not the real PSU or wall power.

---

## Download and install

**Requirements:** Windows 10 or 11 (64-bit). .NET Framework 4.8 is already part of Windows. L-Connect closed.

### Step by step

1. From the latest [release](../../releases/latest), download **`FanLCD-Setup-<version>.exe`** (and optionally `SHA256SUMS.txt`).
2. *(Optional)* **Check the file**: compare `Get-FileHash .\FanLCD-Setup-1.0.0.exe -Algorithm SHA256` (PowerShell) with the line in `SHA256SUMS.txt`.
3. **Run the setup.** Expect the SmartScreen warning ([below](#why-windows-warns-about-fanlcd-smartscreen)), then accept the administrator prompt.
4. Read the notice and choose your **options**:

   | Option | Default | What it does |
   | --- | --- | --- |
   | Start menu shortcut | on | Adds *FanLCD* to the Start menu. |
   | Desktop shortcut | off | Adds a desktop icon. |
   | Start FanLCD with Windows | on | Starts FanLCD at logon with administrator rights (scheduled task, 20 s after login, no prompt). Recommended: the screens only update while FanLCD runs. |
   | Run FanLCD now | on | Starts FanLCD; the first time, the settings window opens. |

5. FanLCD lives in the **tray** (next to the clock; check the **^** arrow). Click the icon for the settings (everything is there, including the **App** tab), right-click for the menu.
   Starting FanLCD again from the Start menu also opens the settings.

FanLCD installs to `C:\Program Files\FanLCD\`. Settings, themes and the log are kept in `C:\ProgramData\FanLCD\`.

### Why Windows warns about FanLCD (SmartScreen)

When you run the FanLCD setup (or the portable `FanLCD.exe`) for the first time, Windows shows **"Windows protected your PC"**.

**Why:** SmartScreen trusts programs that are **code-signed** with a paid certificate, or that **many people have already
downloaded**. FanLCD is a new, free project and isn't code-signed yet. The warning means *Windows doesn't know this program*.
It does **not** mean a virus was found; if Microsoft Defender found something, it would say so and quarantine the file.

**Before running it, check:**
* it came from this repository's [Releases](../../releases) page;
* *(optional)* the SHA256 checksum matches `SHA256SUMS.txt`;
* every release is built by GitHub Actions from the public code in this repository (see [Actions](../../actions)).

**How to run it:** click **More info** (small link under the text), then **Run anyway**, then accept the administrator prompt.
You only need to do this once.

**Alternative:** right-click the downloaded file → **Properties** → tick **Unblock** (bottom of the *General* tab) → **OK**.
For a zip, unblock the zip *before* extracting.

**No "Run anyway" button?**
* **Smart App Control** (Windows 11, *Windows Security → App & browser control*) blocks unsigned apps completely when it's **On**,
  and Microsoft offers no per-app exception. Turning it off lowers your PC's protection; read Microsoft's
  [Smart App Control FAQ](https://support.microsoft.com/windows/smart-app-control-faq-285ea03d-fa88-4d56-882e-6698afdb7003) first and decide for yourself.
* On a **work or school PC**, your administrator decides which apps may run.

The lasting fix is code signing; the project may apply for free open-source signing once public.

### Try it without installing (portable)

Download **`FanLCD-<version>-portable.zip`**, unblock it (Properties → Unblock), extract it to a normal folder
(e.g. `C:\Tools\FanLCD`) and run `FanLCD.exe`. Nothing is added to Program Files, the Start menu, *Apps* or autostart;
tick *Start FanLCD with Windows* in Settings → **App settings** if you want that. Settings still go to `C:\ProgramData\FanLCD\` and carry over to a later install.

### Updating

**From the app (1.1 and later):** FanLCD checks GitHub about once a day and shows a tray note when a new version is out
(or Settings → **App settings** → **Check for updates now**, or the tray menu). Click **Update now**: it downloads the setup, checks its SHA-256 checksum,
installs it with your current options and starts FanLCD again. Settings and themes are kept. **Skip this version** hides
the note until the next release; Settings → **App settings** → **Check for updates automatically** turns the daily check off.
Portable copies show a link to the release page instead.

**By hand:** download the new setup and run it; no need to exit FanLCD first. The setup asks the running FanLCD to close, replaces it,
and keeps your settings and themes. If FanLCD doesn't close in time, the setup tells you how to close it and lets you retry.

---

## First setup

1. Click **Identify screens** (settings header or tray menu). For 20 s each screen shows its **number**, **position name**,
   **serial number** and an arrow labelled **UP**.
2. In the settings window, pick a screen on the left and open the **Screen** tab: give it a **Position name** (e.g. *Top fan*)
   and choose the **Rotation** that makes the arrow point up on that fan.
3. **Content** tab: choose the mode (*Gauge*), a sensor, title, unit, range and warning levels, and up to three extra lines.
4. **Look** tab: pick a theme. **Sizes & position** tab: fine-tune text sizes and positions.
5. Click **Save & apply**. The screens update at once.

**Tip:** set **Warn / critical** to values that fit the sensor, e.g. 75 / 85 °C for a CPU temperature, or 700 / 950 W for
power. From those values the ring fades to the warning and critical colours.

---

## HWiNFO sensors (recommended)

With HWiNFO, FanLCD can show every sensor HWiNFO reads. HWiNFO has to share them first:

1. Install and start **[HWiNFO](https://www.hwinfo.com/)** (*Sensors-only* mode is enough).
2. In the **Sensors** window, click the **gear icon** (bottom right).
3. Click **Main Settings** (bottom of *Sensor Settings*). The option is **not** on the *Sensor Settings* tabs.
4. On the **General / User Interface** tab, tick **Shared Memory Support** → **OK** → **OK**.
5. *(Recommended)* *Sensor Settings → General → Polling Period*: **1000 ms** (or 500), click **Set**. HWiNFO only updates this often.
6. *(Optional)* Let HWiNFO start with Windows (auto-start option in *Main Settings*).
7. In FanLCD, Settings → **App settings** → **Sensors**: keep **HWiNFO** ticked (alone, or together with the built-in library). The header should show **HWiNFO: connected**.
   Click **Refresh** next to *Sensor* to reload the list.

| FanLCD shows | Meaning |
| --- | --- |
| `connected, … readings` | Working. |
| `not found — start HWiNFO and tick … Shared Memory Support` | HWiNFO isn't running, or shared memory is off (step 4). |
| `shared memory switched off (free version: 12-hour limit …)` | The **free HWiNFO** turns shared memory off after 12 hours. Tick it again or restart HWiNFO. In **Auto** mode FanLCD falls back to its built-in sensors meanwhile. |
| `could not open shared memory (…)` | Unexpected; please open an [issue](../../issues) with this line and your `FanLCD.log`. |

> [!IMPORTANT]
> **Corsair AXi / HXi power supplies and FanControl.** A PSU with a USB monitoring link can be read reliably by **one** program
> at a time. FanControl reads it directly when its **PSU** sensors are on (FanControl settings; `"PSU": true` in its
> `userConfig.json`), and then HWiNFO shows no *Corsair* section and FanLCD's `psu.power` shows `--`.
> **Fix:** untick **PSU** in FanControl's settings, then restart HWiNFO. FanControl can still use PSU readings through its
> HWiNFO plugin. Close Corsair iCUE as well, because it also talks to the PSU.

---

## What a screen can show

| Mode | Shows |
| --- | --- |
| **Gauge** | Ring gauge: big value, optional title, up to 3 extra lines; optional picture behind it. |
| **Clock** | Time and date (24 h or 12 h). |
| **Image** | A still picture (PNG/JPG), cropped to the round screen. |
| **Gif** | An animated GIF. |
| **Test** | The identify pattern. |
| **Off** | Black screen. |

<p align="center"><img src="docs/images/extra-lines.png" alt="Gauge with 0 to 3 extra lines"></p>

**Extra rings:** thinner rings for more readings, e.g. a fan or pump RPM next to a temperature: an **inner ring** inside
the main one and an **outer ring** along the screen edge, either or both (Content → *Extra rings*: sensor, range, colour, and the same styling as the main ring: warn / crit colours, blocks, flat ends, glow, rainbow).
Use the same sensor as an extra line to show its number too. FanLCD sees fans that HWiNFO or the built-in library can read
(motherboard headers, GPU fan). The RPM of Lian Li wireless fans is only visible inside FanControl.

<p align="center"><img src="docs/images/second-ring.png" alt="Gauge with an outer ring (left) and with both inner and outer rings (right)"></p>

**Sensor names (aliases)**, working with HWiNFO and with the built-in library:

| Alias | Reading |
| --- | --- |
| `cpu.temp`, `cpu.ccd1`, `cpu.ccd2` | CPU temperature (Tctl/Tdie), per-CCD temperatures |
| `cpu.load`, `cpu.power`, `cpu.clock` | CPU load, package power, average clock |
| `gpu.temp`, `gpu.hotspot`, `gpu.memtemp` | GPU edge, hot spot and memory temperature |
| `gpu.load`, `gpu.power`, `gpu.clock`, `gpu.fan`, `gpu.vram` | GPU load, power, clock, fan speed, VRAM used (GB) |
| `ram.load`, `ram.used` | Memory load (%), memory used (GB) |
| `mb.vrm` | Motherboard VRM / MOS temperature |
| `psu.power`, `psu.in`, `psu.eff` | PSU output / input power and efficiency, for a PSU that reports to the PC: through HWiNFO, or the built-in library for Corsair HXi / RMi and (test) Corsair AX760i / AX860i / AX1200i / AX1500i via the Corsair Link dongle. |

**Corsair PSUs (built-in):** tick *PSU* under App settings → Sensors. HXi / RMi models are read by LibreHardwareMonitor.
The older AXi models connect through the Corsair Link USB dongle; FanLCD reads those itself (test feature) when the dongle
uses the **WinUSB** driver (install it for *USB ID 1B1C 1C00* with [Zadig](https://zadig.akeo.ie): Options → List All Devices,
pick the Corsair dongle, WinUSB, Replace Driver), shows up as a COM port, or `SiUSBXp.dll` is installed. With WinUSB, HWiNFO and
iCUE no longer see the PSU; Device Manager → the dongle → Driver → Roll Back Driver undoes it. *System check* shows which
Corsair PSU was found and how it's connected. Only one program can talk to a PSU at a time, so switch its reading off
in HWiNFO and close iCUE first. The dongle's protocol is documented by the [cpsumon](https://github.com/ka87/cpsumon) project.

Anything else: pick an `hwinfo:…` entry from the list, or use Settings → **App settings** → **List all sensors…**, which writes every sensor with its
exact name to `C:\ProgramData\FanLCD\sensors.txt`.

---

## Themes, ring styles and sizes

<p align="center"><img src="docs/images/themes.png" alt="The 11 built-in themes"></p>

A theme sets colours, background, ring width, glow/rainbow and ring style. On the **Look** tab:

* **Save as new theme…** keeps the theme you started from as it is and saves your version as a new custom theme (first free slot).
* **Save to theme** stores the current look in the selected theme (a changed built-in theme shows *(changed)*);
  **Restore default** brings back the original.
* **8 custom slots**: select *Slot N: (empty)* → **Save into slot…** → name it. **Rename…**, **Clear slot** and **Revert to saved** manage slots.
* **Import… / Export…** share themes as `.fanlcdtheme` files (plain text).
* **Copy look to all screens** applies this screen's look to the others; what they show stays as it is.

<p align="center"><img src="docs/images/ring-styles.png" alt="Smooth ring, blocks, scale marks"></p>

**Sizes & position** tab: resize the title, value, unit, extra lines and min/max numbers (50–200 %) and move them up or down.
On the **Content** tab, untick **show title** to hide it; the value moves up and grows.

<p align="center"><img src="docs/images/sizes.png" alt="Default sizes, enlarged elements, hidden title"></p>

---

## Screens, positions and rotation

FanLCD finds every connected TL / SL Wireless LCD screen and tells them apart by serial number, so any number of fans in any
position works: front, top radiator, bottom, side, or mixed.

<p align="center"><img src="docs/images/identify.png" alt="Identify screen at 0 and 90 degrees"></p>

* **Which screen is which?** **Identify screens**: the big number matches the order in the settings list.
* **Rotation:** for fans mounted turned by 90°, 180° or 270°, pick the rotation that makes the arrow point up.
* **Swap two screens:** change the **Serial number** of each entry on the Screen tab.

---

## Running next to FanControl and L-Connect

* **FanLCD checks for Lian Li software at every start.** If L-Connect or a Lian Li service runs, a window lists them and offers
  **Close them now**: it stops the services (watcher services first, so they can't restart the others), closes the programs, and
  optionally sets the services to *Manual* so they don't start with Windows (undo in the Windows *Services* app). Nothing changes
  unless you click. Run it any time from Settings → **App settings** → **Check for Lian Li software…**.
* **Closing L-Connect alone is not enough**: its services keep running. Stop the services (watcher first), then close the app.
* **L-Connect may start itself again** after a reboot (autostart, and a watcher service that restarts its main service).
  Turn off its autostart (L-Connect's own setting and Task Manager → *Startup apps*) and set both services to *Manual*
  (FanLCD can do this for you); see [Quick start](#quick-start) step 1.
* **FanControl** runs fine next to FanLCD: FanLCD uses only the screens' own USB connection, not the wireless dongle.
* **System check** (tray menu or settings header) shows at a glance: fan screens found, Lian Li software, HWiNFO + shared memory,
  FanControl, with buttons to start or fix each. About 45 s after start, FanLCD also gives a short heads-up if something needed is missing.

---

## Good to know

* **FanLCD must keep running** for the screens to update. Closing it (tray → Exit) stops the gauges.
* **Antivirus and firewalls:** FanLCD is unsigned and starts as administrator at logon (needed for the USB screens and CPU sensors),
  so some antivirus tools may flag it or its startup task. If yours quarantines FanLCD, restore it and add an exception,
  and please report it to the antivirus maker as a false positive. If **Check for updates** fails with *socket error 10013*,
  a firewall blocks FanLCD: allow `C:\Program Files\FanLCD\FanLCD.exe` (in Bitdefender: Protection → Firewall → Rules).
* **Pairing new fans or updating firmware** needs L-Connect. Start it for that, then close it again (and its services) before using FanLCD.
* **FanLCD doesn't touch fan speeds or lighting.** Use FanControl with the [FanControl.LianLi](https://github.com/lewisgibson/FanControl.LianLi) plugin, or your motherboard's software.
* **Free HWiNFO** turns shared memory off every 12 hours; HWiNFO Pro doesn't. In *Auto* mode FanLCD falls back to its built-in sensors meanwhile.
* **CPU sensors without HWiNFO** need the [PawnIO](https://pawnio.eu/) driver (installed with FanControl / LibreHardwareMonitor,
  or `winget install PawnIO`). With only **HWiNFO** ticked under Settings → App settings → Sensors, FanLCD doesn't use that driver at all, which can help if an anti-cheat system objects to it.
* **Values update** at most as often as *Update every (ms)* (bottom bar) and HWiNFO's polling period allow.
* **Your settings** are plain text in `C:\ProgramData\FanLCD\` (`FanLCD.ini`, `themes\`); copy the folder to back them up.
  The file format is described in [docs/CONFIGURATION.md](docs/CONFIGURATION.md).
* **Privacy:** FanLCD collects nothing about you or your PC. Its only network request is the **update check**: about once a day it asks GitHub (api.github.com) which release is the latest. It downloads a new setup only when you click **Update now**, and checks it against the published SHA-256 checksum before installing. Turn the daily check off in Settings → **App settings** → *Check for updates automatically*. Other than that it only opens web pages when you click a link (help, Ko-fi, downloads).
* **One copy at a time:** starting FanLCD while it runs just opens the settings of the running copy.

---

## Troubleshooting

| Problem | What to try |
| --- | --- |
| Not sure what's wrong | Tray → **System check**: screens, Lian Li software, HWiNFO and FanControl in one window. |
| "Windows protected your PC" | Expected for a new, unsigned app; see [Why Windows warns](#why-windows-warns-about-fanlcd-smartscreen). |
| "No fan screens found" | L-Connect or its service is running: tray → **Check for Lian Li software…** → **Close them now**. Also check the receiver/USB hub and fan power. FanLCD keeps looking every 10 s. |
| Screens stop updating or show an old picture | Exit FanLCD from the tray and start it again. If that doesn't help, power-cycle the fans (shut down, or unplug the receiver for 10 s). |
| A value shows `--` | The sensor wasn't found: check its name (Settings → **App settings** → **List all sensors…**) and, for `hwinfo:` sensors, the HWiNFO status. |
| PSU power (`psu.power`) shows `--` | Your PSU may not report to the PC at all, or another program holds it (FanControl **PSU** sensors, iCUE); see [the note](#hwinfo-sensors-recommended). |
| Values update slowly | Lower *Update every (ms)* and HWiNFO's *Polling Period*. |
| Picture is sideways | Set the screen's **Rotation** using **Identify screens**. |
| Setup says FanLCD is still running | Tray → right-click FanLCD → Exit (or end it in Task Manager), then **Retry**. |
| Something else | Open an [issue](../../issues) and attach `C:\ProgramData\FanLCD\FanLCD.log` (set `debug_log = true` in the settings file for more detail). |

---

## Uninstall

Settings → **App settings** → **Uninstall FanLCD…**, or *Windows Settings → Apps → FanLCD → Uninstall*. This closes FanLCD and removes the program,
shortcuts and startup task. At the end you're asked whether to delete your settings and themes too.

---

## Tested setup and versions

FanLCD 1.0.0 was developed and tested on **one** PC, with these versions (November 2026):

| Part | Model / version |
| --- | --- |
| Fans with screens | 3 × Lian Li **TL Wireless LCD** (screen USB ID `1CBE:0006`) via the Lian Li wireless receiver / USB hub |
| Other Lian Li hardware | SL-INF Wireless and SL Wireless fans, Galahad II Trinity Performance AIO (not used by FanLCD) |
| OS | Windows 11 (64-bit) |
| CPU / board | AMD Ryzen 9 7950X3D, ASRock X870E Taichi |
| GPU | Gigabyte Radeon RX 9070 Gaming OC 16G |
| PSU | Corsair AX1200i (read through HWiNFO) |
| HWiNFO | 8.26 (free version) |
| FanControl | v287, with the plugins [FanControl.LianLi](https://github.com/lewisgibson/FanControl.LianLi) 1.1.44 (*Lighting* build) and [FanControl.HWInfo](https://github.com/Rem0o/FanControl.HWInfo) 1.0.0 |
| L-Connect 3 | v2.1.29 (closed while FanLCD runs) |

**SL Wireless LCD** fans (`1CBE:0005`) are detected and use the same protocol in the code FanLCD is based on, but are **untested**.
Reports from other setups are very welcome as [issues](../../issues), whether it works or not.

---

## Building from source

Windows with the .NET SDK 8 (or Visual Studio 2022) and the .NET Framework 4.8 developer pack:

```powershell
git clone https://github.com/SaLei86/FanLCD
cd FanLCD
dotnet build src/FanLCD/FanLCD.csproj -c Release
# -> src/FanLCD/bin/Release/net48/FanLCD.exe + libraries
# setup program (needs Inno Setup 6): iscc installer\FanLCD.iss  -> out\FanLCD-Setup-1.0.0.exe
```

GitHub Actions builds every push, including the setup program and the portable zip; tags (`v*`) become releases.

---

## Support FanLCD

FanLCD is free, open source and made in spare time. **If it works on your PC and you enjoy what it does, please consider
buying me a coffee.** It keeps the project going: testing on more hardware, new features and fixes.

<p><a href="https://ko-fi.com/salei18509"><img src="https://ko-fi.com/img/githubbutton_sm.svg" alt="Support me on Ko-fi"></a></p>

Bug reports, reports of what works on your hardware, and pull requests help just as much. See [Issues](../../issues).
Donations are voluntary and don't buy support, features or any guarantee.

---

## Credits

FanLCD stands on the shoulders of these projects. Thank you to everyone involved.
Only the libraries marked *bundled* ship with FanLCD; **everything else is a separate program you install yourself.**

| Project | By | Used for |
| --- | --- | --- |
| [lian-li-linux](https://github.com/sgtaziz/lian-li-linux) | sgtaziz and contributors (MIT) | The LCD protocol that FanLCD's screen code is based on |
| [FanControl](https://getfancontrol.com/) | Rémi Mercier (Rem0o) | Fan speed control alongside FanLCD |
| [FanControl.LianLi](https://github.com/lewisgibson/FanControl.LianLi) | Lewis Gibson (MIT) | FanControl plugin for Lian Li fan RPM control and lighting (used on the tested PC) |
| [FanControl.LianLi](https://github.com/EightB1ts/FanControl.LianLi) | EightB1ts | Earlier FanControl plugin for wired Lian Li hubs |
| [FanControl.HWInfo](https://github.com/Rem0o/FanControl.HWInfo) | Rem0o (MIT) | Lets FanControl use HWiNFO sensors |
| [HWiNFO](https://www.hwinfo.com/) | Martin Malík, REALiX | Sensor data, read through its shared memory |
| [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) | LibreHardwareMonitor contributors (MPL-2.0) | Built-in sensors (bundled) |
| [DiskInfoToolkit](https://github.com/Blacktempel/DiskInfoToolkit), [RAMSPDToolkit](https://github.com/Blacktempel/RAMSPDToolkit), [BlackSharp](https://github.com/Blacktempel/BlackSharp) | Florian K. / Blacktempel (MPL-2.0) | Libraries used by LibreHardwareMonitor (bundled) |
| [HidSharp](https://www.nuget.org/packages/HidSharp) | James F. Bellinger (Apache-2.0) | USB HID library used by LibreHardwareMonitor (bundled) |
| [PawnIO](https://pawnio.eu/) | namazso | Driver LibreHardwareMonitor uses for CPU sensors (installed separately) |
| [Inno Setup](https://jrsoftware.org/isinfo.php) | Jordan Russell, Martijn Laan | Builds the setup program |
| .NET libraries (System.Memory etc.) | Microsoft / .NET Foundation (MIT) | Bundled runtime libraries |
| [Claude](https://www.anthropic.com/claude) | Anthropic | AI assistant that wrote most of the code and text |

---

## Legal notes and licences

* **Licence:** FanLCD is released under the [MIT License](LICENSE). It is provided "as is", without warranty of any kind, to the
  extent permitted by applicable law.
* **Not affiliated:** FanLCD is an independent, non-commercial community project. It is not made, endorsed, sponsored or supported by
  Lian Li Industrial Co., Ltd., Rémi Mercier (FanControl), REALiX / Martin Malík (HWiNFO), Corsair, AMD, Microsoft or any other company named here.
* **Trademarks:** Lian Li, L-Connect, UNI FAN, HydroShift and Strimer are trademarks of Lian Li Industrial Co., Ltd.; HWiNFO of
  REALiX s.r.o.; Corsair, iCUE and AX1200i of Corsair; other names belong to their owners. They are used only to describe what FanLCD
  works with. FanLCD uses no Lian Li logos, artwork, fonts, software or firmware; its icon, themes and screen designs are original.
* **Comparisons** with L-Connect describe a specific version (v2.1.29) on a specific PC in November 2026, are limited to checkable
  features, and may become outdated as L-Connect changes. Corrections are welcome via [issues](../../issues).
* **Interoperability:** FanLCD talks to the screens to work with hardware you own. Its LCD protocol code is based on the open-source
  **[lian-li-linux](https://github.com/sgtaziz/lian-li-linux)** project by sgtaziz (MIT); FanLCD contains no code from Lian Li's software.
* **HWiNFO** is only read through its documented shared memory interface; FanLCD includes no HWiNFO code. Use of HWiNFO itself
  is subject to HWiNFO's own licence.
* **Bundled libraries:** LibreHardwareMonitor (MPL-2.0), DiskInfoToolkit, RAMSPDToolkit, BlackSharp (MPL-2.0), HidSharp (Apache-2.0),
  System.Memory and related packages (MIT), all unmodified; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for licences and source links.
* **Inno Setup** (by Jordan Russell and Martijn Laan) builds the setup program; its own licence applies to the setup engine.
* **AI-generated code:** most of the code and text was written with an AI assistant (Anthropic's Claude) under human direction and testing.
* **Privacy:** FanLCD collects no data. Its only network request is the optional daily update check against GitHub (Settings → App settings → *Check for updates automatically*).
* **Donations** via Ko-fi are voluntary gifts and don't create any obligation to provide support, features or updates.
