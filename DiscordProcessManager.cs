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

using System.Diagnostics;

namespace DiscordPtbIconReplacer;

internal static class DiscordProcessManager
{
    internal static bool IsRunning(string executablePath)
    {
        List<Process> processes = FindProcesses(executablePath);
        try
        {
            return processes.Any(process => !HasExited(process));
        }
        finally
        {
            DisposeAll(processes);
        }
    }

    internal static ProcessTerminationResult Terminate(
        string executablePath,
        TimeSpan timeout)
    {
        List<Process> processes = FindProcesses(executablePath);
        var failures = new List<string>();
        int found = processes.Count;
        try
        {
            foreach (Process process in processes)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                    }
                }
                catch (InvalidOperationException)
                {
                    // The process exited between discovery and termination.
                }
                catch (Exception exception)
                {
                    failures.Add($"PID {process.Id}: {exception.Message}");
                }
            }

            DateTime deadline = DateTime.UtcNow + timeout;
            foreach (Process process in processes)
            {
                try
                {
                    if (process.HasExited)
                    {
                        continue;
                    }

                    int remainingMilliseconds = Math.Max(
                        0,
                        checked((int)Math.Min(
                            int.MaxValue,
                            (deadline - DateTime.UtcNow).TotalMilliseconds)));
                    _ = process.WaitForExit(remainingMilliseconds);
                }
                catch (InvalidOperationException)
                {
                    // The process exited before waiting began.
                }
                catch (Exception exception)
                {
                    failures.Add($"PID {process.Id}: {exception.Message}");
                }
            }

            int remaining = processes.Count(process => !HasExited(process));
            return new ProcessTerminationResult(
                found,
                found - remaining,
                remaining,
                failures);
        }
        finally
        {
            DisposeAll(processes);
        }
    }

    // Starts Discord the way its Start menu shortcut does: through the install-root launcher,
    // with the app-* directory as working directory.
    internal static void Start(string executablePath)
    {
        string target = Path.GetFullPath(executablePath);
        Process.Start(new ProcessStartInfo
        {
            FileName = DiscordPtbLocator.FindLauncher(target) ?? target,
            WorkingDirectory = Path.GetDirectoryName(target),
            UseShellExecute = true
        })?.Dispose();
    }

    private static List<Process> FindProcesses(string executablePath)
    {
        string target = Path.GetFullPath(executablePath);
        string processName = Path.GetFileNameWithoutExtension(target);
        var matches = new List<Process>();

        foreach (Process process in Process.GetProcessesByName(processName))
        {
            try
            {
                string? processPath = process.MainModule?.FileName;
                if (processPath is not null
                    && Path.GetFullPath(processPath).Equals(
                        target,
                        StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(process);
                    continue;
                }
            }
            catch
            {
                // Ignore inaccessible or already-exited processes.
            }

            process.Dispose();
        }

        return matches;
    }

    private static bool HasExited(Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private static void DisposeAll(IEnumerable<Process> processes)
    {
        foreach (Process process in processes)
        {
            process.Dispose();
        }
    }
}

internal sealed record ProcessTerminationResult(
    int FoundCount,
    int TerminatedCount,
    int RemainingCount,
    IReadOnlyList<string> Failures);
