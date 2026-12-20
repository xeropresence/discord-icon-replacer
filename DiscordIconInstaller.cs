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

namespace DiscordPtbIconReplacer;

internal static class DiscordIconInstaller
{
    internal static DiscordIconReplacementResult Replace(
        string executablePath,
        IconFile icon,
        bool createBackup,
        bool updateAppIcons)
    {
        ArgumentNullException.ThrowIfNull(icon);
        string target = Path.GetFullPath(executablePath);
        IReadOnlyList<string> appIconPaths = updateAppIcons
            ? DiscordPtbLocator.FindAppIconFiles(target)
            : [];
        if (updateAppIcons && appIconPaths.Count == 0)
        {
            throw new InvalidOperationException(
                "Discord icon files can only be updated for a recognized Discord PTB installation.");
        }
        IReadOnlyList<GeneratedTrayIcon> trayIcons = updateAppIcons
            ? DiscordTrayIconRenderer.Render(target, icon)
            : [];
        string? launcherPath = updateAppIcons ? DiscordPtbLocator.FindLauncher(target) : null;

        string[] companionPaths =
        [
            .. appIconPaths,
            .. trayIcons.Select(trayIcon => trayIcon.Path)
        ];
        string[] executablePaths = launcherPath is null ? [target] : [target, launcherPath];
        string[] affectedPaths = [.. executablePaths, .. companionPaths];
        List<FileSnapshot> snapshots = CaptureSnapshots(affectedPaths);
        var newlyCreatedBackups = new List<string>();
        bool succeeded = false;

        try
        {
            foreach (string companionPath in companionPaths)
            {
                if (createBackup && File.Exists(companionPath))
                {
                    string backupPath = PeIconEditor.GetBackupPath(companionPath);
                    if (!File.Exists(backupPath))
                    {
                        File.Copy(companionPath, backupPath, overwrite: false);
                        newlyCreatedBackups.Add(backupPath);
                    }
                }
            }

            var executableResults = new List<IconReplacementResult>(executablePaths.Length);
            foreach (string path in executablePaths)
            {
                IconReplacementResult executableResult = PeIconEditor.ReplaceIcon(
                    path,
                    icon,
                    createBackup);
                executableResults.Add(executableResult);
                if (executableResult.BackupCreated && executableResult.BackupPath is not null)
                {
                    newlyCreatedBackups.Add(executableResult.BackupPath);
                }
            }

            foreach (string appIconPath in appIconPaths)
            {
                AtomicWrite(appIconPath, icon.RawData);
                byte[] written = File.ReadAllBytes(appIconPath);
                if (!written.AsSpan().SequenceEqual(icon.RawData))
                {
                    throw new IOException($"The Discord icon file was not written correctly: {appIconPath}");
                }
            }

            foreach (GeneratedTrayIcon trayIcon in trayIcons)
            {
                AtomicWrite(trayIcon.Path, trayIcon.Data);
                byte[] written = File.ReadAllBytes(trayIcon.Path);
                if (!written.AsSpan().SequenceEqual(trayIcon.Data))
                {
                    throw new IOException($"The Discord tray image was not written correctly: {trayIcon.Path}");
                }
            }

            NotifyShell();
            succeeded = true;
            return new DiscordIconReplacementResult(
                executableResults,
                appIconPaths.ToArray(),
                trayIcons.Select(trayIcon => trayIcon.Path).ToArray());
        }
        catch (Exception failure)
        {
            Exception? recoveryFailure = RestoreSnapshots(snapshots);
            foreach (string backup in newlyCreatedBackups)
            {
                TryDelete(backup);
            }

            if (recoveryFailure is not null)
            {
                throw new IOException(
                    "Icon replacement failed and at least one affected file could not be recovered. Transaction snapshots were preserved beside the affected files.",
                    new AggregateException(failure, recoveryFailure));
            }

            throw;
        }
        finally
        {
            if (succeeded)
            {
                DeleteSnapshots(snapshots);
            }
        }
    }

    internal static DiscordIconRestoreResult Restore(string executablePath)
    {
        string target = Path.GetFullPath(executablePath);
        IReadOnlyList<string> appIconPaths = DiscordPtbLocator.FindAppIconFiles(target);
        IReadOnlyList<string> trayIconPaths = DiscordPtbLocator.FindTrayIconFiles(target);
        string? launcherPath = DiscordPtbLocator.FindLauncher(target);
        string[] executablePaths = launcherPath is null ? [target] : [target, launcherPath];
        string[] candidates = [.. executablePaths, .. appIconPaths, .. trayIconPaths];
        string[] restoreTargets = candidates
            .Where(path => File.Exists(PeIconEditor.GetBackupPath(path)))
            .ToArray();
        if (restoreTargets.Length == 0)
        {
            throw new FileNotFoundException("No executable, Discord app icon, or tray icon backups were found.");
        }

        List<FileSnapshot> snapshots = CaptureSnapshots(restoreTargets);
        bool succeeded = false;
        try
        {
            foreach (string restoreTarget in restoreTargets)
            {
                if (executablePaths.Contains(restoreTarget, StringComparer.OrdinalIgnoreCase))
                {
                    _ = PeIconEditor.RestoreBackup(restoreTarget);
                }
                else
                {
                    byte[] original = File.ReadAllBytes(PeIconEditor.GetBackupPath(restoreTarget));
                    AtomicWrite(restoreTarget, original);
                }
            }

            NotifyShell();
            succeeded = true;
            return new DiscordIconRestoreResult(
                restoreTargets.Where(path =>
                    executablePaths.Contains(path, StringComparer.OrdinalIgnoreCase)).ToArray(),
                restoreTargets.Count(path =>
                    appIconPaths.Contains(path, StringComparer.OrdinalIgnoreCase)),
                restoreTargets.Count(path =>
                    trayIconPaths.Contains(path, StringComparer.OrdinalIgnoreCase)));
        }
        catch (Exception failure)
        {
            Exception? recoveryFailure = RestoreSnapshots(snapshots);
            if (recoveryFailure is not null)
            {
                throw new IOException(
                    "Backup restoration failed and at least one current file could not be recovered. Transaction snapshots were preserved beside the affected files.",
                    new AggregateException(failure, recoveryFailure));
            }

            throw;
        }
        finally
        {
            if (succeeded)
            {
                DeleteSnapshots(snapshots);
            }
        }
    }

    private static List<FileSnapshot> CaptureSnapshots(IEnumerable<string> paths)
    {
        var snapshots = new List<FileSnapshot>();
        try
        {
            foreach (string rawPath in paths.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string path = Path.GetFullPath(rawPath);
                bool existed = File.Exists(path);
                string? snapshotPath = null;
                if (existed)
                {
                    string directory = Path.GetDirectoryName(path)
                        ?? throw new InvalidOperationException($"The file has no containing directory: {path}");
                    snapshotPath = Path.Combine(
                        directory,
                        $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.transaction-backup");
                    File.Copy(path, snapshotPath, overwrite: false);
                }

                snapshots.Add(new FileSnapshot(path, snapshotPath, existed));
            }

            return snapshots;
        }
        catch
        {
            DeleteSnapshots(snapshots);
            throw;
        }
    }

    private static Exception? RestoreSnapshots(List<FileSnapshot> snapshots)
    {
        var failures = new List<Exception>();
        for (int index = snapshots.Count - 1; index >= 0; index--)
        {
            FileSnapshot snapshot = snapshots[index];
            try
            {
                if (!snapshot.Existed)
                {
                    TryDelete(snapshot.TargetPath);
                    continue;
                }

                if (snapshot.SnapshotPath is null || !File.Exists(snapshot.SnapshotPath))
                {
                    throw new FileNotFoundException(
                        "A transaction snapshot is missing.",
                        snapshot.SnapshotPath);
                }

                if (File.Exists(snapshot.TargetPath))
                {
                    File.Replace(
                        snapshot.SnapshotPath,
                        snapshot.TargetPath,
                        destinationBackupFileName: null,
                        ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(snapshot.SnapshotPath, snapshot.TargetPath);
                }
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        DeleteSnapshots(snapshots.Where(snapshot =>
            snapshot.SnapshotPath is null || !File.Exists(snapshot.SnapshotPath)));
        return failures.Count switch
        {
            0 => null,
            1 => failures[0],
            _ => new AggregateException(failures)
        };
    }

    private static void DeleteSnapshots(IEnumerable<FileSnapshot> snapshots)
    {
        foreach (FileSnapshot snapshot in snapshots)
        {
            if (snapshot.SnapshotPath is not null)
            {
                TryDelete(snapshot.SnapshotPath);
            }
        }
    }

    private static void AtomicWrite(string targetPath, byte[] data)
    {
        string target = Path.GetFullPath(targetPath);
        string directory = Path.GetDirectoryName(target)
            ?? throw new InvalidOperationException($"The file has no containing directory: {target}");
        Directory.CreateDirectory(directory);
        string extension = Path.GetExtension(target);
        string working = Path.Combine(
            directory,
            $".{Path.GetFileName(target)}.{Guid.NewGuid():N}.tmp{extension}");

        try
        {
            File.WriteAllBytes(working, data);
            ValidateImageFile(working);
            if (File.Exists(target))
            {
                File.Replace(
                    working,
                    target,
                    destinationBackupFileName: null,
                    ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(working, target);
            }
        }
        finally
        {
            TryDelete(working);
        }
    }
    private static void ValidateImageFile(string path)
    {
        if (Path.GetExtension(path).Equals(".ico", StringComparison.OrdinalIgnoreCase))
        {
            _ = IconFile.Load(path);
            return;
        }

        using Image image = Image.FromFile(path, useEmbeddedColorManagement: false);
        if (image.Width == 0 || image.Height == 0)
        {
            throw new InvalidDataException($"The generated image has invalid dimensions: {path}");
        }
    }


    private static void NotifyShell()
    {
        NativeMethods.SHChangeNotify(
            0x08000000,
            0,
            nint.Zero,
            nint.Zero);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Keep the primary operation result; transaction files remain identifiable.
        }
    }

    private sealed record FileSnapshot(
        string TargetPath,
        string? SnapshotPath,
        bool Existed);
}

// Executables: the selected DiscordPTB.exe first, then the install-root launcher when present.
internal sealed record DiscordIconReplacementResult(
    IReadOnlyList<IconReplacementResult> Executables,
    IReadOnlyList<string> AppIconPaths,
    IReadOnlyList<string> TrayIconPaths);

internal readonly record struct DiscordIconRestoreResult(
    IReadOnlyList<string> ExecutablePaths,
    int AppIconFileCount,
    int TrayIconFileCount);
