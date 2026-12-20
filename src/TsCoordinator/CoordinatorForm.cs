using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using TsSuite.Shared;

namespace TsSuite.Coordinator
{
    public class CoordinatorForm : Form
    {
        private const int HOTKEY_STOP = 1001;
        private const int HOTKEY_PAUSE = 1002;
        private const int HOTKEY_PLACEHOLDER = 1003;
        private const int HOTKEY_KEYEVENT = 1004;
        private const int HOTKEY_SLEEP = 1005;
        private const int HOTKEY_ACTIVEWIN = 1006;

        private MachineIdentity _machine;
        private ScreenInfo _screen;
        private List<TsStep> _steps;
        private Stopwatch _stopwatch;
        private int _lastStepElapsedMs;
        private bool _isCapturing;
        private bool _isPaused;
        private bool _hotkeysRegistered;
        private int _placeholderCounter;
        private int _keyeventCounter;
        private string _lastEventText;
        private string _lastSavedPath;

        private IntPtr _mouseHook;
        private Win32Native.LowLevelMouseProc _mouseProc;
        private CaptureHudForm _hud;
        private uint _ownPid;

        // Identity banner controls
        private Label _lblHostname;
        private Label _lblMacs;
        private Label _lblUuid;
        private Label _lblScreen;
        private Button _btnCopyIds;

        // Game & Launch controls
        private TextBox _txtGameName;
        private TextBox _txtLaunchTarget;
        private Button _btnBrowseLaunch;
        private CheckBox _chkLaunchOnStart;
        private Button _btnAddLaunchStep;

        // Capture controls
        private Button _btnStart;
        private Button _btnStop;
        private Button _btnPause;
        private Button _btnUndo;
        private Button _btnDelete;
        private Button _btnClear;

        // Steps ListView
        private ListView _lvSteps;

        // Bottom bar
        private Label _lblStatus;
        private Button _btnLoad;
        private Button _btnSave;

        public CoordinatorForm()
        {
            _steps = new List<TsStep>();
            _stopwatch = new Stopwatch();
            _lastStepElapsedMs = 0;
            _isCapturing = false;
            _isPaused = false;
            _hotkeysRegistered = false;
            _placeholderCounter = 0;
            _keyeventCounter = 0;
            _lastEventText = "Ready";
            _lastSavedPath = "";
            _mouseHook = IntPtr.Zero;
            _mouseProc = new Win32Native.LowLevelMouseProc(MouseHookCallback);
            _ownPid = (uint)Process.GetCurrentProcess().Id;

            _machine = SystemIdentity.GetCurrentIdentity();
            _screen = SystemIdentity.GetPrimaryScreenInfo();

            InitializeUi();
            PopulateIdentityBanner();
            UpdateButtonStates();
            SetStatus("Ready. Configure your game launch target and click Start Capture.");
        }

        private void InitializeUi()
        {
            this.Text = "TS Coordinator — Input & Identity Recorder";
            this.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            this.Size = new Size(980, 700);
            this.MinimumSize = new Size(860, 600);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(245, 247, 250);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(12);
            root.ColumnCount = 1;
            root.RowCount = 6;
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Identity banner
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Game & Launch setup
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Capture controls
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Hotkey legend
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); // Steps ListView
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Bottom bar
            this.Controls.Add(root);

            // 1. Identity banner
            GroupBox grpIdentity = new GroupBox();
            grpIdentity.Text = "This PC Identity";
            grpIdentity.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            grpIdentity.Dock = DockStyle.Fill;
            grpIdentity.AutoSize = true;
            grpIdentity.Padding = new Padding(10, 6, 10, 8);
            grpIdentity.BackColor = Color.White;

            TableLayoutPanel idGrid = new TableLayoutPanel();
            idGrid.Dock = DockStyle.Fill;
            idGrid.AutoSize = true;
            idGrid.ColumnCount = 5;
            idGrid.RowCount = 2;
            idGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            idGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
            idGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
            idGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12f));
            idGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96f));

            idGrid.Controls.Add(MakeCaptionLabel("Hostname"), 0, 0);
            idGrid.Controls.Add(MakeCaptionLabel("MAC Address(es)"), 1, 0);
            idGrid.Controls.Add(MakeCaptionLabel("SMBIOS UUID"), 2, 0);
            idGrid.Controls.Add(MakeCaptionLabel("Resolution"), 3, 0);

            _lblHostname = MakeValueLabel("-");
            _lblMacs = MakeValueLabel("-");
            _lblUuid = MakeValueLabel("-");
            _lblScreen = MakeValueLabel("-");

            idGrid.Controls.Add(_lblHostname, 0, 1);
            idGrid.Controls.Add(_lblMacs, 1, 1);
            idGrid.Controls.Add(_lblUuid, 2, 1);
            idGrid.Controls.Add(_lblScreen, 3, 1);

            _btnCopyIds = new Button();
            _btnCopyIds.Text = "Copy IDs";
            _btnCopyIds.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            _btnCopyIds.Size = new Size(88, 30);
            _btnCopyIds.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            _btnCopyIds.Click += BtnCopyIds_Click;
            idGrid.Controls.Add(_btnCopyIds, 4, 0);
            idGrid.SetRowSpan(_btnCopyIds, 2);

            grpIdentity.Controls.Add(idGrid);
            root.Controls.Add(grpIdentity, 0, 0);

            // 2. Game & Launch setup
            GroupBox grpGame = new GroupBox();
            grpGame.Text = "Game && Launch Setup";
            grpGame.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            grpGame.Dock = DockStyle.Fill;
            grpGame.AutoSize = true;
            grpGame.Padding = new Padding(10, 6, 10, 8);
            grpGame.BackColor = Color.White;

            TableLayoutPanel gameGrid = new TableLayoutPanel();
            gameGrid.Dock = DockStyle.Fill;
            gameGrid.AutoSize = true;
            gameGrid.ColumnCount = 5;
            gameGrid.RowCount = 2;
            gameGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 195f));
            gameGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            gameGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88f));
            gameGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96f));
            gameGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 122f));

            Label lblGameName = new Label();
            lblGameName.Text = "Game Name:";
            lblGameName.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            lblGameName.TextAlign = ContentAlignment.MiddleLeft;
            lblGameName.Dock = DockStyle.Fill;
            gameGrid.Controls.Add(lblGameName, 0, 0);

            _txtGameName = new TextBox();
            _txtGameName.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            _txtGameName.Dock = DockStyle.Fill;
            _txtGameName.Margin = new Padding(3, 3, 3, 4);
            gameGrid.Controls.Add(_txtGameName, 1, 0);

            _chkLaunchOnStart = new CheckBox();
            _chkLaunchOnStart.Text = "Launch && Record on Start";
            _chkLaunchOnStart.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            _chkLaunchOnStart.AutoSize = true;
            _chkLaunchOnStart.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            _chkLaunchOnStart.Margin = new Padding(8, 5, 3, 3);
            gameGrid.Controls.Add(_chkLaunchOnStart, 2, 0);
            gameGrid.SetColumnSpan(_chkLaunchOnStart, 3);

            Label lblLaunch = new Label();
            lblLaunch.Text = "Launch EXE / BAT / LNK / URI:";
            lblLaunch.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            lblLaunch.TextAlign = ContentAlignment.MiddleLeft;
            lblLaunch.Dock = DockStyle.Fill;
            gameGrid.Controls.Add(lblLaunch, 0, 1);

            _txtLaunchTarget = new TextBox();
            _txtLaunchTarget.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            _txtLaunchTarget.Dock = DockStyle.Fill;
            _txtLaunchTarget.Margin = new Padding(3, 3, 3, 3);
            _txtLaunchTarget.TextChanged += TxtLaunchTarget_TextChanged;
            gameGrid.Controls.Add(_txtLaunchTarget, 1, 1);

            _btnBrowseLaunch = new Button();
            _btnBrowseLaunch.Text = "Browse...";
            _btnBrowseLaunch.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            _btnBrowseLaunch.Dock = DockStyle.Fill;
            _btnBrowseLaunch.Margin = new Padding(3, 2, 3, 2);
            _btnBrowseLaunch.Click += BtnBrowseLaunch_Click;
            gameGrid.Controls.Add(_btnBrowseLaunch, 2, 1);

            Button btnTestLaunch = new Button();
            btnTestLaunch.Text = "Test Launch";
            btnTestLaunch.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            btnTestLaunch.Dock = DockStyle.Fill;
            btnTestLaunch.Margin = new Padding(3, 2, 3, 2);
            btnTestLaunch.Click += BtnTestLaunch_Click;
            gameGrid.Controls.Add(btnTestLaunch, 3, 1);

            _btnAddLaunchStep = new Button();
            _btnAddLaunchStep.Text = "Add Launch Step";
            _btnAddLaunchStep.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            _btnAddLaunchStep.Dock = DockStyle.Fill;
            _btnAddLaunchStep.Margin = new Padding(3, 2, 3, 2);
            _btnAddLaunchStep.Click += BtnAddLaunchStep_Click;
            gameGrid.Controls.Add(_btnAddLaunchStep, 4, 1);

            grpGame.Controls.Add(gameGrid);
            root.Controls.Add(grpGame, 0, 1);

            // 3. Capture Controls
            FlowLayoutPanel ctrlPanel = new FlowLayoutPanel();
            ctrlPanel.Dock = DockStyle.Fill;
            ctrlPanel.AutoSize = true;
            ctrlPanel.Padding = new Padding(0, 6, 0, 4);
            ctrlPanel.WrapContents = true;

            _btnStart = new Button();
            _btnStart.Text = "Start Capture";
            _btnStart.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _btnStart.BackColor = Color.FromArgb(22, 163, 74);
            _btnStart.ForeColor = Color.White;
            _btnStart.FlatStyle = FlatStyle.Flat;
            _btnStart.FlatAppearance.BorderSize = 0;
            _btnStart.Size = new Size(128, 34);
            _btnStart.Margin = new Padding(0, 0, 8, 4);
            _btnStart.Click += BtnStart_Click;
            ctrlPanel.Controls.Add(_btnStart);

            _btnStop = new Button();
            _btnStop.Text = "Stop Capture (Ctrl+Alt+Q)";
            _btnStop.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _btnStop.BackColor = Color.FromArgb(220, 38, 38);
            _btnStop.ForeColor = Color.White;
            _btnStop.FlatStyle = FlatStyle.Flat;
            _btnStop.FlatAppearance.BorderSize = 0;
            _btnStop.Size = new Size(190, 34);
            _btnStop.Margin = new Padding(0, 0, 8, 4);
            _btnStop.Click += BtnStop_Click;
            ctrlPanel.Controls.Add(_btnStop);

            _btnPause = new Button();
            _btnPause.Text = "Pause / Resume (F8)";
            _btnPause.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            _btnPause.Size = new Size(148, 34);
            _btnPause.Margin = new Padding(0, 0, 14, 4);
            _btnPause.Click += BtnPause_Click;
            ctrlPanel.Controls.Add(_btnPause);

            _btnUndo = new Button();
            _btnUndo.Text = "Undo Last Step";
            _btnUndo.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            _btnUndo.Size = new Size(116, 34);
            _btnUndo.Margin = new Padding(0, 0, 6, 4);
            _btnUndo.Click += BtnUndo_Click;
            ctrlPanel.Controls.Add(_btnUndo);

            _btnDelete = new Button();
            _btnDelete.Text = "Delete Selected";
            _btnDelete.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            _btnDelete.Size = new Size(116, 34);
            _btnDelete.Margin = new Padding(0, 0, 6, 4);
            _btnDelete.Click += BtnDelete_Click;
            ctrlPanel.Controls.Add(_btnDelete);

            _btnClear = new Button();
            _btnClear.Text = "Clear All";
            _btnClear.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            _btnClear.Size = new Size(88, 34);
            _btnClear.Margin = new Padding(0, 0, 0, 4);
            _btnClear.Click += BtnClear_Click;
            ctrlPanel.Controls.Add(_btnClear);

            root.Controls.Add(ctrlPanel, 0, 2);

            // 4. Hotkey Legend card
            Panel legendCard = new Panel();
            legendCard.Dock = DockStyle.Fill;
            legendCard.Height = 40;
            legendCard.BackColor = Color.FromArgb(232, 240, 254);
            legendCard.Margin = new Padding(0, 2, 0, 8);
            legendCard.Padding = new Padding(10, 8, 10, 8);

            Label lblLegend = new Label();
            lblLegend.Dock = DockStyle.Fill;
            lblLegend.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            lblLegend.ForeColor = Color.FromArgb(30, 58, 138);
            lblLegend.TextAlign = ContentAlignment.MiddleLeft;
            lblLegend.Text = "Hotkeys during capture:   " +
                             "Ctrl+Alt+Q = Stop   |   " +
                             "F8 = Pause/Resume   |   " +
                             "F9 = {placeholder}   |   " +
                             "F10 = [keyevent]   |   " +
                             "F6 = Sleep (2s)   |   " +
                             "F7 = Active Window Wait/Focus";
            legendCard.Controls.Add(lblLegend);
            root.Controls.Add(legendCard, 0, 3);

            // 5. Steps ListView
            _lvSteps = new ListView();
            _lvSteps.Dock = DockStyle.Fill;
            _lvSteps.View = View.Details;
            _lvSteps.FullRowSelect = true;
            _lvSteps.GridLines = true;
            _lvSteps.HideSelection = false;
            _lvSteps.Font = new Font("Segoe UI", 9f, FontStyle.Regular);

            _lvSteps.Columns.Add("#", 46, HorizontalAlignment.Right);
            _lvSteps.Columns.Add("Type", 130, HorizontalAlignment.Left);
            _lvSteps.Columns.Add("Delta (ms)", 86, HorizontalAlignment.Right);
            _lvSteps.Columns.Add("Coordinates / Value", 420, HorizontalAlignment.Left);
            _lvSteps.Columns.Add("Notes", 240, HorizontalAlignment.Left);
            _lvSteps.SelectedIndexChanged += LvSteps_SelectedIndexChanged;
            root.Controls.Add(_lvSteps, 0, 4);

            // 6. Bottom bar
            TableLayoutPanel bottomBar = new TableLayoutPanel();
            bottomBar.Dock = DockStyle.Fill;
            bottomBar.AutoSize = true;
            bottomBar.ColumnCount = 3;
            bottomBar.Padding = new Padding(0, 8, 0, 0);
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140f));
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140f));

            _lblStatus = new Label();
            _lblStatus.Dock = DockStyle.Fill;
            _lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            _lblStatus.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            _lblStatus.ForeColor = Color.FromArgb(51, 65, 85);
            _lblStatus.AutoEllipsis = true;
            bottomBar.Controls.Add(_lblStatus, 0, 0);

            _btnLoad = new Button();
            _btnLoad.Text = "Load tsinfo.json...";
            _btnLoad.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            _btnLoad.Size = new Size(132, 32);
            _btnLoad.Anchor = AnchorStyles.Right;
            _btnLoad.Click += BtnLoad_Click;
            bottomBar.Controls.Add(_btnLoad, 1, 0);

            _btnSave = new Button();
            _btnSave.Text = "Save tsinfo.json...";
            _btnSave.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _btnSave.BackColor = Color.FromArgb(37, 99, 235);
            _btnSave.ForeColor = Color.White;
            _btnSave.FlatStyle = FlatStyle.Flat;
            _btnSave.FlatAppearance.BorderSize = 0;
            _btnSave.Size = new Size(132, 32);
            _btnSave.Anchor = AnchorStyles.Right;
            _btnSave.Click += BtnSave_Click;
            bottomBar.Controls.Add(_btnSave, 2, 0);

            root.Controls.Add(bottomBar, 0, 5);
        }

        private Label MakeCaptionLabel(string text)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = new Font("Segoe UI", 7.8f, FontStyle.Regular);
            lbl.ForeColor = Color.FromArgb(100, 116, 139);
            lbl.AutoSize = true;
            lbl.Margin = new Padding(3, 0, 3, 1);
            return lbl;
        }

        private Label MakeValueLabel(string text)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = new Font("Consolas", 9f, FontStyle.Bold);
            lbl.ForeColor = Color.FromArgb(15, 23, 42);
            lbl.AutoSize = true;
            lbl.AutoEllipsis = true;
            lbl.Margin = new Padding(3, 0, 8, 2);
            return lbl;
        }

        private void PopulateIdentityBanner()
        {
            _lblHostname.Text = string.IsNullOrEmpty(_machine.hostname) ? "(unknown)" : _machine.hostname;

            if (_machine.macs != null && _machine.macs.Count > 0)
            {
                List<string> formatted = new List<string>();
                for (int i = 0; i < _machine.macs.Count; i++)
                {
                    formatted.Add(SystemIdentity.FormatMacForDisplay(_machine.macs[i]));
                }
                _lblMacs.Text = string.Join(", ", formatted.ToArray());
            }
            else
            {
                _lblMacs.Text = "(none)";
            }

            _lblUuid.Text = string.IsNullOrEmpty(_machine.smbiosUuid) ? "(unavailable)" : _machine.smbiosUuid;
            _lblScreen.Text = string.Format("{0} x {1}", _screen.width, _screen.height);
        }

        private void SetStatus(string message)
        {
            if (_lblStatus != null && !_lblStatus.IsDisposed)
            {
                _lblStatus.Text = message;
            }
        }

        private void UpdateButtonStates()
        {
            _btnStart.Enabled = !_isCapturing;
            _btnStop.Enabled = _isCapturing;
            _btnPause.Enabled = _isCapturing;
            _btnPause.Text = _isPaused ? "Resume (F8)" : "Pause / Resume (F8)";
            _btnUndo.Enabled = _steps.Count > 0;
            _btnDelete.Enabled = _lvSteps.SelectedIndices.Count > 0;
            _btnClear.Enabled = _steps.Count > 0;
            _btnLoad.Enabled = !_isCapturing;
            _btnSave.Enabled = !_isCapturing;
        }

        private void UpdateHud()
        {
            if (_hud != null && !_hud.IsDisposed)
            {
                _hud.UpdateStatus(_isPaused, _steps.Count, _lastEventText);
            }
        }

        private void TxtLaunchTarget_TextChanged(object sender, EventArgs e)
        {
            if (!_isCapturing && !string.IsNullOrEmpty(_txtLaunchTarget.Text.Trim()))
            {
                _chkLaunchOnStart.Checked = true;
            }
        }

        private void BtnCopyIds_Click(object sender, EventArgs e)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Hostname: " + _lblHostname.Text);
            sb.AppendLine("MAC(s): " + _lblMacs.Text);
            sb.AppendLine("SMBIOS UUID: " + _lblUuid.Text);
            sb.AppendLine("Screen: " + _lblScreen.Text);
            try
            {
                Clipboard.SetText(sb.ToString());
                SetStatus("Copied machine identity to clipboard.");
            }
            catch (Exception ex)
            {
                SetStatus("Could not copy to clipboard: " + ex.Message);
            }
        }

        private void BtnBrowseLaunch_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Select Game Launcher / Script / Shortcut";
                ofd.Filter = "Launch Targets (*.exe;*.bat;*.cmd;*.lnk;*.url)|*.exe;*.bat;*.cmd;*.lnk;*.url|All Files (*.*)|*.*";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    _txtLaunchTarget.Text = ofd.FileName;
                    _chkLaunchOnStart.Checked = true;
                    if (string.IsNullOrEmpty(_txtGameName.Text.Trim()))
                    {
                        _txtGameName.Text = Path.GetFileNameWithoutExtension(ofd.FileName);
                    }
                }
            }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr ShellExecuteW(
            IntPtr hwnd, string lpOperation, string lpFile,
            string lpParameters, string lpDirectory, int nShowCmd);

        public static void RunLaunchDiagnostic(string target, string logPath)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Timestamp: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
            sb.AppendLine("Raw target: [" + target + "]");
            string clean = NormalizeLaunchTargetStatic(target);
            sb.AppendLine("Clean target: [" + clean + "]");
            sb.AppendLine("Is64BitProcess: " + Environment.Is64BitProcess);
            sb.AppendLine("CWD: " + Directory.GetCurrentDirectory());

            string err;
            bool ok = TryLaunchTargetStatic(clean, out err);
            sb.AppendLine("TryLaunchTargetStatic ok=" + ok + (string.IsNullOrEmpty(err) ? "" : (" err=" + err)));

            File.WriteAllText(logPath, sb.ToString(), new UTF8Encoding(false));
        }

        private static string NormalizeLaunchTargetStatic(string raw)
        {
            if (raw == null)
            {
                return "";
            }
            string t = raw.Trim();
            if (t.Length >= 2 && t[0] == '"' && t[t.Length - 1] == '"')
            {
                t = t.Substring(1, t.Length - 2).Trim();
            }
            return t;
        }

        private string NormalizeLaunchTarget(string raw)
        {
            return NormalizeLaunchTargetStatic(raw);
        }

        private void BtnTestLaunch_Click(object sender, EventArgs e)
        {
            string target = NormalizeLaunchTarget(_txtLaunchTarget.Text);
            if (string.IsNullOrEmpty(target))
            {
                MessageBox.Show(this, "Enter or browse for a launch target (EXE, BAT, LNK, or URI) first.",
                    "Launch Target Empty", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string err;
            if (TryLaunchTarget(target, out err))
            {
                SetStatus("Launched: " + target);
            }
            else
            {
                SetStatus("Launch FAILED: " + err);
                MessageBox.Show(this, "Could not launch target:\n" + target + "\n\nError: " + err,
                    "Launch Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnAddLaunchStep_Click(object sender, EventArgs e)
        {
            string target = NormalizeLaunchTarget(_txtLaunchTarget.Text);
            if (string.IsNullOrEmpty(target))
            {
                MessageBox.Show(this, "Enter or browse for a launch target (EXE, BAT, LNK, or URI) first.",
                    "Launch Target Empty", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            TsStep step = new TsStep();
            step.type = "launch";
            step.launchTarget = target;
            step.deltaMs = 0;
            step.elapsedMs = _isCapturing ? (int)_stopwatch.ElapsedMilliseconds : _lastStepElapsedMs;
            step.note = "Launch target";
            AddStep(step);
            SetStatus("Added launch step (not launched): " + target);
        }

        private void BtnStart_Click(object sender, EventArgs e)
        {
            StartCapture();
        }

        private void BtnStop_Click(object sender, EventArgs e)
        {
            StopCapture();
        }

        private void BtnPause_Click(object sender, EventArgs e)
        {
            TogglePause();
        }

        private void BtnUndo_Click(object sender, EventArgs e)
        {
            if (_steps.Count > 0)
            {
                TsStep removed = _steps[_steps.Count - 1];
                _steps.RemoveAt(_steps.Count - 1);
                RefreshListView();
                _lastEventText = "Undid: " + removed.Describe();
                UpdateHud();
                UpdateButtonStates();
                SetStatus(_lastEventText);
            }
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            if (_lvSteps.SelectedIndices.Count == 0)
            {
                return;
            }
            List<int> indices = new List<int>();
            foreach (int idx in _lvSteps.SelectedIndices)
            {
                indices.Add(idx);
            }
            indices.Sort();
            for (int i = indices.Count - 1; i >= 0; i--)
            {
                int idx = indices[i];
                if (idx >= 0 && idx < _steps.Count)
                {
                    _steps.RemoveAt(idx);
                }
            }
            RefreshListView();
            UpdateHud();
            UpdateButtonStates();
            SetStatus(string.Format("Deleted {0} selected step(s).", indices.Count));
        }

        private void BtnClear_Click(object sender, EventArgs e)
        {
            if (_steps.Count == 0)
            {
                return;
            }
            DialogResult dr = MessageBox.Show(this,
                "Clear all captured steps and reset placeholder/keyevent counters?",
                "Confirm Clear All", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (dr == DialogResult.Yes)
            {
                _steps.Clear();
                _placeholderCounter = 0;
                _keyeventCounter = 0;
                _lastStepElapsedMs = 0;
                _lastEventText = "Cleared all steps";
                RefreshListView();
                UpdateHud();
                UpdateButtonStates();
                SetStatus("Cleared all steps.");
            }
        }

        private void LvSteps_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateButtonStates();
        }

        private void StartCapture()
        {
            if (_isCapturing)
            {
                return;
            }

            _isCapturing = true;
            _isPaused = false;
            _lastEventText = "Capture started";

            // Carry elapsed forward if appending to previously loaded steps
            _stopwatch.Reset();
            _stopwatch.Start();
            _lastStepElapsedMs = 0;

            string failedHotkeys = RegisterCaptureHotkeys();
            InstallMouseHook();

            if (_hud == null || _hud.IsDisposed)
            {
                _hud = new CaptureHudForm();
            }
            _hud.UpdateStatus(_isPaused, _steps.Count, _lastEventText);
            _hud.Show();

            string launchErr = null;
            string launchTarget = NormalizeLaunchTarget(_txtLaunchTarget.Text);
            if (_chkLaunchOnStart.Checked && !string.IsNullOrEmpty(launchTarget))
            {
                TsStep launchStep = new TsStep();
                launchStep.type = "launch";
                launchStep.launchTarget = launchTarget;
                launchStep.deltaMs = 0;
                launchStep.elapsedMs = 0;
                launchStep.note = "Auto-launched on capture start";
                AddStep(launchStep);
                string err;
                if (!TryLaunchTarget(launchTarget, out err))
                {
                    launchErr = err;
                }
            }

            UpdateButtonStates();

            if (!string.IsNullOrEmpty(launchErr))
            {
                SetStatus("Recording (launch FAILED: " + launchErr + "). Press Ctrl+Alt+Q to stop.");
                MessageBox.Show(this,
                    "Recorded the launch step, but Windows could not start:\n" + launchTarget + "\n\nError: " + launchErr,
                    "Launch Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (!string.IsNullOrEmpty(failedHotkeys))
            {
                SetStatus("Recording (some hotkeys unavailable: " + failedHotkeys + "). Press Ctrl+Alt+Q or Stop to finish.");
            }
            else if (_mouseHook == IntPtr.Zero)
            {
                SetStatus("Recording (warning: mouse hook failed to install). Press Ctrl+Alt+Q or Stop to finish.");
            }
            else
            {
                SetStatus("Recording... Clicks pass straight through. Press Ctrl+Alt+Q to stop.");
            }
        }

        private void StopCapture()
        {
            if (!_isCapturing)
            {
                return;
            }

            _isCapturing = false;
            _isPaused = false;
            _stopwatch.Stop();

            UninstallMouseHook();
            UnregisterCaptureHotkeys();

            if (_hud != null && !_hud.IsDisposed)
            {
                _hud.Hide();
            }

            UpdateButtonStates();
            SetStatus(string.Format("Capture stopped. Total steps: {0}. Click 'Save tsinfo.json...' to export.", _steps.Count));
        }

        private void TogglePause()
        {
            if (!_isCapturing)
            {
                return;
            }

            _isPaused = !_isPaused;
            if (_isPaused)
            {
                _stopwatch.Stop();
                _lastEventText = "Paused";
                SetStatus("Capture PAUSED. Press F8 to resume or Ctrl+Alt+Q to stop.");
            }
            else
            {
                _stopwatch.Start();
                _lastEventText = "Resumed";
                SetStatus("Recording resumed... Press Ctrl+Alt+Q to stop.");
            }

            UpdateHud();
            UpdateButtonStates();
        }

        private string RegisterCaptureHotkeys()
        {
            List<string> failed = new List<string>();
            IntPtr hWnd = this.Handle;

            if (!Win32Native.RegisterHotKey(hWnd, HOTKEY_STOP,
                Win32Native.MOD_CONTROL | Win32Native.MOD_ALT | Win32Native.MOD_NOREPEAT, (uint)Keys.Q))
            {
                failed.Add("Ctrl+Alt+Q");
            }
            if (!Win32Native.RegisterHotKey(hWnd, HOTKEY_PAUSE,
                Win32Native.MOD_NOREPEAT, (uint)Keys.F8))
            {
                failed.Add("F8");
            }
            if (!Win32Native.RegisterHotKey(hWnd, HOTKEY_PLACEHOLDER,
                Win32Native.MOD_NOREPEAT, (uint)Keys.F9))
            {
                failed.Add("F9");
            }
            if (!Win32Native.RegisterHotKey(hWnd, HOTKEY_KEYEVENT,
                Win32Native.MOD_NOREPEAT, (uint)Keys.F10))
            {
                failed.Add("F10");
            }
            if (!Win32Native.RegisterHotKey(hWnd, HOTKEY_SLEEP,
                Win32Native.MOD_NOREPEAT, (uint)Keys.F6))
            {
                failed.Add("F6");
            }
            if (!Win32Native.RegisterHotKey(hWnd, HOTKEY_ACTIVEWIN,
                Win32Native.MOD_NOREPEAT, (uint)Keys.F7))
            {
                failed.Add("F7");
            }

            _hotkeysRegistered = true;
            return string.Join(", ", failed.ToArray());
        }

        private void UnregisterCaptureHotkeys()
        {
            if (!_hotkeysRegistered)
            {
                return;
            }
            if (!this.IsDisposed && this.IsHandleCreated)
            {
                IntPtr hWnd = this.Handle;
                Win32Native.UnregisterHotKey(hWnd, HOTKEY_STOP);
                Win32Native.UnregisterHotKey(hWnd, HOTKEY_PAUSE);
                Win32Native.UnregisterHotKey(hWnd, HOTKEY_PLACEHOLDER);
                Win32Native.UnregisterHotKey(hWnd, HOTKEY_KEYEVENT);
                Win32Native.UnregisterHotKey(hWnd, HOTKEY_SLEEP);
                Win32Native.UnregisterHotKey(hWnd, HOTKEY_ACTIVEWIN);
            }
            _hotkeysRegistered = false;
        }

        private void InstallMouseHook()
        {
            if (_mouseHook != IntPtr.Zero)
            {
                return;
            }
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                _mouseHook = Win32Native.SetWindowsHookEx(
                    Win32Native.WH_MOUSE_LL,
                    _mouseProc,
                    Win32Native.GetModuleHandle(curModule.ModuleName),
                    0);
            }
        }

        private void UninstallMouseHook()
        {
            if (_mouseHook != IntPtr.Zero)
            {
                Win32Native.UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (_isCapturing && !_isPaused && nCode >= 0)
            {
                int msg = wParam.ToInt32();
                if (msg == Win32Native.WM_LBUTTONDOWN || msg == Win32Native.WM_RBUTTONDOWN)
                {
                    try
                    {
                        Win32Native.MSLLHOOKSTRUCT hookStruct =
                            (Win32Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Win32Native.MSLLHOOKSTRUCT));

                        int cx = hookStruct.pt.x;
                        int cy = hookStruct.pt.y;
                        string btn = msg == Win32Native.WM_LBUTTONDOWN ? "left" : "right";

                        bool hitOwnProcess = false;
                        IntPtr hwndUnder = Win32Native.WindowFromPoint(hookStruct.pt);
                        if (hwndUnder != IntPtr.Zero)
                        {
                            uint hitPid;
                            Win32Native.GetWindowThreadProcessId(hwndUnder, out hitPid);
                            if (hitPid == _ownPid)
                            {
                                hitOwnProcess = true;
                            }
                        }

                        if (!hitOwnProcess)
                        {
                            if (!this.IsDisposed && this.IsHandleCreated)
                            {
                                this.BeginInvoke((MethodInvoker)delegate
                                {
                                    RecordClickStep(cx, cy, btn);
                                });
                            }
                        }
                    }
                    catch
                    {
                        // Never block mouse input on callback errors
                    }
                }
            }

            return Win32Native.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32Native.WM_HOTKEY && _isCapturing)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_STOP)
                {
                    StopCapture();
                    return;
                }
                if (id == HOTKEY_PAUSE)
                {
                    TogglePause();
                    return;
                }
                if (!_isPaused)
                {
                    if (id == HOTKEY_PLACEHOLDER)
                    {
                        RecordPlaceholderStep();
                        return;
                    }
                    if (id == HOTKEY_KEYEVENT)
                    {
                        RecordKeyeventStep();
                        return;
                    }
                    if (id == HOTKEY_SLEEP)
                    {
                        RecordSleepStep();
                        return;
                    }
                    if (id == HOTKEY_ACTIVEWIN)
                    {
                        RecordActiveWindowStep();
                        return;
                    }
                }
            }
            base.WndProc(ref m);
        }

        private int TakeDeltaMs(out int elapsedMs)
        {
            elapsedMs = (int)_stopwatch.ElapsedMilliseconds;
            int delta = elapsedMs - _lastStepElapsedMs;
            if (delta < 0)
            {
                delta = 0;
            }
            _lastStepElapsedMs = elapsedMs;
            return delta;
        }

        private void RecordClickStep(int x, int y, string button)
        {
            if (!_isCapturing || _isPaused)
            {
                return;
            }
            int elapsedMs;
            int deltaMs = TakeDeltaMs(out elapsedMs);

            TsStep step = new TsStep();
            step.type = "click";
            step.button = button;
            step.x = x;
            step.y = y;
            step.deltaMs = deltaMs;
            step.elapsedMs = elapsedMs;
            step.note = "";
            AddStep(step);
        }

        private void RecordPlaceholderStep()
        {
            int elapsedMs;
            int deltaMs = TakeDeltaMs(out elapsedMs);

            TsStep step = new TsStep();
            step.type = "placeholder";
            step.token = "{placeholder" + _placeholderCounter + "}";
            if (_placeholderCounter == 0)
            {
                step.mappedColumn = "username";
            }
            else if (_placeholderCounter == 1)
            {
                step.mappedColumn = "password";
            }
            else
            {
                step.mappedColumn = "";
            }
            _placeholderCounter++;

            step.deltaMs = deltaMs;
            step.elapsedMs = elapsedMs;
            step.note = "Text placeholder marker";
            AddStep(step);
        }

        private void RecordKeyeventStep()
        {
            int elapsedMs;
            int deltaMs = TakeDeltaMs(out elapsedMs);

            TsStep step = new TsStep();
            step.type = "keyevent";
            step.token = "[keyevent-" + _keyeventCounter + "]";
            step.keyExpr = "{ENTER}";
            _keyeventCounter++;

            step.deltaMs = deltaMs;
            step.elapsedMs = elapsedMs;
            step.note = "Keyevent marker";
            AddStep(step);
        }

        private void RecordSleepStep()
        {
            int elapsedMs = (int)_stopwatch.ElapsedMilliseconds;
            _lastStepElapsedMs = elapsedMs;

            TsStep step = new TsStep();
            step.type = "sleep";
            step.sleepMs = 2000;
            step.deltaMs = 0;
            step.elapsedMs = elapsedMs;
            step.note = "Explicit sleep marker";
            AddStep(step);
        }

        private void RecordActiveWindowStep()
        {
            string title;
            string exePath;
            Win32Native.GetActiveWindowInfo(out title, out exePath);

            int elapsedMs;
            int deltaMs = TakeDeltaMs(out elapsedMs);

            TsStep step = new TsStep();
            step.type = "win_wait_activate";
            step.windowTitle = title;
            step.windowExe = exePath;
            step.waitTimeoutMs = 30000;
            step.maximizeWindow = false;
            step.deltaMs = deltaMs;
            step.elapsedMs = elapsedMs;
            step.note = "Active window captured via F7";
            AddStep(step);
        }

        private void AddStep(TsStep step)
        {
            step.index = _steps.Count;
            _steps.Add(step);

            ListViewItem item = BuildListViewItem(step);
            _lvSteps.Items.Add(item);
            item.EnsureVisible();

            _lastEventText = step.Describe();
            UpdateHud();
            UpdateButtonStates();
            SetStatus(string.Format("Step #{0}: {1}", step.index, _lastEventText));
        }

        private ListViewItem BuildListViewItem(TsStep step)
        {
            ListViewItem item = new ListViewItem(step.index.ToString());
            item.SubItems.Add(step.type ?? "");
            item.SubItems.Add(step.deltaMs.ToString());
            item.SubItems.Add(step.Describe());
            item.SubItems.Add(step.note ?? "");
            return item;
        }

        private void RefreshListView()
        {
            _lvSteps.BeginUpdate();
            _lvSteps.Items.Clear();
            for (int i = 0; i < _steps.Count; i++)
            {
                _steps[i].index = i;
                _lvSteps.Items.Add(BuildListViewItem(_steps[i]));
            }
            _lvSteps.EndUpdate();
        }

        private bool TryLaunchTarget(string target, out string errorMessage)
        {
            return TryLaunchTargetStatic(target, out errorMessage);
        }

        private static bool TryLaunchTargetStatic(string target, out string errorMessage)
        {
            errorMessage = null;
            string clean = NormalizeLaunchTargetStatic(target);
            if (string.IsNullOrEmpty(clean))
            {
                errorMessage = "Target is empty.";
                return false;
            }

            bool isUri = clean.IndexOf("://", StringComparison.Ordinal) > 0;
            string workDir = "";
            if (!isUri && File.Exists(clean))
            {
                try
                {
                    workDir = Path.GetDirectoryName(clean) ?? "";
                }
                catch
                {
                    workDir = "";
                }
            }

            // For URIs (e.g. com.epicgames.launcher://...), delegate via explorer.exe so
            // Windows opens it completely detached from our process tree/CWD (same as Win+R).
            if (isUri)
            {
                try
                {
                    ProcessStartInfo expPsi = new ProcessStartInfo();
                    expPsi.FileName = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                        "explorer.exe");
                    expPsi.Arguments = "\"" + clean + "\"";
                    expPsi.UseShellExecute = false;
                    expPsi.WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                    Process.Start(expPsi);
                    return true;
                }
                catch
                {
                    // Fall through to Process.Start / ShellExecuteW
                }
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = clean;
                psi.UseShellExecute = true;
                psi.WorkingDirectory = !string.IsNullOrEmpty(workDir)
                    ? workDir
                    : Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                Process.Start(psi);
                return true;
            }
            catch (Exception ex1)
            {
                try
                {
                    IntPtr res = ShellExecuteW(IntPtr.Zero, "open", clean, null,
                        !string.IsNullOrEmpty(workDir) ? workDir : Environment.GetFolderPath(Environment.SpecialFolder.Windows), 1);
                    if (res.ToInt64() > 32)
                    {
                        return true;
                    }
                    errorMessage = string.Format("Process.Start: {0} | ShellExecuteW code: {1}", ex1.Message, res.ToInt64());
                    return false;
                }
                catch (Exception ex2)
                {
                    errorMessage = string.Format("Process.Start: {0} | ShellExecuteW: {1}", ex1.Message, ex2.Message);
                    return false;
                }
            }
        }

        private void BtnLoad_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Load tsinfo.json";
                ofd.Filter = "tsinfo JSON (*.json)|*.json|All Files (*.*)|*.*";
                if (!string.IsNullOrEmpty(_lastSavedPath))
                {
                    ofd.InitialDirectory = Path.GetDirectoryName(_lastSavedPath);
                }
                if (ofd.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    string json = File.ReadAllText(ofd.FileName, Encoding.UTF8);
                    TsInfo info = JsonHelper.Deserialize<TsInfo>(json);
                    if (info == null)
                    {
                        MessageBox.Show(this, "Could not parse the selected JSON file as TsInfo.",
                            "Load Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    _txtGameName.Text = info.gameName ?? "";
                    if (info.launches != null && info.launches.Count > 0)
                    {
                        _txtLaunchTarget.Text = info.launches[0] ?? "";
                    }

                    _steps.Clear();
                    if (info.steps != null)
                    {
                        for (int i = 0; i < info.steps.Count; i++)
                        {
                            _steps.Add(info.steps[i]);
                        }
                    }

                    RecalculateTokenCounters();
                    RefreshListView();
                    _lastSavedPath = ofd.FileName;
                    _lastEventText = string.Format("Loaded {0} steps", _steps.Count);
                    UpdateButtonStates();
                    SetStatus(string.Format("Loaded {0} ({1} steps, next placeholder #{2}, next keyevent #{3}).",
                        Path.GetFileName(ofd.FileName), _steps.Count, _placeholderCounter, _keyeventCounter));
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Failed to load file:\n" + ex.Message,
                        "Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void RecalculateTokenCounters()
        {
            int nextPlaceholder = 0;
            int nextKeyevent = 0;

            Regex phRegex = new Regex(@"^\{placeholder(\d+)\}$", RegexOptions.IgnoreCase);
            Regex keRegex = new Regex(@"^\[keyevent-(\d+)\]$", RegexOptions.IgnoreCase);

            for (int i = 0; i < _steps.Count; i++)
            {
                string tok = _steps[i].token;
                if (string.IsNullOrEmpty(tok))
                {
                    continue;
                }
                Match mp = phRegex.Match(tok.Trim());
                if (mp.Success)
                {
                    int num;
                    if (int.TryParse(mp.Groups[1].Value, out num) && num + 1 > nextPlaceholder)
                    {
                        nextPlaceholder = num + 1;
                    }
                }
                Match mk = keRegex.Match(tok.Trim());
                if (mk.Success)
                {
                    int num;
                    if (int.TryParse(mk.Groups[1].Value, out num) && num + 1 > nextKeyevent)
                    {
                        nextKeyevent = num + 1;
                    }
                }
            }

            _placeholderCounter = nextPlaceholder;
            _keyeventCounter = nextKeyevent;
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "Save tsinfo.json";
                sfd.Filter = "tsinfo JSON (*.json)|*.json|All Files (*.*)|*.*";
                string slug = TsProject.Slugify(_txtGameName.Text.Trim());
                sfd.FileName = string.IsNullOrEmpty(_lastSavedPath)
                    ? (slug + "-tsinfo.json")
                    : Path.GetFileName(_lastSavedPath);
                if (!string.IsNullOrEmpty(_lastSavedPath))
                {
                    sfd.InitialDirectory = Path.GetDirectoryName(_lastSavedPath);
                }

                if (sfd.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    TsInfo info = new TsInfo();
                    info.schemaVersion = "1.0";
                    info.gameName = _txtGameName.Text.Trim();
                    info.capturedAt = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss");
                    info.machine = SystemIdentity.GetCurrentIdentity();
                    info.screen = SystemIdentity.GetPrimaryScreenInfo();

                    HashSet<string> seenLaunches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    string boxLaunch = _txtLaunchTarget.Text.Trim();
                    for (int i = 0; i < _steps.Count; i++)
                    {
                        TsStep s = _steps[i];
                        if (string.Equals(s.type, "launch", StringComparison.OrdinalIgnoreCase) &&
                            !string.IsNullOrEmpty(s.launchTarget))
                        {
                            string lt = s.launchTarget.Trim();
                            if (!seenLaunches.Contains(lt))
                            {
                                seenLaunches.Add(lt);
                                info.launches.Add(lt);
                            }
                        }
                    }
                    if (!string.IsNullOrEmpty(boxLaunch) && !seenLaunches.Contains(boxLaunch))
                    {
                        seenLaunches.Add(boxLaunch);
                        info.launches.Add(boxLaunch);
                    }

                    for (int i = 0; i < _steps.Count; i++)
                    {
                        TsStep copy = _steps[i].Clone();
                        copy.index = i;
                        info.steps.Add(copy);
                    }

                    string json = JsonHelper.SerializePretty(info);
                    File.WriteAllText(sfd.FileName, json, new UTF8Encoding(false));
                    _lastSavedPath = sfd.FileName;
                    SetStatus(string.Format("Saved {0} ({1} steps).", sfd.FileName, info.steps.Count));
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Failed to save file:\n" + ex.Message,
                        "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _isCapturing = false;
            _isPaused = false;
            _stopwatch.Stop();
            UninstallMouseHook();
            UnregisterCaptureHotkeys();

            if (_hud != null && !_hud.IsDisposed)
            {
                _hud.Close();
                _hud.Dispose();
                _hud = null;
            }

            base.OnFormClosing(e);
        }
    }
}
