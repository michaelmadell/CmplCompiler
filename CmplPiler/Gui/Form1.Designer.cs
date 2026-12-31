namespace CmplPiler
{
    partial class Form1
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null!;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            menuStrip = new MenuStrip();
            mnuFile = new ToolStripMenuItem();
            mnuOpen = new ToolStripMenuItem();
            mnuReload = new ToolStripMenuItem();
            mnuRecent = new ToolStripMenuItem();
            mnuFileSep = new ToolStripSeparator();
            mnuExit = new ToolStripMenuItem();
            mnuBuild = new ToolStripMenuItem();
            mnuRunBuild = new ToolStripMenuItem();
            mnuDryRun = new ToolStripMenuItem();
            mnuClean = new ToolStripMenuItem();
            mnuBuildSep = new ToolStripSeparator();
            mnuCancel = new ToolStripMenuItem();
            mnuView = new ToolStripMenuItem();
            mnuAutoScroll = new ToolStripMenuItem();
            mnuClearOutput = new ToolStripMenuItem();
            pnlControls = new Panel();
            lblProfile = new Label();
            cmbProfiles = new ComboBox();
            chkAutoScroll = new CheckBox();
            btnLoad = new Button();
            btnReload = new Button();
            btnDryRun = new Button();
            btnClean = new Button();
            btnBuild = new Button();
            btnCancel = new Button();
            txtOutput = new TextBox();
            statusStrip = new StatusStrip();
            lblStatus = new ToolStripStatusLabel();
            lblElapsed = new ToolStripStatusLabel();
            elapsedTimer = new System.Windows.Forms.Timer(components);
            menuStrip.SuspendLayout();
            pnlControls.SuspendLayout();
            statusStrip.SuspendLayout();
            SuspendLayout();
            //
            // menuStrip
            //
            menuStrip.Items.AddRange(new ToolStripItem[] { mnuFile, mnuBuild, mnuView });
            menuStrip.Location = new Point(0, 0);
            menuStrip.Name = "menuStrip";
            menuStrip.Size = new Size(820, 24);
            menuStrip.TabIndex = 0;
            //
            // mnuFile
            //
            mnuFile.DropDownItems.AddRange(new ToolStripItem[] { mnuOpen, mnuReload, mnuRecent, mnuFileSep, mnuExit });
            mnuFile.Name = "mnuFile";
            mnuFile.Text = "&File";
            //
            // mnuOpen
            //
            mnuOpen.Name = "mnuOpen";
            mnuOpen.ShortcutKeys = Keys.Control | Keys.O;
            mnuOpen.Text = "&Open .cmpl...";
            mnuOpen.Click += btnLoad_Click;
            //
            // mnuReload
            //
            mnuReload.Enabled = false;
            mnuReload.Name = "mnuReload";
            mnuReload.ShortcutKeys = Keys.F5;
            mnuReload.Text = "&Reload Project";
            mnuReload.Click += btnReload_Click;
            //
            // mnuRecent
            //
            mnuRecent.Name = "mnuRecent";
            mnuRecent.Text = "Recent &Projects";
            //
            // mnuFileSep
            //
            mnuFileSep.Name = "mnuFileSep";
            //
            // mnuExit
            //
            mnuExit.Name = "mnuExit";
            mnuExit.Text = "E&xit";
            mnuExit.Click += (_, _) => Close();
            //
            // mnuBuild
            //
            mnuBuild.DropDownItems.AddRange(new ToolStripItem[] { mnuRunBuild, mnuDryRun, mnuClean, mnuBuildSep, mnuCancel });
            mnuBuild.Name = "mnuBuild";
            mnuBuild.Text = "&Build";
            //
            // mnuRunBuild
            //
            mnuRunBuild.Enabled = false;
            mnuRunBuild.Name = "mnuRunBuild";
            mnuRunBuild.ShortcutKeys = Keys.Control | Keys.B;
            mnuRunBuild.Text = "&Build Profile";
            mnuRunBuild.Click += btnBuild_Click;
            //
            // mnuDryRun
            //
            mnuDryRun.Enabled = false;
            mnuDryRun.Name = "mnuDryRun";
            mnuDryRun.ShortcutKeys = Keys.Control | Keys.Shift | Keys.B;
            mnuDryRun.Text = "&Dry Run";
            mnuDryRun.Click += btnDryRun_Click;
            //
            // mnuClean
            //
            mnuClean.Enabled = false;
            mnuClean.Name = "mnuClean";
            mnuClean.Text = "&Clean";
            mnuClean.Click += btnClean_Click;
            //
            // mnuBuildSep
            //
            mnuBuildSep.Name = "mnuBuildSep";
            //
            // mnuCancel
            //
            mnuCancel.Enabled = false;
            mnuCancel.Name = "mnuCancel";
            mnuCancel.Text = "C&ancel";
            mnuCancel.Click += btnCancel_Click;
            //
            // mnuView
            //
            mnuView.DropDownItems.AddRange(new ToolStripItem[] { mnuAutoScroll, mnuClearOutput });
            mnuView.Name = "mnuView";
            mnuView.Text = "&View";
            //
            // mnuAutoScroll
            //
            mnuAutoScroll.Checked = true;
            mnuAutoScroll.CheckOnClick = true;
            mnuAutoScroll.Name = "mnuAutoScroll";
            mnuAutoScroll.Text = "&Auto-Scroll Output";
            mnuAutoScroll.CheckedChanged += mnuAutoScroll_CheckedChanged;
            //
            // mnuClearOutput
            //
            mnuClearOutput.Name = "mnuClearOutput";
            mnuClearOutput.ShortcutKeys = Keys.Control | Keys.L;
            mnuClearOutput.Text = "&Clear Output";
            mnuClearOutput.Click += (_, _) => txtOutput.Clear();
            //
            // pnlControls
            //
            pnlControls.Controls.Add(lblProfile);
            pnlControls.Controls.Add(cmbProfiles);
            pnlControls.Controls.Add(chkAutoScroll);
            pnlControls.Controls.Add(btnLoad);
            pnlControls.Controls.Add(btnReload);
            pnlControls.Controls.Add(btnDryRun);
            pnlControls.Controls.Add(btnClean);
            pnlControls.Controls.Add(btnBuild);
            pnlControls.Controls.Add(btnCancel);
            pnlControls.Dock = DockStyle.Bottom;
            pnlControls.Location = new Point(0, 422);
            pnlControls.Name = "pnlControls";
            pnlControls.Padding = new Padding(8);
            pnlControls.Size = new Size(820, 48);
            pnlControls.TabIndex = 2;
            //
            // lblProfile
            //
            lblProfile.AutoSize = true;
            lblProfile.Location = new Point(10, 16);
            lblProfile.Name = "lblProfile";
            lblProfile.Size = new Size(44, 15);
            lblProfile.Text = "Profile:";
            //
            // cmbProfiles
            //
            cmbProfiles.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            cmbProfiles.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbProfiles.FormattingEnabled = true;
            cmbProfiles.Location = new Point(58, 12);
            cmbProfiles.Name = "cmbProfiles";
            cmbProfiles.Size = new Size(210, 23);
            cmbProfiles.TabIndex = 0;
            //
            // chkAutoScroll
            //
            chkAutoScroll.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            chkAutoScroll.AutoSize = true;
            chkAutoScroll.Checked = true;
            chkAutoScroll.CheckState = CheckState.Checked;
            chkAutoScroll.Location = new Point(276, 15);
            chkAutoScroll.Name = "chkAutoScroll";
            chkAutoScroll.Size = new Size(83, 19);
            chkAutoScroll.TabIndex = 1;
            chkAutoScroll.Text = "Auto-scroll";
            chkAutoScroll.UseVisualStyleBackColor = true;
            chkAutoScroll.CheckedChanged += chkAutoScroll_CheckedChanged;
            //
            // btnLoad
            //
            btnLoad.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnLoad.Location = new Point(366, 9);
            btnLoad.Name = "btnLoad";
            btnLoad.Size = new Size(72, 30);
            btnLoad.TabIndex = 2;
            btnLoad.Text = "Open...";
            btnLoad.UseVisualStyleBackColor = true;
            btnLoad.Click += btnLoad_Click;
            //
            // btnReload
            //
            btnReload.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnReload.Enabled = false;
            btnReload.Location = new Point(444, 9);
            btnReload.Name = "btnReload";
            btnReload.Size = new Size(68, 30);
            btnReload.TabIndex = 3;
            btnReload.Text = "Reload";
            btnReload.UseVisualStyleBackColor = true;
            btnReload.Click += btnReload_Click;
            //
            // btnDryRun
            //
            btnDryRun.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnDryRun.Enabled = false;
            btnDryRun.Location = new Point(518, 9);
            btnDryRun.Name = "btnDryRun";
            btnDryRun.Size = new Size(72, 30);
            btnDryRun.TabIndex = 4;
            btnDryRun.Text = "Dry Run";
            btnDryRun.UseVisualStyleBackColor = true;
            btnDryRun.Click += btnDryRun_Click;
            //
            // btnClean
            //
            btnClean.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnClean.Enabled = false;
            btnClean.Location = new Point(596, 9);
            btnClean.Name = "btnClean";
            btnClean.Size = new Size(64, 30);
            btnClean.TabIndex = 5;
            btnClean.Text = "Clean";
            btnClean.UseVisualStyleBackColor = true;
            btnClean.Click += btnClean_Click;
            //
            // btnBuild
            //
            btnBuild.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnBuild.Enabled = false;
            btnBuild.Location = new Point(666, 9);
            btnBuild.Name = "btnBuild";
            btnBuild.Size = new Size(72, 30);
            btnBuild.TabIndex = 6;
            btnBuild.Text = "Build";
            btnBuild.UseVisualStyleBackColor = true;
            btnBuild.Click += btnBuild_Click;
            //
            // btnCancel
            //
            btnCancel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCancel.Enabled = false;
            btnCancel.Location = new Point(744, 9);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new Size(66, 30);
            btnCancel.TabIndex = 7;
            btnCancel.Text = "Cancel";
            btnCancel.UseVisualStyleBackColor = true;
            btnCancel.Click += btnCancel_Click;
            //
            // txtOutput
            //
            txtOutput.Dock = DockStyle.Fill;
            txtOutput.Font = new Font("Consolas", 9.5F, FontStyle.Regular, GraphicsUnit.Point);
            txtOutput.Location = new Point(0, 24);
            txtOutput.Multiline = true;
            txtOutput.Name = "txtOutput";
            txtOutput.ReadOnly = true;
            txtOutput.ScrollBars = ScrollBars.Both;
            txtOutput.Size = new Size(820, 398);
            txtOutput.TabIndex = 1;
            txtOutput.WordWrap = false;
            //
            // statusStrip
            //
            statusStrip.Items.AddRange(new ToolStripItem[] { lblStatus, lblElapsed });
            statusStrip.Location = new Point(0, 470);
            statusStrip.Name = "statusStrip";
            statusStrip.Size = new Size(820, 22);
            statusStrip.TabIndex = 3;
            //
            // lblStatus
            //
            lblStatus.Name = "lblStatus";
            lblStatus.Spring = true;
            lblStatus.Text = "Idle — open or drop a .cmpl file to begin";
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            //
            // lblElapsed
            //
            lblElapsed.Name = "lblElapsed";
            lblElapsed.Text = "Elapsed: 0.00s";
            //
            // elapsedTimer
            //
            elapsedTimer.Interval = 100;
            elapsedTimer.Tick += elapsedTimer_Tick;
            //
            // Form1
            //
            AllowDrop = true;
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(820, 492);
            Controls.Add(txtOutput);
            Controls.Add(pnlControls);
            Controls.Add(statusStrip);
            Controls.Add(menuStrip);
            MainMenuStrip = menuStrip;
            MinimumSize = new Size(760, 340);
            Name = "Form1";
            Text = "Cmpl Builder";
            DragDrop += Form1_DragDrop;
            DragEnter += Form1_DragEnter;
            FormClosing += Form1_FormClosing;
            menuStrip.ResumeLayout(false);
            menuStrip.PerformLayout();
            pnlControls.ResumeLayout(false);
            pnlControls.PerformLayout();
            statusStrip.ResumeLayout(false);
            statusStrip.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private MenuStrip menuStrip = null!;
        private ToolStripMenuItem mnuFile = null!;
        private ToolStripMenuItem mnuOpen = null!;
        private ToolStripMenuItem mnuReload = null!;
        private ToolStripMenuItem mnuRecent = null!;
        private ToolStripSeparator mnuFileSep = null!;
        private ToolStripMenuItem mnuExit = null!;
        private ToolStripMenuItem mnuBuild = null!;
        private ToolStripMenuItem mnuRunBuild = null!;
        private ToolStripMenuItem mnuDryRun = null!;
        private ToolStripMenuItem mnuClean = null!;
        private ToolStripSeparator mnuBuildSep = null!;
        private ToolStripMenuItem mnuCancel = null!;
        private ToolStripMenuItem mnuView = null!;
        private ToolStripMenuItem mnuAutoScroll = null!;
        private ToolStripMenuItem mnuClearOutput = null!;
        private Panel pnlControls = null!;
        private Label lblProfile = null!;
        private ComboBox cmbProfiles = null!;
        private CheckBox chkAutoScroll = null!;
        private Button btnLoad = null!;
        private Button btnReload = null!;
        private Button btnDryRun = null!;
        private Button btnClean = null!;
        private Button btnBuild = null!;
        private Button btnCancel = null!;
        private TextBox txtOutput = null!;
        private StatusStrip statusStrip = null!;
        private ToolStripStatusLabel lblStatus = null!;
        private ToolStripStatusLabel lblElapsed = null!;
        private System.Windows.Forms.Timer elapsedTimer = null!;
    }
}
