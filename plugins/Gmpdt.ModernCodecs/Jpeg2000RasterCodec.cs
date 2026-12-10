// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;
using CoreJ2K;
using CoreJ2K.Configuration;
using CoreJ2K.j2k.image.input;

namespace Gmpdt.ModernCodecs;

internal static partial class LegacyRasterDecoder
{
    internal static LegacyRasterFrame DecodeJpeg2000(ReadOnlySpan<byte> bytes, bool container)
    {
        var codestream = container ? FindJp2Codestream(bytes) : bytes;
        if (codestream.Length < 45 || !codestream[..4].SequenceEqual(new byte[] { 0xff, 0x4f, 0xff, 0x51 }))
            throw new InvalidDataException("Invalid JPEG 2000 codestream header.");
        uint xEnd = BinaryPrimitives.ReadUInt32BigEndian(codestream[8..]);
        uint yEnd = BinaryPrimitives.ReadUInt32BigEndian(codestream[12..]);
        uint xStart = BinaryPrimitives.ReadUInt32BigEndian(codestream[16..]);
        uint yStart = BinaryPrimitives.ReadUInt32BigEndian(codestream[20..]);
        uint tileWidth = BinaryPrimitives.ReadUInt32BigEndian(codestream[24..]);
        uint tileHeight = BinaryPrimitives.ReadUInt32BigEndian(codestream[28..]);
        uint tileX = BinaryPrimitives.ReadUInt32BigEndian(codestream[32..]);
        uint tileY = BinaryPrimitives.ReadUInt32BigEndian(codestream[36..]);
        int channels = BinaryPrimitives.ReadUInt16BigEndian(codestream[40..]);
        int sizeLength = BinaryPrimitives.ReadUInt16BigEndian(codestream[4..]);
        if (xEnd > MaxSide || yEnd > MaxSide || tileWidth is 0 or > MaxSide || tileHeight is 0 or > MaxSide ||
            tileX > xStart || tileY > yStart || (long)tileWidth + tileX <= xStart || (long)tileHeight + tileY <= yStart ||
            channels is not (1 or 3) || sizeLength != 38 + 3 * channels || codestream.Length < sizeLength + 4)
            throw new InvalidDataException("Unsupported JPEG 2000 dimensions, tiling, or channel layout.");
        int count = PixelCount((long)xEnd - xStart, (long)yEnd - yStart);
        long tilesAcross = ((long)xEnd - tileX + tileWidth - 1) / tileWidth;
        long tilesDown = ((long)yEnd - tileY + tileHeight - 1) / tileHeight;
        if (tilesAcross * tilesDown > 4096)
            throw new InvalidDataException("JPEG 2000 contains too many tiles.");
        for (int i = 42; i < 42 + channels * 3; i += 3)
            if ((codestream[i] & 127) > 15 || codestream[i + 1] != 1 || codestream[i + 2] != 1)
                throw new InvalidDataException("JPEG 2000 requires full-resolution components with at most 16 bits each.");

        try
        {
            using var decoded = J2kImage.FromBytes(bytes.ToArray());
            int width = (int)(xEnd - xStart), height = (int)(yEnd - yStart);
            if (decoded.Width != width || decoded.Height != height || decoded.NumberOfComponents != channels)
                throw new InvalidDataException("JPEG 2000 header and decoded image layouts differ.");
            var red = decoded.GetComponentBytes(0);
            var green = channels == 1 ? red : decoded.GetComponentBytes(1);
            var blue = channels == 1 ? red : decoded.GetComponentBytes(2);
            var pixels = new int[count];
            for (int i = 0; i < count; i++) pixels[i] = Argb(red[i], green[i], blue[i]);
            return new(width, height, pixels);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException)
        {
            throw new InvalidDataException("This JPEG 2000 image could not be decoded.", ex);
        }
    }

    private static ReadOnlySpan<byte> FindJp2Codestream(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 12 || !bytes[..12].SequenceEqual(new byte[] { 0, 0, 0, 12, 0x6a, 0x50, 0x20, 0x20, 0x0d, 0x0a, 0x87, 0x0a }))
            throw new InvalidDataException("Invalid JP2 file signature.");
        while (bytes.Length >= 8)
        {
            ulong length = BinaryPrimitives.ReadUInt32BigEndian(bytes);
            var type = bytes.Slice(4, 4);
            int header = 8;
            if (length == 1)
            {
                if (bytes.Length < 16) break;
                length = BinaryPrimitives.ReadUInt64BigEndian(bytes[8..]);
                header = 16;
            }
            else if (length == 0) length = (ulong)bytes.Length;
            if (length < (ulong)header || length > (ulong)bytes.Length) break;
            if (type.SequenceEqual("jp2c"u8)) return bytes[header..(int)length];
            bytes = bytes[(int)length..];
        }
        throw new InvalidDataException("JP2 is missing a valid codestream box.");
    }
}

internal static partial class LegacyRasterEncoder
{
    internal static void EncodeJpeg2000(Stream output, int width, int height, int[] pixels, bool container)
    {
        byte[] header = Encoding.ASCII.GetBytes(FormattableString.Invariant($"P6\n{width} {height}\n255\n"));
        byte[] source = new byte[header.Length + pixels.Length * 3];
        header.CopyTo(source, 0);
        for (int i = 0, p = header.Length; i < pixels.Length; i++, p += 3)
        {
            source[p] = (byte)(pixels[i] >> 16);
            source[p + 1] = (byte)(pixels[i] >> 8);
            source[p + 2] = (byte)pixels[i];
        }
        using var ppm = new MemoryStream(source, writable: false);
        var input = new ImgReaderPPM(ppm);
        var options = new J2KEncoderConfiguration().WithLossless().WithFileFormat(container);
        output.Write(J2kImage.ToBytes(input, options));
    }
}
