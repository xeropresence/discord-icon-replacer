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

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DiscordPtbIconReplacer;

internal static class DiscordTrayIconRenderer
{
    internal static IReadOnlyList<GeneratedTrayIcon> Render(
        string executablePath,
        IconFile icon)
    {
        ArgumentNullException.ThrowIfNull(icon);
        IReadOnlyList<string> trayFiles = DiscordPtbLocator.FindTrayIconFiles(executablePath);
        if (trayFiles.Count == 0)
        {
            throw new DirectoryNotFoundException(
                "Discord PTB's Windows system-tray image directory was not found.");
        }

        var renderedBySize = new Dictionary<Size, byte[]>();
        var generated = new List<GeneratedTrayIcon>(trayFiles.Count);
        foreach (string trayFile in trayFiles)
        {
            Size size;
            using (Image existing = Image.FromFile(trayFile, useEmbeddedColorManagement: false))
            {
                size = existing.Size;
            }

            if (!renderedBySize.TryGetValue(size, out byte[]? rendered))
            {
                rendered = RenderPng(icon.RawData, size);
                renderedBySize.Add(size, rendered);
            }

            generated.Add(new GeneratedTrayIcon(trayFile, rendered));
        }

        return generated;
    }

    private static byte[] RenderPng(byte[] iconData, Size size)
    {
        using var iconStream = new MemoryStream(iconData, writable: false);
        using var sourceIcon = new Icon(iconStream, size);
        using Bitmap source = sourceIcon.ToBitmap();
        using var output = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
        output.SetResolution(96, 96);

        using (Graphics graphics = Graphics.FromImage(output))
        {
            graphics.Clear(Color.Transparent);
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.CompositingQuality = CompositingQuality.HighQuality;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.SmoothingMode = SmoothingMode.HighQuality;
            graphics.DrawImage(
                source,
                new Rectangle(Point.Empty, size),
                new Rectangle(Point.Empty, source.Size),
                GraphicsUnit.Pixel);
        }

        using var png = new MemoryStream();
        output.Save(png, ImageFormat.Png);
        return png.ToArray();
    }
}

internal sealed record GeneratedTrayIcon(string Path, byte[] Data);
