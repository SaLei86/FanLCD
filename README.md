<p align="center">
  <img src="docs/images/icon.png" width="96" alt="FanLCD icon">
</p>

<h1 align="center">FanLCD</h1>

<p align="center">
  <b>A lightweight companion app for FanControl and HWiNFO: live hardware gauges on the round screens of
  Lian Li TL / SL Wireless LCD fans, without L-Connect.</b><br>
  CPU and GPU temperatures, loads, power, PSU readings from HWiNFO, clocks, pictures and GIFs. Download, set up once, forget it.
</p>

<p align="center">
  <img src="docs/images/hero.png" alt="Three fan screens showing CPU, GPU and power gauges">
</p>

<p align="center">
  Free and open source. <b>If FanLCD works for you and you like it, you can buy me a coffee</b> ☕<br><br>
  <a href="https://ko-fi.com/salei18509"><img src="https://ko-fi.com/img/githubbutton_sm.svg" alt="Support me on Ko-fi"></a>
</p>

> [!WARNING]
> **Read this before you use FanLCD**
>
> * **AI-generated software.** FanLCD was written almost entirely by an AI assistant (Anthropic's Claude), directed and
>   tested by one person. The code has not been through a professional review or audit.
> * **Reverse-engineered hardware protocol.** FanLCD talks to the fan screens over USB using a protocol worked out by the
>   community, not one documented by Lian Li. Bad data could in theory leave a screen blank or confused until the fans are power-cycled.
>   FanLCD only sends pictures and display settings (brightness, frame rate) and never sends firmware updates, but
>   **no guarantee of any kind is given**.
> * **Tested on one PC only** (see [Tested hardware](#tested-hardware)). Other fans, receivers, firmware versions and
>   Windows setups may not work, or may behave differently.
> * **Runs as administrator.** Reading CPU sensors and the USB screens needs it. Only download FanLCD from this
>   repository's [Releases](../../releases) page.
> * **Not affiliated with Lian Li.** "Lian Li", "L-Connect", "TL" and "SL" are named only to say which hardware FanLCD works
>   with. FanLCD is not made, endorsed or supported by Lian Li Industrial Co., Ltd.
>
> You use FanLCD **at your own risk**. The software is provided "as is", without warranty (see [LICENSE](LICENSE)).

> [!CAUTION]
> **L-Connect and all Lian Li services must be closed.** L-Connect 3 and its background service(s) hold the fan screens,
> and FanLCD can't use them while those run. Quit L-Connect and stop/disable the Lian Li services before using FanLCD.
> FanLCD checks this at every start and offers to close them for you
> ([details](#running-next-to-fancontrol-and-l-connect)).

---

## FanLCD works together with FanControl and HWiNFO

FanLCD is a **lightweight companion app**: it only draws on the fan screens. It does **not** control fan speeds or lighting.
The idea is to replace L-Connect with better tools: **FanControl** for much more flexible fan control (curves from any
sensor, mixing, hysteresis), **HWiNFO** for sensors, and FanLCD for the screens. Use it together with:

| Job | Program | Notes |
| --- | --- | --- |
| **Fan speeds** (curves, quiet/boost) | [FanControl](https://getfancontrol.com/) | FanControl is the main tool for good fan control. Lian Li UNI / wireless fans only show up in FanControl with a **Lian Li plugin** in FanControl's `Plugins` folder; without one, FanControl can't see or control them. |
| **Lighting** | the Lian Li plugin, or your motherboard's ARGB software | Depends on the plugin and on how the fans are connected. |
| **Sensors** (temperatures, power, PSU, VRM …) | [HWiNFO](https://www.hwinfo.com/) | One HWiNFO with *Shared Memory Support* can feed both FanLCD and FanControl (through FanControl's HWiNFO plugin). |
| **Fan screens** | **FanLCD** | Gauges, clock, pictures, GIFs. |

**Lian Li plugins for FanControl:**
* Wired UNI hubs (UNI SL, AL, SL-Infinity, SL v2, AL v2): [FanControl.LianLi](https://github.com/EightB1ts/FanControl.LianLi).
* Wireless fans (L-Wireless receiver: TL / SL / SL-INF / CL Wireless): you need a plugin that supports the wireless receiver.
  The tested PC uses a plugin that appears in FanControl as *"Lian Li Uni (Lighting)"*. Check the plugin's own page for the fans it supports.

FanLCD, FanControl with a Lian Li plugin, and L-Connect all talk to Lian Li hardware, but in different ways. FanLCD uses only
the screens' own USB connection, so it runs fine next to FanControl. L-Connect should be closed while either of them runs
(see [below](#running-next-to-fancontrol-and-l-connect)). FanLCD's **System check** shows whether FanControl and HWiNFO are running.

## A real setup

<p align="center"><img src="docs/images/real-setup.jpg" width="300" alt="Three Lian Li TL Wireless LCD fans showing CPU, GPU and PSU power gauges"></p>

Three TL Wireless LCD fans on the tested PC, running FanLCD with FanControl (Lian Li plugin) and HWiNFO, L-Connect closed:

| Screen | Shows |
| --- | --- |
| Top | CPU temperature (`cpu.temp`) with CPU load as an extra line, *Arctic Dial*-style blocks with scale marks |
| Middle | GPU temperature (`gpu.temp`) with GPU load |
| Bottom | **Four readings on one screen:** total PSU output power from the Corsair AX1200i (`psu.power`, via HWiNFO), title hidden, with three extra lines: CPU power, GPU power and PSU efficiency (`hwinfo:Corsair AX1200i\|PSU Efficiency`) |

> [!NOTE]
> **The bottom screen depends on this PC's power supply.** Total power, PSU efficiency and the other PSU readings come from
> the **Corsair AX1200i**, a PSU with a USB monitoring link that HWiNFO can read. Most power supplies have no such link and
> report **nothing** to the PC, so those readings won't exist on your system. Readings like these need a "smart" PSU that
> HWiNFO supports (for example Corsair AXi / HXi / some RMi models, or other brands' digital PSUs with a USB link) and that
> no other program is holding (see the [Corsair PSU note](#hwinfo-sensors-recommended)).
>
> Without such a PSU you can still show **CPU power** (`cpu.power`) and **GPU power** (`gpu.power`). Their sum is a useful
> estimate of system load, but not the wall or PSU power.

## Contents

* [FanLCD works together with FanControl and HWiNFO](#fanlcd-works-together-with-fancontrol-and-hwinfo)
* [A real setup](#a-real-setup)
* [Features](#features)
* [Download and install](#download-and-install)
* [First setup](#first-setup)
* [HWiNFO sensors (recommended)](#hwinfo-sensors-recommended)
* [Screens, positions and rotation](#screens-positions-and-rotation)
* [What a screen can show](#what-a-screen-can-show)
* [Themes, ring styles and sizes](#themes-ring-styles-and-sizes)
* [Running next to FanControl and L-Connect](#running-next-to-fancontrol-and-l-connect)
* [Troubleshooting](#troubleshooting)
* [Uninstall](#uninstall)
* [Tested hardware](#tested-hardware)
* [Building from source](#building-from-source)
* [Support FanLCD](#support-fanlcd)
* [Credits and licences](#credits-and-licences)

## Features

* **Up to four readings on one screen**: a big value plus up to **three extra lines** (e.g. total PSU power with CPU power,
  GPU power and PSU efficiency below it). That's more than the built-in sensor styles of L-Connect 3 offered for the
  TL Wireless LCD on the tested setup (at the time of writing), and any sensor HWiNFO knows can be used.
* **Sensors from HWiNFO** (every reading, including motherboard VRM/MOS, PSU and drives) or from the built-in
  LibreHardwareMonitor library, or **Auto**: HWiNFO when it's running, built-in otherwise.
* **11 built-in themes** plus **8 custom theme slots**. Save, rename, restore, import and export themes as files.
* **Ring styles**: smooth or blocks, scale marks with min/max numbers, flat or round ends, glow and rainbow.
* **Every element can be resized and moved**: title, value, unit, extra lines and min/max numbers. The title can be hidden to make the value bigger.
* **Any number of screens, any mounting**: each screen gets a position name and a rotation (0/90/180/270°). **Identify screens** shows an arrow on every screen so you can tell which is which.
* **Other modes**: clock, picture, animated GIF, test pattern, off.
* **Normal setup program** with optional Start menu and desktop shortcuts, start with Windows and an uninstaller, or a **portable zip**.
* **Finds L-Connect and Lian Li services** that would block the screens and offers to close them.
* **System check** (tray menu or settings header): shows at a glance whether the fan screens were found, Lian Li software is running,
  HWiNFO is running with shared memory on, and FanControl is running, with buttons to start or fix each.
* **Live preview**: the settings window shows exactly what the screen will show.
* Light/dark settings window that follows your Windows theme.

## Download and install

### Before you start

* **Close L-Connect completely**, including its background service, because it holds the screens. See
  [Running next to FanControl and L-Connect](#running-next-to-fancontrol-and-l-connect).
* Windows 10 or 11, 64-bit. .NET Framework 4.8 is already part of Windows.

### Step by step

1. From the latest [release](../../releases/latest), download **`FanLCD-Setup-<version>.exe`**
   (and, optionally, `SHA256SUMS.txt`).
2. *(Optional)* **Check that the file is genuine.** Compare its checksum with the line in `SHA256SUMS.txt`:
   ```powershell
   Get-FileHash .\FanLCD-Setup-1.0.0.exe -Algorithm SHA256
   ```
3. **Run the setup.** Windows will probably show **"Windows protected your PC"**. This is expected; see
   [Why Windows warns about FanLCD](#why-windows-warns-about-fanlcd-smartscreen) for the reason and what to click.
   Accept the administrator prompt.
4. Read the notice (what FanLCD is, the risks, not affiliated with Lian Li) and choose your options:

   | Option | Default | What it does |
   | --- | --- | --- |
   | Start menu shortcut | on | Adds *FanLCD* to the Start menu. |
   | Desktop shortcut | off | Adds a *FanLCD* icon to the desktop. |
   | Start FanLCD with Windows | on | Scheduled task that starts FanLCD at logon with administrator rights, 20 s after login, without a prompt each time. Recommended: the screens only update while FanLCD runs. |
   | Run FanLCD now | on | Last page of the setup. Starts FanLCD; the first time, the settings window opens ([First setup](#first-setup)). |

   FanLCD is installed to `C:\Program Files\FanLCD\` and gets an entry in *Settings → Apps*.
5. FanLCD lives in the **tray** (next to the clock; check the hidden-icons arrow). Double-click the icon for the settings,
   right-click for the menu. Starting FanLCD again from the Start menu also opens the settings.

About 45 seconds after start, FanLCD also gives a short heads-up if HWiNFO is needed but not running, or if FanControl is
installed but not running. Click the notification, or open **System check** from the tray menu, for details and buttons.

When FanLCD starts it checks two things and tells you in a window if something is wrong:
* **Lian Li software is running** (L-Connect or its services) → it offers to close them ([details](#running-next-to-fancontrol-and-l-connect)).
* **No fan screens found** → it lists the usual reasons (L-Connect, receiver/USB hub not connected, fans without power,
  unsupported model) and keeps looking every 10 seconds, so screens that appear later are picked up automatically.

### Why Windows warns about FanLCD (SmartScreen)

When you run the FanLCD setup (or the portable `FanLCD.exe`) for the first time, Windows shows a blue or red box: **"Windows protected your PC — Microsoft
Defender SmartScreen prevented an unrecognized app from starting."**

**Why it happens:** SmartScreen trusts programs that are either **code-signed** with a paid certificate that identifies
the publisher, or **downloaded by many people** for a while. FanLCD is a free hobby project: it is not code-signed, and
a new version hasn't built up that reputation yet. The warning says *Windows doesn't know this program*. It does **not**
mean a virus was found; if Microsoft Defender had found something, it would say so and quarantine the file.

**What to check before you run it:**
* You downloaded it from this repository's [Releases](../../releases) page, not from somewhere else.
* *(Optional)* The SHA256 checksum matches the line in `SHA256SUMS.txt` on the release page (see step 2 above).
* The source code is all here. Every release is built by GitHub Actions from this code; the build log is public
  under [Actions](../../actions).

**How to run it anyway:**
1. In the warning box, click **More info** (the small link under the text).
2. A **Run anyway** button appears at the bottom. Click it.
3. Accept the administrator prompt.

You only need to do this once. After installing, FanLCD starts from Program Files and the startup task without the warning.

**Alternative, before running:** right-click the downloaded file (`FanLCD-Setup-….exe` or the portable zip) → **Properties** → on the *General* tab tick **Unblock**
(at the bottom, next to *Security*) → **OK**. For a `.zip`, unblock the zip *before* extracting it.

**If there is no "Run anyway" button:**
* **Smart App Control** (Windows 11, *Windows Security → App & browser control → Smart App Control*) blocks unsigned apps
  completely when it is **On**, and Microsoft offers no per-app exception. You'd have to switch Smart App Control off, which
  lowers your PC's protection; whether that's worth it is your decision. Reading Microsoft's
  [Smart App Control FAQ](https://support.microsoft.com/windows/smart-app-control-faq-285ea03d-fa88-4d56-882e-6698afdb7003) first is a good idea.
* On a **work or school PC**, your administrator decides which apps may run.

The real fix is code signing. The project may apply for free open-source signing (e.g. SignPath) once it is public;
until then, the warning will appear for every new version.

### Try it first, without installing

Download **`FanLCD-<version>-portable.zip`** instead of the setup:

1. Right-click the zip → *Properties* → tick **Unblock** → *OK* (avoids the SmartScreen warning for the files inside).
2. Extract it to a normal folder, e.g. `C:\Tools\FanLCD` (not a temporary folder, and not from inside the zip viewer).
3. Run `FanLCD.exe`.

Nothing is added to Program Files, the Start menu, *Apps* or autostart. FanLCD runs until you choose **Exit** in the tray
menu or log off; tick *Start with Windows* in the tray menu if you want it to start by itself. Settings go to
`C:\ProgramData\FanLCD\` and carry over if you install the setup version later. To remove a test: exit FanLCD, delete
the folder and, if you like, `C:\ProgramData\FanLCD\`.

For a quick hardware check, use **Identify screens** in the tray menu: every screen should show its number and an arrow
within a few seconds.

### Updating

Download the new `FanLCD-Setup-<version>.exe` and run it; you don't need to exit FanLCD first. The setup asks the running
FanLCD to close, replaces it, and your settings and themes are kept.

Settings, themes and the log are kept in `C:\ProgramData\FanLCD\`.

## First setup

1. In the tray menu or the settings header, click **Identify screens**. For 20 s every screen shows its number,
   its position name, its serial number and an arrow labelled **UP**.
2. In the settings window, pick a screen on the left and open the **Screen** tab:
   * **Position name**: what you call this screen, e.g. *Top fan*, *Front middle*, *Rear*.
   * **Rotation**: choose the value that makes the arrow point up on that fan (see [rotation](#screens-positions-and-rotation)).
3. **Content** tab: choose what the screen shows: mode *Gauge*, a sensor, a title, a unit, the range and the warning levels.
4. **Look** tab: pick a theme.
5. Click **Save & apply**. The screens update straight away, and FanLCD keeps running in the background from then on.

## HWiNFO sensors (recommended)

FanLCD can read every sensor HWiNFO shows: motherboard VRM/MOS temperatures, PSU power (e.g. Corsair AXi/HXi), drive
temperatures, per-core clocks and more. HWiNFO has to share them first:

1. Install and start **[HWiNFO](https://www.hwinfo.com/)**. *Sensors-only* mode is enough.
2. In the **Sensors** window, click the **gear icon** (bottom right) to open *Sensor Settings*.
3. Click **Main Settings** at the bottom of *Sensor Settings*. (The option is not on the *Sensor Settings* tabs.)
4. In *Main Settings*, on the **General / User Interface** tab, tick **Shared Memory Support**. Click **OK**, then **OK** again.
5. *(Optional but recommended)* In *Sensor Settings → General*, set **Polling Period** to **1000 ms** (or 500 ms) and
   click **Set**. HWiNFO only updates its values this often, so a 2000 ms period means the screens change every 2 s at best.
6. *(Optional)* Let HWiNFO start with Windows. Its *Main Settings* have an auto-start option, so FanLCD always finds it.
7. In FanLCD's settings, set **Sensors from** (bottom bar) to **Auto** or **HWiNFO only**. The header should now show
   **HWiNFO: connected, N sensors / N readings**. Click **Refresh** next to *Sensor* to reload the list.

| Status in FanLCD | Meaning |
| --- | --- |
| `connected, … readings` | Working. |
| `not found — start HWiNFO and tick … Shared Memory Support` | HWiNFO isn't running, or shared memory is off (step 4). |
| `shared memory switched off (free version: 12-hour limit …)` | The **free HWiNFO** switches shared memory off after 12 hours. Tick it again, or restart HWiNFO. In **Auto** mode FanLCD falls back to the built-in sensors in the meantime. |
| `could not open shared memory (…)` | Unexpected error; please open an issue with that line and your `FanLCD.log`. |

> [!IMPORTANT]
> **Corsair AXi / HXi power supplies (e.g. AX1200i) and FanControl**
>
> A Corsair PSU with a USB monitoring link can only be read reliably by **one** program at a time. FanControl's built-in
> sensor library reads it directly when its **PSU** sensors are enabled (in FanControl's settings; `"PSU": true` in its
> `userConfig.json`). Whichever program starts first gets the PSU, and the other loses it. HWiNFO then shows no
> *Corsair AX…* section, and FanLCD's `psu.power` / `psu.in` show `--`.
>
> **Fix:**
> 1. In **FanControl → Settings**, untick **PSU** and save. FanControl's fan curves rarely use PSU sensors; check that yours don't.
> 2. **Restart HWiNFO** (tray icon → Exit, then start it again) and check that the *Corsair AX…* section is back.
> 3. FanLCD picks up the PSU readings within a few seconds.
>
> HWiNFO then owns the PSU and shares it with FanLCD. FanControl can still use the PSU readings through its HWiNFO plugin.
> The same applies to Corsair iCUE: close it, because it also talks to the PSU.

HWiNFO readings appear in the sensor lists as `hwinfo:<sensor>|<label>`, e.g.
`hwinfo:Corsair AX1200i|PSU Power Out`. The short names (aliases) such as `cpu.temp` use HWiNFO automatically when it's available.

## Screens, positions and rotation

FanLCD finds every TL / SL Wireless LCD screen that is connected and keeps them apart by serial number, so any number of fans
in any position works: front intake, top radiator, bottom, side, or mixed.

<p align="center"><img src="docs/images/identify.png" alt="Identify screen at 0 and 90 degrees"></p>

* **Which screen is which?** Use **Identify screens**: the big number matches the order in the settings list, and the position name shows on the screen.
* **Rotation:** a fan can be mounted turned by 90°, 180° or 270°, for example on a top radiator or upside down. Open the
  **Screen** tab and pick the rotation that makes the arrow point up. *90° clockwise* turns the picture a quarter turn clockwise.
* **Swap what two screens show:** change the **Serial number** of each entry, or rename the positions.

## What a screen can show

| Mode | What it shows |
| --- | --- |
| **Gauge** | Ring gauge with a big value, an optional title and up to 3 extra lines. A picture can be put behind it. |
| **Clock** | Time and date (24 h or 12 h). |
| **Image** | A still picture (PNG/JPG), cropped to the round screen. |
| **Gif** | An animated GIF. |
| **Test** | The identify pattern. |
| **Off** | Black screen. |

<p align="center"><img src="docs/images/extra-lines.png" alt="Gauge with 0 to 3 extra lines"></p>

**Sensor names (aliases).** They work with HWiNFO and with the built-in library:

| Alias | Reading |
| --- | --- |
| `cpu.temp`, `cpu.ccd1`, `cpu.ccd2` | CPU temperature (Tctl/Tdie), per-CCD temperatures |
| `cpu.load`, `cpu.power`, `cpu.clock` | CPU total load, package power, average clock |
| `gpu.temp`, `gpu.hotspot`, `gpu.memtemp` | GPU edge, hot spot and memory temperature |
| `gpu.load`, `gpu.power`, `gpu.clock`, `gpu.fan`, `gpu.vram` | GPU load, power, clock, fan speed, VRAM used (GB) |
| `ram.load`, `ram.used` | Memory load (%), memory used (GB) |
| `mb.vrm` | Motherboard VRM / MOS temperature |
| `psu.power`, `psu.in` | PSU output and input power. **Only with a PSU that has a USB monitoring link** that HWiNFO supports (e.g. Corsair AXi/HXi); most PSUs don't report anything. **HWiNFO only**, and no other program (FanControl PSU sensors, iCUE) may be holding it. |

Anything else: pick an `hwinfo:…` entry or a built-in `/…` identifier from the list, or use **List sensors…** in the tray menu,
which writes every sensor with its exact name to `C:\ProgramData\FanLCD\sensors.txt`.

## Themes, ring styles and sizes

<p align="center"><img src="docs/images/themes.png" alt="The 11 built-in themes"></p>

A theme sets the colours, background, ring width, glow/rainbow and the ring style. On the **Look** tab:

* **Save to theme** stores the current look in the selected theme. A changed built-in theme is marked *(changed)*;
  **Restore default** brings back the original.
* **8 custom slots**: select *Slot N: (empty)*, then **Save into slot…** and give it a name. **Rename…** and **Clear slot**
  manage slots; **Revert to saved** undoes unsaved edits.
* **Import… / Export…** share themes as `.fanlcdtheme` files (plain text).
* **Copy look to all screens** applies this screen's look to all the others; what they show stays as it is.

<p align="center"><img src="docs/images/ring-styles.png" alt="Smooth ring, blocks, scale marks"></p>

**Sizes & position** tab: resize the title, value, unit, extra lines and min/max numbers (50–200 %) and move them up or down. On the
**Content** tab, untick **show title** to hide the title; the value moves up and gets bigger.

<p align="center"><img src="docs/images/sizes.png" alt="Default sizes, enlarged elements, hidden title"></p>

## Running next to FanControl and L-Connect

* **FanLCD checks for Lian Li software at every start.** If L-Connect or a Lian Li service is running, a window lists what was
  found and offers **Close them now**: it stops the services and closes the programs. Optionally it also sets the services
  to *Manual* so they don't start with Windows (undo in the Windows *Services* app). Nothing is changed unless you click it.
  You can choose **Don't warn me again**, and run the check any time from the tray menu → **Check for Lian Li software…**.
* **L-Connect 3 must not run** while FanLCD drives the screens. Both talk to the same USB device, and whichever opens it first wins.
  Quit L-Connect from its tray icon **and** stop or disable its background service (Windows *Services* app, look for the
  Lian Li / L-Connect service), or uninstall it. If FanLCD shows "No LCD screens found. Is L-Connect still running?", this is the reason.
* **Fan speeds and lighting** are not FanLCD's job. [FanControl](https://getfancontrol.com/) with a Lian Li plugin
  controls the fans while FanLCD drives the screens (see [FanLCD works together with FanControl and HWiNFO](#fanlcd-works-together-with-fancontrol-and-hwinfo)). FanLCD uses only the screens' own USB connection, not the wireless
  dongle, so the two don't get in each other's way.
* **CPU sensors without HWiNFO** need the [PawnIO](https://pawnio.eu/) driver (installed with FanControl / LibreHardwareMonitor,
  or `winget install PawnIO`). With **Sensors from: HWiNFO only** FanLCD doesn't load the built-in library or the driver at all,
  which also helps if an anti-cheat system objects to the driver.

## Troubleshooting

| Problem | What to try |
| --- | --- |
| Not sure what's wrong | Tray menu → **System check**: screens, Lian Li software, HWiNFO and FanControl status in one window. |
| "Windows protected your PC" | Expected for a new, unsigned app; see [Why Windows warns about FanLCD](#why-windows-warns-about-fanlcd-smartscreen). |
| "No LCD screens found" | L-Connect or its service is still running: tray menu → **Check for Lian Li software…** → **Close them now**. Check the fans' USB receiver/hub is connected. |
| Screens show nothing new / a stale picture | Exit FanLCD from the tray and start it again. If that doesn't help, power-cycle the fans (shut down, or unplug the receiver for 10 s). |
| PSU power (`psu.power` / `psu.in`) shows `--` | Only one program can read a Corsair AXi/HXi PSU. If FanControl's **PSU** sensors (or iCUE) are on, turn them off and restart HWiNFO; see [the note in the HWiNFO section](#hwinfo-sensors-recommended). |
| A value shows `--` | The sensor wasn't found. Check its name (tray → **List sensors…**); for `hwinfo:` sensors check the HWiNFO status. |
| Values update slowly | Lower *Update every (ms)* in the bottom bar and HWiNFO's *Polling Period*. |
| Picture is sideways | Set the screen's **Rotation** (Screen tab) using **Identify screens**. |
| Something else | Open an [issue](../../issues) and attach `C:\ProgramData\FanLCD\FanLCD.log`. Turn on `debug_log = true` in the settings file for more detail. |

## Uninstall

Tray menu → **Uninstall FanLCD…**, or *Windows Settings → Apps → FanLCD → Uninstall*. This closes FanLCD and removes the
program, the shortcuts and the startup task. At the end you're asked whether to delete your settings and themes in
`C:\ProgramData\FanLCD\` too.

## Tested hardware

FanLCD has been developed and tested on **one** PC:

| Part | Model |
| --- | --- |
| Fans with screens | 3 × Lian Li **TL Wireless LCD** (screen USB ID `1CBE:0006`) via the Lian Li wireless receiver / USB hub |
| Other Lian Li hardware in the PC | SL-INF wireless and SL wireless fans, Galahad II Trinity Performance AIO (not used by FanLCD) |
| OS | Windows 11 |
| CPU / board | AMD Ryzen 9 7950X3D, ASRock X870E Taichi |
| GPU | Gigabyte Radeon RX 9070 Gaming OC 16G |
| PSU | Corsair AX1200i (read through HWiNFO) |
| Software alongside | HWiNFO 8.26 (free), FanControl v287 with a Lian Li wireless plugin |

**SL Wireless LCD** fans (`1CBE:0005`) use the same protocol in the code this is based on and are detected, but they have
**not been tested**. Reports for other setups are welcome as [issues](../../issues), whether it works or not.

## Building from source

Requirements: Windows with the .NET SDK 8 (or Visual Studio 2022) and the .NET Framework 4.8 developer pack.

```powershell
git clone https://github.com/SaLei86/FanLCD
cd FanLCD
dotnet build src/FanLCD/FanLCD.csproj -c Release
# -> src/FanLCD/bin/Release/net48/FanLCD.exe + libraries
# setup program (needs Inno Setup 6): iscc installer\FanLCD.iss  -> out\FanLCD-Setup-1.0.0.exe
```

Every push is built by GitHub Actions, which also compiles the setup program (`installer/FanLCD.iss`, Inno Setup 6) and the
portable zip; tagged versions (`v*`) become releases.
The settings file format is described in [docs/CONFIGURATION.md](docs/CONFIGURATION.md).

## Support FanLCD

FanLCD is free, open source and made in spare time. **If it works on your PC and you enjoy what it does, please consider
buying me a coffee.** It keeps the project going: testing on more hardware, new features and fixes.

<p><a href="https://ko-fi.com/salei18509"><img src="https://ko-fi.com/img/githubbutton_sm.svg" alt="Support me on Ko-fi"></a></p>

Bug reports, tested-hardware reports and pull requests help just as much. See [Issues](../../issues).

## Credits and licences

* FanLCD is released under the [MIT License](LICENSE).
* The LCD protocol is based on **[lian-li-linux](https://github.com/sgtaziz/lian-li-linux)** by sgtaziz (MIT).
* Bundled libraries: LibreHardwareMonitor (MPL-2.0), DiskInfoToolkit, RAMSPDToolkit, BlackSharp (MPL-2.0),
  HidSharp (Apache-2.0), System.Memory and friends (MIT). See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
* HWiNFO is a product of Martin Malík (REALiX). FanLCD only reads its shared memory and does not include any HWiNFO code.
* The icon, themes and screen designs are original.
