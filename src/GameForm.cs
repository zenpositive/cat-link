using System;
using System.Drawing;
using System.Windows.Forms;

namespace CatLink
{
    sealed class GameForm : Form, IStage
    {
        readonly Panel glass = new Panel();
        readonly object gate = new object();
        readonly Rectangle screen;
        Native.Rect field;
        IntPtr me;
        Size shape = new Size(16, 9);
        bool full = true, relative, over, live;
        string words = "Getting the picture";

        public event Action<bool> Fronted;
        public event Action<int, int, bool, bool> Pointed;
        public event Action<Keys> Typed;
        public event Action Quit;

        public GameForm(Rectangle near)
        {
            screen = Screen.FromRectangle(near).Bounds;
            Text = "Cat Link";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.Black;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (ArgumentException) { } catch (System.IO.FileNotFoundException) { }
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            glass.BackColor = Color.Black;
            glass.Enabled = false;
            Controls.Add(glass);
            Bounds = screen;
        }

        public IntPtr Glass { get { return glass.Handle; } }

        public Size Room { get { return glass.ClientSize; } }

        public bool Full { get { return full; } }

        public float Scale96 { get { return Native.ScaleOf(Handle); } }

        public bool OverButton { set { over = value; } }

        public string Words { set { words = value; Invalidate(); } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            me = Handle;
            int dark = 1, black = 0;
            Native.DwmSetWindowAttribute(me, 20, ref dark, 4);
            Native.DwmSetWindowAttribute(me, 35, ref black, 4);
        }

        public void Turn()
        {
            full = !full;
            if (full)
            {
                Rectangle at = Screen.FromHandle(me).Bounds;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = at;
            }
            else
            {
                Rectangle at = Screen.FromHandle(me).WorkingArea;
                FormBorderStyle = FormBorderStyle.Sizable;
                int wide = at.Width * 3 / 4, high = wide * shape.Height / shape.Width;
                ClientSize = new Size(wide, high);
                Location = new Point(at.X + (at.Width - Width) / 2, at.Y + Math.Max(0, (at.Height - Height) / 2));
            }
            Fit();
        }

        public void Shape(int width, int height)
        {
            if (width <= 0 || height <= 0) return;
            shape = new Size(width, height);
            live = true;
            Fit();
        }

        void Fit()
        {
            if (!IsHandleCreated) return;
            glass.Bounds = ClientRectangle;
            Rectangle c = RectangleToScreen(ClientRectangle);
            double by = Math.Min((double)c.Width / shape.Width, (double)c.Height / shape.Height);
            int w = Math.Max(2, (int)Math.Round(shape.Width * by)), h = Math.Max(2, (int)Math.Round(shape.Height * by));
            lock (gate)
            {
                field.Left = c.X + (c.Width - w) / 2;
                field.Top = c.Y + (c.Height - h) / 2;
                field.Right = field.Left + w;
                field.Bottom = field.Top + h;
            }
            if (relative) Hold();
        }

        public bool Picture(out Native.Rect f)
        {
            lock (gate) f = field;
            return live;
        }

        public bool Mine(Native.Point at) { return Native.GetAncestor(Native.WindowFromPoint(at), 2) == me; }

        public bool Relative
        {
            get { return relative; }
            set
            {
                if (relative == value) return;
                relative = value;
                if (value) Hold();
                else Native.FreeCursor(IntPtr.Zero);
                Native.SetCursor(value ? IntPtr.Zero : Cursors.Default.Handle);
            }
        }

        void Hold()
        {
            Native.Rect f, r = new Native.Rect();
            Picture(out f);
            r.Left = (f.Left + f.Right) / 2;
            r.Top = (f.Top + f.Bottom) / 2;
            r.Right = r.Left + 1;
            r.Bottom = r.Top + 1;
            Native.ClipCursor(ref r);
        }

        public void PlacePointer(int px, int py)
        {
            Native.Rect f;
            if (px < 0 || !Picture(out f)) return;
            Native.SetCursorPos(f.Left + Native.Part(px, f.Width - 1, 65535), f.Top + Native.Part(py, f.Height - 1, 65535));
        }

        protected override void OnResize(EventArgs e) { Fit(); base.OnResize(e); }

        protected override void OnMove(EventArgs e) { Fit(); base.OnMove(e); }

        protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (Fronted != null) Fronted(true); }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (Fronted != null) Fronted(false); }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Point(e, false, false); }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (Pointed != null) Pointed(-1, -1, false, false); }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) Point(e, true, true); }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (e.Button == MouseButtons.Left) Point(e, true, false); }

        void Point(MouseEventArgs e, bool click, bool down) { if (Pointed != null) Pointed(e.X, e.Y, click, down); }

        protected override bool ProcessCmdKey(ref Message m, Keys key)
        {
            if (key != (Keys.Alt | Keys.F4) && Typed != null) Typed(key);
            return key != (Keys.Alt | Keys.F4) || base.ProcessCmdKey(ref m, key);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && Quit != null)
            {
                e.Cancel = true;
                Quit();
                return;
            }
            Relative = false;
            base.OnFormClosing(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Color.Black);
            using (Font f = new Font("Segoe UI", 16 * Scale96, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(0x9A, 0xA3, 0x9A)))
            using (StringFormat s = new StringFormat())
            {
                s.Alignment = s.LineAlignment = StringAlignment.Center;
                e.Graphics.DrawString(words, f, b, ClientRectangle, s);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0020 && (m.LParam.ToInt64() & 0xFFFF) == 1)
            {
                Native.SetCursor(relative ? IntPtr.Zero : (over ? Cursors.Hand : Cursors.Default).Handle);
                m.Result = new IntPtr(1);
                return;
            }
            if (m.Msg == 0x0112)
            {
                long what = m.WParam.ToInt64() & 0xFFF0;
                if (what == 0xF100 || what == 0xF140 || what == 0xF170) return;
            }
            base.WndProc(ref m);
        }
    }
}
