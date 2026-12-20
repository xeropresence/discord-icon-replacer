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

internal static class CommandLine
{
    internal static int Run(string[] args)
    {
        try
        {
            string command = args[0];
            if (command.Equals("--detect", StringComparison.OrdinalIgnoreCase) && args.Length == 1)
            {
                string? executable = DiscordPtbLocator.FindExecutable();
                if (executable is null)
                {
                    Console.Error.WriteLine("Discord PTB was not found under LocalAppData.");
                    return 1;
                }

                Console.WriteLine(executable);
                return 0;
            }

            if (command.Equals("--inspect", StringComparison.OrdinalIgnoreCase) && args.Length == 2)
            {
                PeIconInfo info = PeIconEditor.Inspect(args[1]);
                Console.WriteLine(
                    $"Group icon resources: {info.GroupResourceCount}; icon images: {info.IconResourceCount}");
                return 0;
            }
            if (command.Equals("--list-icons", StringComparison.OrdinalIgnoreCase) && args.Length == 1)
            {
                foreach (BundledIcon icon in BundledIcons.All)
                {
                    Console.WriteLine(icon);
                }

                return 0;
            }
            if (command.Equals("--kill", StringComparison.OrdinalIgnoreCase) && args.Length == 2)
            {
                ProcessTerminationResult result = DiscordProcessManager.Terminate(
                    args[1],
                    TimeSpan.FromSeconds(5));
                Console.WriteLine(
                    $"Matched {result.FoundCount}; terminated {result.TerminatedCount}; remaining {result.RemainingCount}");
                foreach (string failure in result.Failures)
                {
                    Console.Error.WriteLine(failure);
                }

                return result.RemainingCount == 0 ? 0 : 1;
            }



            bool isCustomReplace = command.Equals("--replace", StringComparison.OrdinalIgnoreCase);
            bool isBundledReplace = command.Equals("--replace-bundled", StringComparison.OrdinalIgnoreCase);
            if ((isCustomReplace || isBundledReplace)
                && (args.Length == 3
                    || (args.Length == 4
                        && args[3].Equals("--no-backup", StringComparison.OrdinalIgnoreCase))))
            {
                IconFile icon;
                if (isBundledReplace)
                {
                    BundledIcon bundled = BundledIcons.All.FirstOrDefault(candidate =>
                            candidate.Name.Equals(args[2], StringComparison.OrdinalIgnoreCase)
                            || candidate.ToString().Equals(args[2], StringComparison.OrdinalIgnoreCase))
                        ?? throw new ArgumentException($"No bundled icon is named '{args[2]}'.");
                    icon = bundled.Load();
                }
                else
                {
                    icon = IconFile.Load(args[2]);
                }

                bool updateAppIcons = DiscordPtbLocator.FindAppIconFiles(args[1]).Count > 0;
                DiscordIconReplacementResult result = DiscordIconInstaller.Replace(
                    args[1],
                    icon,
                    createBackup: args.Length == 3,
                    updateAppIcons);
                foreach (IconReplacementResult executable in result.Executables)
                {
                    Console.WriteLine(
                        $"Replaced {executable.ImageCount} icon images in {executable.ExecutablePath}");
                }
                foreach (string appIconPath in result.AppIconPaths)
                {
                    Console.WriteLine($"Updated Discord taskbar/tray icon: {appIconPath}");
                }
                Console.WriteLine(
                    $"Updated Discord runtime tray state images: {result.TrayIconPaths.Count}");
                foreach (IconReplacementResult executable in result.Executables)
                {
                    if (executable.BackupPath is not null)
                    {
                        Console.WriteLine(
                            executable.BackupCreated
                                ? $"Backup created: {executable.BackupPath}"
                                : $"Existing backup preserved: {executable.BackupPath}");
                    }
                }

                return 0;
            }

            if (command.Equals("--restore", StringComparison.OrdinalIgnoreCase) && args.Length == 2)
            {
                DiscordIconRestoreResult restored = DiscordIconInstaller.Restore(args[1]);
                foreach (string executablePath in restored.ExecutablePaths)
                {
                    Console.WriteLine($"Restored: {executablePath}");
                }
                Console.WriteLine($"Restored Discord app.ico files: {restored.AppIconFileCount}");
                Console.WriteLine($"Restored Discord runtime tray images: {restored.TrayIconFileCount}");
                return 0;
            }

            PrintUsage();
            return 2;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine("Usage:");
        Console.Error.WriteLine("  DiscordPtbIconReplacer --detect");
        Console.Error.WriteLine("  DiscordPtbIconReplacer --inspect <application.exe>");
        Console.Error.WriteLine("  DiscordPtbIconReplacer --list-icons");
        Console.Error.WriteLine("  DiscordPtbIconReplacer --kill <DiscordPTB.exe>");
        Console.Error.WriteLine("  DiscordPtbIconReplacer --replace <application.exe> <icon.ico> [--no-backup]");
        Console.Error.WriteLine("  DiscordPtbIconReplacer --replace-bundled <application.exe> <name> [--no-backup]");
        Console.Error.WriteLine("  DiscordPtbIconReplacer --restore <application.exe>");
    }
}
