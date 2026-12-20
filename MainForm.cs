// Discord PTB Icon Replacer - replaces the icon resources embedded in Discord PTB.
// Copyright (C) 2026 xeropresence
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System.Drawing;

namespace DiscordPtbIconReplacer;

internal sealed class MainForm : Form
{
    private const string IconSourceUrl =
        "https://github.com/Ezzud/Discord-Icon-Changer/tree/5edd94ef3a59af0f67a8df778aab1fe2a8239765/src/assets/icons";

    private readonly TextBox _executablePath = new() { Dock = DockStyle.Fill };
    private readonly TextBox _customIconPath = new() { Dock = DockStyle.Fill, Enabled = false };
    private readonly ImageList _galleryImages = new()
    {
        ImageSize = new Size(64, 64),
        ColorDepth = ColorDepth.Depth32Bit,
        TransparentColor = Color.Transparent
    };
    private readonly ListView _iconGallery = new()
    {
        Dock = DockStyle.Fill,
        View = View.LargeIcon,
        MultiSelect = false,
        HideSelection = false,
        AutoArrange = true,
        ShowItemToolTips = true,
        BorderStyle = BorderStyle.FixedSingle
    };
    private readonly CheckBox _createBackup = new()
    {
        Text = "Keep original backups for every changed file",
        Checked = true,
        AutoSize = true
    };
    private readonly CheckBox _updateDiscordIcons = new()
    {
        Text = "Also update the launcher, app.ico files, and all live tray states",
        Checked = true,
        AutoSize = true
    };
    private readonly Button _browseExecutableButton = new() { Text = "Browse…", AutoSize = true };
    private readonly Button _browseCustomButton = new() { Text = "Browse…", AutoSize = true };
    private readonly LinkLabel _sourceLink = new() { Text = "Icon source", AutoSize = true };
    private readonly Button _killDiscordButton = new()
    {
        Text = "Kill Discord PTB",
        AutoSize = true,
        Padding = new Padding(10, 4, 10, 4)
    };
    private readonly Button _replaceButton = new()
    {
        Text = "Replace icon",
        AutoSize = true,
        Padding = new Padding(10, 4, 10, 4)
    };
    private readonly Button _restoreButton = new()
    {
        Text = "Restore backups",
        AutoSize = true,
        Padding = new Padding(10, 4, 10, 4)
    };
    private readonly Button _killPatchRestartButton = new()
    {
        Text = "Kill, patch, and restart",
        AutoSize = true,
        Padding = new Padding(10, 4, 10, 4)
    };
    private readonly Label _status = new()
    {
        Dock = DockStyle.Fill,
        AutoEllipsis = true,
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(10),
        BorderStyle = BorderStyle.FixedSingle
    };

    private bool _useCustomIcon;
    private bool _busy;

    internal MainForm()
    {
        Text = "Discord PTB Icon Replacer";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(820, 650);
        ClientSize = new Size(1000, 760);
        Font = new Font("Segoe UI", 9F);

        _iconGallery.LargeImageList = _galleryImages;
        Controls.Add(BuildLayout());
        PopulateGallery();

        _executablePath.TextChanged += (_, _) => RefreshActions();
        _customIconPath.TextChanged += (_, _) => RefreshActions();
        _iconGallery.SelectedIndexChanged += (_, _) => GallerySelectionChanged();
        _updateDiscordIcons.CheckedChanged += (_, _) => RefreshActions();
        _browseExecutableButton.Click += (_, _) => BrowseForExecutable();
        _browseCustomButton.Click += (_, _) => BrowseForCustomIcon();
        _sourceLink.LinkClicked += (_, _) => OpenIconSource();
        _killDiscordButton.Click += async (_, _) => await KillDiscordAsync();
        _replaceButton.Click += async (_, _) => await ReplaceIconAsync();
        _restoreButton.Click += async (_, _) => await RestoreBackupsAsync();
        _killPatchRestartButton.Click += async (_, _) => await KillPatchRestartAsync();
        FormClosed += (_, _) => _galleryImages.Dispose();

        string? executable = DiscordPtbLocator.FindExecutable();
        _executablePath.Text = executable ?? string.Empty;
        _customIconPath.Text = DiscordPtbLocator.FindDefaultIcon() ?? string.Empty;
        SelectBundledIcon("Sakura");
        _status.Text = executable is null
            ? "Discord PTB was not detected. Select DiscordPTB.exe manually."
            : $"Discord PTB detected. Choose one of {BundledIcons.All.Count} visible icon styles.";
        RefreshActions();
    }

    private Control BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24),
            ColumnCount = 1,
            RowCount = 7
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));

        root.Controls.Add(new Label
        {
            Text = "Replace every Discord PTB icon",
            AutoSize = true,
            Font = new Font(Font.FontFamily, 17F, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 8)
        });
        root.Controls.Add(new Label
        {
            Text = "Updates DiscordPTB.exe, the launcher behind its Start menu shortcut, both app.ico files, and every Windows tray-state PNG used by Discord Desktop Core. Discord PTB must be stopped while files are changed.",
            AutoSize = true,
            MaximumSize = new Size(920, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 0, 0, 18)
        });
        root.Controls.Add(BuildPickerRow(
            "Executable",
            _executablePath,
            _browseExecutableButton));
        root.Controls.Add(BuildGalleryPanel());
        root.Controls.Add(BuildPickerRow(
            "Custom .ico",
            _customIconPath,
            _browseCustomButton));
        root.Controls.Add(BuildActionPanel());
        root.Controls.Add(_status);
        return root;
    }

    private Control BuildGalleryPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(105, 6, 0, 12)
        };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var heading = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 6)
        };
        heading.Controls.Add(new Label
        {
            Text = "Built-in icon gallery — click an image to select it",
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 3, 14, 0)
        });
        heading.Controls.Add(_sourceLink);

        panel.Controls.Add(heading);
        panel.Controls.Add(_iconGallery);
        return panel;
    }

    private static Control BuildPickerRow(string label, Control input, Button button)
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 3,
            Margin = new Padding(0, 0, 0, 10)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));
        row.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 7, 8, 0)
        });
        row.Controls.Add(input);
        button.Anchor = AnchorStyles.Right;
        button.Margin = new Padding(8, 0, 0, 0);
        row.Controls.Add(button);
        return row;
    }

    private Control BuildActionPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Margin = new Padding(0, 0, 0, 12)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var options = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Dock = DockStyle.Left
        };
        options.Controls.Add(_updateDiscordIcons);
        options.Controls.Add(_createBackup);
        panel.Controls.Add(options);

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Dock = DockStyle.Right
        };
        buttons.Controls.Add(_killPatchRestartButton);
        buttons.Controls.Add(_replaceButton);
        buttons.Controls.Add(_restoreButton);
        buttons.Controls.Add(_killDiscordButton);
        panel.Controls.Add(buttons);
        return panel;
    }

    private void PopulateGallery()
    {
        _iconGallery.BeginUpdate();
        try
        {
            foreach (BundledIcon bundled in BundledIcons.All)
            {
                IconFile icon = bundled.Load();
                _galleryImages.Images.Add(CreateThumbnail(icon));
                _iconGallery.Items.Add(new ListViewItem
                {
                    Text = bundled.ToString(),
                    ImageIndex = _galleryImages.Images.Count - 1,
                    Tag = bundled,
                    ToolTipText = bundled.ToString()
                });
            }
        }
        finally
        {
            _iconGallery.EndUpdate();
        }
    }

    private static Bitmap CreateThumbnail(IconFile icon)
    {
        using var stream = new MemoryStream(icon.RawData, writable: false);
        using var source = new Icon(stream, new Size(64, 64));
        return source.ToBitmap();
    }

    private void SelectBundledIcon(string name)
    {
        foreach (ListViewItem item in _iconGallery.Items)
        {
            if (item.Tag is BundledIcon bundled
                && bundled.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                item.Selected = true;
                item.Focused = true;
                item.EnsureVisible();
                return;
            }
        }

        if (_iconGallery.Items.Count > 0)
        {
            _iconGallery.Items[0].Selected = true;
        }
    }

    private void GallerySelectionChanged()
    {
        if (_iconGallery.SelectedItems.Count > 0)
        {
            _useCustomIcon = false;
            _customIconPath.Enabled = false;
            if (_iconGallery.SelectedItems[0].Tag is BundledIcon bundled)
            {
                _status.Text = $"Selected: {bundled}";
            }
        }

        RefreshActions();
    }

    private IconFile LoadSelectedIcon()
    {
        if (!_useCustomIcon
            && _iconGallery.SelectedItems.Count == 1
            && _iconGallery.SelectedItems[0].Tag is BundledIcon bundled)
        {
            return bundled.Load();
        }

        string customPath = _customIconPath.Text.Trim();
        if (!File.Exists(customPath))
        {
            throw new FileNotFoundException("Select an existing custom .ico file first.");
        }

        return IconFile.Load(customPath);
    }

    private void BrowseForExecutable()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Select DiscordPTB.exe",
            Filter = "Applications (*.exe)|*.exe|All files (*.*)|*.*",
            CheckFileExists = true,
            FileName = Path.GetFileName(_executablePath.Text)
        };
        SetInitialDirectory(dialog, _executablePath.Text);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _executablePath.Text = dialog.FileName;
        }
    }

    private void BrowseForCustomIcon()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Select a Windows icon",
            Filter = "Windows icons (*.ico)|*.ico",
            CheckFileExists = true,
            FileName = Path.GetFileName(_customIconPath.Text)
        };
        SetInitialDirectory(dialog, _customIconPath.Text);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _useCustomIcon = true;
            _iconGallery.SelectedIndices.Clear();
            _customIconPath.Enabled = true;
            _customIconPath.Text = dialog.FileName;
            _status.Text = $"Selected custom icon: {Path.GetFileName(dialog.FileName)}";
            RefreshActions();
        }
    }

    private static void SetInitialDirectory(FileDialog dialog, string currentPath)
    {
        try
        {
            string? directory = Path.GetDirectoryName(currentPath);
            if (directory is not null && Directory.Exists(directory))
            {
                dialog.InitialDirectory = directory;
            }
        }
        catch
        {
            // The user can still browse from the dialog's default directory.
        }
    }

    private void OpenIconSource()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = IconSourceUrl,
                UseShellExecute = true
            });
        }
        catch (Exception exception)
        {
            ShowError($"Could not open the icon source: {exception.Message}");
        }
    }

    private async Task KillDiscordAsync()
    {
        string executable = _executablePath.Text.Trim();
        if (!File.Exists(executable))
        {
            ShowError("Select an existing DiscordPTB.exe first.");
            return;
        }

        if (!DiscordProcessManager.IsRunning(executable))
        {
            _status.Text = "Discord PTB is not running.";
            return;
        }

        SetBusy(true, "Stopping Discord PTB…");
        try
        {
            await StopDiscordAsync(executable);
        }
        finally
        {
            SetBusy(false, _status.Text);
        }
    }

    private async Task ReplaceIconAsync()
    {
        ReplacementRequest? request = PrepareReplacement(killPatchRestart: false);
        if (request is null)
        {
            return;
        }

        SetBusy(true, "Rendering and replacing executable, app, and tray icons…");
        try
        {
            if (await ApplyReplacementAsync(request))
            {
                MessageBox.Show(
                    this,
                    "Every Discord PTB icon was replaced. Start Discord PTB to load the new notification-tray images.",
                    "Icons replaced",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }
        finally
        {
            SetBusy(false, _status.Text);
        }
    }

    private async Task KillPatchRestartAsync()
    {
        ReplacementRequest? request = PrepareReplacement(killPatchRestart: true);
        if (request is null)
        {
            return;
        }

        SetBusy(true, "Stopping Discord PTB…");
        try
        {
            if (!await StopDiscordAsync(request.Executable))
            {
                return;
            }

            _status.Text = "Rendering and replacing executable, app, and tray icons…";
            if (!await ApplyReplacementAsync(request))
            {
                _status.Text += " Discord PTB was left stopped.";
                return;
            }

            string replaced = _status.Text;
            try
            {
                DiscordProcessManager.Start(request.Executable);
                _status.Text = $"{replaced} Discord PTB started.";
            }
            catch (Exception exception)
            {
                ShowError($"The icons were replaced, but Discord PTB could not be started: {exception.Message}");
                _status.Text = $"{replaced} Discord PTB could not be started.";
            }
        }
        finally
        {
            SetBusy(false, _status.Text);
        }
    }

    // Reports its own failures; true when no matching Discord PTB process remains.
    private async Task<bool> StopDiscordAsync(string executable)
    {
        try
        {
            ProcessTerminationResult result = await Task.Run(() =>
                DiscordProcessManager.Terminate(executable, TimeSpan.FromSeconds(5)));
            if (result.RemainingCount != 0)
            {
                string details = result.Failures.Count == 0
                    ? string.Empty
                    : $"\r\n\r\n{string.Join("\r\n", result.Failures)}";
                ShowError($"{result.RemainingCount} Discord PTB processes could not be stopped.{details}");
                _status.Text = "Discord PTB is still running.";
                return false;
            }

            _status.Text = result.FoundCount == 0
                ? "Discord PTB was already stopped."
                : $"Stopped {result.TerminatedCount} Discord PTB processes.";
            return true;
        }
        catch (Exception exception)
        {
            ShowError(exception.Message);
            _status.Text = "Discord PTB could not be stopped.";
            return false;
        }
    }

    // Validates the inputs; Replace icon also asks for confirmation, Kill, patch, and restart never prompts.
    // Null when the replacement must not run.
    private ReplacementRequest? PrepareReplacement(bool killPatchRestart)
    {
        string executable = _executablePath.Text.Trim();
        if (!File.Exists(executable))
        {
            ShowError("Select an existing DiscordPTB.exe first.");
            return null;
        }

        IconFile icon;
        try
        {
            icon = LoadSelectedIcon();
        }
        catch (Exception exception)
        {
            ShowError(exception.Message);
            return null;
        }

        bool updateDiscordIcons = _updateDiscordIcons.Checked;
        if (updateDiscordIcons && DiscordPtbLocator.FindAppIconFiles(executable).Count == 0)
        {
            ShowError("The selected executable is not inside a recognized Discord PTB app-* directory.");
            return null;
        }

        if (killPatchRestart)
        {
            return new ReplacementRequest(executable, icon, _createBackup.Checked, updateDiscordIcons);
        }

        if (DiscordProcessManager.IsRunning(executable))
        {
            ShowError("Discord PTB is running. Use Kill Discord PTB first, or Kill, patch, and restart.");
            return null;
        }

        int trayImageCount = updateDiscordIcons
            ? DiscordPtbLocator.FindTrayIconFiles(executable).Count
            : 0;
        string launcherScope = updateDiscordIcons && DiscordPtbLocator.FindLauncher(executable) is not null
            ? "the install-root DiscordPTB.exe launcher, "
            : string.Empty;
        string scope = updateDiscordIcons
            ? $"\r\n\r\nThis will also replace {launcherScope}both app.ico files, and {trayImageCount} runtime tray-state images."
            : string.Empty;
        string backupText = _createBackup.Checked
            ? "\r\n\r\nOne original backup will be kept beside every changed file."
            : "\r\n\r\nNo permanent backups will be kept.";
        if (MessageBox.Show(
                this,
                "This modifies DiscordPTB.exe and invalidates the digital signature of every executable it changes. Discord updates may require the replacement to be repeated."
                    + scope
                    + backupText,
                "Replace every Discord icon?",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.OK)
        {
            return null;
        }

        return new ReplacementRequest(executable, icon, _createBackup.Checked, updateDiscordIcons);
    }

    // Reports its own failures; true when every icon was replaced and verified.
    private async Task<bool> ApplyReplacementAsync(ReplacementRequest request)
    {
        try
        {
            DiscordIconReplacementResult result = await Task.Run(() =>
                DiscordIconInstaller.Replace(
                    request.Executable,
                    request.Icon,
                    request.CreateBackup,
                    request.UpdateDiscordIcons));
            _status.Text =
                $"Replaced {result.Executables.Count} executables, "
                + $"{result.AppIconPaths.Count} app.ico files, and "
                + $"{result.TrayIconPaths.Count} runtime tray images.";
            return true;
        }
        catch (Exception exception)
        {
            ShowError(exception.Message);
            _status.Text = "No unverified icon replacement was left in place.";
            return false;
        }
    }

    private async Task RestoreBackupsAsync()
    {
        string executable = _executablePath.Text.Trim();
        BackupCounts backups = GetBackupCounts(executable);
        if (!File.Exists(executable) || backups.Total == 0)
        {
            ShowError("No executable, app.ico, or runtime tray backups were found.");
            return;
        }

        if (DiscordProcessManager.IsRunning(executable))
        {
            ShowError("Discord PTB is running. Use Kill Discord PTB before restoring backups.");
            return;
        }

        if (MessageBox.Show(
                this,
                $"Restore {backups.Total} available backups?\r\n\r\nExecutables: {backups.Executables}\r\napp.ico files: {backups.AppIcons}\r\nRuntime tray images: {backups.TrayImages}",
                "Restore original Discord icons?",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.OK)
        {
            return;
        }

        SetBusy(true, "Restoring executable, app, and runtime tray images…");
        try
        {
            DiscordIconRestoreResult restored = await Task.Run(() =>
                DiscordIconInstaller.Restore(executable));
            _status.Text =
                $"Restored {restored.ExecutablePaths.Count} executables, {restored.AppIconFileCount} app.ico files, "
                + $"and {restored.TrayIconFileCount} runtime tray images.";
            MessageBox.Show(
                this,
                "All available original Discord icon files were restored.",
                "Backups restored",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            ShowError(exception.Message);
            _status.Text = "The backups could not be restored.";
        }
        finally
        {
            SetBusy(false, _status.Text);
        }
    }

    private BackupCounts GetBackupCounts(string executable)
    {
        if (!File.Exists(executable))
        {
            return default;
        }

        string? launcher = DiscordPtbLocator.FindLauncher(executable);
        int executables = (File.Exists(PeIconEditor.GetBackupPath(executable)) ? 1 : 0)
            + (launcher is not null && File.Exists(PeIconEditor.GetBackupPath(launcher)) ? 1 : 0);
        int appIcons = DiscordPtbLocator.FindAppIconFiles(executable)
            .Count(path => File.Exists(PeIconEditor.GetBackupPath(path)));
        int trayImages = DiscordPtbLocator.FindTrayIconFiles(executable)
            .Count(path => File.Exists(PeIconEditor.GetBackupPath(path)));
        return new BackupCounts(executables, appIcons, trayImages);
    }

    private void RefreshActions()
    {
        if (_busy)
        {
            return;
        }

        string executable = _executablePath.Text.Trim();
        bool executableExists = File.Exists(executable);
        bool iconSelected = (!_useCustomIcon && _iconGallery.SelectedItems.Count == 1)
            || (_useCustomIcon && File.Exists(_customIconPath.Text.Trim()));
        bool isDiscordPtb = executableExists
            && Path.GetFileName(executable).Equals("DiscordPTB.exe", StringComparison.OrdinalIgnoreCase);
        _replaceButton.Enabled = executableExists && iconSelected;
        _killDiscordButton.Enabled = isDiscordPtb;
        _killPatchRestartButton.Enabled = isDiscordPtb && iconSelected;
        _restoreButton.Enabled = executableExists && GetBackupCounts(executable).Total > 0;
    }

    private void SetBusy(bool busy, string status)
    {
        _busy = busy;
        UseWaitCursor = busy;
        _executablePath.Enabled = !busy;
        _customIconPath.Enabled = !busy && _useCustomIcon;
        _iconGallery.Enabled = !busy;
        _createBackup.Enabled = !busy;
        _updateDiscordIcons.Enabled = !busy;
        _browseExecutableButton.Enabled = !busy;
        _browseCustomButton.Enabled = !busy;
        _sourceLink.Enabled = !busy;
        _killDiscordButton.Enabled = !busy;
        _killPatchRestartButton.Enabled = !busy;
        _replaceButton.Enabled = !busy;
        _restoreButton.Enabled = !busy;
        _status.Text = status;

        if (!busy)
        {
            RefreshActions();
        }
    }

    private void ShowError(string message)
    {
        MessageBox.Show(
            this,
            message,
            "Discord PTB Icon Replacer",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }

    private sealed record ReplacementRequest(
        string Executable,
        IconFile Icon,
        bool CreateBackup,
        bool UpdateDiscordIcons);

    private readonly record struct BackupCounts(
        int Executables,
        int AppIcons,
        int TrayImages)
    {
        internal int Total => Executables + AppIcons + TrayImages;
    }
}
