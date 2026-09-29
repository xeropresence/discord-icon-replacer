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

namespace DiscordPtbIconReplacer;

internal sealed class IconFile
{
    private const int HeaderSize = 6;
    private const int DirectoryEntrySize = 16;

    private IconFile(byte[] rawData, IReadOnlyList<IconImage> images)
    {
        RawData = rawData;
        Images = images;
    }

    internal byte[] RawData { get; }

    internal IReadOnlyList<IconImage> Images { get; }

    internal static IconFile Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Parse(File.ReadAllBytes(path));
    }

    internal static IconFile Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return Parse(buffer.ToArray());
    }

    private static IconFile Parse(byte[] bytes)
    {
        if (bytes.Length < HeaderSize)
        {
            throw new InvalidDataException("The selected file is too short to be an ICO file.");
        }

        ReadOnlySpan<byte> data = bytes;
        ushort reserved = BinaryPrimitives.ReadUInt16LittleEndian(data);
        ushort type = BinaryPrimitives.ReadUInt16LittleEndian(data[2..]);
        ushort count = BinaryPrimitives.ReadUInt16LittleEndian(data[4..]);

        if (reserved != 0 || type != 1 || count == 0)
        {
            throw new InvalidDataException("The selected file is not a valid Windows icon (.ico).");
        }

        long directoryEnd = HeaderSize + (long)count * DirectoryEntrySize;
        if (directoryEnd > bytes.Length)
        {
            throw new InvalidDataException("The ICO directory is truncated.");
        }

        var images = new List<IconImage>(count);
        for (int index = 0; index < count; index++)
        {
            int entryOffset = HeaderSize + index * DirectoryEntrySize;
            ReadOnlySpan<byte> entry = data.Slice(entryOffset, DirectoryEntrySize);
            uint imageSize = BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]);
            uint imageOffset = BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]);

            if (imageSize == 0 || imageOffset > bytes.Length || imageSize > bytes.Length - imageOffset)
            {
                throw new InvalidDataException($"ICO image {index + 1} points outside the file.");
            }

            images.Add(new IconImage(
                entry[0],
                entry[1],
                entry[2],
                entry[3],
                BinaryPrimitives.ReadUInt16LittleEndian(entry[4..]),
                BinaryPrimitives.ReadUInt16LittleEndian(entry[6..]),
                data.Slice(checked((int)imageOffset), checked((int)imageSize)).ToArray()));
        }

        return new IconFile(bytes, images);
    }

    internal byte[] BuildGroupResource()
    {
        const int GroupEntrySize = 14;
        byte[] group = new byte[HeaderSize + Images.Count * GroupEntrySize];
        Span<byte> data = group;
        BinaryPrimitives.WriteUInt16LittleEndian(data, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(data[2..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(data[4..], checked((ushort)Images.Count));

        for (int index = 0; index < Images.Count; index++)
        {
            IconImage image = Images[index];
            Span<byte> entry = data.Slice(HeaderSize + index * GroupEntrySize, GroupEntrySize);
            entry[0] = image.Width;
            entry[1] = image.Height;
            entry[2] = image.ColorCount;
            entry[3] = image.Reserved;
            BinaryPrimitives.WriteUInt16LittleEndian(entry[4..], image.Planes);
            BinaryPrimitives.WriteUInt16LittleEndian(entry[6..], image.BitCount);
            BinaryPrimitives.WriteUInt32LittleEndian(entry[8..], checked((uint)image.Data.Length));
            BinaryPrimitives.WriteUInt16LittleEndian(entry[12..], checked((ushort)(index + 1)));
        }

        return group;
    }
}

internal sealed record IconImage(
    byte Width,
    byte Height,
    byte ColorCount,
    byte Reserved,
    ushort Planes,
    ushort BitCount,
    byte[] Data);
