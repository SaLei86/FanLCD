# Settings file reference

Everything in the settings window is stored in `C:\ProgramData\FanLCD\FanLCD.ini`. You normally don't need to edit it,
but hand edits are fine: FanLCD notices the change and applies it within a few seconds (or use tray → **Reload settings**).
Lines starting with `#` are comments. Colours are `#RRGGBB`.

## `[general]`

| Key | Default | Meaning |
| --- | --- | --- |
| `update_ms` | `1000` | How often gauges are redrawn (250–10000 ms). |
| `jpeg_quality` | `90` | Picture quality sent to the screens (50–100). |
| `sensors_hwinfo` | `true` | Read HWiNFO's shared memory. |
| `sensors_library` | `true` | Use the built-in library (LibreHardwareMonitor). With both on, each reading comes from whichever has it. |
| `prefer_library` | `false` | Both on: try the built-in library first (default: HWiNFO first). |
| `library_cpu`, `library_gpu`, `library_memory` | `true` | What the built-in library reads. |
| `library_storage`, `library_psu`, `library_controllers` | `false` | Drives; Corsair HXi / RMi PSUs over USB (not AXi); fan controllers such as Corsair Commander or NZXT. |
| `sensor_source` | | Older files only: `auto`, `hwinfo` or `lhm`; read once and replaced by the keys above. |
| `gpu` | *(empty)* | Part of the GPU name to prefer when there are several (e.g. `9070`). |
| `motherboard_sensors` | `false` | Built-in library: also read motherboard sensors (needs the PawnIO driver). |
| `debug_log` | `false` | Write detailed information to `FanLCD.log`. |

## `[screen1]`, `[screen2]`, …

One section per screen.

| Key | Meaning |
| --- | --- |
| `serial` | Screen serial number (shown by **Identify screens**). |
| `position` | Your name for the screen, e.g. `Top fan`. |
| `mode` | `gauge`, `clock`, `image`, `gif`, `test` or `off`. |
| `rotate` | `0`, `90`, `180` or `270` (clockwise). |
| `brightness` | 0–100 %. |
| `theme` | Theme name; the theme is applied first and the keys below override it. |

**Gauge content**

| Key | Meaning |
| --- | --- |
| `sensor` | Main reading: an alias (`cpu.temp`, `gpu.load`, `psu.power` …), `hwinfo:<sensor>\|<label>`, or a built-in `/…` identifier. |
| `label`, `unit`, `decimals` | Title above the value, unit after it, decimals (0–2). |
| `show_title` | `false` hides the title; the value moves up and grows. |
| `min`, `max` | Ring range. |
| `warn`, `crit` | From these values the ring fades to the warn / critical colour. |
| `sensor2` … `sensor4`, `label2` …, `unit2` …, `decimals2` … | Up to three extra lines under the value. |

**Look**

| Key | Meaning |
| --- | --- |
| `color`, `warn_color`, `crit_color` | Ring colours (normal / warning / critical). |
| `text_color`, `track_color` | Text colour, colour of the unfilled ring. |
| `bg_color`, `bg_color2` | Background gradient: centre and edge. |
| `thickness` | Ring width in pixels (6–60). |
| `glow`, `rainbow` | Glow behind the ring; rainbow-coloured ring. |
| `segments` | `0` = smooth ring, otherwise number of blocks (e.g. 30). |
| `ticks` | Scale marks inside the ring plus min/max numbers. |
| `flat_ends` | Square ring ends instead of round ones. |

**Layout** (sizes in %, 100 = automatic; shifts in pixels, positive = down)

| Key | Range |
| --- | --- |
| `title_size`, `value_size`, `unit_size`, `numbers_size` | 50–200 |
| `line_size` | 50–150 (extra lines) |
| `ring2_sensor` | Inner ring, thinner, inside the main one (empty = none), e.g. a fan RPM |
| `ring2_min`, `ring2_max` | Range of the inner ring |
| `ring2_color` | `#RRGGBB` colour of the inner ring |
| `ring3_sensor` | Outer ring along the screen edge (empty = none) |
| `ring3_min`, `ring3_max` | Range of the outer ring |
| `ring3_color` | `#RRGGBB` colour of the outer ring |
| `ring2_levels`, `ring3_levels` | `true` = colour the ring by its warn / crit levels |
| `ring2_warn`, `ring2_crit`, `ring3_warn`, `ring3_crit` | Levels for those colours |
| `ring2_warn_color`, `ring2_crit_color`, `ring3_…` | `#RRGGBB` warn / crit colours of the extra rings |
| `ring2_rainbow`, `ring3_rainbow` | Rainbow sweep instead of a single colour |
| `ring2_segments`, `ring3_segments` | Number of blocks (0 = smooth) |
| `ring2_flat_ends`, `ring2_glow` (and `ring3_…`) | Square ends / glow |
| `unit_custom`, `unit2_custom` … `unit4_custom` | `false` (default) = unit comes from the sensor; `true` = use the `unit…` text as typed |
| `lines_bold` | `true` / `false`: values of the extra lines in bold |
| `title_bold`, `unit_bold` | `true` / `false`: main title / unit in bold |
| `label2_bold` … `label4_bold`, `unit2_bold` … `unit4_bold` | `true` / `false`: an extra line's title / unit in bold |
| `line2_shift` … `line4_shift` | −200…200 px: move one extra line (+ = down), added to `lines_shift` |
| `title_shift`, `value_shift`, `lines_shift` | −80 … 80 |

**Pictures and clock**

| Key | Meaning |
| --- | --- |
| `image` | Path to a PNG/JPG (image mode, or behind a gauge) or a GIF (gif mode). |
| `background_dim` | Darkens a picture behind a gauge (0–100 %). |
| `clock_24h` | 24-hour clock. |

## Theme files (`.fanlcdtheme`)

Your themes are in `C:\ProgramData\FanLCD\themes\`: `slot1.fanlcdtheme` … `slot8.fanlcdtheme`, and
`builtin-<name>.fanlcdtheme` for your saved changes to a built-in theme. A theme file holds `name` plus any of the look
and layout keys above (`accent`, `warn`, `crit`, `text`, `track`, `bg1`, `bg2`, `thickness`, `glow`, `rainbow`,
`segments`, `ticks`, `flat_ends`, `title_size` … `lines_shift`).
