using CmplPiler.Cli;
using CmplPiler.Core;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CmplPiler
{
    public partial class Form1 : Form
    {
        private const int WM_SETREDRAW = 0x000B;
        private const int EM_GETFIRSTVISIBLELINE = 0x00CE;
        private const int EM_LINESCROLL = 0x00B6;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private readonly RecentProjectsStore _recentStore = new();
        private readonly Stopwatch _operationStopwatch = new();
        private CmplProject? _currentProject;
        private string? _currentProjectFile;
        private CancellationTokenSource? _buildCts;
        private bool _isBusy;

        public Form1(string? projectFile = null)
        {
            InitializeComponent();
            TryLoadApplicationIcon();
            RefreshRecentMenu();
            UpdateActionStates();

            if (projectFile != null)
                Load += (_, _) => LoadProject(projectFile);
        }

        private void TryLoadApplicationIcon()
        {
            try
            {
                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    Icon? associated = Icon.ExtractAssociatedIcon(exePath);
                    if (associated != null)
                        Icon = associated;
                }
            }
            catch
            {
                // Fall back to default WinForms icon if extraction fails.
            }
        }

        private void btnLoad_Click(object? sender, EventArgs e)
        {
            using OpenFileDialog openFileDialog = new();
            openFileDialog.Filter = "Cmpl files (*.cmpl)|*.cmpl|All files (*.*)|*.*";

            if (openFileDialog.ShowDialog() != DialogResult.OK)
                return;

            LoadProject(openFileDialog.FileName);
        }

        private void btnReload_Click(object? sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(_currentProjectFile))
                LoadProject(_currentProjectFile);
        }

        private void LoadProject(string fileName)
        {
            string? previousProfile = cmbProfiles.SelectedItem?.ToString();

            try
            {
                string fullPath = Path.GetFullPath(fileName);
                _currentProject = CmplParser.LoadFile(fullPath);
                _currentProjectFile = fullPath;
                Text = $"Cmpl Builder - {_currentProject.ProjectName}";

                cmbProfiles.Items.Clear();
                foreach (var profile in _currentProject.Profiles)
                {
                    cmbProfiles.Items.Add(profile.Name ?? "<unnamed>");
                }

                if (cmbProfiles.Items.Count > 0)
                {
                    int restoredIndex = previousProfile != null
                        ? cmbProfiles.Items.IndexOf(previousProfile)
                        : -1;
                    cmbProfiles.SelectedIndex = restoredIndex >= 0 ? restoredIndex : 0;
                }

                _recentStore.Record(fullPath);
                RefreshRecentMenu();

                SetStatus($"Loaded '{_currentProject.ProjectName}' ({_currentProject.Profiles.Count} profile(s))");
                Log($"Project '{_currentProject.ProjectName}' loaded from {fullPath} ({_currentProject.Profiles.Count} profile(s))");
            }
            catch (Exception ex)
            {
                _currentProject = null;
                cmbProfiles.Items.Clear();
                SetStatus("Failed to load project");
                Log($"[ERROR] Error loading project: {ex.Message}");
            }
            finally
            {
                UpdateActionStates();
            }
        }

        private void RefreshRecentMenu()
        {
            mnuRecent.DropDownItems.Clear();
            var recent = _recentStore.Load();

            if (recent.Count == 0)
            {
                var emptyItem = new ToolStripMenuItem("(No recent projects)") { Enabled = false };
                mnuRecent.DropDownItems.Add(emptyItem);
                return;
            }

            foreach (var path in recent)
            {
                string captured = path;
                var item = new ToolStripMenuItem(captured);
                item.Click += (_, _) =>
                {
                    if (!File.Exists(captured))
                    {
                        Log($"[ERROR] Recent file no longer exists: {captured}");
                        SetStatus("Recent project not found");
                        return;
                    }
                    LoadProject(captured);
                };
                mnuRecent.DropDownItems.Add(item);
            }

            mnuRecent.DropDownItems.Add(new ToolStripSeparator());
            var clearItem = new ToolStripMenuItem("Clear Recent Projects");
            clearItem.Click += (_, _) =>
            {
                _recentStore.Clear();
                RefreshRecentMenu();
            };
            mnuRecent.DropDownItems.Add(clearItem);
        }

        private CmplProfile? GetSelectedProfile()
        {
            if (_currentProject == null || cmbProfiles.SelectedIndex == -1)
                return null;

            string? selectedName = cmbProfiles.SelectedItem?.ToString();
            return _currentProject.Profiles.Find(p => p.Name == selectedName);
        }

        private void btnDryRun_Click(object? sender, EventArgs e)
        {
            var selectedProfile = GetSelectedProfile();
            if (_currentProject == null || selectedProfile == null || _isBusy)
                return;

            txtOutput.Clear();
            try
            {
                var executionOrder = CmplParser.ResolveExecutionOrder(_currentProject, [selectedProfile]);
                Log($"--- Dry Run: {_currentProject.ProjectName} [{selectedProfile.Name}] ---");

                foreach (var profile in executionOrder)
                {
                    if (executionOrder.Count > 1)
                        Log($"\n[Profile: {profile.Name}]");

                    foreach (var task in CommandGenerator.GenerateTasks(_currentProject, profile))
                        Log($"> {task}");
                }

                SetStatus($"Dry run complete ({executionOrder.Count} profile(s))");
                lblElapsed.Text = "Elapsed: 0.00s";
            }
            catch (Exception ex)
            {
                SetStatus("Dry run failed");
                Log($"[ERROR] {ex.Message}");
            }
        }

        private async void btnBuild_Click(object? sender, EventArgs e)
        {
            var selectedProfile = GetSelectedProfile();
            if (_currentProject == null || selectedProfile == null || _isBusy)
                return;

            await ExecuteOperationAsync(
                operationLabel: "Building",
                profile: selectedProfile,
                runAsync: async (runner, token) =>
                {
                    var executionOrder = CmplParser.ResolveExecutionOrder(_currentProject, [selectedProfile]);
                    foreach (var profile in executionOrder)
                    {
                        Log($"--- Starting Build Profile: {profile.Name} ---");
                        int exitCode = await runner.RunAsync(_currentProject, profile, token);
                        if (exitCode != 0)
                            return exitCode;
                    }
                    return 0;
                });
        }

        private async void btnClean_Click(object? sender, EventArgs e)
        {
            var selectedProfile = GetSelectedProfile();
            if (_currentProject == null || selectedProfile == null || _isBusy)
                return;

            await ExecuteOperationAsync(
                operationLabel: "Cleaning",
                profile: selectedProfile,
                runAsync: async (runner, token) =>
                {
                    Log($"--- Cleaning Profile: {selectedProfile.Name} ---");
                    return await runner.CleanAsync(_currentProject, selectedProfile, token);
                });
        }

        private async Task ExecuteOperationAsync(
            string operationLabel,
            CmplProfile profile,
            Func<BuildRunner, CancellationToken, Task<int>> runAsync)
        {
            _isBusy = true;
            UpdateActionStates();
            txtOutput.Clear();

            var runner = new BuildRunner();
            runner.OutputReceived += Log;
            runner.ErrorReceived += Log;

            _buildCts = new CancellationTokenSource();
            _operationStopwatch.Restart();
            elapsedTimer.Start();
            SetStatus($"{operationLabel} {profile.Name}...");

            try
            {
                int exitCode = await runAsync(runner, _buildCts.Token);
                _operationStopwatch.Stop();
                string elapsed = CliRunner.FormatElapsed(_operationStopwatch.Elapsed);
                lblElapsed.Text = $"Elapsed: {elapsed}";

                if (exitCode == 0)
                {
                    SetStatus($"Succeeded ({elapsed})");
                    Log($"\n--- Completed successfully in {elapsed} ---");
                }
                else
                {
                    SetStatus($"Failed (exit code {exitCode})");
                    Log($"\n[ERROR] Failed with exit code {exitCode} after {elapsed}.");
                }
            }
            catch (OperationCanceledException)
            {
                _operationStopwatch.Stop();
                string elapsed = CliRunner.FormatElapsed(_operationStopwatch.Elapsed);
                lblElapsed.Text = $"Elapsed: {elapsed}";
                SetStatus("Cancelled");
                Log($"\n--- Cancelled after {elapsed} ---");
            }
            catch (Exception ex)
            {
                _operationStopwatch.Stop();
                string elapsed = CliRunner.FormatElapsed(_operationStopwatch.Elapsed);
                lblElapsed.Text = $"Elapsed: {elapsed}";
                SetStatus("Failed");
                Log($"\n[ERROR] {ex.Message}");
            }
            finally
            {
                elapsedTimer.Stop();
                _buildCts.Dispose();
                _buildCts = null;
                _isBusy = false;
                UpdateActionStates();
            }
        }

        private void btnCancel_Click(object? sender, EventArgs e)
        {
            _buildCts?.Cancel();
        }

        private void elapsedTimer_Tick(object? sender, EventArgs e)
        {
            lblElapsed.Text = $"Elapsed: {CliRunner.FormatElapsed(_operationStopwatch.Elapsed)}";
        }

        private void chkAutoScroll_CheckedChanged(object? sender, EventArgs e)
        {
            if (mnuAutoScroll.Checked != chkAutoScroll.Checked)
                mnuAutoScroll.Checked = chkAutoScroll.Checked;
        }

        private void mnuAutoScroll_CheckedChanged(object? sender, EventArgs e)
        {
            if (chkAutoScroll.Checked != mnuAutoScroll.Checked)
                chkAutoScroll.Checked = mnuAutoScroll.Checked;
        }

        private void Form1_DragEnter(object? sender, DragEventArgs e)
        {
            if (!_isBusy && e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Any(f => f.EndsWith(".cmpl", StringComparison.OrdinalIgnoreCase)))
                {
                    e.Effect = DragDropEffects.Copy;
                    return;
                }
            }
            e.Effect = DragDropEffects.None;
        }

        private void Form1_DragDrop(object? sender, DragEventArgs e)
        {
            if (_isBusy || e.Data?.GetData(DataFormats.FileDrop) is not string[] files)
                return;

            string? cmplFile = files.FirstOrDefault(f => f.EndsWith(".cmpl", StringComparison.OrdinalIgnoreCase));
            if (cmplFile != null)
                LoadProject(cmplFile);
        }

        private void Form1_FormClosing(object? sender, FormClosingEventArgs e)
        {
            _buildCts?.Cancel();
        }

        private void UpdateActionStates()
        {
            bool hasProject = _currentProject != null && cmbProfiles.Items.Count > 0;
            bool canRun = hasProject && !_isBusy;

            btnLoad.Enabled = !_isBusy;
            mnuOpen.Enabled = !_isBusy;
            cmbProfiles.Enabled = hasProject && !_isBusy;

            btnReload.Enabled = !string.IsNullOrEmpty(_currentProjectFile) && !_isBusy;
            mnuReload.Enabled = btnReload.Enabled;

            btnBuild.Enabled = canRun;
            mnuRunBuild.Enabled = canRun;
            btnDryRun.Enabled = canRun;
            mnuDryRun.Enabled = canRun;
            btnClean.Enabled = canRun;
            mnuClean.Enabled = canRun;

            btnCancel.Enabled = _isBusy;
            mnuCancel.Enabled = _isBusy;
        }

        private void SetStatus(string text)
        {
            if (InvokeRequired)
            {
                BeginInvoke(() => lblStatus.Text = text);
            }
            else
            {
                lblStatus.Text = text;
            }
        }

        private void Log(string message)
        {
            if (IsDisposed)
                return;

            if (txtOutput.InvokeRequired)
            {
                try
                {
                    txtOutput.BeginInvoke(() => AppendOutputLine(message));
                }
                catch (ObjectDisposedException)
                {
                    // Form closed while output was arriving.
                }
            }
            else
            {
                AppendOutputLine(message);
            }
        }

        private void AppendOutputLine(string message)
        {
            string line = message + Environment.NewLine;
            if (chkAutoScroll.Checked)
            {
                txtOutput.AppendText(line);
                return;
            }

            // Preserve the user's current scroll offset and selection when auto-scroll is disabled.
            int firstVisibleLine = (int)SendMessage(txtOutput.Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
            int selStart = txtOutput.SelectionStart;
            int selLength = txtOutput.SelectionLength;

            SendMessage(txtOutput.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                txtOutput.AppendText(line);
                txtOutput.Select(selStart, selLength);

                int newFirstVisible = (int)SendMessage(txtOutput.Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
                int delta = firstVisibleLine - newFirstVisible;
                if (delta != 0)
                    SendMessage(txtOutput.Handle, EM_LINESCROLL, IntPtr.Zero, (IntPtr)delta);
            }
            finally
            {
                SendMessage(txtOutput.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                txtOutput.Invalidate();
            }
        }
    }
}
