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

using System.Reflection;

namespace DiscordPtbIconReplacer;

internal static class BundledIcons
{
    private const string ResourcePrefix = "DiscordPtbIconReplacer.Icons.";
    private const string ResourceSuffix = ".ico";

    internal static IReadOnlyList<BundledIcon> All { get; } = LoadCatalog();

    private static IReadOnlyList<BundledIcon> LoadCatalog()
    {
        return Assembly.GetExecutingAssembly()
            .GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                && name.EndsWith(ResourceSuffix, StringComparison.OrdinalIgnoreCase))
            .Select(name => new BundledIcon(
                name[ResourcePrefix.Length..^ResourceSuffix.Length],
                name))
            .OrderBy(icon => icon.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}

internal sealed record BundledIcon(string Name, string ResourceName)
{
    internal IconFile Load()
    {
        Stream stream = typeof(BundledIcons).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded icon resource '{ResourceName}' is missing.");
        using (stream)
        {
            return IconFile.Load(stream);
        }
    }

    public override string ToString() => Name.Replace("(Zoomed)", "(Zoom)", StringComparison.Ordinal);
}
