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

using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DiscordPtbIconReplacer;

internal static partial class NativeMethods
{
    internal const int RtIcon = 3;
    internal const int RtGroupIcon = 14;
    internal const uint LoadLibraryAsDataFile = 0x00000002;
    internal const uint LoadLibraryAsImageResource = 0x00000020;
    internal const int ErrorResourceTypeNotFound = 1813;

    internal delegate bool EnumResourceNameCallback(
        nint module,
        nint type,
        nint name,
        nint parameter);

    internal delegate bool EnumResourceLanguageCallback(
        nint module,
        nint type,
        nint name,
        ushort language,
        nint parameter);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern nint LoadLibraryExW(string fileName, nint file, uint flags);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool FreeLibrary(nint module);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool EnumResourceNamesW(
        nint module,
        nint type,
        EnumResourceNameCallback callback,
        nint parameter);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool EnumResourceLanguagesW(
        nint module,
        nint type,
        nint name,
        EnumResourceLanguageCallback callback,
        nint parameter);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern nint BeginUpdateResourceW(
        string fileName,
        [MarshalAs(UnmanagedType.Bool)] bool deleteExistingResources);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UpdateResourceW(
        nint update,
        nint type,
        nint name,
        ushort language,
        [In] byte[]? data,
        uint dataSize);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool EndUpdateResourceW(
        nint update,
        [MarshalAs(UnmanagedType.Bool)] bool discard);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern nint FindResourceExW(
        nint module,
        nint type,
        nint name,
        ushort language);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern nint LoadResource(nint module, nint resourceInfo);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern uint SizeofResource(nint module, nint resourceInfo);

    [DllImport("kernel32.dll")]
    internal static extern nint LockResource(nint resourceData);

    [DllImport("shell32.dll")]
    internal static extern void SHChangeNotify(
        uint eventId,
        uint flags,
        nint item1,
        nint item2);

    internal static Win32Exception LastError(string operation) =>
        new(Marshal.GetLastWin32Error(), operation);
}
