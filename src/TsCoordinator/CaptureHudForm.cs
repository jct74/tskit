using System;
using System.Drawing;
using System.Windows.Forms;
using TsSuite.Shared;

namespace TsSuite.Coordinator
{
    public class CaptureHudForm : Form
    {
        private Label _lblBadge;
        private Label _lblSteps;
        private Label _lblCoords;
        private Label _lblLastEvent;
        private Label _lblHotkeys;
        private Timer _cursorTimer;

        public CaptureHudForm()
        {
            InitializeHud();
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Win32Native.WS_EX_LAYERED
                    | Win32Native.WS_EX_TRANSPARENT
                    | Win32Native.WS_EX_TOOLWINDOW
                    | Win32Native.WS_EX_TOPMOST;
                return cp;
            }
        }

        private void InitializeHud()
        {
            this.Text = "TS Coordinator HUD";
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.Opacity = 0.88;
            this.BackColor = Color.FromArgb(24, 28, 36);
            this.ForeColor = Color.FromArgb(236, 240, 246);
            this.Size = new Size(430, 88);
            this.DoubleBuffered = true;

            _lblBadge = new Label();
            _lblBadge.Text = "REC";
            _lblBadge.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _lblBadge.ForeColor = Color.White;
            _lblBadge.BackColor = Color.FromArgb(214, 48, 49);
            _lblBadge.TextAlign = ContentAlignment.MiddleCenter;
            _lblBadge.Location = new Point(12, 10);
            _lblBadge.Size = new Size(70, 24);
            this.Controls.Add(_lblBadge);

            _lblSteps = new Label();
            _lblSteps.Text = "Steps: 0";
            _lblSteps.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _lblSteps.ForeColor = Color.FromArgb(236, 240, 246);
            _lblSteps.Location = new Point(92, 10);
            _lblSteps.Size = new Size(110, 24);
            _lblSteps.TextAlign = ContentAlignment.MiddleLeft;
            this.Controls.Add(_lblSteps);

            _lblCoords = new Label();
            _lblCoords.Text = "X: 0  Y: 0";
            _lblCoords.Font = new Font("Consolas", 9.5f, FontStyle.Bold);
            _lblCoords.ForeColor = Color.FromArgb(116, 185, 255);
            _lblCoords.Location = new Point(210, 10);
            _lblCoords.Size = new Size(206, 24);
            _lblCoords.TextAlign = ContentAlignment.MiddleRight;
            this.Controls.Add(_lblCoords);

            _lblLastEvent = new Label();
            _lblLastEvent.Text = "Last: Waiting for input...";
            _lblLastEvent.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            _lblLastEvent.ForeColor = Color.FromArgb(200, 208, 220);
            _lblLastEvent.Location = new Point(12, 39);
            _lblLastEvent.Size = new Size(406, 20);
            _lblLastEvent.AutoEllipsis = true;
            this.Controls.Add(_lblLastEvent);

            _lblHotkeys = new Label();
            _lblHotkeys.Text = "F6 Sleep | F7 ActiveWin | F8 Pause | F9 {ph} | F10 [key] | Ctrl+Alt+Q Stop";
            _lblHotkeys.Font = new Font("Segoe UI", 7.8f, FontStyle.Regular);
            _lblHotkeys.ForeColor = Color.FromArgb(148, 163, 184);
            _lblHotkeys.Location = new Point(12, 62);
            _lblHotkeys.Size = new Size(406, 18);
            this.Controls.Add(_lblHotkeys);

            PositionTopRight();

            _cursorTimer = new Timer();
            _cursorTimer.Interval = 50;
            _cursorTimer.Tick += CursorTimer_Tick;
            _cursorTimer.Start();
        }

        private void PositionTopRight()
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            int margin = 16;
            this.Location = new Point(area.Right - this.Width - margin, area.Top + margin);
        }

        private void CursorTimer_Tick(object sender, EventArgs e)
        {
            Win32Native.POINT pt;
            if (Win32Native.GetCursorPos(out pt))
            {
                _lblCoords.Text = string.Format("X: {0}  Y: {1}", pt.x, pt.y);
            }
        }

        public void UpdateStatus(bool paused, int stepCount, string lastEvent)
        {
            if (this.IsDisposed)
            {
                return;
            }

            if (paused)
            {
                _lblBadge.Text = "PAUSED";
                _lblBadge.BackColor = Color.FromArgb(217, 119, 6);
            }
            else
            {
                _lblBadge.Text = "REC";
                _lblBadge.BackColor = Color.FromArgb(214, 48, 49);
            }

            _lblSteps.Text = string.Format("Steps: {0}", stepCount);

            string summary = string.IsNullOrEmpty(lastEvent) ? "Waiting for input..." : lastEvent;
            if (summary.Length > 64)
            {
                summary = summary.Substring(0, 61) + "...";
            }
            _lblLastEvent.Text = "Last: " + summary;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen borderPen = new Pen(Color.FromArgb(58, 68, 86), 1))
            {
                e.Graphics.DrawRectangle(borderPen, 0, 0, this.Width - 1, this.Height - 1);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_cursorTimer != null)
                {
                    _cursorTimer.Stop();
                    _cursorTimer.Dispose();
                    _cursorTimer = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
