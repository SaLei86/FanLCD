using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FanLCD
{
    /// <summary>Colours for the settings window; follows the Windows light/dark app setting.</summary>
    internal sealed class Palette
    {
        public Color Window, Sidebar, Card, Input, Border, Text, Muted, Accent, AccentText, Hover, Good, Bad;
        public bool Dark;

        public static readonly Palette DarkP = new Palette
        {
            Dark = true,
            Window = Color.FromArgb(0x1B, 0x1C, 0x20), Sidebar = Color.FromArgb(0x16, 0x17, 0x1A), Card = Color.FromArgb(0x25, 0x27, 0x2C),
            Input = Color.FromArgb(0x1D, 0x1F, 0x23), Border = Color.FromArgb(0x3A, 0x3D, 0x44), Text = Color.FromArgb(0xEC, 0xEE, 0xF2),
            Muted = Color.FromArgb(0x9A, 0xA0, 0xAA), Accent = Color.FromArgb(0x4C, 0x9A, 0xFF), AccentText = Color.White,
            Hover = Color.FromArgb(0x30, 0x33, 0x39), Good = Color.FromArgb(0x3D, 0xD6, 0x8C), Bad = Color.FromArgb(0x70, 0x75, 0x7E),
        };

        public static readonly Palette LightP = new Palette
        {
            Dark = false,
            Window = Color.FromArgb(0xF3, 0xF4, 0xF7), Sidebar = Color.FromArgb(0xEA, 0xEC, 0xF0), Card = Color.White,
            Input = Color.White, Border = Color.FromArgb(0xD5, 0xD8, 0xDE), Text = Color.FromArgb(0x1A, 0x1C, 0x20),
            Muted = Color.FromArgb(0x66, 0x6C, 0x76), Accent = Color.FromArgb(0x1F, 0x6F, 0xE5), AccentText = Color.White,
            Hover = Color.FromArgb(0xE6, 0xE9, 0xEE), Good = Color.FromArgb(0x1E, 0xA8, 0x62), Bad = Color.FromArgb(0xA0, 0xA5, 0xAE),
        };

        public static Palette Current()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    if (k?.GetValue("AppsUseLightTheme") is int v && v == 1) return LightP;
            }
            catch { }
            return DarkP;
        }
    }

    internal static class Ui
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>Dark title bar on Windows 10 20H1+ / 11.</summary>
        public static void TitleBar(Form f, bool dark)
        {
            try
            {
                int v = dark ? 1 : 0;
                if (DwmSetWindowAttribute(f.Handle, 20, ref v, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref v, 4);
            }
            catch { }
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>Applies the palette to a control tree. Controls tagged "keep" keep their own colours.</summary>
        public static void Style(Control root, Palette p)
        {
            foreach (Control c in root.Controls)
            {
                if (Equals(c.Tag, "keep")) continue;
                switch (c)
                {
                    case PrimaryButton _: break;
                    case Button b:
                        b.FlatStyle = FlatStyle.Flat;
                        b.BackColor = p.Card == root.BackColor ? p.Hover : p.Card;
                        b.ForeColor = p.Text;
                        b.FlatAppearance.BorderColor = p.Border;
                        b.FlatAppearance.MouseOverBackColor = p.Hover;
                        b.Padding = new Padding(8, 2, 8, 2);
                        b.Cursor = Cursors.Hand;
                        break;
                    case TextBox t: t.BackColor = p.Input; t.ForeColor = p.Text; t.BorderStyle = BorderStyle.FixedSingle; break;
                    case ComboBox cb: cb.FlatStyle = FlatStyle.Flat; cb.BackColor = p.Input; cb.ForeColor = p.Text; break;
                    case NumericUpDown n: n.BackColor = p.Input; n.ForeColor = p.Text; n.BorderStyle = BorderStyle.FixedSingle; break;
                    case CheckBox ch:
                        ch.ForeColor = p.Text; ch.FlatStyle = FlatStyle.Flat;
                        ch.FlatAppearance.BorderColor = p.Border; ch.FlatAppearance.CheckedBackColor = p.Accent;
                        break;
                    case TrackBar tb: tb.BackColor = root.BackColor; break;
                    case ListBox lb: lb.BackColor = p.Sidebar; lb.ForeColor = p.Text; lb.BorderStyle = BorderStyle.None; break;
                    case Label l: if (!(l.Tag is string tag && tag == "muted")) l.ForeColor = p.Text; else l.ForeColor = p.Muted; break;
                }
                if (c.HasChildren) Style(c, p);
            }
        }
    }

    /// <summary>Rounded "card" with a title; content goes into <see cref="Body"/>.</summary>
    internal sealed class Card : Panel
    {
        readonly Palette _p;
        public readonly TableLayoutPanel Body;

        public Card(string title, Palette p)
        {
            _p = p;
            DoubleBuffered = true;
            // Repaint the whole card when its size changes, or the old rounded edge stays behind as a trail.
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            BackColor = p.Window;
            Padding = new Padding(16, 12, 16, 14);
            Margin = new Padding(0, 0, 0, 12);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            var head = new Label { Text = title, AutoSize = true, Font = new Font("Segoe UI Semibold", 10.5f), ForeColor = p.Text, Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 8), BackColor = p.Card, Tag = "keep" };
            Body = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, BackColor = p.Card };
            Body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
            Body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Controls.Add(Body);
            Controls.Add(head);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(_p.Window);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Ui.Round(r, 10))
            using (var b = new SolidBrush(_p.Card))
            using (var pen = new Pen(_p.Border))
            {
                e.Graphics.FillPath(b, path);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }

    /// <summary>Accent-coloured main action button.</summary>
    internal sealed class PrimaryButton : Button
    {
        public PrimaryButton(string text, Palette p)
        {
            Text = text;
            FlatStyle = FlatStyle.Flat;
            BackColor = p.Accent;
            ForeColor = p.AccentText;
            FlatAppearance.BorderSize = 0;
            FlatAppearance.MouseOverBackColor = ControlPaint.Light(p.Accent, 0.15f);
            Font = new Font("Segoe UI Semibold", 9.5f);
            AutoSize = true;
            Padding = new Padding(14, 4, 14, 4);
            Cursor = Cursors.Hand;
            // A disabled main button must look disabled, not like a blue button that does nothing.
            EnabledChanged += (s, e) =>
            {
                BackColor = Enabled ? p.Accent : p.Border;
                ForeColor = Enabled ? p.AccentText : p.Muted;
                Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            };
        }
    }

    /// <summary>Section switcher: text tabs with an accent underline.</summary>
    internal sealed class TabStripBar : FlowLayoutPanel
    {
        readonly Palette _p;
        public event Action<int> Selected;
        int _index;

        public TabStripBar(Palette p, params string[] tabs)
        {
            _p = p;
            Height = 44;
            Dock = DockStyle.Top;
            BackColor = p.Window;
            Padding = new Padding(16, 6, 0, 0);
            WrapContents = false;
            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                var l = new Label
                {
                    Text = tabs[i], AutoSize = false, Height = 34, Width = TextRenderer.MeasureText(tabs[i], new Font("Segoe UI Semibold", 10f)).Width + 28,
                    TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI Semibold", 10f), Cursor = Cursors.Hand, Tag = "keep",
                    Margin = new Padding(0, 0, 4, 0),
                };
                l.Click += (s, e) => Select(idx);
                l.Paint += (s, e) =>
                {
                    if (idx != _index) return;
                    using (var b = new SolidBrush(_p.Accent)) e.Graphics.FillRectangle(b, 10, l.Height - 3, l.Width - 20, 3);
                };
                Controls.Add(l);
            }
            Select(0);
        }

        public void Select(int idx)
        {
            _index = idx;
            for (int i = 0; i < Controls.Count; i++)
            {
                Controls[i].ForeColor = i == idx ? _p.Text : _p.Muted;
                Controls[i].Invalidate();
            }
            Selected?.Invoke(idx);
        }
    }

    /// <summary>One status line for the header: a coloured dot and a short text. Grey/green = fine, red = needs attention.</summary>
    sealed class StatusLine : Control
    {
        public enum State { Ok, Problem, Off }
        public State Current { get; private set; }
        public string Tip { get; private set; }
        public Palette Palette;
        static readonly Color Red = Color.FromArgb(0xFF, 0x5C, 0x5C), Green = Color.FromArgb(0x4C, 0xC3, 0x6A);

        public StatusLine()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent; Tag = "keep"; Visible = false;
            Font = new Font("Segoe UI", 9f);
        }

        public void Set(string text, State st, string tip)
        {
            Tip = tip;
            if (string.IsNullOrEmpty(text)) { Visible = false; return; }
            if (Text == text && Current == st && Visible) return;
            Text = text; Current = st;
            Font = new Font("Segoe UI", 9f, st == State.Problem ? FontStyle.Bold : FontStyle.Regular);
            Cursor = st == State.Problem ? Cursors.Hand : Cursors.Default;
            var sz = TextRenderer.MeasureText(text, Font);
            Size = new Size(sz.Width + 16, sz.Height + 2);
            Visible = true;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var muted = Palette?.Muted ?? Color.Gray;
            Color dot = Current == State.Problem ? Red : Current == State.Ok ? Green : muted;
            int d = 8, y = (Height - d) / 2;
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, 1, y, d, d);
            TextRenderer.DrawText(g, Text, Font, new Point(14, 1), Current == State.Problem ? Red : muted, TextFormatFlags.NoPadding);
        }
    }
}
