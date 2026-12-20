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

internal static class DiscordPtbLocator
{
    internal static string? FindExecutable()
    {
        string root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DiscordPTB");

        if (!Directory.Exists(root))
        {
            return null;
        }

        return Directory.EnumerateDirectories(root, "app-*", SearchOption.TopDirectoryOnly)
            .Select(path => new
            {
                Path = Path.Combine(path, "DiscordPTB.exe"),
                Version = ParseVersion(Path.GetFileName(path))
            })
            .Where(candidate => candidate.Version is not null && File.Exists(candidate.Path))
            .OrderByDescending(candidate => candidate.Version)
            .Select(candidate => candidate.Path)
            .FirstOrDefault();
    }

    internal static string? FindDefaultIcon()
    {
        string path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DiscordPTB",
            "app.ico");

        return File.Exists(path) ? path : null;
    }
    internal static IReadOnlyList<string> FindAppIconFiles(string executablePath)
    {
        string? rootDirectory = FindInstallRoot(executablePath);
        if (rootDirectory is null)
        {
            return [];
        }

        return
        [
            Path.Combine(rootDirectory, "app.ico"),
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executablePath))!, "app.ico")
        ];
    }

    // The install-root DiscordPTB.exe launcher targeted by Discord's Start menu shortcut.
    // Older Squirrel-only installs launch through Update.exe and have none.
    internal static string? FindLauncher(string executablePath)
    {
        string? rootDirectory = FindInstallRoot(executablePath);
        if (rootDirectory is null)
        {
            return null;
        }

        string launcher = Path.Combine(rootDirectory, "DiscordPTB.exe");
        return File.Exists(launcher) ? launcher : null;
    }
    internal static IReadOnlyList<string> FindTrayIconFiles(string executablePath)
    {
        if (FindAppIconFiles(executablePath).Count == 0)
        {
            return [];
        }

        string? versionDirectory = Path.GetDirectoryName(Path.GetFullPath(executablePath));
        string modulesDirectory = Path.Combine(versionDirectory!, "modules");
        if (!Directory.Exists(modulesDirectory))
        {
            return [];
        }

        return Directory
            .EnumerateDirectories(
                modulesDirectory,
                "discord_desktop_core-*",
                SearchOption.TopDirectoryOnly)
            .Select(module => Path.Combine(
                module,
                "discord_desktop_core",
                "app",
                "images",
                "systemtray",
                "win32"))
            .Where(Directory.Exists)
            .SelectMany(directory => Directory.EnumerateFiles(
                directory,
                "tray*.png",
                SearchOption.TopDirectoryOnly))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }


    private static string? FindInstallRoot(string executablePath)
    {
        string target = Path.GetFullPath(executablePath);
        if (!Path.GetFileName(target).Equals("DiscordPTB.exe", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string? versionDirectory = Path.GetDirectoryName(target);
        string? rootDirectory = versionDirectory is null
            ? null
            : Directory.GetParent(versionDirectory)?.FullName;
        if (versionDirectory is null
            || rootDirectory is null
            || ParseVersion(Path.GetFileName(versionDirectory)) is null
            || !Path.GetFileName(rootDirectory).Equals("DiscordPTB", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return rootDirectory;
    }

    private static Version? ParseVersion(string directoryName)
    {
        const string Prefix = "app-";
        return directoryName.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
            && Version.TryParse(directoryName.AsSpan(Prefix.Length), out Version? version)
                ? version
                : null;
    }
}
