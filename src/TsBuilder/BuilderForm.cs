using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using TsSuite.Shared;

namespace TsSuite.Builder
{
    public class BuilderForm : Form
    {
        private TsProject _project;
        private string _projectPath;
        private bool _updatingUi;
        private bool _building;

        // Top toolbar controls
        private ToolStrip _toolStrip;

        // Tab control
        private TabControl _tabs;

        // Tab 1: Game, Launch & Pre-flight
        private TextBox _txtGameName;
        private Label _lblOutputPreview;
        private NumericUpDown _numScreenW;
        private NumericUpDown _numScreenH;
        private ListBox _lstLaunches;
        private TextBox _txtCloseProcesses;
        private TextBox _txtSkipLoginProc;
        private TextBox _txtSkipLoginTarget;
        private CheckBox _chkBlockInput;

        // Tab 2: Procedure Steps
        private DataGridView _gridSteps;
        private int _selectedStepIndex = -1;
        private ComboBox _cboStepType;
        private NumericUpDown _numStepDelta;
        private Panel _pnlClickFields;
        private NumericUpDown _numClickX;
        private NumericUpDown _numClickY;
        private ComboBox _cboClickBtn;
        private Panel _pnlWindowFields;
        private TextBox _txtWinTitle;
        private TextBox _txtWinExe;
        private NumericUpDown _numWinTimeout;
        private CheckBox _chkWinMaximize;
        private Panel _pnlLaunchFields;
        private TextBox _txtStepLaunch;
        private Panel _pnlPlaceholderFields;
        private TextBox _txtPhToken;
        private ComboBox _cboPhColumn;
        private Panel _pnlKeyeventFields;
        private TextBox _txtKeyToken;
        private ComboBox _cboKeyPreset;
        private TextBox _txtKeyExpr;
        private Panel _pnlSleepFields;
        private NumericUpDown _numSleepMs;
        private ComboBox _cboSleepColumn;
        private TextBox _txtStepNote;

        // Tab 3: Devices & Params
        private DataGridView _gridDevices;

        // Tab 4: Build & Console
        private TextBox _txtAut2exe;
        private TextBox _txtOutputDir;
        private ComboBox _cboArch;
        private ComboBox _cboCompression;
        private TextBox _txtAbortHotkey;
        private CheckBox _chkBuildRelease;
        private CheckBox _chkBuildDebug;
        private CheckBox _chkExportAu3;
        private Label _lblBuildTargets;
        private Button _btnBuild;
        private Button _btnOpenOutDir;
        private TextBox _txtConsole;

        // Status bar
        private StatusStrip _statusStrip;
        private ToolStripStatusLabel _lblStatus;

        public BuilderForm(string initialPath)
        {
            _project = TsProject.CreateDefault(AppDomain.CurrentDomain.BaseDirectory);
            _projectPath = null;

            InitializeComponent();
            BindProjectToUi();

            if (!string.IsNullOrEmpty(initialPath) && File.Exists(initialPath))
            {
                string ext = Path.GetExtension(initialPath).ToLowerInvariant();
                if (ext == ".tsproj")
                {
                    LoadProjectFile(initialPath);
                }
                else if (ext == ".json")
                {
                    ImportTsInfoFile(initialPath);
                }
            }
        }

        private void InitializeComponent()
        {
            Text = "TS Builder - AutoIt Login & Launch Compiler";
            Size = new Size(1120, 740);
            MinimumSize = new Size(960, 620);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);

            BuildToolbar();
            BuildStatusBar();

            _tabs = new TabControl();
            _tabs.Dock = DockStyle.Fill;
            _tabs.Padding = new Point(12, 5);

            TabPage tabGame = new TabPage("Game, Launch && Pre-flight");
            TabPage tabSteps = new TabPage("Procedure Steps");
            TabPage tabDevices = new TabPage("Devices && Params");
            TabPage tabBuild = new TabPage("Build && Console");

            BuildGameTab(tabGame);
            BuildStepsTab(tabSteps);
            BuildDevicesTab(tabDevices);
            BuildBuildTab(tabBuild);

            _tabs.TabPages.Add(tabGame);
            _tabs.TabPages.Add(tabSteps);
            _tabs.TabPages.Add(tabDevices);
            _tabs.TabPages.Add(tabBuild);

            Controls.Add(_tabs);
            Controls.Add(_toolStrip);
            Controls.Add(_statusStrip);
        }

        private void BuildToolbar()
        {
            _toolStrip = new ToolStrip();
            _toolStrip.GripStyle = ToolStripGripStyle.Hidden;
            _toolStrip.Padding = new Padding(4, 2, 4, 2);

            ToolStripButton btnNew = new ToolStripButton("New");
            btnNew.Click += delegate(object s, EventArgs e) { OnNewProject(); };

            ToolStripButton btnOpen = new ToolStripButton("Open .tsproj...");
            btnOpen.Click += delegate(object s, EventArgs e) { OnOpenProject(); };

            ToolStripButton btnSave = new ToolStripButton("Save .tsproj...");
            btnSave.Click += delegate(object s, EventArgs e) { OnSaveProject(); };

            ToolStripSeparator sep1 = new ToolStripSeparator();

            ToolStripButton btnImport = new ToolStripButton("Import tsinfo.json...");
            btnImport.Click += delegate(object s, EventArgs e) { OnImportTsInfo(); };

            ToolStripButton btnAddThisPc = new ToolStripButton("Add This PC");
            btnAddThisPc.Click += delegate(object s, EventArgs e) { OnAddThisPc(); };

            ToolStripSeparator sep2 = new ToolStripSeparator();

            ToolStripButton btnQuickBuild = new ToolStripButton("Quick Build");
            btnQuickBuild.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnQuickBuild.ForeColor = Color.FromArgb(20, 120, 40);
            btnQuickBuild.Click += delegate(object s, EventArgs e) { OnQuickBuild(); };

            _toolStrip.Items.Add(btnNew);
            _toolStrip.Items.Add(btnOpen);
            _toolStrip.Items.Add(btnSave);
            _toolStrip.Items.Add(sep1);
            _toolStrip.Items.Add(btnImport);
            _toolStrip.Items.Add(btnAddThisPc);
            _toolStrip.Items.Add(sep2);
            _toolStrip.Items.Add(btnQuickBuild);
        }

        private void BuildStatusBar()
        {
            _statusStrip = new StatusStrip();
            _lblStatus = new ToolStripStatusLabel("Ready");
            _statusStrip.Items.Add(_lblStatus);
        }

        private void BuildGameTab(TabPage page)
        {
            page.Padding = new Padding(14);
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 168));

            // Group 1: Game Identity & Screen
            GroupBox grpGame = new GroupBox();
            grpGame.Text = "Game Information && Output Names";
            grpGame.Dock = DockStyle.Fill;
            grpGame.Padding = new Padding(10);

            Label lblName = new Label();
            lblName.Text = "Game Name:";
            lblName.Location = new Point(14, 28);
            lblName.AutoSize = true;

            _txtGameName = new TextBox();
            _txtGameName.Location = new Point(110, 25);
            _txtGameName.Width = 320;
            _txtGameName.TextChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.gameName = _txtGameName.Text.Trim();
                UpdateSlugPreview();
            };

            _lblOutputPreview = new Label();
            _lblOutputPreview.Location = new Point(110, 52);
            _lblOutputPreview.Size = new Size(700, 20);
            _lblOutputPreview.ForeColor = Color.FromArgb(40, 80, 140);

            Label lblScreen = new Label();
            lblScreen.Text = "Screen Ref:";
            lblScreen.Location = new Point(14, 80);
            lblScreen.AutoSize = true;

            _numScreenW = new NumericUpDown();
            _numScreenW.Location = new Point(110, 77);
            _numScreenW.Width = 80;
            _numScreenW.Maximum = 16000;
            _numScreenW.ValueChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.screen.width = (int)_numScreenW.Value;
            };

            Label lblX = new Label();
            lblX.Text = "x";
            lblX.Location = new Point(196, 80);
            lblX.AutoSize = true;

            _numScreenH = new NumericUpDown();
            _numScreenH.Location = new Point(214, 77);
            _numScreenH.Width = 80;
            _numScreenH.Maximum = 16000;
            _numScreenH.ValueChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.screen.height = (int)_numScreenH.Value;
            };

            Label lblScreenHint = new Label();
            lblScreenHint.Text = "Reference resolution from tsinfo.json capture (clicks use raw pixel coordinates).";
            lblScreenHint.Location = new Point(308, 80);
            lblScreenHint.AutoSize = true;
            lblScreenHint.ForeColor = Color.DimGray;

            grpGame.Controls.Add(lblName);
            grpGame.Controls.Add(_txtGameName);
            grpGame.Controls.Add(_lblOutputPreview);
            grpGame.Controls.Add(lblScreen);
            grpGame.Controls.Add(_numScreenW);
            grpGame.Controls.Add(lblX);
            grpGame.Controls.Add(_numScreenH);
            grpGame.Controls.Add(lblScreenHint);

            // Group 2: Launch Targets
            GroupBox grpLaunch = new GroupBox();
            grpLaunch.Text = "Launch Targets (EXE, BAT, LNK, or URI — supports {colKey} placeholders)";
            grpLaunch.Dock = DockStyle.Fill;
            grpLaunch.Padding = new Padding(10);

            _lstLaunches = new ListBox();
            _lstLaunches.Dock = DockStyle.Fill;
            _lstLaunches.IntegralHeight = false;

            Panel pnlLaunchBtns = new Panel();
            pnlLaunchBtns.Dock = DockStyle.Right;
            pnlLaunchBtns.Width = 135;
            pnlLaunchBtns.Padding = new Padding(8, 0, 0, 0);

            Button btnAddFile = new Button();
            btnAddFile.Text = "Add File...";
            btnAddFile.Location = new Point(8, 0);
            btnAddFile.Size = new Size(122, 28);
            btnAddFile.Click += delegate(object s, EventArgs e)
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Title = "Select Launch Target File";
                    ofd.Filter = "Executables & Shortcuts|*.exe;*.bat;*.cmd;*.lnk|All Files|*.*";
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        _project.launches.Add(ofd.FileName);
                        RefreshLaunchesList();
                    }
                }
            };

            Button btnAddUri = new Button();
            btnAddUri.Text = "Add URI...";
            btnAddUri.Location = new Point(8, 34);
            btnAddUri.Size = new Size(122, 28);
            btnAddUri.Click += delegate(object s, EventArgs e)
            {
                string uri = PromptInput("Add Launch URI", "Enter URI or command (e.g. com.epicgames.launcher://...):", "");
                if (!string.IsNullOrEmpty(uri))
                {
                    _project.launches.Add(uri.Trim());
                    RefreshLaunchesList();
                }
            };

            Button btnRemoveLaunch = new Button();
            btnRemoveLaunch.Text = "Remove";
            btnRemoveLaunch.Location = new Point(8, 68);
            btnRemoveLaunch.Size = new Size(122, 28);
            btnRemoveLaunch.Click += delegate(object s, EventArgs e)
            {
                int idx = _lstLaunches.SelectedIndex;
                if (idx >= 0 && idx < _project.launches.Count)
                {
                    _project.launches.RemoveAt(idx);
                    RefreshLaunchesList();
                }
            };

            pnlLaunchBtns.Controls.Add(btnAddFile);
            pnlLaunchBtns.Controls.Add(btnAddUri);
            pnlLaunchBtns.Controls.Add(btnRemoveLaunch);

            Label lblLaunchHint = new Label();
            lblLaunchHint.Text = "Note: If your Procedure Steps already contain a 'launch' step, those steps run in order instead of launching this list at the start.";
            lblLaunchHint.Dock = DockStyle.Bottom;
            lblLaunchHint.Height = 22;
            lblLaunchHint.ForeColor = Color.DimGray;

            grpLaunch.Controls.Add(_lstLaunches);
            grpLaunch.Controls.Add(pnlLaunchBtns);
            grpLaunch.Controls.Add(lblLaunchHint);

            // Group 3: Pre-flight Settings
            GroupBox grpPreflight = new GroupBox();
            grpPreflight.Text = "Pre-flight Settings";
            grpPreflight.Dock = DockStyle.Fill;
            grpPreflight.Padding = new Padding(10);

            Label lblClose = new Label();
            lblClose.Text = "Close processes first:";
            lblClose.Location = new Point(14, 28);
            lblClose.AutoSize = true;

            _txtCloseProcesses = new TextBox();
            _txtCloseProcesses.Location = new Point(210, 25);
            _txtCloseProcesses.Width = 360;
            _txtCloseProcesses.TextChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.preflight.closeProcesses = _txtCloseProcesses.Text.Trim();
            };

            Label lblCloseHint = new Label();
            lblCloseHint.Text = "Comma-separated (e.g. EpicGamesLauncher.exe, steam.exe)";
            lblCloseHint.Location = new Point(580, 28);
            lblCloseHint.AutoSize = true;
            lblCloseHint.ForeColor = Color.DimGray;

            Label lblSkipProc = new Label();
            lblSkipProc.Text = "Skip login if process running:";
            lblSkipProc.Location = new Point(14, 60);
            lblSkipProc.AutoSize = true;

            _txtSkipLoginProc = new TextBox();
            _txtSkipLoginProc.Location = new Point(210, 57);
            _txtSkipLoginProc.Width = 360;
            _txtSkipLoginProc.TextChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.preflight.skipLoginIfProcessRunning = _txtSkipLoginProc.Text.Trim();
            };

            Label lblSkipTarget = new Label();
            lblSkipTarget.Text = "Shortcut launch target:";
            lblSkipTarget.Location = new Point(14, 92);
            lblSkipTarget.AutoSize = true;

            _txtSkipLoginTarget = new TextBox();
            _txtSkipLoginTarget.Location = new Point(210, 89);
            _txtSkipLoginTarget.Width = 520;
            _txtSkipLoginTarget.TextChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.preflight.skipLoginLaunchTarget = _txtSkipLoginTarget.Text.Trim();
            };

            _chkBlockInput = new CheckBox();
            _chkBlockInput.Text = "Block keyboard/mouse input during login (always released on exit or {PAUSE} abort)";
            _chkBlockInput.Location = new Point(210, 122);
            _chkBlockInput.AutoSize = true;
            _chkBlockInput.CheckedChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.preflight.blockInputDuringRun = _chkBlockInput.Checked;
            };

            grpPreflight.Controls.Add(lblClose);
            grpPreflight.Controls.Add(_txtCloseProcesses);
            grpPreflight.Controls.Add(lblCloseHint);
            grpPreflight.Controls.Add(lblSkipProc);
            grpPreflight.Controls.Add(_txtSkipLoginProc);
            grpPreflight.Controls.Add(lblSkipTarget);
            grpPreflight.Controls.Add(_txtSkipLoginTarget);
            grpPreflight.Controls.Add(_chkBlockInput);

            root.Controls.Add(grpGame, 0, 0);
            root.Controls.Add(grpLaunch, 0, 1);
            root.Controls.Add(grpPreflight, 0, 2);

            page.Controls.Add(root);
        }

        private void BuildStepsTab(TabPage page)
        {
            page.Padding = new Padding(10);
            SplitContainer split = new SplitContainer();
            split.Dock = DockStyle.Fill;
            split.SplitterDistance = 640;
            split.FixedPanel = FixedPanel.Panel2;

            // Left panel: grid + buttons
            Panel pnlLeft = new Panel();
            pnlLeft.Dock = DockStyle.Fill;

            _gridSteps = new DataGridView();
            _gridSteps.Dock = DockStyle.Fill;
            _gridSteps.AllowUserToAddRows = false;
            _gridSteps.AllowUserToDeleteRows = false;
            _gridSteps.AllowUserToResizeRows = false;
            _gridSteps.ReadOnly = true;
            _gridSteps.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _gridSteps.MultiSelect = false;
            _gridSteps.RowHeadersVisible = false;
            _gridSteps.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _gridSteps.BackgroundColor = Color.White;

            _gridSteps.Columns.Add("colIdx", "#");
            _gridSteps.Columns["colIdx"].FillWeight = 10;
            _gridSteps.Columns.Add("colType", "Type");
            _gridSteps.Columns["colType"].FillWeight = 22;
            _gridSteps.Columns.Add("colDelta", "Delta ms");
            _gridSteps.Columns["colDelta"].FillWeight = 16;
            _gridSteps.Columns.Add("colDetails", "Details");
            _gridSteps.Columns["colDetails"].FillWeight = 48;
            _gridSteps.Columns.Add("colNote", "Note");
            _gridSteps.Columns["colNote"].FillWeight = 26;

            _gridSteps.SelectionChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                if (_gridSteps.SelectedRows.Count > 0)
                {
                    LoadStepIntoEditor(_gridSteps.SelectedRows[0].Index);
                }
                else
                {
                    LoadStepIntoEditor(-1);
                }
            };

            FlowLayoutPanel pnlStepBtns = new FlowLayoutPanel();
            pnlStepBtns.Dock = DockStyle.Bottom;
            pnlStepBtns.Height = 38;
            pnlStepBtns.Padding = new Padding(0, 6, 0, 0);

            Button btnAddStep = new Button();
            btnAddStep.Text = "Add Step";
            btnAddStep.Size = new Size(85, 28);
            btnAddStep.Click += delegate(object s, EventArgs e)
            {
                TsStep step = new TsStep();
                step.type = "click";
                step.button = "left";
                step.deltaMs = 500;
                _project.steps.Add(step);
                _project.ReindexSteps();
                RefreshStepsGrid(_project.steps.Count - 1);
            };

            Button btnDupStep = new Button();
            btnDupStep.Text = "Duplicate";
            btnDupStep.Size = new Size(85, 28);
            btnDupStep.Click += delegate(object s, EventArgs e)
            {
                if (_selectedStepIndex >= 0 && _selectedStepIndex < _project.steps.Count)
                {
                    TsStep copy = _project.steps[_selectedStepIndex].Clone();
                    _project.steps.Insert(_selectedStepIndex + 1, copy);
                    _project.ReindexSteps();
                    RefreshStepsGrid(_selectedStepIndex + 1);
                }
            };

            Button btnUp = new Button();
            btnUp.Text = "Move Up";
            btnUp.Size = new Size(85, 28);
            btnUp.Click += delegate(object s, EventArgs e)
            {
                if (_selectedStepIndex > 0 && _selectedStepIndex < _project.steps.Count)
                {
                    TsStep item = _project.steps[_selectedStepIndex];
                    _project.steps.RemoveAt(_selectedStepIndex);
                    _project.steps.Insert(_selectedStepIndex - 1, item);
                    _project.ReindexSteps();
                    RefreshStepsGrid(_selectedStepIndex - 1);
                }
            };

            Button btnDown = new Button();
            btnDown.Text = "Move Down";
            btnDown.Size = new Size(90, 28);
            btnDown.Click += delegate(object s, EventArgs e)
            {
                if (_selectedStepIndex >= 0 && _selectedStepIndex < _project.steps.Count - 1)
                {
                    TsStep item = _project.steps[_selectedStepIndex];
                    _project.steps.RemoveAt(_selectedStepIndex);
                    _project.steps.Insert(_selectedStepIndex + 1, item);
                    _project.ReindexSteps();
                    RefreshStepsGrid(_selectedStepIndex + 1);
                }
            };

            Button btnDelStep = new Button();
            btnDelStep.Text = "Delete";
            btnDelStep.Size = new Size(78, 28);
            btnDelStep.Click += delegate(object s, EventArgs e)
            {
                if (_selectedStepIndex >= 0 && _selectedStepIndex < _project.steps.Count)
                {
                    _project.steps.RemoveAt(_selectedStepIndex);
                    _project.ReindexSteps();
                    int next = _selectedStepIndex >= _project.steps.Count ? _project.steps.Count - 1 : _selectedStepIndex;
                    RefreshStepsGrid(next);
                }
            };

            pnlStepBtns.Controls.Add(btnAddStep);
            pnlStepBtns.Controls.Add(btnDupStep);
            pnlStepBtns.Controls.Add(btnUp);
            pnlStepBtns.Controls.Add(btnDown);
            pnlStepBtns.Controls.Add(btnDelStep);

            pnlLeft.Controls.Add(_gridSteps);
            pnlLeft.Controls.Add(pnlStepBtns);

            // Right panel: adaptive step editor
            GroupBox grpEditor = new GroupBox();
            grpEditor.Text = "Step Editor";
            grpEditor.Dock = DockStyle.Fill;
            grpEditor.Padding = new Padding(10);

            int y = 26;
            Label lblType = new Label();
            lblType.Text = "Type:";
            lblType.Location = new Point(12, y + 3);
            lblType.AutoSize = true;

            _cboStepType = new ComboBox();
            _cboStepType.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboStepType.Location = new Point(110, y);
            _cboStepType.Width = 240;
            _cboStepType.Items.AddRange(new object[] { "click", "launch", "win_wait_activate", "sleep", "placeholder", "keyevent" });
            _cboStepType.SelectedIndexChanged += delegate(object s, EventArgs e)
            {
                UpdateStepEditorVisibility();
            };

            y += 32;
            Label lblDelta = new Label();
            lblDelta.Text = "Delta ms:";
            lblDelta.Location = new Point(12, y + 3);
            lblDelta.AutoSize = true;

            _numStepDelta = new NumericUpDown();
            _numStepDelta.Location = new Point(110, y);
            _numStepDelta.Width = 120;
            _numStepDelta.Maximum = 600000;
            _numStepDelta.Increment = 100;

            int fieldTop = y + 34;

            // Click panel
            _pnlClickFields = new Panel();
            _pnlClickFields.Location = new Point(10, fieldTop);
            _pnlClickFields.Size = new Size(370, 110);

            Label lblX = new Label(); lblX.Text = "X:"; lblX.Location = new Point(2, 6); lblX.AutoSize = true;
            _numClickX = new NumericUpDown(); _numClickX.Location = new Point(100, 2); _numClickX.Width = 90; _numClickX.Maximum = 20000;
            Label lblY = new Label(); lblY.Text = "Y:"; lblY.Location = new Point(2, 36); lblY.AutoSize = true;
            _numClickY = new NumericUpDown(); _numClickY.Location = new Point(100, 32); _numClickY.Width = 90; _numClickY.Maximum = 20000;
            Label lblBtn = new Label(); lblBtn.Text = "Button:"; lblBtn.Location = new Point(2, 66); lblBtn.AutoSize = true;
            _cboClickBtn = new ComboBox(); _cboClickBtn.DropDownStyle = ComboBoxStyle.DropDownList; _cboClickBtn.Location = new Point(100, 62); _cboClickBtn.Width = 120;
            _cboClickBtn.Items.AddRange(new object[] { "left", "right", "middle" });
            _pnlClickFields.Controls.AddRange(new Control[] { lblX, _numClickX, lblY, _numClickY, lblBtn, _cboClickBtn });

            // Window panel
            _pnlWindowFields = new Panel();
            _pnlWindowFields.Location = new Point(10, fieldTop);
            _pnlWindowFields.Size = new Size(370, 140);

            Label lblWt = new Label(); lblWt.Text = "Window Title:"; lblWt.Location = new Point(2, 6); lblWt.AutoSize = true;
            _txtWinTitle = new TextBox(); _txtWinTitle.Location = new Point(100, 2); _txtWinTitle.Width = 240;
            Label lblWe = new Label(); lblWe.Text = "Window EXE:"; lblWe.Location = new Point(2, 36); lblWe.AutoSize = true;
            _txtWinExe = new TextBox(); _txtWinExe.Location = new Point(100, 32); _txtWinExe.Width = 240;
            Label lblWto = new Label(); lblWto.Text = "Timeout ms:"; lblWto.Location = new Point(2, 66); lblWto.AutoSize = true;
            _numWinTimeout = new NumericUpDown(); _numWinTimeout.Location = new Point(100, 62); _numWinTimeout.Width = 120; _numWinTimeout.Maximum = 600000; _numWinTimeout.Increment = 1000;
            _chkWinMaximize = new CheckBox(); _chkWinMaximize.Text = "Maximize window after activating"; _chkWinMaximize.Location = new Point(100, 96); _chkWinMaximize.AutoSize = true;
            _pnlWindowFields.Controls.AddRange(new Control[] { lblWt, _txtWinTitle, lblWe, _txtWinExe, lblWto, _numWinTimeout, _chkWinMaximize });

            // Launch panel
            _pnlLaunchFields = new Panel();
            _pnlLaunchFields.Location = new Point(10, fieldTop);
            _pnlLaunchFields.Size = new Size(370, 90);

            Label lblLt = new Label(); lblLt.Text = "Launch Target:"; lblLt.Location = new Point(2, 6); lblLt.AutoSize = true;
            _txtStepLaunch = new TextBox(); _txtStepLaunch.Location = new Point(100, 2); _txtStepLaunch.Width = 240;
            Label lblLh = new Label(); lblLh.Text = "Supports .exe, .bat, .lnk, URIs, and {colKey} placeholders."; lblLh.Location = new Point(100, 30); lblLh.Size = new Size(240, 36); lblLh.ForeColor = Color.DimGray;
            _pnlLaunchFields.Controls.AddRange(new Control[] { lblLt, _txtStepLaunch, lblLh });

            // Placeholder panel
            _pnlPlaceholderFields = new Panel();
            _pnlPlaceholderFields.Location = new Point(10, fieldTop);
            _pnlPlaceholderFields.Size = new Size(370, 100);

            Label lblPt = new Label(); lblPt.Text = "Token:"; lblPt.Location = new Point(2, 6); lblPt.AutoSize = true;
            _txtPhToken = new TextBox(); _txtPhToken.Location = new Point(100, 2); _txtPhToken.Width = 240;
            Label lblPc = new Label(); lblPc.Text = "Column:"; lblPc.Location = new Point(2, 38); lblPc.AutoSize = true;
            _cboPhColumn = new ComboBox(); _cboPhColumn.Location = new Point(100, 34); _cboPhColumn.Width = 240; _cboPhColumn.DropDownStyle = ComboBoxStyle.DropDown;
            Label lblPh = new Label(); lblPh.Text = "Typed with Send($val, 1) raw literal mode so ! + ^ # { } are safe."; lblPh.Location = new Point(100, 62); lblPh.Size = new Size(240, 32); lblPh.ForeColor = Color.DimGray;
            _pnlPlaceholderFields.Controls.AddRange(new Control[] { lblPt, _txtPhToken, lblPc, _cboPhColumn, lblPh });

            // Keyevent panel
            _pnlKeyeventFields = new Panel();
            _pnlKeyeventFields.Location = new Point(10, fieldTop);
            _pnlKeyeventFields.Size = new Size(370, 120);

            Label lblKt = new Label(); lblKt.Text = "Token:"; lblKt.Location = new Point(2, 6); lblKt.AutoSize = true;
            _txtKeyToken = new TextBox(); _txtKeyToken.Location = new Point(100, 2); _txtKeyToken.Width = 240;
            Label lblKp = new Label(); lblKp.Text = "Preset:"; lblKp.Location = new Point(2, 36); lblKp.AutoSize = true;
            _cboKeyPreset = new ComboBox(); _cboKeyPreset.DropDownStyle = ComboBoxStyle.DropDownList; _cboKeyPreset.Location = new Point(100, 32); _cboKeyPreset.Width = 240;
            _cboKeyPreset.Items.AddRange(new object[]
            {
                "Enter ({ENTER})",
                "Tab ({TAB})",
                "Escape ({ESC})",
                "Ctrl+A + Delete (^a{DELETE})",
                "Ctrl+A + Backspace (^a{BS})",
                "Paste (^v)",
                "Alt+F4 (!{F4})",
                "Custom"
            });
            _cboKeyPreset.SelectedIndexChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                string expr = GetPresetKeyExpr(_cboKeyPreset.SelectedIndex);
                if (expr != null)
                {
                    _txtKeyExpr.Text = expr;
                }
            };
            Label lblKe = new Label(); lblKe.Text = "Send() Expr:"; lblKe.Location = new Point(2, 68); lblKe.AutoSize = true;
            _txtKeyExpr = new TextBox(); _txtKeyExpr.Location = new Point(100, 64); _txtKeyExpr.Width = 240;
            _pnlKeyeventFields.Controls.AddRange(new Control[] { lblKt, _txtKeyToken, lblKp, _cboKeyPreset, lblKe, _txtKeyExpr });

            // Sleep panel
            _pnlSleepFields = new Panel();
            _pnlSleepFields.Location = new Point(10, fieldTop);
            _pnlSleepFields.Size = new Size(370, 100);

            Label lblSm = new Label(); lblSm.Text = "Sleep ms:"; lblSm.Location = new Point(2, 6); lblSm.AutoSize = true;
            _numSleepMs = new NumericUpDown(); _numSleepMs.Location = new Point(100, 2); _numSleepMs.Width = 120; _numSleepMs.Maximum = 600000; _numSleepMs.Increment = 250;
            Label lblSc = new Label(); lblSc.Text = "Per-PC (sec):"; lblSc.Location = new Point(2, 36); lblSc.AutoSize = true;
            _cboSleepColumn = new ComboBox(); _cboSleepColumn.DropDownStyle = ComboBoxStyle.DropDown; _cboSleepColumn.Location = new Point(100, 32); _cboSleepColumn.Width = 240;
            Label lblSh = new Label(); lblSh.Text = "If column is set, reads seconds per PC; falls back to Sleep ms."; lblSh.Location = new Point(100, 60); lblSh.Size = new Size(240, 34); lblSh.ForeColor = Color.DimGray;
            _pnlSleepFields.Controls.AddRange(new Control[] { lblSm, _numSleepMs, lblSc, _cboSleepColumn, lblSh });

            // Note & Apply
            int noteTop = fieldTop + 150;
            Label lblNote = new Label();
            lblNote.Text = "Note:";
            lblNote.Location = new Point(12, noteTop + 3);
            lblNote.AutoSize = true;

            _txtStepNote = new TextBox();
            _txtStepNote.Location = new Point(110, noteTop);
            _txtStepNote.Width = 240;

            Button btnApply = new Button();
            btnApply.Text = "Apply Changes";
            btnApply.Location = new Point(110, noteTop + 36);
            btnApply.Size = new Size(140, 32);
            btnApply.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            btnApply.Click += delegate(object s, EventArgs e) { ApplyEditorToSelectedStep(); };

            grpEditor.Controls.Add(lblType);
            grpEditor.Controls.Add(_cboStepType);
            grpEditor.Controls.Add(lblDelta);
            grpEditor.Controls.Add(_numStepDelta);
            grpEditor.Controls.Add(_pnlClickFields);
            grpEditor.Controls.Add(_pnlWindowFields);
            grpEditor.Controls.Add(_pnlLaunchFields);
            grpEditor.Controls.Add(_pnlPlaceholderFields);
            grpEditor.Controls.Add(_pnlKeyeventFields);
            grpEditor.Controls.Add(_pnlSleepFields);
            grpEditor.Controls.Add(lblNote);
            grpEditor.Controls.Add(_txtStepNote);
            grpEditor.Controls.Add(btnApply);

            split.Panel1.Controls.Add(pnlLeft);
            split.Panel2.Controls.Add(grpEditor);
            page.Controls.Add(split);

            UpdateStepEditorVisibility();
        }

        private void BuildDevicesTab(TabPage page)
        {
            page.Padding = new Padding(10);

            Label lblInfo = new Label();
            lblInfo.Text = "Matching priority inside compiled exe:  1) MAC Address(es)  ->  2) SMBIOS UUID  ->  3) Hostname.   Separate multiple MACs with ';'.";
            lblInfo.Dock = DockStyle.Top;
            lblInfo.Height = 26;
            lblInfo.ForeColor = Color.FromArgb(40, 80, 140);

            _gridDevices = new DataGridView();
            _gridDevices.Dock = DockStyle.Fill;
            _gridDevices.AllowUserToAddRows = false;
            _gridDevices.AllowUserToDeleteRows = false;
            _gridDevices.AllowUserToResizeRows = false;
            _gridDevices.RowHeadersVisible = false;
            _gridDevices.BackgroundColor = Color.White;
            _gridDevices.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;
            _gridDevices.CellValueChanged += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (_updatingUi || e.RowIndex < 0 || e.ColumnIndex < 0) return;
                CommitDeviceCell(e.RowIndex, e.ColumnIndex);
            };
            _gridDevices.CurrentCellDirtyStateChanged += delegate(object s, EventArgs e)
            {
                if (_gridDevices.IsCurrentCellDirty && _gridDevices.CurrentCell is DataGridViewCheckBoxCell)
                {
                    _gridDevices.CommitEdit(DataGridViewDataErrorContexts.Commit);
                }
            };

            FlowLayoutPanel pnlBtns = new FlowLayoutPanel();
            pnlBtns.Dock = DockStyle.Bottom;
            pnlBtns.Height = 40;
            pnlBtns.Padding = new Padding(0, 6, 0, 0);

            Button btnAddRow = new Button();
            btnAddRow.Text = "Add PC Row";
            btnAddRow.Size = new Size(92, 28);
            btnAddRow.Click += delegate(object s, EventArgs e)
            {
                _project.rows.Add(new DeviceRow());
                RefreshDevicesGrid();
            };

            Button btnAddThisPc = new Button();
            btnAddThisPc.Text = "Add This PC";
            btnAddThisPc.Size = new Size(92, 28);
            btnAddThisPc.Click += delegate(object s, EventArgs e) { OnAddThisPc(); };

            Button btnDelRow = new Button();
            btnDelRow.Text = "Delete Row";
            btnDelRow.Size = new Size(90, 28);
            btnDelRow.Click += delegate(object s, EventArgs e)
            {
                if (_gridDevices.CurrentRow != null)
                {
                    int idx = _gridDevices.CurrentRow.Index;
                    if (idx >= 0 && idx < _project.rows.Count)
                    {
                        _project.rows.RemoveAt(idx);
                        RefreshDevicesGrid();
                    }
                }
            };

            Button btnAddCol = new Button();
            btnAddCol.Text = "Add Custom Column...";
            btnAddCol.Size = new Size(140, 28);
            btnAddCol.Click += delegate(object s, EventArgs e)
            {
                string key = PromptInput("Add Custom Column", "Enter column key (letters, numbers, underscore):", "");
                if (string.IsNullOrEmpty(key)) return;
                key = key.Trim().ToLowerInvariant().Replace(" ", "_");
                if (HasColumn(_project, key))
                {
                    MessageBox.Show(this, "Column '" + key + "' already exists.", "Duplicate Column", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                string header = PromptInput("Column Header", "Enter display header for '" + key + "':", key);
                if (string.IsNullOrEmpty(header)) header = key;
                _project.columns.Add(new ColumnDef(key, header.Trim()));
                RefreshDevicesGrid();
                RefreshColumnDropdowns();
            };

            Button btnRemCol = new Button();
            btnRemCol.Text = "Remove Column...";
            btnRemCol.Size = new Size(120, 28);
            btnRemCol.Click += delegate(object s, EventArgs e)
            {
                string key = PromptInput("Remove Column", "Enter column key to remove (cannot remove hostname/mac/smbios_uuid):", "");
                if (string.IsNullOrEmpty(key)) return;
                key = key.Trim().ToLowerInvariant();
                if (key == "hostname" || key == "mac" || key == "smbios_uuid")
                {
                    MessageBox.Show(this, "Identity columns (hostname, mac, smbios_uuid) cannot be removed.", "Protected Column", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                for (int i = _project.columns.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(_project.columns[i].key, key, StringComparison.OrdinalIgnoreCase))
                    {
                        _project.columns.RemoveAt(i);
                    }
                }
                RefreshDevicesGrid();
                RefreshColumnDropdowns();
            };

            Button btnImportCsv = new Button();
            btnImportCsv.Text = "Import CSV...";
            btnImportCsv.Size = new Size(96, 28);
            btnImportCsv.Click += delegate(object s, EventArgs e)
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Filter = "CSV Files|*.csv|All Files|*.*";
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        try
                        {
                            ImportCsv(_project, ofd.FileName);
                            RefreshDevicesGrid();
                            RefreshColumnDropdowns();
                            SetStatus("Imported CSV: " + ofd.FileName);
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show(this, "CSV import failed:\n" + ex.Message, "Import Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                }
            };

            Button btnExportCsv = new Button();
            btnExportCsv.Text = "Export CSV...";
            btnExportCsv.Size = new Size(96, 28);
            btnExportCsv.Click += delegate(object s, EventArgs e)
            {
                using (SaveFileDialog sfd = new SaveFileDialog())
                {
                    sfd.Filter = "CSV Files|*.csv|All Files|*.*";
                    sfd.FileName = "devices.csv";
                    if (sfd.ShowDialog(this) == DialogResult.OK)
                    {
                        try
                        {
                            ExportCsv(_project, sfd.FileName);
                            SetStatus("Exported CSV: " + sfd.FileName);
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show(this, "CSV export failed:\n" + ex.Message, "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                }
            };

            pnlBtns.Controls.Add(btnAddRow);
            pnlBtns.Controls.Add(btnAddThisPc);
            pnlBtns.Controls.Add(btnDelRow);
            pnlBtns.Controls.Add(btnAddCol);
            pnlBtns.Controls.Add(btnRemCol);
            pnlBtns.Controls.Add(btnImportCsv);
            pnlBtns.Controls.Add(btnExportCsv);

            page.Controls.Add(_gridDevices);
            page.Controls.Add(lblInfo);
            page.Controls.Add(pnlBtns);
        }

        private void BuildBuildTab(TabPage page)
        {
            page.Padding = new Padding(12);

            GroupBox grpSettings = new GroupBox();
            grpSettings.Text = "Build Configuration";
            grpSettings.Dock = DockStyle.Top;
            grpSettings.Height = 220;

            Label lblAut = new Label();
            lblAut.Text = "Aut2exe.exe:";
            lblAut.Location = new Point(14, 28);
            lblAut.AutoSize = true;

            _txtAut2exe = new TextBox();
            _txtAut2exe.Location = new Point(120, 25);
            _txtAut2exe.Width = 540;
            _txtAut2exe.TextChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.build.aut2exePath = _txtAut2exe.Text.Trim();
            };

            Button btnBrowseAut = new Button();
            btnBrowseAut.Text = "Browse...";
            btnBrowseAut.Location = new Point(670, 24);
            btnBrowseAut.Size = new Size(86, 25);
            btnBrowseAut.Click += delegate(object s, EventArgs e)
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Filter = "Aut2exe|Aut2exe*.exe|Executables|*.exe";
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        _txtAut2exe.Text = ofd.FileName;
                    }
                }
            };

            Label lblOut = new Label();
            lblOut.Text = "Output Folder:";
            lblOut.Location = new Point(14, 60);
            lblOut.AutoSize = true;

            _txtOutputDir = new TextBox();
            _txtOutputDir.Location = new Point(120, 57);
            _txtOutputDir.Width = 540;
            _txtOutputDir.TextChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.build.outputDir = _txtOutputDir.Text.Trim();
            };

            Button btnBrowseOut = new Button();
            btnBrowseOut.Text = "Browse...";
            btnBrowseOut.Location = new Point(670, 56);
            btnBrowseOut.Size = new Size(86, 25);
            btnBrowseOut.Click += delegate(object s, EventArgs e)
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.SelectedPath = _txtOutputDir.Text;
                    if (fbd.ShowDialog(this) == DialogResult.OK)
                    {
                        _txtOutputDir.Text = fbd.SelectedPath;
                    }
                }
            };

            Label lblArch = new Label();
            lblArch.Text = "Architecture:";
            lblArch.Location = new Point(14, 94);
            lblArch.AutoSize = true;

            _cboArch = new ComboBox();
            _cboArch.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboArch.Location = new Point(120, 91);
            _cboArch.Width = 90;
            _cboArch.Items.AddRange(new object[] { "x64", "x86" });
            _cboArch.SelectedIndexChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi || _cboArch.SelectedItem == null) return;
                _project.build.architecture = _cboArch.SelectedItem.ToString();
            };

            Label lblComp = new Label();
            lblComp.Text = "Compression:";
            lblComp.Location = new Point(236, 94);
            lblComp.AutoSize = true;

            _cboCompression = new ComboBox();
            _cboCompression.DropDownStyle = ComboBoxStyle.DropDownList;
            _cboCompression.Location = new Point(328, 91);
            _cboCompression.Width = 70;
            _cboCompression.Items.AddRange(new object[] { "0", "1", "2", "3", "4" });
            _cboCompression.SelectedIndexChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi || _cboCompression.SelectedItem == null) return;
                int c;
                if (int.TryParse(_cboCompression.SelectedItem.ToString(), out c))
                {
                    _project.build.compression = c;
                }
            };

            Label lblHk = new Label();
            lblHk.Text = "Abort Hotkey:";
            lblHk.Location = new Point(426, 94);
            lblHk.AutoSize = true;

            _txtAbortHotkey = new TextBox();
            _txtAbortHotkey.Location = new Point(518, 91);
            _txtAbortHotkey.Width = 100;
            _txtAbortHotkey.TextChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.build.abortHotkey = _txtAbortHotkey.Text.Trim();
            };

            _chkBuildRelease = new CheckBox();
            _chkBuildRelease.Text = "Build ts-<slug>.exe (release, no log)";
            _chkBuildRelease.Location = new Point(120, 128);
            _chkBuildRelease.AutoSize = true;
            _chkBuildRelease.CheckedChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.build.buildRelease = _chkBuildRelease.Checked;
            };

            _chkBuildDebug = new CheckBox();
            _chkBuildDebug.Text = "Build bugts-<slug>.exe (writes .log with full values)";
            _chkBuildDebug.Location = new Point(380, 128);
            _chkBuildDebug.AutoSize = true;
            _chkBuildDebug.CheckedChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.build.buildDebug = _chkBuildDebug.Checked;
            };

            _chkExportAu3 = new CheckBox();
            _chkExportAu3.Text = "Export .au3 script files";
            _chkExportAu3.Location = new Point(120, 154);
            _chkExportAu3.AutoSize = true;
            _chkExportAu3.CheckedChanged += delegate(object s, EventArgs e)
            {
                if (_updatingUi) return;
                _project.build.exportAu3 = _chkExportAu3.Checked;
            };

            _lblBuildTargets = new Label();
            _lblBuildTargets.Location = new Point(380, 156);
            _lblBuildTargets.AutoSize = true;
            _lblBuildTargets.ForeColor = Color.FromArgb(40, 80, 140);

            _btnBuild = new Button();
            _btnBuild.Text = "BUILD BINARIES";
            _btnBuild.Location = new Point(120, 180);
            _btnBuild.Size = new Size(190, 32);
            _btnBuild.BackColor = Color.FromArgb(34, 139, 58);
            _btnBuild.ForeColor = Color.White;
            _btnBuild.FlatStyle = FlatStyle.Flat;
            _btnBuild.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            _btnBuild.Click += delegate(object s, EventArgs e) { StartBuild(); };

            Button btnPreview = new Button();
            btnPreview.Text = "Preview .au3";
            btnPreview.Location = new Point(322, 180);
            btnPreview.Size = new Size(120, 32);
            btnPreview.Click += delegate(object s, EventArgs e) { ShowPreviewAu3(); };

            _btnOpenOutDir = new Button();
            _btnOpenOutDir.Text = "Open Output Folder";
            _btnOpenOutDir.Location = new Point(454, 180);
            _btnOpenOutDir.Size = new Size(150, 32);
            _btnOpenOutDir.Click += delegate(object s, EventArgs e)
            {
                string dir = _project.build.outputDir;
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    Process.Start("explorer.exe", dir);
                }
                else
                {
                    MessageBox.Show(this, "Output folder does not exist yet:\n" + dir, "Folder Not Found", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            grpSettings.Controls.AddRange(new Control[]
            {
                lblAut, _txtAut2exe, btnBrowseAut,
                lblOut, _txtOutputDir, btnBrowseOut,
                lblArch, _cboArch, lblComp, _cboCompression, lblHk, _txtAbortHotkey,
                _chkBuildRelease, _chkBuildDebug, _chkExportAu3, _lblBuildTargets,
                _btnBuild, btnPreview, _btnOpenOutDir
            });

            _txtConsole = new TextBox();
            _txtConsole.Dock = DockStyle.Fill;
            _txtConsole.Multiline = true;
            _txtConsole.ReadOnly = true;
            _txtConsole.ScrollBars = ScrollBars.Both;
            _txtConsole.WordWrap = false;
            _txtConsole.BackColor = Color.FromArgb(24, 24, 28);
            _txtConsole.ForeColor = Color.FromArgb(220, 230, 220);
            _txtConsole.Font = new Font("Consolas", 9.5F, FontStyle.Regular, GraphicsUnit.Point);

            Panel spacer = new Panel();
            spacer.Dock = DockStyle.Top;
            spacer.Height = 8;

            page.Controls.Add(_txtConsole);
            page.Controls.Add(spacer);
            page.Controls.Add(grpSettings);
        }

        // ==================== UI BINDING & REFRESH ====================

        private void BindProjectToUi()
        {
            _updatingUi = true;
            try
            {
                _txtGameName.Text = _project.gameName ?? "";
                _numScreenW.Value = Math.Min(_numScreenW.Maximum, Math.Max(0, _project.screen.width));
                _numScreenH.Value = Math.Min(_numScreenH.Maximum, Math.Max(0, _project.screen.height));
                _txtCloseProcesses.Text = _project.preflight.closeProcesses ?? "";
                _txtSkipLoginProc.Text = _project.preflight.skipLoginIfProcessRunning ?? "";
                _txtSkipLoginTarget.Text = _project.preflight.skipLoginLaunchTarget ?? "";
                _chkBlockInput.Checked = _project.preflight.blockInputDuringRun;

                _txtAut2exe.Text = _project.build.aut2exePath ?? "";
                _txtOutputDir.Text = _project.build.outputDir ?? "";
                _cboArch.SelectedItem = string.Equals(_project.build.architecture, "x86", StringComparison.OrdinalIgnoreCase) ? "x86" : "x64";
                int comp = _project.build.compression;
                if (comp < 0) comp = 0;
                if (comp > 4) comp = 4;
                _cboCompression.SelectedItem = comp.ToString();
                _txtAbortHotkey.Text = string.IsNullOrEmpty(_project.build.abortHotkey) ? "{PAUSE}" : _project.build.abortHotkey;
                _chkBuildRelease.Checked = _project.build.buildRelease;
                _chkBuildDebug.Checked = _project.build.buildDebug;
                _chkExportAu3.Checked = _project.build.exportAu3;

                UpdateSlugPreview();
                RefreshLaunchesList();
                RefreshColumnDropdowns();
                RefreshStepsGrid(_project.steps.Count > 0 ? 0 : -1);
                RefreshDevicesGrid();
            }
            finally
            {
                _updatingUi = false;
            }
            UpdateTitle();
        }

        private void UpdateTitle()
        {
            string filePart = string.IsNullOrEmpty(_projectPath) ? "(unsaved)" : Path.GetFileName(_projectPath);
            Text = "TS Builder - " + (_project.gameName ?? "MyGame") + " [" + filePart + "]";
        }

        private void UpdateSlugPreview()
        {
            string slug = TsProject.Slugify(_project.gameName);
            string rel = "ts-" + slug + ".exe";
            string dbg = "bugts-" + slug + ".exe";
            _lblOutputPreview.Text = "Output executables:  " + rel + "   |   " + dbg;
            if (_lblBuildTargets != null)
            {
                _lblBuildTargets.Text = "Targets: " + rel + " / " + dbg;
            }
            UpdateTitle();
        }

        private void RefreshLaunchesList()
        {
            _lstLaunches.Items.Clear();
            for (int i = 0; i < _project.launches.Count; i++)
            {
                _lstLaunches.Items.Add(_project.launches[i]);
            }
        }

        private void RefreshColumnDropdowns()
        {
            string prevPh = _cboPhColumn.Text;
            string prevSleep = _cboSleepColumn.Text;

            _cboPhColumn.Items.Clear();
            _cboSleepColumn.Items.Clear();
            _cboSleepColumn.Items.Add("");
            for (int i = 0; i < _project.columns.Count; i++)
            {
                _cboPhColumn.Items.Add(_project.columns[i].key);
                _cboSleepColumn.Items.Add(_project.columns[i].key);
            }

            _cboPhColumn.Text = prevPh;
            _cboSleepColumn.Text = prevSleep;
        }

        private void RefreshStepsGrid(int selectIndex)
        {
            _updatingUi = true;
            try
            {
                _gridSteps.Rows.Clear();
                for (int i = 0; i < _project.steps.Count; i++)
                {
                    TsStep st = _project.steps[i];
                    _gridSteps.Rows.Add(i, st.type ?? "", st.deltaMs, st.Describe(), st.note ?? "");
                }
                if (selectIndex >= 0 && selectIndex < _gridSteps.Rows.Count)
                {
                    _gridSteps.ClearSelection();
                    _gridSteps.Rows[selectIndex].Selected = true;
                    _gridSteps.CurrentCell = _gridSteps.Rows[selectIndex].Cells[0];
                    LoadStepIntoEditor(selectIndex);
                }
                else
                {
                    LoadStepIntoEditor(-1);
                }
            }
            finally
            {
                _updatingUi = false;
            }
        }

        private void LoadStepIntoEditor(int index)
        {
            _selectedStepIndex = index;
            bool prev = _updatingUi;
            _updatingUi = true;
            try
            {
                if (index < 0 || index >= _project.steps.Count)
                {
                    _txtStepNote.Text = "";
                    return;
                }
                TsStep st = _project.steps[index];
                string t = (st.type ?? "click").ToLowerInvariant();
                _cboStepType.SelectedItem = _cboStepType.Items.Contains(t) ? t : "click";
                _numStepDelta.Value = Math.Min(_numStepDelta.Maximum, Math.Max(0, st.deltaMs));

                _numClickX.Value = Math.Min(_numClickX.Maximum, Math.Max(0, st.x));
                _numClickY.Value = Math.Min(_numClickY.Maximum, Math.Max(0, st.y));
                string btn = string.IsNullOrEmpty(st.button) ? "left" : st.button.ToLowerInvariant();
                _cboClickBtn.SelectedItem = _cboClickBtn.Items.Contains(btn) ? btn : "left";

                _txtWinTitle.Text = st.windowTitle ?? "";
                _txtWinExe.Text = st.windowExe ?? "";
                _numWinTimeout.Value = Math.Min(_numWinTimeout.Maximum, Math.Max(0, st.waitTimeoutMs));
                _chkWinMaximize.Checked = st.maximizeWindow;

                _txtStepLaunch.Text = st.launchTarget ?? "";
                _txtPhToken.Text = st.token ?? "";
                _cboPhColumn.Text = st.mappedColumn ?? "";

                _txtKeyToken.Text = st.token ?? "";
                _txtKeyExpr.Text = string.IsNullOrEmpty(st.keyExpr) ? "{ENTER}" : st.keyExpr;
                _cboKeyPreset.SelectedIndex = MatchKeyPresetIndex(_txtKeyExpr.Text);

                _numSleepMs.Value = Math.Min(_numSleepMs.Maximum, Math.Max(0, st.sleepMs));
                _cboSleepColumn.Text = st.sleepColumn ?? "";

                _txtStepNote.Text = st.note ?? "";
            }
            finally
            {
                _updatingUi = prev;
            }
            UpdateStepEditorVisibility();
        }

        private void UpdateStepEditorVisibility()
        {
            string t = _cboStepType.SelectedItem != null ? _cboStepType.SelectedItem.ToString() : "click";
            _pnlClickFields.Visible = (t == "click");
            _pnlWindowFields.Visible = (t == "win_wait_activate");
            _pnlLaunchFields.Visible = (t == "launch");
            _pnlPlaceholderFields.Visible = (t == "placeholder");
            _pnlKeyeventFields.Visible = (t == "keyevent");
            _pnlSleepFields.Visible = (t == "sleep");
        }

        private void ApplyEditorToSelectedStep()
        {
            if (_selectedStepIndex < 0 || _selectedStepIndex >= _project.steps.Count)
            {
                return;
            }
            TsStep st = _project.steps[_selectedStepIndex];
            st.type = _cboStepType.SelectedItem != null ? _cboStepType.SelectedItem.ToString() : "click";
            st.deltaMs = (int)_numStepDelta.Value;

            if (st.type == "click")
            {
                st.x = (int)_numClickX.Value;
                st.y = (int)_numClickY.Value;
                st.button = _cboClickBtn.SelectedItem != null ? _cboClickBtn.SelectedItem.ToString() : "left";
            }
            else if (st.type == "win_wait_activate")
            {
                st.windowTitle = _txtWinTitle.Text.Trim();
                st.windowExe = _txtWinExe.Text.Trim();
                st.waitTimeoutMs = (int)_numWinTimeout.Value;
                st.maximizeWindow = _chkWinMaximize.Checked;
            }
            else if (st.type == "launch")
            {
                st.launchTarget = _txtStepLaunch.Text.Trim();
            }
            else if (st.type == "placeholder")
            {
                st.token = _txtPhToken.Text.Trim();
                st.mappedColumn = _cboPhColumn.Text.Trim();
            }
            else if (st.type == "keyevent")
            {
                st.token = _txtKeyToken.Text.Trim();
                st.keyExpr = string.IsNullOrEmpty(_txtKeyExpr.Text) ? "{ENTER}" : _txtKeyExpr.Text;
            }
            else if (st.type == "sleep")
            {
                st.sleepMs = (int)_numSleepMs.Value;
                st.sleepColumn = _cboSleepColumn.Text.Trim();
            }

            st.note = _txtStepNote.Text.Trim();
            RefreshStepsGrid(_selectedStepIndex);
            SetStatus("Updated step #" + _selectedStepIndex);
        }

        private void RefreshDevicesGrid()
        {
            _updatingUi = true;
            try
            {
                _gridDevices.Columns.Clear();
                _gridDevices.Rows.Clear();

                DataGridViewCheckBoxColumn chkCol = new DataGridViewCheckBoxColumn();
                chkCol.Name = "__enabled";
                chkCol.HeaderText = "Enabled";
                chkCol.Width = 60;
                _gridDevices.Columns.Add(chkCol);

                for (int c = 0; c < _project.columns.Count; c++)
                {
                    ColumnDef def = _project.columns[c];
                    DataGridViewTextBoxColumn col = new DataGridViewTextBoxColumn();
                    col.Name = def.key;
                    col.HeaderText = string.IsNullOrEmpty(def.headerName) ? def.key : def.headerName;
                    col.Tag = def.key;
                    _gridDevices.Columns.Add(col);
                }

                for (int r = 0; r < _project.rows.Count; r++)
                {
                    DeviceRow row = _project.rows[r];
                    object[] cells = new object[_project.columns.Count + 1];
                    cells[0] = row.enabled;
                    for (int c = 0; c < _project.columns.Count; c++)
                    {
                        cells[c + 1] = row.GetValue(_project.columns[c].key);
                    }
                    _gridDevices.Rows.Add(cells);
                }
            }
            finally
            {
                _updatingUi = false;
            }
        }

        private void CommitDeviceCell(int rowIndex, int colIndex)
        {
            if (rowIndex < 0 || rowIndex >= _project.rows.Count) return;
            DeviceRow row = _project.rows[rowIndex];
            DataGridViewCell cell = _gridDevices.Rows[rowIndex].Cells[colIndex];

            if (colIndex == 0)
            {
                bool val = false;
                if (cell.Value is bool) val = (bool)cell.Value;
                row.enabled = val;
            }
            else
            {
                string key = _gridDevices.Columns[colIndex].Name;
                row.SetValue(key, cell.Value == null ? "" : cell.Value.ToString());
            }
        }

        // ==================== TOOLBAR & ACTIONS ====================

        private void OnNewProject()
        {
            _project = TsProject.CreateDefault(AppDomain.CurrentDomain.BaseDirectory);
            _projectPath = null;
            BindProjectToUi();
            SetStatus("Created new project.");
        }

        private void OnOpenProject()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "TS Project|*.tsproj|JSON Files|*.json|All Files|*.*";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    LoadProjectFile(ofd.FileName);
                }
            }
        }

        private void LoadProjectFile(string path)
        {
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                TsProject loaded = JsonHelper.Deserialize<TsProject>(json);
                if (loaded == null)
                {
                    throw new InvalidOperationException("Deserialized project was null.");
                }
                if (loaded.screen == null) loaded.screen = new ScreenInfo();
                if (loaded.launches == null) loaded.launches = new List<string>();
                if (loaded.steps == null) loaded.steps = new List<TsStep>();
                if (loaded.columns == null) loaded.columns = new List<ColumnDef>();
                if (loaded.rows == null) loaded.rows = new List<DeviceRow>();
                if (loaded.preflight == null) loaded.preflight = new PreflightSettings();
                if (loaded.build == null) loaded.build = new BuildSettings();
                EnsureDefaultColumns(loaded);
                loaded.ReindexSteps();

                _project = loaded;
                _projectPath = path;
                BindProjectToUi();
                SetStatus("Loaded: " + path);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Failed to open project:\n" + ex.Message, "Open Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnSaveProject()
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "TS Project|*.tsproj|All Files|*.*";
                sfd.FileName = TsProject.Slugify(_project.gameName) + ".tsproj";
                if (!string.IsNullOrEmpty(_projectPath))
                {
                    sfd.InitialDirectory = Path.GetDirectoryName(_projectPath);
                    sfd.FileName = Path.GetFileName(_projectPath);
                }
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        _project.ReindexSteps();
                        string json = JsonHelper.SerializePretty(_project);
                        File.WriteAllText(sfd.FileName, json, new UTF8Encoding(false));
                        _projectPath = sfd.FileName;
                        UpdateTitle();
                        SetStatus("Saved: " + sfd.FileName);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, "Failed to save project:\n" + ex.Message, "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void OnImportTsInfo()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "TS Info JSON|tsinfo*.json;*.json|All Files|*.*";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    ImportTsInfoFile(ofd.FileName);
                }
            }
        }

        private void ImportTsInfoFile(string path)
        {
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                TsInfo info = JsonHelper.Deserialize<TsInfo>(json);
                if (info == null)
                {
                    throw new InvalidOperationException("Deserialized tsinfo.json was null.");
                }
                ImportTsInfoIntoProject(_project, info);
                BindProjectToUi();
                SetStatus("Imported tsinfo.json: " + path + " (" + _project.steps.Count + " steps)");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Failed to import tsinfo.json:\n" + ex.Message, "Import Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnAddThisPc()
        {
            MachineIdentity id = SystemIdentity.GetCurrentIdentity();
            AddMachineIfMissing(_project, id);
            RefreshDevicesGrid();
            SetStatus("Added/checked current PC: " + id.hostname);
        }

        private void OnQuickBuild()
        {
            _tabs.SelectedIndex = 3;
            StartBuild();
        }

        private void ShowPreviewAu3()
        {
            string slug = TsProject.Slugify(_project.gameName);
            string code = AutoItGenerator.GenerateScript(_project, _chkBuildDebug.Checked, slug);

            Form preview = new Form();
            preview.Text = "Preview Generated AutoIt3 Script (" + (_chkBuildDebug.Checked ? "DEBUG" : "RELEASE") + ")";
            preview.Size = new Size(920, 640);
            preview.StartPosition = FormStartPosition.CenterParent;

            TextBox tb = new TextBox();
            tb.Dock = DockStyle.Fill;
            tb.Multiline = true;
            tb.ReadOnly = true;
            tb.ScrollBars = ScrollBars.Both;
            tb.WordWrap = false;
            tb.Font = new Font("Consolas", 9.5F);
            tb.Text = code;

            preview.Controls.Add(tb);
            preview.ShowDialog(this);
        }

        private void StartBuild()
        {
            if (_building) return;
            _building = true;
            _btnBuild.Enabled = false;
            _txtConsole.Clear();
            AppendConsole("Starting build at " + DateTime.Now.ToString("HH:mm:ss") + "...");
            SetStatus("Building binaries...");

            TsProject snapshot = _project;
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                List<BuildResult> results = AutoItCompiler.Compile(snapshot, delegate(string msg)
                {
                    AppendConsoleThreadSafe(msg);
                });

                int okCount = 0;
                for (int i = 0; i < results.Count; i++)
                {
                    if (results[i].success) okCount++;
                }

                string summary = string.Format("Build finished: {0}/{1} succeeded.", okCount, results.Count);
                AppendConsoleThreadSafe("");
                AppendConsoleThreadSafe(summary);

                BeginInvoke(new MethodInvoker(delegate()
                {
                    _building = false;
                    _btnBuild.Enabled = true;
                    SetStatus(summary);
                }));
            });
        }

        private void AppendConsoleThreadSafe(string line)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new MethodInvoker(delegate() { AppendConsole(line); }));
            }
            else
            {
                AppendConsole(line);
            }
        }

        private void AppendConsole(string line)
        {
            _txtConsole.AppendText(line + Environment.NewLine);
        }

        private void SetStatus(string msg)
        {
            _lblStatus.Text = msg;
        }

        private string PromptInput(string title, string prompt, string defaultValue)
        {
            Form dlg = new Form();
            dlg.Text = title;
            dlg.Size = new Size(440, 155);
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.StartPosition = FormStartPosition.CenterParent;

            Label lbl = new Label();
            lbl.Text = prompt;
            lbl.Location = new Point(14, 14);
            lbl.Size = new Size(400, 22);

            TextBox txt = new TextBox();
            txt.Text = defaultValue ?? "";
            txt.Location = new Point(14, 40);
            txt.Size = new Size(396, 24);

            Button btnOk = new Button();
            btnOk.Text = "OK";
            btnOk.DialogResult = DialogResult.OK;
            btnOk.Location = new Point(246, 76);
            btnOk.Size = new Size(78, 28);

            Button btnCancel = new Button();
            btnCancel.Text = "Cancel";
            btnCancel.DialogResult = DialogResult.Cancel;
            btnCancel.Location = new Point(332, 76);
            btnCancel.Size = new Size(78, 28);

            dlg.Controls.Add(lbl);
            dlg.Controls.Add(txt);
            dlg.Controls.Add(btnOk);
            dlg.Controls.Add(btnCancel);
            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnCancel;

            return dlg.ShowDialog(this) == DialogResult.OK ? txt.Text : null;
        }

        private static string GetPresetKeyExpr(int presetIndex)
        {
            switch (presetIndex)
            {
                case 0: return "{ENTER}";
                case 1: return "{TAB}";
                case 2: return "{ESC}";
                case 3: return "^a{DELETE}";
                case 4: return "^a{BS}";
                case 5: return "^v";
                case 6: return "!{F4}";
                default: return null;
            }
        }

        private static int MatchKeyPresetIndex(string expr)
        {
            switch (expr)
            {
                case "{ENTER}": return 0;
                case "{TAB}": return 1;
                case "{ESC}": return 2;
                case "^a{DELETE}": return 3;
                case "^a{BS}": return 4;
                case "^v": return 5;
                case "!{F4}": return 6;
                default: return 7;
            }
        }

        // ==================== SHARED STATIC HELPERS ====================

        public static void ImportTsInfoIntoProject(TsProject project, TsInfo info)
        {
            if (project == null || info == null)
            {
                return;
            }
            if (!string.IsNullOrEmpty(info.gameName))
            {
                project.gameName = info.gameName;
            }
            if (info.screen != null)
            {
                project.screen = new ScreenInfo();
                project.screen.width = info.screen.width;
                project.screen.height = info.screen.height;
            }
            project.launches = new List<string>();
            if (info.launches != null)
            {
                for (int i = 0; i < info.launches.Count; i++)
                {
                    if (!string.IsNullOrEmpty(info.launches[i]))
                    {
                        project.launches.Add(info.launches[i]);
                    }
                }
            }
            project.steps = new List<TsStep>();
            if (info.steps != null)
            {
                for (int i = 0; i < info.steps.Count; i++)
                {
                    if (info.steps[i] != null)
                    {
                        project.steps.Add(info.steps[i].Clone());
                    }
                }
            }
            project.ReindexSteps();
            EnsureDefaultColumns(project);

            if (info.machine != null)
            {
                AddMachineIfMissing(project, info.machine);
            }
        }

        public static void EnsureDefaultColumns(TsProject project)
        {
            if (project.columns == null)
            {
                project.columns = new List<ColumnDef>();
            }
            AddColIfMissing(project, "hostname", "Hostname");
            AddColIfMissing(project, "mac", "MAC Address(es)");
            AddColIfMissing(project, "smbios_uuid", "SMBIOS UUID");
            AddColIfMissing(project, "username", "Username");
            AddColIfMissing(project, "password", "Password");
            AddColIfMissing(project, "shortwait", "Short Wait (s)");
            AddColIfMissing(project, "prepasswait", "Pre-Pass Wait (s)");
        }

        private static void AddColIfMissing(TsProject project, string key, string header)
        {
            if (!HasColumn(project, key))
            {
                project.columns.Add(new ColumnDef(key, header));
            }
        }

        private static bool HasColumn(TsProject project, string key)
        {
            if (project.columns == null) return false;
            for (int i = 0; i < project.columns.Count; i++)
            {
                if (string.Equals(project.columns[i].key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static DeviceRow FindMatchingRow(TsProject project, MachineIdentity id)
        {
            if (project == null || project.rows == null || id == null)
            {
                return null;
            }

            HashSet<string> targetMacs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (id.macs != null)
            {
                for (int i = 0; i < id.macs.Count; i++)
                {
                    string norm = SystemIdentity.NormalizeMac(id.macs[i]);
                    if (!string.IsNullOrEmpty(norm))
                    {
                        targetMacs.Add(norm);
                    }
                }
            }
            string targetUuid = (id.smbiosUuid ?? "").Trim().ToUpperInvariant();
            string targetHost = (id.hostname ?? "").Trim().ToUpperInvariant();

            for (int r = 0; r < project.rows.Count; r++)
            {
                DeviceRow row = project.rows[r];
                string rowMacs = row.GetValue("mac");
                if (!string.IsNullOrEmpty(rowMacs) && targetMacs.Count > 0)
                {
                    string[] parts = rowMacs.Replace(',', ';').Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int p = 0; p < parts.Length; p++)
                    {
                        string norm = SystemIdentity.NormalizeMac(parts[p]);
                        if (!string.IsNullOrEmpty(norm) && targetMacs.Contains(norm))
                        {
                            return row;
                        }
                    }
                }

                string rowUuid = row.GetValue("smbios_uuid").Trim().ToUpperInvariant();
                if (!string.IsNullOrEmpty(targetUuid) && !string.IsNullOrEmpty(rowUuid) && rowUuid == targetUuid)
                {
                    return row;
                }

                string rowHost = row.GetValue("hostname").Trim().ToUpperInvariant();
                if (!string.IsNullOrEmpty(targetHost) && !string.IsNullOrEmpty(rowHost) && rowHost == targetHost)
                {
                    return row;
                }
            }
            return null;
        }

        public static DeviceRow AddMachineIfMissing(TsProject project, MachineIdentity id)
        {
            if (project == null || id == null)
            {
                return null;
            }
            DeviceRow existing = FindMatchingRow(project, id);
            if (existing != null)
            {
                return existing;
            }

            List<string> displayMacs = new List<string>();
            if (id.macs != null)
            {
                for (int i = 0; i < id.macs.Count; i++)
                {
                    string fmt = SystemIdentity.FormatMacForDisplay(id.macs[i]);
                    if (!string.IsNullOrEmpty(fmt))
                    {
                        displayMacs.Add(fmt);
                    }
                }
            }

            DeviceRow row = new DeviceRow();
            row.enabled = true;
            row.SetValue("hostname", id.hostname ?? "");
            row.SetValue("mac", string.Join(";", displayMacs.ToArray()));
            row.SetValue("smbios_uuid", id.smbiosUuid ?? "");
            project.rows.Add(row);
            return row;
        }

        public static void ExportCsv(TsProject project, string path)
        {
            if (project == null) throw new ArgumentNullException("project");
            StringBuilder sb = new StringBuilder();

            // Header
            sb.Append("enabled");
            for (int c = 0; c < project.columns.Count; c++)
            {
                sb.Append(',');
                sb.Append(EscapeCsvField(project.columns[c].key));
            }
            sb.Append("\r\n");

            // Rows
            for (int r = 0; r < project.rows.Count; r++)
            {
                DeviceRow row = project.rows[r];
                sb.Append(row.enabled ? "true" : "false");
                for (int c = 0; c < project.columns.Count; c++)
                {
                    sb.Append(',');
                    sb.Append(EscapeCsvField(row.GetValue(project.columns[c].key)));
                }
                sb.Append("\r\n");
            }

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        public static void ImportCsv(TsProject project, string path)
        {
            if (project == null) throw new ArgumentNullException("project");
            string content = File.ReadAllText(path, Encoding.UTF8);
            List<List<string>> records = ParseCsv(content);
            if (records.Count == 0)
            {
                return;
            }

            List<string> headers = records[0];
            int enabledIdx = -1;
            for (int i = 0; i < headers.Count; i++)
            {
                string h = (headers[i] ?? "").Trim();
                headers[i] = h;
                if (string.Equals(h, "enabled", StringComparison.OrdinalIgnoreCase))
                {
                    enabledIdx = i;
                }
                else if (!string.IsNullOrEmpty(h) && !HasColumn(project, h))
                {
                    project.columns.Add(new ColumnDef(h, h));
                }
            }

            project.rows = new List<DeviceRow>();
            for (int r = 1; r < records.Count; r++)
            {
                List<string> rec = records[r];
                bool allEmpty = true;
                for (int i = 0; i < rec.Count; i++)
                {
                    if (!string.IsNullOrEmpty(rec[i]))
                    {
                        allEmpty = false;
                        break;
                    }
                }
                if (allEmpty) continue;

                DeviceRow row = new DeviceRow();
                row.enabled = true;
                for (int i = 0; i < headers.Count && i < rec.Count; i++)
                {
                    if (i == enabledIdx)
                    {
                        string v = (rec[i] ?? "").Trim().ToLowerInvariant();
                        row.enabled = !(v == "false" || v == "0" || v == "no");
                    }
                    else if (!string.IsNullOrEmpty(headers[i]))
                    {
                        row.SetValue(headers[i], rec[i] ?? "");
                    }
                }
                project.rows.Add(row);
            }
        }

        private static string EscapeCsvField(string field)
        {
            if (field == null)
            {
                return "";
            }
            if (field.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) >= 0)
            {
                return "\"" + field.Replace("\"", "\"\"") + "\"";
            }
            return field;
        }

        private static List<List<string>> ParseCsv(string content)
        {
            List<List<string>> rows = new List<List<string>>();
            List<string> currentRow = new List<string>();
            StringBuilder field = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < content.Length; i++)
            {
                char ch = content[i];
                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < content.Length && content[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(ch);
                    }
                }
                else
                {
                    if (ch == '"')
                    {
                        inQuotes = true;
                    }
                    else if (ch == ',')
                    {
                        currentRow.Add(field.ToString());
                        field.Length = 0;
                    }
                    else if (ch == '\r')
                    {
                        if (i + 1 < content.Length && content[i + 1] == '\n')
                        {
                            i++;
                        }
                        currentRow.Add(field.ToString());
                        field.Length = 0;
                        rows.Add(currentRow);
                        currentRow = new List<string>();
                    }
                    else if (ch == '\n')
                    {
                        currentRow.Add(field.ToString());
                        field.Length = 0;
                        rows.Add(currentRow);
                        currentRow = new List<string>();
                    }
                    else
                    {
                        field.Append(ch);
                    }
                }
            }

            if (field.Length > 0 || currentRow.Count > 0)
            {
                currentRow.Add(field.ToString());
                rows.Add(currentRow);
            }
            return rows;
        }
    }
}
