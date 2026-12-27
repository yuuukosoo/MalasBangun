using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MalasBangun
{
    // =========================================================================
    // Graphics Helper: Crisp Anti-Aliased Rounded Rectangles
    // =========================================================================
    static class UiDraw
    {
        public static GraphicsPath RoundedRect(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }
            int d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
            Rectangle arc = new Rectangle(rect.Location, new Size(d, d));
            path.AddArc(arc, 180, 90);
            arc.X = rect.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = rect.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = rect.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
        public static Color ResolveParentFill(Control ctrl)
        {
            Control p = ctrl != null ? ctrl.Parent : null;
            while (p != null)
            {
                RoundedCard rc = p as RoundedCard;
                if (rc != null) return rc.FillColor;
                if (p.BackColor != Color.Transparent) return p.BackColor;
                p = p.Parent;
            }
            return ThemePalette.Surface;
        }
    }

    // =========================================================================
    // Soft Panel (shadcn #FFFFFF card with 16px radius & #E5E5E5 1px hairline)
    // =========================================================================
    class RoundedCard : Panel
    {
        public int CornerRadius = 16;
        public Color FillColor = ThemePalette.Surface;
        public Color BorderColor = ThemePalette.Edge;
        public bool DashedBorder = false;

        public RoundedCard()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            this.BackColor = Color.Transparent;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color bg = UiDraw.ResolveParentFill(this);
            using (Brush b = new SolidBrush(bg))
                e.Graphics.FillRectangle(b, this.ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Whisper-soft 1px bottom edge shadow (panel-edge style, never floating)
            if (!DashedBorder && FillColor == ThemePalette.Surface)
            {
                Rectangle shadowRect = new Rectangle(1, 2, this.Width - 3, this.Height - 3);
                using (GraphicsPath sp = UiDraw.RoundedRect(shadowRect, CornerRadius))
                using (Pen shadowPen = new Pen(Color.FromArgb(16, 0, 0, 0), 1f))
                {
                    g.DrawPath(shadowPen, sp);
                }
            }

            Rectangle cardRect = new Rectangle(1, 1, this.Width - 3, this.Height - 4);
            using (GraphicsPath path = UiDraw.RoundedRect(cardRect, CornerRadius))
            {
                using (Brush fill = new SolidBrush(FillColor))
                    g.FillPath(fill, path);

                using (Pen border = new Pen(BorderColor, 1f))
                {
                    if (DashedBorder) border.DashStyle = DashStyle.Dash;
                    g.DrawPath(border, path);
                }
            }
        }
    }

    // =========================================================================
    // Shadcn-Inspired Rounded Button (Primary Black, Secondary Wash, Outline, Danger)
    // =========================================================================
    enum ButtonVariant
    {
        Primary,
        Secondary,
        Outline,
        Danger,
        Amber
    }

    class ShadcnButton : Control
    {
        public ButtonVariant Variant = ButtonVariant.Primary;
        public int CornerRadius = 10;

        private bool _hovered;
        private bool _pressed;

        public ShadcnButton()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            this.Cursor = Cursors.Hand;
            this.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            this.Size = new Size(160, 44);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; this.Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; this.Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; this.Focus(); this.Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; this.Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { this.Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { this.Invalidate(); base.OnLostFocus(e); }
        protected override void OnTextChanged(EventArgs e) { this.Invalidate(); base.OnTextChanged(e); }
        protected override void OnEnabledChanged(EventArgs e)
        {
            this.Cursor = this.Enabled ? Cursors.Hand : Cursors.No;
            this.Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                this.OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (Brush b = new SolidBrush(UiDraw.ResolveParentFill(this)))
                e.Graphics.FillRectangle(b, this.ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color bg, fg, border;
            if (!this.Enabled)
            {
                bg = ThemePalette.Wash;
                fg = ThemePalette.Muted;
                border = ThemePalette.Edge;
            }
            else if (Variant == ButtonVariant.Primary)
            {
                bg = _pressed ? Color.FromArgb(50, 50, 50) : (_hovered ? Color.FromArgb(38, 38, 38) : ThemePalette.Ink);
                fg = ThemePalette.Inverse;
                border = bg;
            }
            else if (Variant == ButtonVariant.Danger)
            {
                bg = _pressed ? Color.FromArgb(153, 27, 27) : (_hovered ? Color.FromArgb(185, 28, 28) : ThemePalette.Danger);
                fg = Color.White;
                border = bg;
            }
            else if (Variant == ButtonVariant.Amber)
            {
                bg = _pressed ? Color.FromArgb(146, 64, 14) : (_hovered ? Color.FromArgb(180, 83, 9) : ThemePalette.Amber);
                fg = Color.White;
                border = bg;
            }
            else if (Variant == ButtonVariant.Outline)
            {
                bg = _pressed ? ThemePalette.WashHover : (_hovered ? ThemePalette.Wash : ThemePalette.Surface);
                fg = ThemePalette.ControlInk;
                border = _hovered ? ThemePalette.EdgeStrong : ThemePalette.Edge;
            }
            else // Secondary
            {
                bg = _pressed ? Color.FromArgb(224, 224, 224) : (_hovered ? ThemePalette.WashHover : ThemePalette.Wash);
                fg = ThemePalette.ControlInk;
                border = _hovered ? ThemePalette.EdgeStrong : ThemePalette.Edge;
            }

            Rectangle rect = new Rectangle(1, 1, this.Width - 3, this.Height - 3);
            using (GraphicsPath path = UiDraw.RoundedRect(rect, CornerRadius))
            {
                using (Brush b = new SolidBrush(bg)) g.FillPath(b, path);
                using (Pen p = new Pen(border, 1f)) g.DrawPath(p, path);

                if (this.Focused)
                {
                    Rectangle focusRect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
                    using (GraphicsPath fp = UiDraw.RoundedRect(focusRect, CornerRadius + 1))
                    using (Pen fpen = new Pen(Color.FromArgb(115, 115, 115), 2f))
                        g.DrawPath(fpen, fp);
                }
            }

            using (Brush tb = new SolidBrush(fg))
            {
                StringFormat sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(this.Text, this.Font, tb, rect, sf);
            }
        }
    }

    // =========================================================================
    // Home Screen Interactive Choice Card (Title + Subtitle + Action Pill)
    // =========================================================================
    class ChoiceCard : Control
    {
        public string StepTag = "1";
        public string CardTitle = "";
        public string CardSubtitle = "";
        public string ActionLabel = "";
        public bool IsPrimaryStyle = true;

        private bool _hovered;
        private bool _pressed;

        public ChoiceCard()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            this.Cursor = Cursors.Hand;
            this.Size = new Size(496, 134);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; this.Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; this.Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; this.Focus(); this.Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; this.Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { this.Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { this.Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                this.OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color pbg = this.Parent != null ? this.Parent.BackColor : ThemePalette.Wash;
            using (Brush b = new SolidBrush(pbg)) e.Graphics.FillRectangle(b, this.ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle shadowRect = new Rectangle(1, 2, this.Width - 3, this.Height - 3);
            using (GraphicsPath sp = UiDraw.RoundedRect(shadowRect, 16))
            using (Pen spen = new Pen(Color.FromArgb(18, 0, 0, 0), 1f))
                g.DrawPath(spen, sp);

            Rectangle rect = new Rectangle(1, 1, this.Width - 3, this.Height - 4);
            Color cardBg = _pressed ? ThemePalette.Wash : ThemePalette.Surface;
            Color cardBorder = this.Focused ? ThemePalette.Ink : (_hovered ? ThemePalette.EdgeStrong : ThemePalette.Edge);

            using (GraphicsPath path = UiDraw.RoundedRect(rect, 16))
            {
                using (Brush b = new SolidBrush(cardBg)) g.FillPath(b, path);
                using (Pen p = new Pen(cardBorder, this.Focused ? 2f : 1f)) g.DrawPath(p, path);
            }

            // Step number badge (crisp monochrome chip)
            Rectangle badgeRect = new Rectangle(22, 22, 32, 32);
            using (GraphicsPath bp = UiDraw.RoundedRect(badgeRect, 8))
            using (Brush bb = new SolidBrush(IsPrimaryStyle ? ThemePalette.Ink : ThemePalette.Wash))
            using (Pen bpen = new Pen(IsPrimaryStyle ? ThemePalette.Ink : ThemePalette.Edge, 1f))
            {
                g.FillPath(bb, bp);
                g.DrawPath(bpen, bp);
            }
            using (Font bf = new Font("Segoe UI", 11f, FontStyle.Bold))
            using (Brush btb = new SolidBrush(IsPrimaryStyle ? ThemePalette.Inverse : ThemePalette.ControlInk))
            {
                StringFormat csf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(StepTag, bf, btb, badgeRect, csf);
            }

            // Title & Description (clear grotesk hierarchy)
            int textX = 68;
            int textW = this.Width - textX - 24;
            using (Font tf = new Font("Segoe UI", 15f, FontStyle.Bold))
            using (Brush tb = new SolidBrush(ThemePalette.Ink))
            {
                g.DrawString(CardTitle, tf, tb, new RectangleF(textX, 19, textW, 28));
            }
            using (Font df = new Font("Segoe UI", 10.5f, FontStyle.Regular))
            using (Brush db = new SolidBrush(ThemePalette.Muted))
            {
                g.DrawString(CardSubtitle, df, db, new RectangleF(textX, 49, textW, 38));
            }

            // Action Pill Button bottom-left aligned with text
            Rectangle pillRect = new Rectangle(textX, 88, 186, 34);
            Color pillBg = IsPrimaryStyle
                ? (_hovered ? Color.FromArgb(40, 40, 40) : ThemePalette.Ink)
                : (_hovered ? ThemePalette.WashHover : ThemePalette.Wash);
            Color pillFg = IsPrimaryStyle ? ThemePalette.Inverse : ThemePalette.ControlInk;

            using (GraphicsPath pp = UiDraw.RoundedRect(pillRect, 17))
            using (Brush pb = new SolidBrush(pillBg))
            {
                g.FillPath(pb, pp);
                if (!IsPrimaryStyle)
                {
                    using (Pen ppen = new Pen(ThemePalette.Edge, 1f)) g.DrawPath(ppen, pp);
                }
            }
            using (Font pf = new Font("Segoe UI", 9.8f, FontStyle.Bold))
            using (Brush ptb = new SolidBrush(pillFg))
            {
                StringFormat csf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(ActionLabel, pf, ptb, pillRect, csf);
            }
        }
    }

    // =========================================================================
    // Shadcn Preview Tabs / Segmented Switch (#F5F5F5 10px track + #FFFFFF 6px chip)
    // =========================================================================
    class SegmentedSwitch : Control
    {
        private string _leftLabel = "Opsi 1";
        private string _rightLabel = "Opsi 2";
        private int _selectedIndex;
        private int _hoverIndex = -1;

        public event Action<int> SelectedIndexChanged;

        public string LeftLabel { get { return _leftLabel; } set { _leftLabel = value; this.Invalidate(); } }
        public string RightLabel { get { return _rightLabel; } set { _rightLabel = value; this.Invalidate(); } }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (value < 0) value = 0;
                if (value > 1) value = 1;
                if (_selectedIndex != value)
                {
                    _selectedIndex = value;
                    this.Invalidate();
                }
            }
        }

        public SegmentedSwitch()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            this.Cursor = Cursors.Hand;
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            this.Size = new Size(320, 40);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = e.X < (this.Width / 2) ? 0 : 1;
            if (_hoverIndex != idx) { _hoverIndex = idx; this.Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverIndex = -1;
            this.Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                this.Focus();
                int idx = e.X < (this.Width / 2) ? 0 : 1;
                if (idx != _selectedIndex)
                {
                    _selectedIndex = idx;
                    this.Invalidate();
                    Action<int> handler = SelectedIndexChanged;
                    if (handler != null) handler(_selectedIndex);
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color pbg = this.Parent != null ? this.Parent.BackColor : ThemePalette.Surface;
            if (pbg == Color.Transparent) pbg = ThemePalette.Surface;
            using (Brush b = new SolidBrush(pbg)) e.Graphics.FillRectangle(b, this.ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle track = new Rectangle(1, 1, this.Width - 3, this.Height - 3);
            using (GraphicsPath tp = UiDraw.RoundedRect(track, 10))
            using (Brush tb = new SolidBrush(ThemePalette.Wash))
            using (Pen tpen = new Pen(ThemePalette.Edge, 1f))
            {
                g.FillPath(tb, tp);
                g.DrawPath(tpen, tp);
            }

            int pad = 4;
            int halfW = (track.Width - (pad * 2)) / 2;
            Rectangle leftChip = new Rectangle(track.X + pad, track.Y + pad, halfW, track.Height - (pad * 2));
            Rectangle rightChip = new Rectangle(leftChip.Right, track.Y + pad, track.Width - (pad * 2) - halfW, track.Height - (pad * 2));

            Rectangle activeChip = _selectedIndex == 0 ? leftChip : rightChip;
            using (GraphicsPath ap = UiDraw.RoundedRect(activeChip, 6))
            using (Brush ab = new SolidBrush(ThemePalette.Surface))
            using (Pen apen = new Pen(ThemePalette.Edge, 1f))
            {
                g.FillPath(ab, ap);
                g.DrawPath(apen, ap);
            }

            StringFormat csf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
            Color leftColor = _selectedIndex == 0 ? ThemePalette.Ink : (_hoverIndex == 0 ? ThemePalette.ControlInk : ThemePalette.MutedOnWash);
            Color rightColor = _selectedIndex == 1 ? ThemePalette.Ink : (_hoverIndex == 1 ? ThemePalette.ControlInk : ThemePalette.MutedOnWash);

            using (Brush lb = new SolidBrush(leftColor)) g.DrawString(_leftLabel, this.Font, lb, leftChip, csf);
            using (Brush rb = new SolidBrush(rightColor)) g.DrawString(_rightLabel, this.Font, rb, rightChip, csf);
        }
    }

    // =========================================================================
    // Crisp Rounded TextBox Wrapper (#FFFFFF with #E5E5E5 border & focus ring)
    // =========================================================================
    class RoundedTextBox : Panel
    {
        public readonly TextBox Inner;
        private bool _focused;

        public override string Text
        {
            get { return Inner.Text; }
            set { Inner.Text = value; }
        }

        public RoundedTextBox()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            this.BackColor = Color.Transparent;
            this.Size = new Size(340, 44);
            this.Cursor = Cursors.IBeam;

            Inner = new TextBox();
            Inner.BorderStyle = BorderStyle.None;
            Inner.BackColor = ThemePalette.Surface;
            Inner.ForeColor = ThemePalette.Ink;
            Inner.Font = new Font("Segoe UI", 11f, FontStyle.Regular);
            Inner.GotFocus += delegate { _focused = true; this.Invalidate(); };
            Inner.LostFocus += delegate { _focused = false; this.Invalidate(); };
            this.Controls.Add(Inner);

            this.Click += delegate { Inner.Focus(); };
            this.Resize += delegate { LayoutInner(); };
            LayoutInner();
        }

        public void LayoutInner()
        {
            int padX = 14;
            int h = Inner.PreferredHeight;
            int top = Math.Max(6, (this.Height - h) / 2);
            Inner.Location = new Point(padX, top);
            Inner.Width = Math.Max(40, this.Width - (padX * 2));
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (Brush b = new SolidBrush(UiDraw.ResolveParentFill(this)))
                e.Graphics.FillRectangle(b, this.ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(1, 1, this.Width - 3, this.Height - 3);
            using (GraphicsPath path = UiDraw.RoundedRect(rect, 8))
            using (Brush bg = new SolidBrush(ThemePalette.Surface))
            using (Pen pen = new Pen(_focused ? ThemePalette.Ink : ThemePalette.Edge, _focused ? 1.5f : 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }
        }
    }

    // =========================================================================
    // Compact Status Pill with Tiny Functional Dot (shadcn monochrome + signal dot)
    // =========================================================================
    class StatusPill : Control
    {
        public Color DotColor = ThemePalette.StatusGreen;
        public Color FillColor = ThemePalette.Wash;
        public Color TextColor = ThemePalette.ControlInk;

        public StatusPill()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            this.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            this.Size = new Size(220, 30);
        }

        protected override void OnTextChanged(EventArgs e) { this.Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (Brush b = new SolidBrush(UiDraw.ResolveParentFill(this)))
                e.Graphics.FillRectangle(b, this.ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new Rectangle(1, 1, this.Width - 3, this.Height - 3);
            using (GraphicsPath path = UiDraw.RoundedRect(rect, rect.Height / 2))
            using (Brush bg = new SolidBrush(FillColor))
            using (Pen border = new Pen(ThemePalette.Edge, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            // Tiny functional signal dot (8px)
            int dotY = (this.Height - 8) / 2;
            using (Brush dot = new SolidBrush(DotColor))
                g.FillEllipse(dot, 12, dotY, 8, 8);

            Rectangle textRect = new Rectangle(26, 0, this.Width - 34, this.Height);
            using (Brush tb = new SolidBrush(TextColor))
            {
                StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
                g.DrawString(this.Text, this.Font, tb, textRect, sf);
            }
        }
    }

    // =========================================================================
    // Minimal Status Dot Indicator (Pure Green Circle with Accessible Name)
    // =========================================================================
    class StatusDot : Control
    {
        public Color DotColor = ThemePalette.StatusGreen;

        public StatusDot()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            this.Size = new Size(16, 16);
            this.AccessibleRole = AccessibleRole.StatusBar;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color pbg = this.Parent != null ? this.Parent.BackColor : ThemePalette.Surface;
            if (pbg == Color.Transparent) pbg = ThemePalette.Surface;
            using (Brush b = new SolidBrush(pbg)) e.Graphics.FillRectangle(b, this.ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int d = 10;
            int x = (this.Width - d) / 2;
            int y = (this.Height - d) / 2;
            using (Brush b = new SolidBrush(DotColor))
                g.FillEllipse(b, x, y, d, d);
        }
    }

    // =========================================================================
    // Crisp Vector Gear Icon Button (Top-Right Settings Utility, 36x36)
    // =========================================================================
    class GearIconButton : Control
    {
        private bool _hovered;
        private bool _pressed;

        public GearIconButton()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            this.Cursor = Cursors.Hand;
            this.Size = new Size(36, 36);
            this.AccessibleName = "Pengaturan Server";
            this.AccessibleRole = AccessibleRole.PushButton;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; this.Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; this.Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; this.Focus(); this.Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; this.Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { this.Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { this.Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                this.OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color pbg = this.Parent != null ? this.Parent.BackColor : ThemePalette.Surface;
            if (pbg == Color.Transparent) pbg = ThemePalette.Surface;
            using (Brush b = new SolidBrush(pbg)) e.Graphics.FillRectangle(b, this.ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(1, 1, this.Width - 3, this.Height - 3);
            Color bg = _pressed ? ThemePalette.WashHover : (_hovered ? ThemePalette.Wash : ThemePalette.Surface);
            Color border = this.Focused ? ThemePalette.Ink : (_hovered ? ThemePalette.EdgeStrong : ThemePalette.Edge);

            using (GraphicsPath path = UiDraw.RoundedRect(rect, 8))
            {
                using (Brush b = new SolidBrush(bg)) g.FillPath(b, path);
                using (Pen p = new Pen(border, this.Focused ? 1.5f : 1f)) g.DrawPath(p, path);
            }

            // Clean 16px vector gear icon (2px rounded strokes, shadcn icon spec)
            float cx = this.Width / 2f;
            float cy = this.Height / 2f;
            using (Pen iconPen = new Pen(ThemePalette.ControlInk, 1.8f))
            {
                iconPen.StartCap = LineCap.Round;
                iconPen.EndCap = LineCap.Round;

                // Inner hub + outer ring
                g.DrawEllipse(iconPen, cx - 2.7f, cy - 2.7f, 5.4f, 5.4f);
                g.DrawEllipse(iconPen, cx - 6.0f, cy - 6.0f, 12.0f, 12.0f);

                // 8 crisp gear teeth
                for (int i = 0; i < 8; i++)
                {
                    double angle = i * Math.PI / 4.0;
                    float x1 = cx + (float)(Math.Cos(angle) * 6.2);
                    float y1 = cy + (float)(Math.Sin(angle) * 6.2);
                    float x2 = cx + (float)(Math.Cos(angle) * 8.4);
                    float y2 = cy + (float)(Math.Sin(angle) * 8.4);
                    g.DrawLine(iconPen, x1, y1, x2, y2);
                }
            }
        }
    }

    // =========================================================================
    // Crisp Vector Back Arrow Icon Button (Top-Left Navigation, 36x36)
    // =========================================================================
    class BackIconButton : Control
    {
        private bool _hovered;
        private bool _pressed;

        public BackIconButton()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            this.Cursor = Cursors.Hand;
            this.Size = new Size(36, 36);
            this.AccessibleName = "Kembali ke Menu Utama";
            this.AccessibleRole = AccessibleRole.PushButton;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; this.Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; this.Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; this.Focus(); this.Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; this.Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { this.Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { this.Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                this.OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (Brush b = new SolidBrush(UiDraw.ResolveParentFill(this)))
                e.Graphics.FillRectangle(b, this.ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(1, 1, this.Width - 3, this.Height - 3);
            Color bg = _pressed ? ThemePalette.WashHover : (_hovered ? ThemePalette.Wash : ThemePalette.Surface);
            Color border = this.Focused ? ThemePalette.Ink : (_hovered ? ThemePalette.EdgeStrong : ThemePalette.Edge);

            using (GraphicsPath path = UiDraw.RoundedRect(rect, 8))
            {
                using (Brush b = new SolidBrush(bg)) g.FillPath(b, path);
                using (Pen p = new Pen(border, this.Focused ? 1.5f : 1f)) g.DrawPath(p, path);
            }

            // Crisp left arrow vector icon (2px rounded caps)
            float cy = this.Height / 2f;
            float leftX = 11.5f;
            float rightX = 24.5f;
            using (Pen iconPen = new Pen(ThemePalette.ControlInk, 2f))
            {
                iconPen.StartCap = LineCap.Round;
                iconPen.EndCap = LineCap.Round;
                iconPen.LineJoin = LineJoin.Round;
                g.DrawLine(iconPen, rightX, cy, leftX, cy);
                g.DrawLine(iconPen, leftX + 5.2f, cy - 5.2f, leftX, cy);
                g.DrawLine(iconPen, leftX + 5.2f, cy + 5.2f, leftX, cy);
            }
        }
    }
}
