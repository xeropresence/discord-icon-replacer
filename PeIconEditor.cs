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

using System.Buffers.Binary;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DiscordPtbIconReplacer;

internal static class PeIconEditor
{
    private const uint ShellChangeAssociationChanged = 0x08000000;
    private const uint ShellNotifyIdList = 0x0000;

    internal static string GetBackupPath(string executablePath) =>
        Path.GetFullPath(executablePath) + ".icon-backup";

    internal static PeIconInfo Inspect(string executablePath)
    {
        string target = NormalizeExistingFile(executablePath, "executable");
        ResourceInventory inventory = ReadInventory(target);
        return new PeIconInfo(inventory.Groups.Count, inventory.Icons.Count);
    }

    internal static IconReplacementResult ReplaceIcon(
        string executablePath,
        string iconPath,
        bool createBackup)
    {
        string iconFilePath = NormalizeExistingFile(iconPath, "icon");
        return ReplaceIcon(executablePath, IconFile.Load(iconFilePath), createBackup);
    }

    internal static IconReplacementResult ReplaceIcon(
        string executablePath,
        IconFile icon,
        bool createBackup)
    {
        ArgumentNullException.ThrowIfNull(icon);
        string target = NormalizeExistingFile(executablePath, "executable");
        // Validate the target before creating any files beside it.
        _ = ReadInventory(target);

        string directory = Path.GetDirectoryName(target)
            ?? throw new InvalidOperationException("The executable has no containing directory.");
        string token = Guid.NewGuid().ToString("N");
        string working = Path.Combine(directory, $".{Path.GetFileName(target)}.{token}.tmp.exe");
        string rollback = Path.Combine(directory, $".{Path.GetFileName(target)}.{token}.rollback");
        string backup = GetBackupPath(target);
        bool backupExisted = File.Exists(backup);
        bool backupCreated = false;
        bool replaced = false;
        bool succeeded = false;

        var original = new FileInfo(target);
        long originalLength = original.Length;
        DateTime originalWriteTimeUtc = original.LastWriteTimeUtc;

        try
        {
            File.Copy(target, working, overwrite: false);
            ApplyIconResources(working, icon);
            VerifyIconResources(working, icon);

            if (createBackup && !backupExisted)
            {
                File.Copy(target, backup, overwrite: false);
                backupCreated = true;
            }

            var current = new FileInfo(target);
            if (!current.Exists
                || current.Length != originalLength
                || current.LastWriteTimeUtc != originalWriteTimeUtc)
            {
                throw new IOException("The target executable changed while it was being prepared. No replacement was made.");
            }

            File.Replace(working, target, rollback, ignoreMetadataErrors: true);
            replaced = true;
            VerifyIconResources(target, icon);
            NativeMethods.SHChangeNotify(
                ShellChangeAssociationChanged,
                ShellNotifyIdList,
                nint.Zero,
                nint.Zero);
            succeeded = true;

            return new IconReplacementResult(
                target,
                icon.Images.Count,
                createBackup ? backup : null,
                backupCreated);
        }
        catch (Exception failure)
        {
            if (replaced && File.Exists(rollback))
            {
                try
                {
                    File.Replace(rollback, target, destinationBackupFileName: null, ignoreMetadataErrors: true);
                    replaced = false;
                }
                catch (Exception restoreFailure)
                {
                    throw new IOException(
                        $"Icon replacement failed and automatic recovery also failed. The original executable remains at '{rollback}'.",
                        new AggregateException(failure, restoreFailure));
                }
            }

            throw;
        }
        finally
        {
            TryDelete(working);

            if (succeeded || !replaced)
            {
                TryDelete(rollback);
            }

            if (!succeeded && backupCreated && !backupExisted)
            {
                // A failed operation must not leave a partial or misleading permanent backup.
                TryDelete(backup);
            }
        }
    }

    internal static string RestoreBackup(string executablePath)
    {
        string target = Path.GetFullPath(executablePath);
        string backup = GetBackupPath(target);
        _ = NormalizeExistingFile(target, "executable");
        _ = NormalizeExistingFile(backup, "backup");
        _ = ReadInventory(backup);

        string directory = Path.GetDirectoryName(target)
            ?? throw new InvalidOperationException("The executable has no containing directory.");
        string token = Guid.NewGuid().ToString("N");
        string working = Path.Combine(directory, $".{Path.GetFileName(target)}.{token}.restore.exe");
        string rollback = Path.Combine(directory, $".{Path.GetFileName(target)}.{token}.rollback");
        bool replaced = false;
        bool succeeded = false;

        try
        {
            File.Copy(backup, working, overwrite: false);
            File.Replace(working, target, rollback, ignoreMetadataErrors: true);
            replaced = true;
            _ = ReadInventory(target);
            NativeMethods.SHChangeNotify(
                ShellChangeAssociationChanged,
                ShellNotifyIdList,
                nint.Zero,
                nint.Zero);
            succeeded = true;
            return target;
        }
        catch (Exception failure)
        {
            if (replaced && File.Exists(rollback))
            {
                try
                {
                    File.Replace(rollback, target, destinationBackupFileName: null, ignoreMetadataErrors: true);
                    replaced = false;
                }
                catch (Exception restoreFailure)
                {
                    throw new IOException(
                        $"Backup restoration failed and the pre-restore executable could not be recovered. It remains at '{rollback}'.",
                        new AggregateException(failure, restoreFailure));
                }
            }

            throw;
        }
        finally
        {
            TryDelete(working);
            if (succeeded || !replaced)
            {
                TryDelete(rollback);
            }
        }
    }

    private static void ApplyIconResources(string executablePath, IconFile icon)
    {
        ResourceInventory inventory = ReadInventory(executablePath);
        List<ResourceEntry> groups = inventory.Groups.Count > 0
            ? inventory.Groups
            : [new ResourceEntry(ResourceIdentifier.FromId(1), 0)];
        ushort[] languages = groups
            .Select(group => group.Language)
            .Distinct()
            .ToArray();
        byte[] groupData = icon.BuildGroupResource();
        var desiredIcons = new HashSet<ResourceEntry>();

        nint update = NativeMethods.BeginUpdateResourceW(
            executablePath,
            deleteExistingResources: false);
        if (update == nint.Zero)
        {
            throw NativeMethods.LastError("Windows could not begin updating the executable resources.");
        }

        bool endCalled = false;
        try
        {
            foreach (ushort language in languages)
            {
                for (int index = 0; index < icon.Images.Count; index++)
                {
                    ResourceIdentifier id = ResourceIdentifier.FromId(checked((ushort)(index + 1)));
                    var entry = new ResourceEntry(id, language);
                    desiredIcons.Add(entry);
                    UpdateResource(
                        update,
                        NativeMethods.RtIcon,
                        id,
                        language,
                        icon.Images[index].Data);
                }
            }

            foreach (ResourceEntry group in groups)
            {
                UpdateResource(
                    update,
                    NativeMethods.RtGroupIcon,
                    group.Name,
                    group.Language,
                    groupData);
            }

            foreach (ResourceEntry oldIcon in inventory.Icons)
            {
                if (!desiredIcons.Contains(oldIcon))
                {
                    UpdateResource(
                        update,
                        NativeMethods.RtIcon,
                        oldIcon.Name,
                        oldIcon.Language,
                        data: null);
                }
            }

            endCalled = true;
            if (!NativeMethods.EndUpdateResourceW(update, discard: false))
            {
                throw NativeMethods.LastError("Windows could not commit the executable resource update.");
            }
        }
        finally
        {
            if (!endCalled)
            {
                _ = NativeMethods.EndUpdateResourceW(update, discard: true);
            }
        }
    }

    private static void VerifyIconResources(string executablePath, IconFile icon)
    {
        ResourceInventory inventory = ReadInventory(executablePath);
        if (inventory.Groups.Count == 0)
        {
            throw new InvalidDataException("The updated executable contains no group icon resource.");
        }

        byte[] expectedGroup = icon.BuildGroupResource();
        HashSet<ushort> languages = inventory.Groups
            .Select(group => group.Language)
            .ToHashSet();
        var expectedIcons = new HashSet<ResourceEntry>();
        foreach (ushort language in languages)
        {
            for (int index = 0; index < icon.Images.Count; index++)
            {
                expectedIcons.Add(new ResourceEntry(
                    ResourceIdentifier.FromId(checked((ushort)(index + 1))),
                    language));
            }
        }

        if (!expectedIcons.SetEquals(inventory.Icons))
        {
            throw new InvalidDataException("The updated executable contains an unexpected icon resource set.");
        }

        nint module = LoadResourceModule(executablePath);
        try
        {
            foreach (ResourceEntry group in inventory.Groups)
            {
                byte[] actualGroup = ReadResourceBytes(
                    module,
                    NativeMethods.RtGroupIcon,
                    group.Name,
                    group.Language);
                if (!actualGroup.AsSpan().SequenceEqual(expectedGroup))
                {
                    throw new InvalidDataException("A group icon resource does not match the selected ICO file.");
                }

                for (int index = 0; index < icon.Images.Count; index++)
                {
                    byte[] actualImage = ReadResourceBytes(
                        module,
                        NativeMethods.RtIcon,
                        ResourceIdentifier.FromId(checked((ushort)(index + 1))),
                        group.Language);
                    if (!actualImage.AsSpan().SequenceEqual(icon.Images[index].Data))
                    {
                        throw new InvalidDataException($"Icon image {index + 1} was not written correctly.");
                    }
                }
            }
        }
        finally
        {
            _ = NativeMethods.FreeLibrary(module);
        }
    }

    private static ResourceInventory ReadInventory(string executablePath)
    {
        nint module = LoadResourceModule(executablePath);
        try
        {
            return new ResourceInventory(
                EnumerateResources(module, NativeMethods.RtGroupIcon),
                EnumerateResources(module, NativeMethods.RtIcon));
        }
        finally
        {
            _ = NativeMethods.FreeLibrary(module);
        }
    }

    private static nint LoadResourceModule(string executablePath)
    {
        nint module = NativeMethods.LoadLibraryExW(
            executablePath,
            nint.Zero,
            NativeMethods.LoadLibraryAsDataFile | NativeMethods.LoadLibraryAsImageResource);
        if (module == nint.Zero)
        {
            throw NativeMethods.LastError("Windows could not open the file as a PE executable.");
        }

        return module;
    }

    private static List<ResourceEntry> EnumerateResources(nint module, int type)
    {
        var resources = new List<ResourceEntry>();
        Win32Exception? callbackFailure = null;

        NativeMethods.EnumResourceNameCallback nameCallback = (_, _, nativeName, _) =>
        {
            ResourceIdentifier name = ResourceIdentifier.FromNative(nativeName);
            NativeMethods.EnumResourceLanguageCallback languageCallback = (_, _, _, language, _) =>
            {
                resources.Add(new ResourceEntry(name, language));
                return true;
            };

            if (!NativeMethods.EnumResourceLanguagesW(
                    module,
                    (nint)type,
                    nativeName,
                    languageCallback,
                    nint.Zero))
            {
                callbackFailure = NativeMethods.LastError("Windows could not enumerate resource languages.");
                return false;
            }

            return true;
        };

        if (!NativeMethods.EnumResourceNamesW(
                module,
                (nint)type,
                nameCallback,
                nint.Zero))
        {
            if (callbackFailure is not null)
            {
                throw callbackFailure;
            }

            int error = Marshal.GetLastWin32Error();
            if (error != NativeMethods.ErrorResourceTypeNotFound)
            {
                throw new Win32Exception(error, "Windows could not enumerate executable resources.");
            }
        }

        return resources;
    }

    private static byte[] ReadResourceBytes(
        nint module,
        int type,
        ResourceIdentifier name,
        ushort language)
    {
        using NativeResourceName nativeName = name.Pin();
        nint resourceInfo = NativeMethods.FindResourceExW(
            module,
            (nint)type,
            nativeName.Pointer,
            language);
        if (resourceInfo == nint.Zero)
        {
            throw NativeMethods.LastError("Windows could not find an expected icon resource.");
        }

        uint size = NativeMethods.SizeofResource(module, resourceInfo);
        nint resource = NativeMethods.LoadResource(module, resourceInfo);
        nint data = resource == nint.Zero ? nint.Zero : NativeMethods.LockResource(resource);
        if (size == 0 || data == nint.Zero)
        {
            throw NativeMethods.LastError("Windows could not read an expected icon resource.");
        }

        byte[] bytes = new byte[checked((int)size)];
        Marshal.Copy(data, bytes, 0, bytes.Length);
        return bytes;
    }

    private static void UpdateResource(
        nint update,
        int type,
        ResourceIdentifier name,
        ushort language,
        byte[]? data)
    {
        using NativeResourceName nativeName = name.Pin();
        if (!NativeMethods.UpdateResourceW(
                update,
                (nint)type,
                nativeName.Pointer,
                language,
                data,
                checked((uint)(data?.Length ?? 0))))
        {
            throw NativeMethods.LastError("Windows could not update an icon resource.");
        }
    }

    private static string NormalizeExistingFile(string path, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"The selected {description} does not exist.", fullPath);
        }

        return fullPath;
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
            // Preserve the primary result or failure; temporary files are harmless and identifiable.
        }
    }

    private sealed record ResourceInventory(
        List<ResourceEntry> Groups,
        List<ResourceEntry> Icons);

    private readonly record struct ResourceEntry(
        ResourceIdentifier Name,
        ushort Language);
}

internal readonly record struct PeIconInfo(int GroupResourceCount, int IconResourceCount);

internal readonly record struct IconReplacementResult(
    string ExecutablePath,
    int ImageCount,
    string? BackupPath,
    bool BackupCreated);

internal readonly record struct ResourceIdentifier(ushort? Id, string? Text)
{
    internal static ResourceIdentifier FromId(ushort id) => new(id, null);

    internal static ResourceIdentifier FromNative(nint value)
    {
        if (((nuint)value >> 16) == 0)
        {
            return FromId((ushort)(nuint)value);
        }

        return new ResourceIdentifier(
            null,
            Marshal.PtrToStringUni(value)
                ?? throw new InvalidDataException("A PE resource has an invalid name."));
    }

    internal NativeResourceName Pin() => new(this);
}

internal sealed class NativeResourceName : IDisposable
{
    private readonly bool _ownsPointer;

    internal NativeResourceName(ResourceIdentifier identifier)
    {
        if (identifier.Id is ushort id)
        {
            Pointer = (nint)id;
            return;
        }

        Pointer = Marshal.StringToHGlobalUni(
            identifier.Text
                ?? throw new InvalidDataException("A PE resource identifier has no value."));
        _ownsPointer = true;
    }

    internal nint Pointer { get; }

    public void Dispose()
    {
        if (_ownsPointer)
        {
            Marshal.FreeHGlobal(Pointer);
        }
    }
}
