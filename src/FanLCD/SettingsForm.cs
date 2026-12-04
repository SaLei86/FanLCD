using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using FanLCD.Util;

namespace FanLCD
{
    /// <summary>Settings window: per-screen mode, sensors, colours, picture, rotation, with live preview.</summary>
    internal sealed class SettingsForm : Form
    {
        readonly AppSettings _settings;
        SensorHub _sensors;
        readonly HashSet<string> _connected;
        readonly Action _identify, _applied, _systemCheck;
        readonly AppActions _app;
        readonly ToolTip _tip = new ToolTip();
        readonly List<string> _sensorItems;
        bool _loading;
        ScreenSettings _cur;

        readonly ListBox _list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly ComboBox _serial = DropDownList(), _mode = DropDownList(), _rotate = DropDownList(), _theme = DropDownList();
        readonly Button _cBg1 = ColorButton(), _cBg2 = ColorButton();
        readonly NumericUpDown _thick = new NumericUpDown { Minimum = 6, Maximum = 60, Width = 55 };
        readonly NumericUpDown _segments = new NumericUpDown { Minimum = 0, Maximum = 60, Width = 55 };
        readonly CheckBox _ticks = new CheckBox { Text = "scale marks", AutoSize = true }, _flat = new CheckBox { Text = "flat ends", AutoSize = true };
        readonly CheckBox _glow = new CheckBox { Text = "glow", AutoSize = true }, _rainbow = new CheckBox { Text = "rainbow ring", AutoSize = true };
        readonly ComboBox _sensor = Editable(), _sensor2 = Editable(), _sensor3 = Editable(), _sensor4 = Editable(), _ring2 = Editable(), _ring3 = Editable();
        readonly NumericUpDown _r2Min = Num(), _r2Max = Num(), _r3Min = Num(), _r3Max = Num();
        readonly Button _cRing2 = ColorButton(), _cRing3 = ColorButton();
        // extra ring styles (same options as the main ring)
        readonly CheckBox _r2Lv = new CheckBox { Text = "warn / crit colours", AutoSize = true }, _r3Lv = new CheckBox { Text = "warn / crit colours", AutoSize = true };
        readonly NumericUpDown _r2Warn = Num(), _r2Crit = Num(), _r3Warn = Num(), _r3Crit = Num();
        readonly Button _cR2Warn = ColorButton(), _cR2Crit = ColorButton(), _cR3Warn = ColorButton(), _cR3Crit = ColorButton();
        readonly CheckBox _r2Rb = new CheckBox { Text = "rainbow", AutoSize = true }, _r3Rb = new CheckBox { Text = "rainbow", AutoSize = true };
        readonly CheckBox _r2Flat = new CheckBox { Text = "flat ends", AutoSize = true }, _r3Flat = new CheckBox { Text = "flat ends", AutoSize = true };
        readonly CheckBox _r2Glow = new CheckBox { Text = "glow", AutoSize = true }, _r3Glow = new CheckBox { Text = "glow", AutoSize = true };
        readonly NumericUpDown _r2Seg = new NumericUpDown { Minimum = 0, Maximum = 60, Width = 55 }, _r3Seg = new NumericUpDown { Minimum = 0, Maximum = 60, Width = 55 };
        // units: from the sensor unless "custom"
        readonly CheckBox _cuUnit = Custom(), _cuUnit2 = Custom(), _cuUnit3 = Custom(), _cuUnit4 = Custom();
        static CheckBox Custom() => new CheckBox { Text = "own", AutoSize = true, Margin = new Padding(2, 6, 0, 0) };
        readonly TextBox _label = new TextBox(), _unit = new TextBox(), _label2 = new TextBox(), _unit2 = new TextBox(), _label3 = new TextBox(), _unit3 = new TextBox(), _label4 = new TextBox(), _unit4 = new TextBox(), _image = new TextBox();
        readonly NumericUpDown _min = Num(), _max = Num(), _warn = Num(), _crit = Num();
        readonly NumericUpDown _dec = new NumericUpDown { Minimum = 0, Maximum = 2, Width = 50 };
        readonly NumericUpDown _dec2 = new NumericUpDown { Minimum = 0, Maximum = 2, Width = 50 };
        readonly NumericUpDown _dec3 = new NumericUpDown { Minimum = 0, Maximum = 2, Width = 50 };
        readonly NumericUpDown _dec4 = new NumericUpDown { Minimum = 0, Maximum = 2, Width = 50 };
        readonly NumericUpDown _lineScale = Pct(150);
        readonly CheckBox _linesBold = new CheckBox { Text = "bold values", AutoSize = true };
        readonly CheckBox _bTitle = Bold(), _bUnit = Bold(), _bLabel2 = Bold(), _bUnit2 = Bold(), _bLabel3 = Bold(), _bUnit3 = Bold(), _bLabel4 = Bold(), _bUnit4 = Bold();
        readonly NumericUpDown _shift2 = Shift(200), _shift3 = Shift(200), _shift4 = Shift(200);
        static CheckBox Bold() => new CheckBox { Text = "B", AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Margin = new Padding(2, 5, 8, 3) };
        readonly NumericUpDown _titleSize = Pct(200), _valueSize = Pct(200), _unitSize = Pct(200), _numSize = Pct(200);
        readonly NumericUpDown _titleShift = Shift(), _valueShift = Shift(), _linesShift = Shift();
        readonly TextBox _position = new TextBox { Width = 160 };
        readonly CheckBox _showTitle = new CheckBox { Text = "show title", AutoSize = true, Checked = true };
        static NumericUpDown Pct(int max) => new NumericUpDown { Minimum = 50, Maximum = max, Increment = 5, Width = 55, Value = 100 };
        static NumericUpDown Shift(int range = 80) => new NumericUpDown { Minimum = -range, Maximum = range, Increment = 2, Width = 55 };
        readonly TrackBar _dim = Slider(), _bright = Slider();
        readonly CheckBox _h24 = new CheckBox { Text = "24-hour clock", AutoSize = true };
        readonly Button _cAccent = ColorButton(), _cWarn = ColorButton(), _cCrit = ColorButton(), _cText = ColorButton(), _cTrack = ColorButton();
        readonly NumericUpDown _update = new NumericUpDown { Minimum = 250, Maximum = 10000, Increment = 250, Width = 80 };
        readonly NumericUpDown _quality = new NumericUpDown { Minimum = 50, Maximum = 100, Width = 60 };
        readonly Button _saveAsNew = new Button { Text = "Save as new theme…", AutoSize = true };
        readonly Button _saveTheme = new Button { Text = "Save to theme", AutoSize = true },
                        _restoreTheme = new Button { Text = "Restore default", AutoSize = true },
                        _renameTheme = new Button { Text = "Rename…", AutoSize = true },
                        _clearTheme = new Button { Text = "Clear slot", AutoSize = true };
        // Sensor sources (App settings): any combination of HWiNFO and the built-in library.
        readonly CheckBox _sHw = new CheckBox { Text = "HWiNFO (shared memory)", AutoSize = true };
        readonly CheckBox _sLib = new CheckBox { Text = "Built-in library (LibreHardwareMonitor)", AutoSize = true };
        readonly CheckBox _sPreferLib = new CheckBox { Text = "when both have a reading, use the built-in one first", AutoSize = true };
        readonly CheckBox _sCpu = new CheckBox { Text = "CPU", AutoSize = true }, _sGpu = new CheckBox { Text = "GPU", AutoSize = true },
            _sMem = new CheckBox { Text = "memory", AutoSize = true }, _sMb = new CheckBox { Text = "motherboard", AutoSize = true },
            _sStorage = new CheckBox { Text = "drives", AutoSize = true }, _sPsu = new CheckBox { Text = "PSU", AutoSize = true },
            _sCtl = new CheckBox { Text = "controllers", AutoSize = true };
        readonly StatusLine _hwState = new StatusLine(), _fcState = new StatusLine();
        bool? _hwInstalled, _fcInstalled;   // looked up once per window (registry), running state every 2 s
        bool _hwUp;
        readonly PictureBox _preview = new PictureBox { Width = 300, Height = 300, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
        readonly Label _reading = new Label { AutoSize = false, Width = 300, Height = 110 };
        readonly Timer _previewTimer = new Timer { Interval = 250 };
        readonly Dictionary<string, Image> _imageCache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);

        static ComboBox DropDownList() => new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
        static ComboBox Editable() => new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = 260, DropDownWidth = 680, MaxDropDownItems = 25 };
        static NumericUpDown Num() => new NumericUpDown { Minimum = -1000, Maximum = 100000, DecimalPlaces = 1, Width = 70 };
        static TrackBar Slider() => new TrackBar { Minimum = 0, Maximum = 100, TickFrequency = 10, Width = 200, AutoSize = false, Height = 30 };
        static Button ColorButton() => new Button { Width = 50, Height = 24, FlatStyle = FlatStyle.Flat };

        /// <summary>Small wrench drawn in code (no image files, follows the theme's text colour).</summary>
        public static Bitmap WrenchIcon(Color c, int size = 18)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float k = size / 18f;
                using (var pen = new Pen(c, 3.2f * k) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                    g.DrawLine(pen, 3.5f * k, 14.5f * k, 10f * k, 8f * k);                   // handle
                using (var br = new SolidBrush(c)) g.FillEllipse(br, 7.5f * k, 1.5f * k, 9f * k, 9f * k); // head
                g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;   // cut the jaw open
                using (var clear = new SolidBrush(Color.Transparent))
                {
                    var st = g.Save();
                    g.TranslateTransform(12f * k, 6f * k); g.RotateTransform(-45);
                    g.FillRectangle(clear, -1.6f * k, -7f * k, 3.2f * k, 5.6f * k);
                    g.FillEllipse(clear, -1.6f * k, -2.8f * k, 3.2f * k, 3.2f * k);
                    g.Restore(st);
                }
            }
            return bmp;
        }

        /// <summary>Header status. Red only when a program is installed but not running or not working;
        /// a program that isn't installed (or isn't used) is not a problem.</summary>
        void UpdateStatus()
        {
            bool hwRun = SystemCheck.HwInfoRunning, fcRun = SystemCheck.FanControlRunning;
            if (_hwInstalled == null) _hwInstalled = hwRun || SystemCheck.HwInfoExe() != null;
            if (_fcInstalled == null) _fcInstalled = fcRun || SystemCheck.FanControlExe() != null;
            bool hwShares = _sensors?.HwInfoState?.StartsWith("connected") == true;
            _hwUp = hwRun && hwShares;

            if (!_settings.UseHwInfo) _hwState.Set(null, StatusLine.State.Ok, null);           // not used: say nothing
            else if (_hwUp) _hwState.Set("HWiNFO connected", StatusLine.State.Ok, null);
            else if (hwRun) _hwState.Set("HWiNFO: shared memory off", StatusLine.State.Problem,
                "HWiNFO runs but doesn't share its readings. The free HWiNFO stops sharing after 12 hours:\nrestart HWiNFO (tray icon → Exit, then start it). Click for the system check.");
            else if (_hwInstalled == true) _hwState.Set("HWiNFO not running", StatusLine.State.Problem,
                "HWiNFO is installed but not running. Start it (with Shared Memory Support on). Click for the system check.");
            else _hwState.Set("HWiNFO not installed", StatusLine.State.Off,
                "HWiNFO isn't installed; readings come from the built-in library. Untick HWiNFO in App settings → Sensors to hide this.");

            if (fcRun) _fcState.Set("FanControl running", StatusLine.State.Ok, null);
            else if (_fcInstalled == true) _fcState.Set("FanControl not running", StatusLine.State.Problem,
                "FanControl is installed but not running, so your fans aren't controlled by it. Click for the system check.");
            else _fcState.Set(null, StatusLine.State.Ok, null);
            foreach (var l in new[] { _hwState, _fcState }) _tip.SetToolTip(l, l.Tip ?? "");
        }

        /// <summary>Draws the whole window in one pass (WS_EX_COMPOSITED), so resizing leaves no trails or flicker.</summary>
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x02000000; return cp; }
        }

        public SettingsForm(AppSettings settings, SensorHub sensors, IEnumerable<string> connectedSerials, Action identify, Action applied, Action systemCheck = null, AppActions app = null)
        {
            _app = app ?? new AppActions();
            _settings = settings;
            _sensors = sensors;
            _connected = new HashSet<string>(connectedSerials, StringComparer.OrdinalIgnoreCase);
            _identify = identify;
            _systemCheck = systemCheck;
            _applied = applied;

            // Every connected screen gets an entry, even without a [screen] section yet.
            foreach (var serial in _connected.Where(s => _settings.Screens.All(x => x.Serial != s)))
                _settings.Screens.Add(new ScreenSettings { Name = "screen" + (_settings.Screens.Count + 1), Serial = serial, Mode = ScreenMode.Clock });

            // Show the window right away with the shortcuts; the full sensor list (slow: reads all hardware) follows.
            _sensorItems = SensorHub.Aliases.Select(a => SensorHub.AliasText.TryGetValue(a, out var w) ? $"{a}   ({w})" : a).ToList();
            Shown += async (s, e) =>
            {
                var hub = _sensors;
                List<string> items;
                try { items = await System.Threading.Tasks.Task.Run(() => BuildSensorItems(hub)); }
                catch (Exception ex) { Log.Info("Sensor list: " + ex.Message); return; }
                if (IsDisposed || !ReferenceEquals(hub, _sensors)) return;
                ApplySensorItems(items);
            };

            Text = AppInfo.Name + " settings";
            Icon = AppIcon.Get();
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1280, 820);
            MinimumSize = new Size(1100, 640);

            BuildLayout();
            Wire();

            _update.Value = Math.Max(_update.Minimum, Math.Min(_update.Maximum, _settings.UpdateMs));
            _quality.Value = Math.Max(_quality.Minimum, Math.Min(_quality.Maximum, _settings.JpegQuality));

            UpdateStatus();
            RefreshList();
            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        }

        Palette _p;
        Panel[] _sections;
        bool _appMode;
        Label _libFound;
        Action<bool> ShowApp;

        void BuildLayout()
        {
            _p = Palette.Current();
            BackColor = _p.Window;
            ForeColor = _p.Text;
            Font = new Font("Segoe UI", 9.5f);
            HandleCreated += (s, e) => Ui.TitleBar(this, _p.Dark);

            _mode.Items.AddRange(Enum.GetNames(typeof(ScreenMode)));
            FillThemes();
            _rotate.Items.AddRange(new object[] { "0°", "90° clockwise", "180°", "270° clockwise (90° anticlockwise)" });
            FillSensorCombos();

            Label Muted(string t) => new Label { Text = t, AutoSize = true, Margin = new Padding(8, 7, 2, 3), Tag = "muted" };
            Label Note(string t) => new Label { Text = t, AutoSize = true, MaximumSize = new Size(460, 0), Tag = "muted" };   // wraps instead of running off the card
            FlowLayoutPanel Flow(params Control[] cs)
            {
                var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
                f.Controls.AddRange(cs);
                return f;
            }
            Button Btn(string t, Action a) { var b = new Button { Text = t, AutoSize = true, Margin = new Padding(0, 2, 6, 2) }; b.Click += (s, e) => a(); return b; }
            void Row(Card card, string caption, Control c)
            {
                card.Body.Controls.Add(new Label { Text = caption, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 8, 4), Tag = "muted" });
                c.Margin = new Padding(0, 3, 0, 3);
                card.Body.Controls.Add(c);
            }
            Panel Section(params Card[] cards)
            {
                var f = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
                                              Padding = new Padding(16, 8, 16, 8), BackColor = _p.Window, Visible = false };
                f.Controls.AddRange(cards);
                f.Resize += (s, e) => { foreach (Control c in f.Controls) c.MinimumSize = new Size(Math.Max(300, f.ClientSize.Width - 56), 0); };
                // vertical scrolling only
                f.AutoScroll = false; f.HorizontalScroll.Maximum = 0; f.HorizontalScroll.Visible = false; f.AutoScroll = true;
                return f;
            }

            // ---- header ----
            var header = new Panel { Dock = DockStyle.Top, Height = 68, BackColor = _p.Sidebar, Padding = new Padding(18, 12, 18, 8) };
            var logo = new PictureBox { Image = new Icon(AppIcon.Get(), 48, 48).ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(40, 40), Location = new Point(18, 14), Tag = "keep" };
            var title = new Label { Text = AppInfo.Name, Font = new Font("Segoe UI Semibold", 15f), AutoSize = true, Location = new Point(68, 10) };
            var version = new Label { Text = "v" + AppInfo.Version, AutoSize = true, Tag = "muted" };
            title.SizeChanged += (s, e) => version.Location = new Point(title.Right + 2, 19);
            version.Location = new Point(title.Right + 2, 19);
            var tagline = new Label { Text = AppInfo.Tagline, AutoSize = true, Location = new Point(70, 40), Tag = "muted" };
            // Support link: red heart, grey text that warms up on hover. No pop-ups, no nagging.
            var red = Color.FromArgb(0xFF, 0x5E, 0x5B);
            var heart = new Label { Text = "♥", AutoSize = true, ForeColor = red, Tag = "keep", Cursor = Cursors.Hand };
            var support = new LinkLabel { Text = "Support", AutoSize = true, Tag = "keep", LinkBehavior = LinkBehavior.HoverUnderline,
                                          LinkColor = _p.Muted, ActiveLinkColor = red, Cursor = Cursors.Hand };
            EventHandler warm = (s, e) => support.LinkColor = red, cool = (s, e) => support.LinkColor = _p.Muted;
            foreach (Control c in new Control[] { heart, support }) { c.MouseEnter += warm; c.MouseLeave += cool; _tip.SetToolTip(c, "FanLCD is free. If it's useful to you, you can buy me a coffee on Ko-fi."); }
            support.LinkClicked += (s, e) => OpenLink(AppInfo.SupportUrl);
            heart.Click += (s, e) => OpenLink(AppInfo.SupportUrl);
            void PlaceSupport() { heart.Location = new Point(version.Right + 8, 19); support.Location = new Point(heart.Right - 1, 19); }
            version.SizeChanged += (s, e) => PlaceSupport(); version.LocationChanged += (s, e) => PlaceSupport(); heart.SizeChanged += (s, e) => PlaceSupport(); PlaceSupport();
            var identify = new Button { Text = "Identify screens", AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            identify.Click += (s, e) => _identify?.Invoke();
            var check = new Button { Text = "System check", AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            var appBtn = new Button { Text = " App settings", AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right,
                                      Image = WrenchIcon(_p.Text), ImageAlign = ContentAlignment.MiddleLeft, TextImageRelation = TextImageRelation.ImageBeforeText, Padding = new Padding(6, 0, 4, 0) };
            appBtn.Click += (s, e) => ShowApp?.Invoke(!_appMode);
            check.Click += (s, e) => _systemCheck?.Invoke();
            foreach (var l in new[] { _hwState, _fcState })
            {
                l.Palette = _p; l.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                l.Click += (s, e) => { if (((StatusLine)s).Current == StatusLine.State.Problem) _systemCheck?.Invoke(); };
                l.SizeChanged += (s, e) => PlaceStatus();
            }
            header.Controls.AddRange(new Control[] { logo, title, version, heart, support, tagline, identify, check, appBtn, _hwState, _fcState });
            void PlaceStatus()
            {
                // two short lines stacked right of the tagline, left of the buttons
                int w = Math.Max(_hwState.Width, _fcState.Width), x = appBtn.Left - w - 18;
                bool both = _hwState.Visible && _fcState.Visible;
                _hwState.Location = new Point(x, both ? 13 : 24);
                _fcState.Location = new Point(x, both ? 35 : 24);
            }
            header.Resize += (s, e) =>
            {
                identify.Location = new Point(header.Width - identify.Width - 18, 18);
                check.Location = new Point(identify.Left - check.Width - 8, 18);
                appBtn.Location = new Point(check.Left - appBtn.Width - 8, 18);
                PlaceStatus();
            };

            // ---- sidebar: screens ----
            var sidebar = new Panel { Dock = DockStyle.Left, Width = 250, BackColor = _p.Sidebar, Padding = new Padding(12, 8, 12, 12) };
            var screensCaption = new Label { Text = "SCREENS", Dock = DockStyle.Top, Height = 28, Font = new Font("Segoe UI Semibold", 8.5f), Tag = "muted", TextAlign = ContentAlignment.MiddleLeft };
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = 60;
            _list.DrawItem += DrawScreenItem;
            _list.Dock = DockStyle.Fill;
            sidebar.Controls.Add(_list);
            sidebar.Controls.Add(screensCaption);

            // ---- sections ----
            var cShow = new Card("What the screen shows", _p);
            Row(cShow, "Mode", _mode);
            Row(cShow, "Sensor", Flow(_sensor, Btn("Refresh", RefreshSensors)));
            Row(cShow, "Title", Flow(_label, _bTitle, _showTitle));
            Row(cShow, "Unit", Flow(_unit, _cuUnit, _bUnit, Muted("decimals"), _dec));
            Row(cShow, "Gauge range", Flow(Muted("min"), _min, Muted("max"), _max));
            Row(cShow, "Warn / critical", Flow(_warn, _crit));

            var cLines = new Card("Extra lines under the value", _p);
            Row(cLines, "Line 2", _sensor2);
            Row(cLines, "", Flow(Muted("title"), _label2, _bLabel2, Muted("unit"), _unit2, _cuUnit2, _bUnit2, Muted("decimals"), _dec2));
            Row(cLines, "Line 3", _sensor3);
            Row(cLines, "", Flow(Muted("title"), _label3, _bLabel3, Muted("unit"), _unit3, _cuUnit3, _bUnit3, Muted("decimals"), _dec3));
            Row(cLines, "Line 4", _sensor4);
            Row(cLines, "", Flow(Muted("title"), _label4, _bLabel4, Muted("unit"), _unit4, _cuUnit4, _bUnit4, Muted("decimals"), _dec4));

            var cRing2 = new Card("Extra rings", _p);
            Row(cRing2, "Inner ring", _ring2);
            Row(cRing2, "", Flow(Muted("min"), _r2Min, Muted("max"), _r2Max, Muted("colour"), _cRing2));
            Row(cRing2, "", Flow(_r2Lv, Muted("warn"), _r2Warn, _cR2Warn, Muted("crit"), _r2Crit, _cR2Crit));
            Row(cRing2, "", Flow(Muted("blocks"), _r2Seg, _r2Flat, _r2Glow, _r2Rb));
            Row(cRing2, "Outer ring", _ring3);
            Row(cRing2, "", Flow(Muted("min"), _r3Min, Muted("max"), _r3Max, Muted("colour"), _cRing3));
            Row(cRing2, "", Flow(_r3Lv, Muted("warn"), _r3Warn, _cR3Warn, Muted("crit"), _r3Crit, _cR3Crit));
            Row(cRing2, "", Flow(Muted("blocks"), _r3Seg, _r3Flat, _r3Glow, _r3Rb));
            Row(cRing2, "", Muted("Thinner rings for more readings, e.g. fan or pump RPM next to a temperature: one inside the main ring,\none along the screen edge. Use either or both; leave a sensor empty for none.\nShow a ring's number too by using the same sensor as an extra line."));

            var browse = new Button { Text = "Browse…", AutoSize = true };
            var clear = new Button { Text = "Clear", AutoSize = true };
            browse.Click += (s, e) => BrowseImage();
            clear.Click += (s, e) => _image.Text = "";
            _image.Width = 230;
            var cPic = new Card("Picture, GIF and clock", _p);
            Row(cPic, "Picture / GIF", Flow(_image, browse, clear));
            Row(cPic, "Darken picture %", _dim);
            Row(cPic, "Clock", _h24);

            _theme.Width = 260; _theme.DropDownWidth = 320; _theme.MaxDropDownItems = 24;
            _saveTheme.Click += (s, e) => SaveToTheme();
            _saveAsNew.Click += (s, e) => SaveAsNewTheme();
            _restoreTheme.Click += (s, e) => RestoreTheme();
            _renameTheme.Click += (s, e) => RenameTheme();
            _clearTheme.Click += (s, e) => ClearTheme();
            var cTheme = new Card("Theme", _p);
            Row(cTheme, "Theme", _theme);
            foreach (var b in new[] { _saveAsNew, _saveTheme, _restoreTheme, _renameTheme, _clearTheme }) b.Margin = new Padding(0, 2, 6, 2);
            Row(cTheme, "", Flow(_saveAsNew, _saveTheme, _restoreTheme));
            Row(cTheme, "Custom slots", Flow(_renameTheme, _clearTheme));
            Row(cTheme, "Share", Flow(Btn("Import…", ImportTheme), Btn("Export…", ExportTheme)));
            Row(cTheme, "", Btn("Copy look to all screens", CopyLookToAll));

            var cColours = new Card("Colours", _p);
            Row(cColours, "Ring", Flow(Muted("normal"), _cAccent, Muted("warn"), _cWarn, Muted("critical"), _cCrit, Muted("track"), _cTrack));
            Row(cColours, "Text", _cText);
            Row(cColours, "Background", Flow(Muted("centre"), _cBg1, Muted("edge"), _cBg2));

            var cRing = new Card("Ring style", _p);
            Row(cRing, "Width", _thick);
            Row(cRing, "Blocks", Flow(_segments, Muted("0 = smooth ring, 20–40 = blocks")));
            Row(cRing, "Details", Flow(_ticks, _flat, _glow, _rainbow));
            Row(cRing, "", Muted("rainbow ring replaces the normal / warn / critical colours (shown striped)"));

            var cSizes = new Card("Sizes (%)", _p);
            Row(cSizes, "Title", Flow(_titleSize, Muted("untick \"show title\" (Content) to hide it and enlarge the value")));
            Row(cSizes, "Value", _valueSize);
            Row(cSizes, "Unit", _unitSize);
            Row(cSizes, "Extra lines", Flow(_lineScale, _linesBold, Muted("100 = automatic by number of lines")));
            Row(cSizes, "Min / max numbers", _numSize);
            var cMove = new Card("Position (px, + moves down)", _p);
            Row(cMove, "Title", _titleShift);
            Row(cMove, "Value", _valueShift);
            Row(cMove, "Extra lines (all)", _linesShift);
            Row(cMove, "Line 2", Flow(_shift2, Muted("each line moves on its own, on top of \"all\"")));
            Row(cMove, "Line 3", _shift3);
            Row(cMove, "Line 4", _shift4);
            Row(cMove, "", Btn("Reset sizes and positions", () =>
            {
                foreach (var n in new[] { _titleSize, _valueSize, _unitSize, _lineScale, _numSize }) n.Value = 100;
                foreach (var n in new[] { _titleShift, _valueShift, _linesShift, _shift2, _shift3, _shift4 }) n.Value = 0;
            }));

            var cScreen = new Card("This screen", _p);
            Row(cScreen, "Serial number", _serial);
            Row(cScreen, "Position name", Flow(_position, Muted("e.g. Top fan — shown in the list")));
            Row(cScreen, "Rotation", _rotate);
            Row(cScreen, "", Muted("Click Identify screens: each screen shows its number and an arrow.\nPick the rotation that makes the arrow point up on that fan."));
            Row(cScreen, "Brightness %", _bright);

            // ---- App settings: everything that is also in the tray menu ----
            var cStart = new Card("Startup", _p);
            var startup = new CheckBox { Text = "Start FanLCD with Windows", AutoSize = true, Checked = Program.StartupInstalled() };
            startup.CheckedChanged += (s, e) =>
            {
                if (!Program.InstallStartup(startup.Checked)) { MessageBox.Show(this, "Could not change the startup task; see the log.", AppInfo.Name); }
                startup.Checked = Program.StartupInstalled();
            };
            Row(cStart, "", startup);

            var cUpd = new Card("Updates", _p);
            var auto = new CheckBox { Text = "Check for updates automatically (once a day)", AutoSize = true, Checked = Updater.AutoCheck };
            auto.CheckedChanged += (s, e) => Updater.AutoCheck = auto.Checked;
            Row(cUpd, "Version", Flow(Muted(AppInfo.Version), Btn("Check for updates now", () => _app.CheckUpdates?.Invoke())));
            Row(cUpd, "", auto);

            var cSensors = new Card("Sensors", _p);
            _sHw.Checked = _settings.UseHwInfo; _sLib.Checked = _settings.UseLibrary; _sPreferLib.Checked = _settings.PreferLibrary;
            _sCpu.Checked = _settings.LibCpu; _sGpu.Checked = _settings.LibGpu; _sMem.Checked = _settings.LibMemory; _sMb.Checked = _settings.Motherboard;
            _sStorage.Checked = _settings.LibStorage; _sPsu.Checked = _settings.LibPsu; _sCtl.Checked = _settings.LibControllers;
            Row(cSensors, "Sources", _sHw);
            Row(cSensors, "", _sLib);
            Row(cSensors, "", _sPreferLib);
            Row(cSensors, "Built-in reads", Flow(_sCpu, _sGpu, _sMem, _sMb));
            Row(cSensors, "", Flow(_sStorage, _sPsu, _sCtl));
            _libFound = Note(_sensors?.LibraryFound() is string f0 ? "Found: " + f0 : "");
            Row(cSensors, "", _libFound);
            Row(cSensors, "", Note("Tick both sources to use both: each reading comes from whichever has it."));
            Row(cSensors, "", Note("PSU: Corsair HXi / RMi over USB, and (test) AX760i / AX860i / AX1200i / AX1500i through the Corsair Link dongle. Only one program can read a PSU, so switch it off in HWiNFO, FanControl and iCUE first. System check shows how your PSU is connected."));
            Row(cSensors, "", Note("Controllers: fan hubs such as Corsair Commander or NZXT. Leave off if FanControl already controls them."));
            Row(cSensors, "", Note("Changes apply after Save && apply."));
            void SyncSensorBoxes()
            {
                foreach (var c in new Control[] { _sCpu, _sGpu, _sMem, _sMb, _sStorage, _sPsu, _sCtl }) c.Enabled = _sLib.Checked;
                _sPreferLib.Enabled = _sLib.Checked && _sHw.Checked;
                if (!_sHw.Checked && !_sLib.Checked) _sLib.Checked = true; // at least one source
            }
            _sHw.CheckedChanged += (s, e) => SyncSensorBoxes();
            _sLib.CheckedChanged += (s, e) => SyncSensorBoxes();
            SyncSensorBoxes();

            var cTools = new Card("Tools", _p);
            Row(cTools, "Checks", Flow(Btn("System check…", () => _systemCheck?.Invoke()), Btn("Check for Lian Li software…", () => _app.CheckLianLi?.Invoke())));
            Row(cTools, "Sensors", Flow(Btn("List all sensors…", () => _app.ListSensors?.Invoke()), Muted("names to use as sensor, with live values")));
            Row(cTools, "Files", Flow(Btn("Open log folder", () => _app.OpenLogFolder?.Invoke()), Btn("Edit settings file (advanced)…", () => _app.EditFile?.Invoke())));

            var cAbout = new Card("About", _p);
            Row(cAbout, "", Muted($"{AppInfo.Name} {AppInfo.Version}: unofficial, not affiliated with Lian Li. AI-generated, use at your own risk."));
            Row(cAbout, "", Flow(Btn("About…", () => _app.About?.Invoke()), Btn("Website", () => OpenLink(AppInfo.Website)), Btn("♥ Support (Ko-fi)", () => OpenLink(AppInfo.SupportUrl))));
            var uninstall = Btn("Uninstall FanLCD…", () => _app.Uninstall?.Invoke());
            uninstall.Enabled = _app.Uninstall != null;
            Row(cAbout, "", Flow(uninstall, Btn("Exit FanLCD", () => { Close(); _app.Exit?.Invoke(); }), Muted("the screens stop updating when FanLCD exits")));

            _sections = new[] { Section(cShow, cLines, cRing2, cPic), Section(cTheme, cColours, cRing), Section(cSizes, cMove), Section(cScreen), Section(cStart, cUpd, cSensors, cTools, cAbout) };
            var center = new Panel { Dock = DockStyle.Fill, BackColor = _p.Window };
            foreach (var sec in _sections) center.Controls.Add(sec);
            // Per-screen settings in tabs; app-wide settings (startup, updates, sensors, tools) open from the header button.
            var tabs = new TabStripBar(_p, "Content", "Look", "Sizes && position", "Screen");
            int tabIndex = 0;
            tabs.Selected += idx => { tabIndex = idx; for (int k = 0; k < _sections.Length; k++) _sections[k].Visible = k == idx; };
            var appBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(16, 10, 0, 0), BackColor = _p.Window, WrapContents = false, Visible = false };
            var appTitle = new Label { Text = "App settings", AutoSize = true, Font = new Font("Segoe UI Semibold", 11f), Margin = new Padding(6, 2, 12, 0) };
            var appNote = new Label { Text = "apply to FanLCD as a whole, not to one screen", AutoSize = true, Tag = "muted", Margin = new Padding(0, 6, 16, 0) };
            var back = new LinkLabel { Text = "← Back to screen settings", AutoSize = true, Margin = new Padding(0, 6, 0, 0), LinkBehavior = LinkBehavior.HoverUnderline, Tag = "keep",
                                       LinkColor = _p.Accent, ActiveLinkColor = _p.Accent };
            back.LinkClicked += (s, e) => ShowApp(false);
            appBar.Controls.AddRange(new Control[] { appTitle, appNote, back });
            center.Controls.Add(tabs);
            center.Controls.Add(appBar);
            tabs.Select(0);
            ShowApp = on =>
            {
                _appMode = on;
                center.SuspendLayout();
                tabs.Visible = !on; appBar.Visible = on;
                for (int k = 0; k < _sections.Length; k++) _sections[k].Visible = on ? k == _sections.Length - 1 : k == tabIndex;
                center.ResumeLayout();
                appBtn.BackColor = on ? _p.Accent : _p.Card; appBtn.ForeColor = on ? _p.AccentText : _p.Text;
            };

            // ---- preview ----
            var right = new Panel { Dock = DockStyle.Right, Width = 370, BackColor = _p.Window, Padding = new Padding(16, 16, 24, 16) };
            var prevCaption = new Label { Text = "LIVE PREVIEW", AutoSize = true, Location = new Point(30, 14), Font = new Font("Segoe UI Semibold", 8.5f), Tag = "muted" };
            _preview.Size = new Size(320, 320);
            _preview.Location = new Point(30, 40);
            _preview.BackColor = Color.Black;
            _preview.Tag = "keep";
            using (var gp = new GraphicsPath()) { gp.AddEllipse(0, 0, 320, 320); _preview.Region = new Region(gp); }
            _reading.Location = new Point(30, 372);
            _reading.Size = new Size(330, 130);
            _reading.Tag = "muted";
            right.Controls.AddRange(new Control[] { prevCaption, _preview, _reading });

            // ---- bottom bar ----
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = _p.Sidebar };
            var general = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14, 14, 0, 0), WrapContents = false, BackColor = _p.Sidebar };
            general.Controls.AddRange(new Control[] { Muted("Update every (ms)"), _update, Muted("  JPEG quality"), _quality });
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 11, 14, 0), WrapContents = false, BackColor = _p.Sidebar };
            var save = new PrimaryButton("Save && apply", _p);
            var close = new Button { Text = "Close", AutoSize = true };
            save.Click += (s, e) => Save();
            close.Click += (s, e) => Close();
            buttons.Controls.AddRange(new Control[] { save, close });
            bottom.Controls.Add(general);
            bottom.Controls.Add(buttons);

            Controls.Add(center);
            Controls.Add(right);
            Controls.Add(sidebar);
            Controls.Add(header);
            Controls.Add(bottom);
            AcceptButton = save;

            _label.Width = 160; _unit.Width = 70; _label2.Width = 84; _unit2.Width = 46; _label3.Width = 84; _unit3.Width = 46; _label4.Width = 84; _unit4.Width = 46;
            foreach (var c in new[] { _cuUnit, _cuUnit2, _cuUnit3, _cuUnit4 }) _tip.SetToolTip(c, "Tick to type your own unit. Unticked, the unit comes from the sensor (°C, %, W, RPM…).");
            foreach (var c in new[] { _sensor, _sensor2, _sensor3, _sensor4, _ring2, _ring3 }) c.Width = 250;
            foreach (var c in new[] { _mode, _serial, _rotate }) c.Width = 250;
            foreach (var b in new[] { _cAccent, _cWarn, _cCrit, _cText, _cTrack, _cBg1, _cBg2, _cRing2, _cRing3, _cR2Warn, _cR2Crit, _cR3Warn, _cR3Crit }) { b.Tag = "keep"; b.Width = 44; b.Height = 26; b.FlatAppearance.BorderColor = _p.Border; b.Cursor = Cursors.Hand; }
            // Ring colours that don't apply (rainbow ring on) are dimmed and striped, so it's obvious they're off.
            foreach (var b in new[] { _cAccent, _cWarn, _cCrit })
            {
                var btn = b;
                btn.Paint += (s, e) =>
                {
                    if (btn.Enabled) return;
                    var r = btn.ClientRectangle;
                    using (var dim = new SolidBrush(Color.FromArgb(170, _p.Window))) e.Graphics.FillRectangle(dim, r);
                    using (var hatch = new System.Drawing.Drawing2D.HatchBrush(System.Drawing.Drawing2D.HatchStyle.WideUpwardDiagonal, Color.FromArgb(200, _p.Muted), Color.Transparent))
                        e.Graphics.FillRectangle(hatch, r);
                    using (var pen = new Pen(_p.Border)) e.Graphics.DrawRectangle(pen, 0, 0, r.Width - 1, r.Height - 1);
                };
                btn.EnabledChanged += (s, e) => btn.Invalidate();
            }
            _dim.Width = 260; _bright.Width = 260;
            Ui.Style(this, _p);
            foreach (var t in new[] { _dim, _bright }) t.BackColor = _p.Card;
        }

        void DrawScreenItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _settings.Screens.Count) return;
            var sc = _settings.Screens[e.Index];
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var bg = new SolidBrush(_p.Sidebar)) g.FillRectangle(bg, e.Bounds);
            var r = new RectangleF(e.Bounds.X + 2, e.Bounds.Y + 3, e.Bounds.Width - 4, e.Bounds.Height - 6);
            if (sel)
                using (var path = Ui.Round(r, 8))
                using (var b = new SolidBrush(_p.Card))
                using (var acc = new SolidBrush(_p.Accent))
                {
                    g.FillPath(b, path);
                    g.FillRectangle(acc, r.X, r.Y + 12, 3, r.Height - 24);
                }
            bool on = _connected.Contains(sc.Serial);
            using (var dot = new SolidBrush(on ? _p.Good : _p.Bad)) g.FillEllipse(dot, r.X + 14, r.Y + 13, 9, 9);
            string name = string.IsNullOrWhiteSpace(sc.Position) ? $"Screen {e.Index + 1}" : sc.Position;
            string what = sc.Mode == ScreenMode.Gauge ? (string.IsNullOrEmpty(sc.Label) ? "Gauge" : sc.Label) : sc.Mode.ToString();
            using (var f1 = new Font("Segoe UI Semibold", 10f))
            using (var f2 = new Font("Segoe UI", 8.5f))
            using (var t1 = new SolidBrush(_p.Text))
            using (var t2 = new SolidBrush(_p.Muted))
            {
                g.DrawString(name, f1, t1, r.X + 30, r.Y + 6);
                g.DrawString(what + (on ? "" : "  ·  not connected") + (string.IsNullOrEmpty(sc.Theme) ? "" : "  ·  " + sc.Theme), f2, t2, r.X + 30, r.Y + 28);
            }
        }

        void Wire()
        {
            _list.SelectedIndexChanged += (s, e) => { LoadScreen(); ShowApp?.Invoke(false); };
            _list.MouseDown += (s, e) => ShowApp?.Invoke(false);
            EventHandler changed = (s, e) => { if (!_loading) { _dirtySinceOpen = true; StoreScreen(); _previewTimer.Stop(); _previewTimer.Start(); } };
            foreach (var c in new Control[] { _serial, _mode, _rotate, _sensor, _sensor2, _sensor3, _sensor4, _ring2, _ring3 }) ((ComboBox)c).SelectedIndexChanged += changed;
            foreach (var c in new Control[] { _sensor, _sensor2, _sensor3, _sensor4, _ring2, _ring3, _label, _unit, _label2, _unit2, _label3, _unit3, _label4, _unit4, _position, _image }) c.TextChanged += changed;
            foreach (var n in new[] { _r2Warn, _r2Crit, _r3Warn, _r3Crit, _r2Seg, _r3Seg, _r2Min, _r2Max, _r3Min, _r3Max, _min, _max, _warn, _crit, _dec, _dec2, _dec3, _dec4, _lineScale, _thick, _segments, _titleSize, _valueSize, _unitSize, _numSize, _titleShift, _valueShift, _linesShift }) n.ValueChanged += changed;
            _ticks.CheckedChanged += changed;
            _showTitle.CheckedChanged += changed;
            foreach (var c in new[] { _linesBold, _bTitle, _bUnit, _bLabel2, _bUnit2, _bLabel3, _bUnit3, _bLabel4, _bUnit4 }) c.CheckedChanged += changed;
            foreach (var n in new[] { _shift2, _shift3, _shift4 }) n.ValueChanged += changed;
            _flat.CheckedChanged += changed;
            foreach (var c in new[] { _r2Lv, _r3Lv, _r2Rb, _r3Rb, _r2Flat, _r3Flat, _r2Glow, _r3Glow }) { c.CheckedChanged += changed; c.CheckedChanged += (s, e) => UpdateEnabled(); }
            foreach (var c in new[] { _cuUnit, _cuUnit2, _cuUnit3, _cuUnit4 }) c.CheckedChanged += (s, e) => { if (!_loading) { SyncUnits(); changed(s, e); } };
            foreach (var c in new[] { _sensor, _sensor2, _sensor3, _sensor4 }) { c.SelectedIndexChanged += (s, e) => { if (!_loading) SyncUnits(); }; c.Leave += (s, e) => { if (!_loading) SyncUnits(); }; }
            _glow.CheckedChanged += changed;
            _rainbow.CheckedChanged += changed;
            _rainbow.CheckedChanged += (s, e) => UpdateEnabled();
            _theme.SelectedIndexChanged += (s, e) => OnThemeSelected();
            _dim.ValueChanged += changed;
            _bright.ValueChanged += changed;
            _h24.CheckedChanged += changed;
            foreach (var b in new[] { _cAccent, _cWarn, _cCrit, _cText, _cTrack, _cBg1, _cBg2, _cRing2, _cRing3, _cR2Warn, _cR2Crit, _cR3Warn, _cR3Crit })
                b.Click += (s, e) =>
                {
                    using (var dlg = new ColorDialog { Color = ((Button)s).BackColor, FullOpen = true, CustomColors = CustomColors.Load() })
                    {
                        bool ok = dlg.ShowDialog(this) == DialogResult.OK;
                        // Keep "Add to Custom Colors" between uses, and remember picked colours as recent ones.
                        CustomColors.Save(dlg.CustomColors, ok ? dlg.Color : (Color?)null);
                        if (ok) { ((Button)s).BackColor = dlg.Color; changed(s, e); }
                    }
                };
            _previewTimer.Tick += (s, e) => { _previewTimer.Stop(); UpdatePreview(); };
            var live = new Timer { Interval = 2000 };
            live.Tick += (s, e) =>
            {
                bool wasUp = _hwUp;
                UpdateStatus();
                if (_hwUp && !wasUp) RefreshSensors(); // HWiNFO came up while the window was open
            };
            live.Tick += (s, e) => { if (Visible) UpdatePreview(); };
            live.Start();
            FormClosed += (s, e) => { live.Dispose(); _previewTimer.Dispose(); foreach (var i in _imageCache.Values) i.Dispose(); };
        }

        List<string> BuildSensorItems() => BuildSensorItems(_sensors);

        /// <summary>Puts a freshly built sensor list into the pickers (UI thread).</summary>
        void ApplySensorItems(List<string> items)
        {
            _sensorItems.Clear();
            _sensorItems.AddRange(items);
            bool was = _loading;
            FillSensorCombos();
            if (_cur != null && !_dirtySinceOpen) LoadScreen();
            if (_libFound != null) _libFound.Text = _sensors?.LibraryFound() is string f ? "Found: " + f : "";
            _loading = was;
        }

        bool _dirtySinceOpen;

        /// <summary>Every sensor, for the pickers. Can run on a worker thread (no UI access).</summary>
        static List<string> BuildSensorItems(SensorHub _sensors)
        {
            // Shortcuts first, each saying what it is and where it currently reads from; then every HWiNFO and built-in sensor.
            _sensors?.Update(true);
            var items = SensorHub.Aliases.Select(a =>
            {
                SensorHub.AliasText.TryGetValue(a, out var what);
                string now = _sensors?.Describe(a) ?? "";
                return $"{a}   (Auto: {what} → {now})";
            }).ToList();
            if (_sensors != null) items.AddRange(_sensors.ListAll().Select(x => $"{x.id}   ({x.label})"));
            return items;
        }

        void FillSensorCombos()
        {
            bool was = _loading; _loading = true;
            foreach (var c in new[] { _sensor, _sensor2, _sensor3, _sensor4, _ring2, _ring3 })
            {
                string text = c.Text;
                c.BeginUpdate();
                c.Items.Clear();
                if (c != _sensor) c.Items.Add("");
                c.Items.AddRange(_sensorItems.Cast<object>().ToArray());
                c.EndUpdate();
                c.Text = text;
            }
            _loading = was;
        }

        /// <summary>After Save && apply changed the sensor sources, the app builds a new sensor hub: list its sensors.</summary>
        public void UseSensors(SensorHub hub)
        {
            if (hub == null || ReferenceEquals(hub, _sensors)) return;
            _sensors = hub;
            _hwUp = false;
            RefreshSensors();
        }

        async void RefreshSensors()
        {
            var hub = _sensors;
            List<string> items;
            try { items = await System.Threading.Tasks.Task.Run(() => BuildSensorItems(hub)); }
            catch (Exception ex) { Log.Info("Sensor list: " + ex.Message); return; }
            if (IsDisposed || !ReferenceEquals(hub, _sensors)) return;
            _dirtySinceOpen = false;   // values are saved at this point (sources changed via Save & apply)
            ApplySensorItems(items);
            UpdateStatus();
        }

        // ---------------- themes ----------------

        sealed class ThemeEntry
        {
            public Theme Theme;   // null for "(none)" and empty slots
            public int Slot = -1; // slot index for slot entries
            public bool None;
            public string Text;
            public override string ToString() => Text;
        }

        ThemeEntry SelectedEntry => _theme.SelectedItem as ThemeEntry;

        void FillThemes(string selectName = null, int selectSlot = -1)
        {
            bool was = _loading; _loading = true;
            _theme.BeginUpdate();
            _theme.Items.Clear();
            _theme.Items.Add(new ThemeEntry { None = true, Text = "(no theme)" });
            foreach (var t in Themes.BuiltIn)
                _theme.Items.Add(new ThemeEntry { Theme = t, Text = t.Name + (t.IsModified ? "  (changed)" : "") });
            for (int i = 0; i < Themes.SlotCount; i++)
            {
                var t = Themes.Slots[i];
                _theme.Items.Add(new ThemeEntry { Theme = t, Slot = i, Text = $"Slot {i + 1}: " + (t == null ? "(empty)" : t.Name) });
            }
            _theme.EndUpdate();
            SelectThemeEntry(selectName, selectSlot);
            _loading = was;
            UpdateThemeButtons();
        }

        void SelectThemeEntry(string name, int slot = -1)
        {
            bool was = _loading; _loading = true;
            int idx = 0;
            for (int i = 0; i < _theme.Items.Count; i++)
            {
                var e = (ThemeEntry)_theme.Items[i];
                if (slot >= 0 ? e.Slot == slot
                              : e.Theme != null && string.Equals(e.Theme.Name, name, StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
            }
            _theme.SelectedIndex = idx;
            _loading = was;
            UpdateThemeButtons();
        }

        void UpdateThemeButtons()
        {
            var e = SelectedEntry;
            bool builtIn = e?.Theme != null && e.Theme.IsBuiltIn;
            bool slot = e != null && e.Slot >= 0, filled = slot && e.Theme != null;
            _saveTheme.Enabled = e != null && !e.None;
            _saveTheme.Text = slot && !filled ? "Save into slot…" : "Save to theme";
            _restoreTheme.Enabled = builtIn || filled;
            _restoreTheme.Text = filled ? "Revert to saved" : "Restore default";
            _renameTheme.Enabled = filled;
            _clearTheme.Enabled = filled;
        }

        void OnThemeSelected()
        {
            if (_loading || _cur == null) return;
            var e = SelectedEntry;
            UpdateThemeButtons();
            if (e == null) return;
            StoreScreen();
            if (e.Theme == null) { _cur.Theme = ""; RefreshList(); return; } // "(no theme)" or an empty slot: look stays
            Themes.Apply(_cur, e.Theme);
            LoadScreen();
            RefreshList();
        }

        void ApplyAndSelect(Theme t)
        {
            if (_cur != null && t != null) { Themes.Apply(_cur, t); LoadScreen(); RefreshList(); }
            FillThemes(t?.Name, t != null && t.IsUser ? t.Slot : -1);
        }

        void RenameScreensTheme(string oldName, string newName)
        {
            foreach (var sc in _settings.Screens.Where(x => string.Equals(x.Theme, oldName, StringComparison.OrdinalIgnoreCase)))
                sc.Theme = newName;
        }

        static string Prompt(IWin32Window owner, string title, string text, string value)
        {
            using (var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                                      StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(360, 110), Font = new Font("Segoe UI", 9f) })
            {
                var lbl = new Label { Text = text, Left = 12, Top = 12, AutoSize = true };
                var box = new TextBox { Text = value, Left = 12, Top = 36, Width = 336 };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 192, Top = 72, Width = 75 };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Left = 273, Top = 72, Width = 75 };
                f.Controls.AddRange(new Control[] { lbl, box, ok, cancel });
                f.AcceptButton = ok; f.CancelButton = cancel;
                return f.ShowDialog(owner) == DialogResult.OK ? box.Text.Trim() : null;
            }
        }

        void SaveToTheme()
        {
            var e = SelectedEntry;
            if (_cur == null || e == null || e.None) return;
            StoreScreen();
            try
            {
                if (e.Slot >= 0 && e.Theme == null)
                {
                    string name = Prompt(this, "Save into slot", $"Name for slot {e.Slot + 1}:", "My theme");
                    if (string.IsNullOrEmpty(name)) return;
                    ApplyAndSelect(Themes.SaveSlot(e.Slot, name, _cur));
                    return;
                }
                if (e.Theme.IsBuiltIn &&
                    MessageBox.Show(this, $"Save this screen's look into the built-in theme \"{e.Theme.Name}\"?\n\n" +
                                          "\"Restore default\" brings back the original at any time.",
                                    AppInfo.Name, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                ApplyAndSelect(Themes.SaveInto(e.Theme, _cur));
            }
            catch (Exception ex) { MessageBox.Show(this, "Could not save the theme: " + ex.Message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        /// <summary>Saves this screen's look as a new custom theme in the first free slot (the theme it started from stays as it was).</summary>
        void SaveAsNewTheme()
        {
            if (_cur == null) return;
            StoreScreen();
            try
            {
                int slot = Array.FindIndex(Themes.Slots, t => t == null);
                if (slot < 0)
                {
                    string pick = Prompt(this, "All custom slots are used", "All 8 slots are full. Number of the slot to overwrite (1–8):", "8");
                    if (!int.TryParse(pick, out int n) || n < 1 || n > Themes.Slots.Length) return;
                    slot = n - 1;
                    if (MessageBox.Show(this, $"Overwrite slot {n} (\"{Themes.Slots[slot]?.Name}\")?", AppInfo.Name, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                }
                string baseName = string.IsNullOrWhiteSpace(_cur.Theme) ? "My theme" : _cur.Theme + " (mine)";
                string name = Prompt(this, "Save as new theme", "Name for the new theme:", Themes.UniqueName(baseName, slot));
                if (string.IsNullOrWhiteSpace(name)) return;
                ApplyAndSelect(Themes.SaveSlot(slot, name, _cur));
            }
            catch (Exception ex) { MessageBox.Show(this, "Could not save the theme: " + ex.Message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        void RestoreTheme()
        {
            var e = SelectedEntry;
            if (e?.Theme == null) return;
            if (e.Theme.IsBuiltIn && e.Theme.IsModified)
            {
                if (MessageBox.Show(this, $"Forget your changes to \"{e.Theme.Name}\" and go back to the original?", AppInfo.Name,
                                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                ApplyAndSelect(Themes.RestoreBuiltIn(e.Theme.Name));
            }
            else ApplyAndSelect(e.Theme); // undo unsaved edits on this screen
        }

        void RenameTheme()
        {
            var e = SelectedEntry;
            if (e?.Theme == null || e.Slot < 0) return;
            string name = Prompt(this, "Rename theme", $"New name for slot {e.Slot + 1}:", e.Theme.Name);
            if (string.IsNullOrEmpty(name) || name == e.Theme.Name) return;
            if (Themes.NameTaken(name, e.Slot))
            {
                MessageBox.Show(this, $"\"{name}\" is already used by another theme.", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string old = e.Theme.Name;
            try { Themes.RenameSlot(e.Slot, name); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, AppInfo.Name); return; }
            RenameScreensTheme(old, name);
            FillThemes(null, e.Slot);
            RefreshList();
        }

        void ClearTheme()
        {
            var e = SelectedEntry;
            if (e?.Theme == null || e.Slot < 0) return;
            if (MessageBox.Show(this, $"Empty slot {e.Slot + 1} (\"{e.Theme.Name}\")? Screens keep their current colours.", AppInfo.Name,
                                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            RenameScreensTheme(e.Theme.Name, "");
            Themes.ClearSlot(e.Slot);
            FillThemes(null, e.Slot);
        }

        void ImportTheme()
        {
            using (var dlg = new OpenFileDialog { Filter = $"{AppInfo.Name} theme (*{Themes.Extension};*.fdtheme)|*{Themes.Extension};*.fdtheme|All files|*.*", Multiselect = true })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                Theme last = null;
                var e = SelectedEntry;
                foreach (var f in dlg.FileNames)
                {
                    // Into the selected empty slot first, then the first free one.
                    int slot = e != null && e.Slot >= 0 && Themes.Slots[e.Slot] == null && last == null ? e.Slot : Array.IndexOf(Themes.Slots, null);
                    if (slot < 0)
                    {
                        MessageBox.Show(this, $"All {Themes.SlotCount} slots are full. Clear a slot first.", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        break;
                    }
                    try { last = Themes.ImportIntoSlot(slot, f); }
                    catch (Exception ex) { MessageBox.Show(this, $"{Path.GetFileName(f)}: {ex.Message}", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error); }
                }
                if (last != null) ApplyAndSelect(last);
            }
        }

        void ExportTheme()
        {
            if (_cur == null) return;
            StoreScreen();
            string name = string.IsNullOrEmpty(_cur.Theme) ? "My theme" : _cur.Theme;
            using (var dlg = new SaveFileDialog { Filter = $"{AppInfo.Name} theme (*{Themes.Extension})|*{Themes.Extension}", FileName = Themes.SafeFileName(name) })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try { Themes.SaveFile(Themes.FromScreen(name, _cur), dlg.FileName); }
                catch (Exception ex) { MessageBox.Show(this, "Could not export: " + ex.Message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        void CopyLookToAll()
        {
            if (_cur == null) return;
            StoreScreen();
            int n = 0;
            foreach (var sc in _settings.Screens.Where(x => !ReferenceEquals(x, _cur))) { sc.CopyLookFrom(_cur); n++; }
            MessageBox.Show(this, $"Copied the colours, ring style and brightness of this screen to {n} other screen(s).\n" +
                                  "What each screen shows (sensors, titles, ranges, picture) and its rotation were not changed.\n\n" +
                                  "Click \"Save & apply\" to send it to the screens.",
                            AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void RefreshList()
        {
            int sel = _list.SelectedIndex;
            _list.Items.Clear();
            for (int i = 0; i < _settings.Screens.Count; i++)
            {
                var sc = _settings.Screens[i];
                _list.Items.Add(string.IsNullOrWhiteSpace(sc.Position) ? $"Screen {i + 1}" : sc.Position);
            }
            if (sel >= 0 && sel < _list.Items.Count) _list.SelectedIndex = sel;
            _list.Invalidate();
        }

        static string SensorKey(string text)
        {
            text = (text ?? "").Trim();
            int i = text.IndexOf("   (", StringComparison.Ordinal);
            return i > 0 ? text.Substring(0, i).Trim() : text;
        }

        string SensorDisplay(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            return _sensorItems.FirstOrDefault(x => SensorKey(x) == key) ?? key;
        }

        /// <summary>Units that aren't "custom" follow the sensor: the box shows the sensor's unit and can't be edited.</summary>
        void SyncUnits()
        {
            if (_cur == null) return;
            bool was = _loading; _loading = true;
            void One(TextBox box, CheckBox custom, ComboBox sensor, Action<string> store)
            {
                box.ReadOnly = !custom.Checked;
                if (!custom.Checked)
                {
                    string u = _sensors?.Unit(SensorKey(sensor.Text));
                    if (u != null && box.Text != u) { box.Text = u; store(u); }
                }
            }
            One(_unit, _cuUnit, _sensor, u => _cur.Unit = u);
            One(_unit2, _cuUnit2, _sensor2, u => _cur.Unit2 = u);
            One(_unit3, _cuUnit3, _sensor3, u => _cur.Unit3 = u);
            One(_unit4, _cuUnit4, _sensor4, u => _cur.Unit4 = u);
            _loading = was;
        }

        static decimal Clip(NumericUpDown n, int v) => Math.Max(n.Minimum, Math.Min(n.Maximum, v));

        static decimal Clamp(NumericUpDown n, double v) => Math.Max(n.Minimum, Math.Min(n.Maximum, (decimal)v));

        void LoadScreen()
        {
            if (_list.SelectedIndex < 0) return;
            _loading = true;
            _cur = _settings.Screens[_list.SelectedIndex];
            _serial.Items.Clear();
            foreach (var s in _connected.Concat(new[] { _cur.Serial }).Where(s => !string.IsNullOrEmpty(s)).Distinct()) _serial.Items.Add(s);
            _serial.SelectedItem = _cur.Serial;
            _mode.SelectedItem = _cur.Mode.ToString();
            _sensor.Text = SensorDisplay(_cur.Sensor);
            _label.Text = _cur.Label; _unit.Text = _cur.Unit; _dec.Value = _cur.Decimals;
            _min.Value = Clamp(_min, _cur.Min); _max.Value = Clamp(_max, _cur.Max);
            _warn.Value = Clamp(_warn, _cur.Warn); _crit.Value = Clamp(_crit, _cur.Crit);
            _sensor2.Text = SensorDisplay(_cur.Sensor2);
            _ring2.Text = SensorDisplay(_cur.Ring2Sensor);
            _r2Min.Value = Clamp(_r2Min, _cur.Ring2Min); _r2Max.Value = Clamp(_r2Max, _cur.Ring2Max); _cRing2.BackColor = _cur.Ring2Color;
            _ring3.Text = SensorDisplay(_cur.Ring3Sensor);
            _r3Min.Value = Clamp(_r3Min, _cur.Ring3Min); _r3Max.Value = Clamp(_r3Max, _cur.Ring3Max); _cRing3.BackColor = _cur.Ring3Color;
            _r2Lv.Checked = _cur.Ring2Levels; _r3Lv.Checked = _cur.Ring3Levels;
            _r2Warn.Value = Clamp(_r2Warn, _cur.Ring2Warn); _r2Crit.Value = Clamp(_r2Crit, _cur.Ring2Crit);
            _r3Warn.Value = Clamp(_r3Warn, _cur.Ring3Warn); _r3Crit.Value = Clamp(_r3Crit, _cur.Ring3Crit);
            _cR2Warn.BackColor = _cur.Ring2WarnColor; _cR2Crit.BackColor = _cur.Ring2CritColor; _cR3Warn.BackColor = _cur.Ring3WarnColor; _cR3Crit.BackColor = _cur.Ring3CritColor;
            _r2Rb.Checked = _cur.Ring2Rainbow; _r3Rb.Checked = _cur.Ring3Rainbow; _r2Flat.Checked = _cur.Ring2Flat; _r3Flat.Checked = _cur.Ring3Flat;
            _r2Glow.Checked = _cur.Ring2Glow; _r3Glow.Checked = _cur.Ring3Glow;
            _r2Seg.Value = Math.Max(0, Math.Min(60, _cur.Ring2Segments)); _r3Seg.Value = Math.Max(0, Math.Min(60, _cur.Ring3Segments));
            _cuUnit.Checked = _cur.UnitCustom; _cuUnit2.Checked = _cur.Unit2Custom; _cuUnit3.Checked = _cur.Unit3Custom; _cuUnit4.Checked = _cur.Unit4Custom;
            _label2.Text = _cur.Label2; _unit2.Text = _cur.Unit2; _dec2.Value = _cur.Decimals2;
            _sensor3.Text = SensorDisplay(_cur.Sensor3);
            _label3.Text = _cur.Label3; _unit3.Text = _cur.Unit3; _dec3.Value = _cur.Decimals3;
            _sensor4.Text = SensorDisplay(_cur.Sensor4);
            _label4.Text = _cur.Label4; _unit4.Text = _cur.Unit4; _dec4.Value = _cur.Decimals4;
            _lineScale.Value = Math.Max(50, Math.Min(150, _cur.LineScale));
            _titleSize.Value = Clip(_titleSize, _cur.TitleSize); _valueSize.Value = Clip(_valueSize, _cur.ValueSize);
            _unitSize.Value = Clip(_unitSize, _cur.UnitSize); _numSize.Value = Clip(_numSize, _cur.NumbersSize);
            _titleShift.Value = Clip(_titleShift, _cur.TitleShift); _valueShift.Value = Clip(_valueShift, _cur.ValueShift);
            _linesShift.Value = Clip(_linesShift, _cur.LinesShift);
            _position.Text = _cur.Position;
            _showTitle.Checked = _cur.ShowTitle;
            _linesBold.Checked = _cur.LinesBold;
            _bTitle.Checked = _cur.TitleBold; _bUnit.Checked = _cur.UnitBold;
            _bLabel2.Checked = _cur.LabelBold2; _bUnit2.Checked = _cur.UnitBold2;
            _bLabel3.Checked = _cur.LabelBold3; _bUnit3.Checked = _cur.UnitBold3;
            _bLabel4.Checked = _cur.LabelBold4; _bUnit4.Checked = _cur.UnitBold4;
            _shift2.Value = Math.Max(-200, Math.Min(200, _cur.LineShift2));
            _shift3.Value = Math.Max(-200, Math.Min(200, _cur.LineShift3));
            _shift4.Value = Math.Max(-200, Math.Min(200, _cur.LineShift4));
            _cAccent.BackColor = _cur.Accent; _cWarn.BackColor = _cur.WarnColor; _cCrit.BackColor = _cur.CritColor;
            _cText.BackColor = _cur.Text; _cTrack.BackColor = _cur.Track;
            _cBg1.BackColor = _cur.Bg1; _cBg2.BackColor = _cur.Bg2;
            _thick.Value = (decimal)Math.Max(6, Math.Min(60, _cur.Thickness));
            _glow.Checked = _cur.Glow; _rainbow.Checked = _cur.Rainbow;
            _segments.Value = Math.Max(0, Math.Min(60, _cur.Segments)); _ticks.Checked = _cur.Ticks; _flat.Checked = _cur.FlatEnds;
            SelectThemeEntry(_cur.Theme);
            _image.Text = _cur.Image;
            _dim.Value = _cur.BackgroundDim;
            _rotate.SelectedIndex = ((_cur.Rotate % 360 + 360) % 360) / 90;
            _bright.Value = _cur.Brightness;
            _h24.Checked = _cur.Fixed24h;
            _loading = false;
            SyncUnits();
            UpdateEnabled();
            UpdatePreview();
        }

        void StoreScreen()
        {
            if (_cur == null) return;
            if (_serial.SelectedItem is string serial) _cur.Serial = serial;
            if (_mode.SelectedItem is string m && Enum.TryParse(m, out ScreenMode mode)) _cur.Mode = mode;
            _cur.Sensor = SensorKey(_sensor.Text);
            _cur.Label = _label.Text; _cur.Unit = _unit.Text; _cur.Decimals = (int)_dec.Value;
            _cur.Min = (double)_min.Value; _cur.Max = (double)_max.Value;
            _cur.Warn = (double)_warn.Value; _cur.Crit = (double)_crit.Value;
            _cur.Sensor2 = SensorKey(_sensor2.Text);
            _cur.Ring2Sensor = SensorKey(_ring2.Text);
            _cur.Ring2Min = (double)_r2Min.Value; _cur.Ring2Max = (double)_r2Max.Value; _cur.Ring2Color = _cRing2.BackColor;
            _cur.Ring3Sensor = SensorKey(_ring3.Text);
            _cur.Ring3Min = (double)_r3Min.Value; _cur.Ring3Max = (double)_r3Max.Value; _cur.Ring3Color = _cRing3.BackColor;
            _cur.Ring2Levels = _r2Lv.Checked; _cur.Ring3Levels = _r3Lv.Checked;
            _cur.Ring2Warn = (double)_r2Warn.Value; _cur.Ring2Crit = (double)_r2Crit.Value; _cur.Ring3Warn = (double)_r3Warn.Value; _cur.Ring3Crit = (double)_r3Crit.Value;
            _cur.Ring2WarnColor = _cR2Warn.BackColor; _cur.Ring2CritColor = _cR2Crit.BackColor; _cur.Ring3WarnColor = _cR3Warn.BackColor; _cur.Ring3CritColor = _cR3Crit.BackColor;
            _cur.Ring2Rainbow = _r2Rb.Checked; _cur.Ring3Rainbow = _r3Rb.Checked; _cur.Ring2Flat = _r2Flat.Checked; _cur.Ring3Flat = _r3Flat.Checked;
            _cur.Ring2Glow = _r2Glow.Checked; _cur.Ring3Glow = _r3Glow.Checked;
            _cur.Ring2Segments = (int)_r2Seg.Value; _cur.Ring3Segments = (int)_r3Seg.Value;
            _cur.UnitCustom = _cuUnit.Checked; _cur.Unit2Custom = _cuUnit2.Checked; _cur.Unit3Custom = _cuUnit3.Checked; _cur.Unit4Custom = _cuUnit4.Checked;
            _cur.Label2 = _label2.Text; _cur.Unit2 = _unit2.Text; _cur.Decimals2 = (int)_dec2.Value;
            _cur.Sensor3 = SensorKey(_sensor3.Text);
            _cur.Label3 = _label3.Text; _cur.Unit3 = _unit3.Text; _cur.Decimals3 = (int)_dec3.Value;
            _cur.Sensor4 = SensorKey(_sensor4.Text);
            _cur.Label4 = _label4.Text; _cur.Unit4 = _unit4.Text; _cur.Decimals4 = (int)_dec4.Value;
            _cur.LineScale = (int)_lineScale.Value;
            _cur.TitleSize = (int)_titleSize.Value; _cur.ValueSize = (int)_valueSize.Value; _cur.UnitSize = (int)_unitSize.Value;
            _cur.NumbersSize = (int)_numSize.Value; _cur.TitleShift = (int)_titleShift.Value; _cur.ValueShift = (int)_valueShift.Value;
            _cur.LinesShift = (int)_linesShift.Value;
            _cur.Position = _position.Text.Trim();
            _cur.ShowTitle = _showTitle.Checked;
            _cur.LinesBold = _linesBold.Checked;
            _cur.TitleBold = _bTitle.Checked; _cur.UnitBold = _bUnit.Checked;
            _cur.LabelBold2 = _bLabel2.Checked; _cur.UnitBold2 = _bUnit2.Checked;
            _cur.LabelBold3 = _bLabel3.Checked; _cur.UnitBold3 = _bUnit3.Checked;
            _cur.LabelBold4 = _bLabel4.Checked; _cur.UnitBold4 = _bUnit4.Checked;
            _cur.LineShift2 = (int)_shift2.Value; _cur.LineShift3 = (int)_shift3.Value; _cur.LineShift4 = (int)_shift4.Value;
            _cur.Accent = _cAccent.BackColor; _cur.WarnColor = _cWarn.BackColor; _cur.CritColor = _cCrit.BackColor;
            _cur.Text = _cText.BackColor; _cur.Track = _cTrack.BackColor;
            _cur.Bg1 = _cBg1.BackColor; _cur.Bg2 = _cBg2.BackColor;
            _cur.Thickness = (float)_thick.Value;
            _cur.Glow = _glow.Checked; _cur.Rainbow = _rainbow.Checked;
            _cur.Segments = (int)_segments.Value; _cur.Ticks = _ticks.Checked; _cur.FlatEnds = _flat.Checked;
            _cur.Image = _image.Text.Trim();
            _cur.BackgroundDim = _dim.Value;
            if (_rotate.SelectedIndex >= 0) _cur.Rotate = _rotate.SelectedIndex * 90;
            _cur.Brightness = _bright.Value;
            _cur.Fixed24h = _h24.Checked;
            UpdateEnabled();
        }

        void UpdateEnabled()
        {
            bool gauge = _cur?.Mode == ScreenMode.Gauge;
            bool picture = _cur?.Mode == ScreenMode.Image || _cur?.Mode == ScreenMode.Gif;
            foreach (var c in new Control[] { _ring2, _r2Min, _r2Max, _cRing2, _ring3, _r3Min, _r3Max, _cRing3, _r2Lv, _r3Lv, _r2Rb, _r3Rb, _r2Flat, _r3Flat, _r2Glow, _r3Glow, _r2Seg, _r3Seg, _cuUnit, _cuUnit2, _cuUnit3, _cuUnit4, _sensor, _label, _unit, _dec, _min, _max, _warn, _crit, _sensor2, _label2, _unit2, _dec2, _sensor3, _label3, _unit3, _dec3, _sensor4, _label4, _unit4, _dec4, _lineScale, _linesBold, _bTitle, _bUnit, _bLabel2, _bUnit2, _bLabel3, _bUnit3, _bLabel4, _bUnit4, _shift2, _shift3, _shift4, _cWarn, _cCrit, _thick, _rainbow, _segments, _ticks, _flat })
                c.Enabled = gauge;
            _dim.Enabled = gauge || _cur?.Mode == ScreenMode.Clock;
            _image.Enabled = gauge || picture || _cur?.Mode == ScreenMode.Clock;
            _h24.Enabled = _cur?.Mode == ScreenMode.Clock;
            // Rainbow colours the ring by position, so the three ring colours have no effect then.
            bool ringColours = gauge && !_rainbow.Checked;
            _cAccent.Enabled = ringColours || !gauge; _cWarn.Enabled = ringColours; _cCrit.Enabled = ringColours;
            foreach (var b in new[] { _cAccent, _cWarn, _cCrit }) b.FlatAppearance.BorderColor = b.Enabled ? _p.Border : _p.Window;
            _tip.SetToolTip(_cWarn, _rainbow.Checked ? "Not used while \"rainbow ring\" is ticked" : "Ring colour from the warn value");
            _tip.SetToolTip(_cCrit, _rainbow.Checked ? "Not used while \"rainbow ring\" is ticked" : "Ring colour from the critical value");
            // extra rings: level colours only when ticked and not rainbow
            foreach (var (lv, rb, cs) in new[] { (_r2Lv, _r2Rb, new Control[] { _r2Warn, _cR2Warn, _r2Crit, _cR2Crit }), (_r3Lv, _r3Rb, new Control[] { _r3Warn, _cR3Warn, _r3Crit, _cR3Crit }) })
            {
                lv.Enabled = gauge && !rb.Checked;
                foreach (var c in cs) c.Enabled = gauge && lv.Checked && !rb.Checked;
            }
            _cRing2.Enabled = gauge && !_r2Rb.Checked; _cRing3.Enabled = gauge && !_r3Rb.Checked;
        }

        Image CachedImage(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            if (_imageCache.TryGetValue(path, out var img)) return img;
            try
            {
                using (var ms = new MemoryStream(File.ReadAllBytes(path)))
                using (var src = Image.FromStream(ms))
                    img = new Bitmap(src); // first frame for GIFs
            }
            catch { img = null; }
            _imageCache[path] = img;
            return img;
        }

        void UpdatePreview()
        {
            if (_cur == null) return;
            try
            {
                _sensors?.Update();
                float? v = _sensors?.Value(_cur.Sensor), v2 = string.IsNullOrEmpty(_cur.Sensor2) ? null : _sensors?.Value(_cur.Sensor2),
                       v3 = string.IsNullOrEmpty(_cur.Sensor3) ? null : _sensors?.Value(_cur.Sensor3),
                       v4 = string.IsNullOrEmpty(_cur.Sensor4) ? null : _sensors?.Value(_cur.Sensor4),
                       r2 = string.IsNullOrEmpty(_cur.Ring2Sensor) ? null : _sensors?.Value(_cur.Ring2Sensor),
                       r3 = string.IsNullOrEmpty(_cur.Ring3Sensor) ? null : _sensors?.Value(_cur.Ring3Sensor);
                byte[] jpeg;
                var img = CachedImage(_cur.Image);
                switch (_cur.Mode)
                {
                    case ScreenMode.Gauge: jpeg = Renderer.Gauge(_cur.WithUnits(_sensors == null ? null : (Func<string, string>)_sensors.Unit), v, new[] { v2, v3, v4, r2, r3 }, img, 90); break;
                    case ScreenMode.Clock: jpeg = Renderer.Clock(_cur, img, 90); break;
                    case ScreenMode.Image:
                    case ScreenMode.Gif: jpeg = img != null ? Renderer.Picture(img, _cur.Rotate, 90) : Renderer.BlackJpeg(); break;
                    case ScreenMode.Test: jpeg = Renderer.Test(_cur, _list.SelectedIndex, 90); break;
                    default: jpeg = Renderer.BlackJpeg(); break;
                }
                var old = _preview.Image;
                using (var ms = new MemoryStream(jpeg)) _preview.Image = new Bitmap(Image.FromStream(ms));
                old?.Dispose();
                _reading.Text = _cur.Mode == ScreenMode.Gauge && _sensors != null
                    ? $"Sensor: {_sensors.Describe(_cur.Sensor)}" + (string.IsNullOrEmpty(_cur.Sensor2) ? "" : $"\nSecond: {_sensors.Describe(_cur.Sensor2)}")
                      + (string.IsNullOrEmpty(_cur.Sensor3) ? "" : $"\nThird: {_sensors.Describe(_cur.Sensor3)}")
                      + (string.IsNullOrEmpty(_cur.Sensor4) ? "" : $"\nFourth: {_sensors.Describe(_cur.Sensor4)}")
                      + (string.IsNullOrEmpty(_cur.Ring2Sensor) ? "" : $"\nInner ring: {_sensors.Describe(_cur.Ring2Sensor)}")
                      + (string.IsNullOrEmpty(_cur.Ring3Sensor) ? "" : $"\nOuter ring: {_sensors.Describe(_cur.Ring3Sensor)}")
                    : (_cur.Mode == ScreenMode.Gif ? "Preview shows the first GIF frame." : "");
            }
            catch (Exception e) { _reading.Text = "Preview failed: " + e.Message; }
        }

        void BrowseImage()
        {
            using (var dlg = new OpenFileDialog { Filter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files|*.*" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                _image.Text = dlg.FileName;
                if (dlg.FileName.EndsWith(".gif", StringComparison.OrdinalIgnoreCase) && _cur.Mode != ScreenMode.Gauge)
                    _mode.SelectedItem = ScreenMode.Gif.ToString();
                else if (_cur.Mode != ScreenMode.Gauge && _cur.Mode != ScreenMode.Clock)
                    _mode.SelectedItem = ScreenMode.Image.ToString();
            }
        }

        void Save()
        {
            StoreScreen();
            _settings.UpdateMs = (int)_update.Value;
            _settings.JpegQuality = (int)_quality.Value;
            _settings.UseHwInfo = _sHw.Checked;
            _settings.UseLibrary = _sLib.Checked || !_sHw.Checked;
            _settings.PreferLibrary = _sPreferLib.Checked;
            _settings.LibCpu = _sCpu.Checked; _settings.LibGpu = _sGpu.Checked; _settings.LibMemory = _sMem.Checked;
            _settings.Motherboard = _sMb.Checked; _settings.LibStorage = _sStorage.Checked;
            _settings.LibPsu = _sPsu.Checked; _settings.LibControllers = _sCtl.Checked;
            var dup = _settings.Screens.Where(s => !string.IsNullOrEmpty(s.Serial)).GroupBy(s => s.Serial).FirstOrDefault(g => g.Count() > 1);
            if (dup != null)
            {
                MessageBox.Show(this, $"Two screens use serial {dup.Key}. Give each screen its own serial.", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                _settings.Save();
                RefreshList();
                Log.Info("Settings saved from the settings window");
                _applied?.Invoke(); // push to the screens right away
            }
            catch (Exception e)
            {
                MessageBox.Show(this, "Could not save: " + e.Message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        static void OpenLink(string url)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

    }
}

namespace FanLCD
{
    /// <summary>Tray-app actions the settings window can trigger (same as the tray menu).</summary>
    internal sealed class AppActions
    {
        public Action CheckUpdates, CheckLianLi, ListSensors, OpenLogFolder, EditFile, About, Uninstall, Exit;
    }
}

namespace FanLCD
{
    /// <summary>The colour picker's 16 custom colours, kept in %ProgramData%\FanLCD\custom-colors.txt.</summary>
    internal static class CustomColors
    {
        static string FilePath => System.IO.Path.Combine(FanLCD.Util.Log.DataDirectory, "custom-colors.txt");
        const int White = 0xFFFFFF; // the dialog's empty slot (BGR int)

        public static int[] Load()
        {
            var list = new int[16];
            for (int i = 0; i < 16; i++) list[i] = White;
            try
            {
                if (System.IO.File.Exists(FilePath))
                {
                    var parts = System.IO.File.ReadAllText(FilePath).Split(new[] { ',', ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < parts.Length && i < 16; i++)
                        if (int.TryParse(parts[i], System.Globalization.NumberStyles.HexNumber, null, out int v)) list[i] = v;
                }
            }
            catch { }
            return list;
        }

        /// <summary>Saves the dialog's custom colours; a picked colour not yet in the list goes into the first empty slot (or replaces the last one).</summary>
        public static void Save(int[] colors, Color? picked)
        {
            try
            {
                var list = (colors ?? Load()).Take(16).ToList();
                while (list.Count < 16) list.Add(White);
                if (picked.HasValue)
                {
                    int bgr = picked.Value.R | (picked.Value.G << 8) | (picked.Value.B << 16);
                    if (!list.Contains(bgr) && bgr != White)
                    {
                        int free = list.IndexOf(White);
                        if (free < 0) { list.RemoveAt(15); list.Insert(0, bgr); }
                        else list[free] = bgr;
                    }
                }
                System.IO.File.WriteAllText(FilePath, string.Join(",", list.Select(v => v.ToString("X6"))));
            }
            catch (Exception e) { FanLCD.Util.Log.Debug("Custom colours: " + e.Message); }
        }
    }
}
