// SPDX-License-Identifier: GPL-3.0-or-later
// QOY wire format and color conversion follow Chainfire's MIT-licensed reference.
using System;
using System.Buffers.Binary;
using System.IO;

namespace Gmpdt.ModernCodecs;

internal static partial class LegacyRasterDecoder
{
    private static ReadOnlySpan<byte> QoiEnd => [0, 0, 0, 0, 0, 0, 0, 1];
    private static ReadOnlySpan<byte> QoyEnd => [255, 255, 255, 255, 255, 255, 255, 255];

    private static ReadOnlySpan<byte> ReadQuiteOkHeader(ReadOnlySpan<byte> bytes, bool yuv,
        out int width, out int height, out int count, out bool alpha)
    {
        if (bytes.Length < 23 || !bytes[..4].SequenceEqual(yuv ? "qoyf"u8 : "qoif"u8) ||
            !bytes[^8..].SequenceEqual(yuv ? QoyEnd : QoiEnd) || bytes[12] is not (3 or 4) || bytes[13] > 1)
            throw new InvalidDataException("Invalid Quite OK image header or end marker.");

        uint headerWidth = BinaryPrimitives.ReadUInt32BigEndian(bytes[4..]);
        uint headerHeight = BinaryPrimitives.ReadUInt32BigEndian(bytes[8..]);
        count = PixelCount(headerWidth, headerHeight);
        width = (int)headerWidth;
        height = (int)headerHeight;
        alpha = bytes[12] == 4;
        return bytes[14..^8];
    }

    private ref struct ChunkReader(ReadOnlySpan<byte> remaining)
    {
        private ReadOnlySpan<byte> remaining = remaining;

        internal byte Read()
        {
            if (remaining.IsEmpty) throw new InvalidDataException("Incomplete Quite OK image chunk.");
            byte value = remaining[0];
            remaining = remaining[1..];
            return value;
        }

        internal void Finish(int run)
        {
            if (run != 0 || !remaining.IsEmpty)
                throw new InvalidDataException("Quite OK image chunks do not match the dimensions.");
        }
    }

    private static int QoiIndex(int pixel) =>
        (((pixel >> 16) & 255) * 3 + ((pixel >> 8) & 255) * 5 + (pixel & 255) * 7 + (int)((uint)pixel >> 24) * 11) & 63;

    private static int AddRgb(int pixel, int r, int g, int b) =>
        Argb(unchecked((byte)((pixel >> 16) + r)), unchecked((byte)((pixel >> 8) + g)),
            unchecked((byte)(pixel + b)), (byte)((uint)pixel >> 24));

    internal static LegacyRasterFrame DecodeQoi(ReadOnlySpan<byte> bytes)
    {
        var reader = new ChunkReader(ReadQuiteOkHeader(bytes, false, out int width, out int height, out int count, out _));
        var pixels = new int[count];
        Span<int> index = stackalloc int[64];
        index.Clear();
        int pixel = Argb(0, 0, 0), run = 0;
        for (int i = 0; i < count; i++)
        {
            if (run > 0) run--;
            else
            {
                int operation = reader.Read();
                if (operation == 0xfe)
                    pixel = Argb(reader.Read(), reader.Read(), reader.Read(), (byte)((uint)pixel >> 24));
                else if (operation == 0xff)
                    pixel = Argb(reader.Read(), reader.Read(), reader.Read(), reader.Read());
                else
                {
                    int data = operation & 63;
                    switch (operation >> 6)
                    {
                        case 0: pixel = index[data]; break;
                        case 1: pixel = AddRgb(pixel, (data >> 4) - 2, ((data >> 2) & 3) - 2, (data & 3) - 2); break;
                        case 2:
                            int dg = data - 32, extra = reader.Read();
                            pixel = AddRgb(pixel, dg + (extra >> 4) - 8, dg, dg + (extra & 15) - 8);
                            break;
                        case 3: run = data; break;
                    }
                }
                index[QoiIndex(pixel)] = pixel;
            }
            pixels[i] = pixel;
        }
        reader.Finish(run);
        return new(width, height, pixels);
    }

    private static byte AddDelta(byte value, int delta) => unchecked((byte)(value + delta));

    private static void DecodeQoyAlpha(ref ChunkReader reader, int tag, scoped Span<byte> a)
    {
        switch (tag)
        {
            case 0xf8:
                a.Fill(reader.Read());
                break;
            case 0xf9:
                int packed = reader.Read();
                a[0] = AddDelta(a[2], (packed >> 6) - 2);
                a[1] = AddDelta(a[3], ((packed >> 4) & 3) - 2);
                a[2] = AddDelta(a[0], ((packed >> 2) & 3) - 2);
                a[3] = AddDelta(a[1], (packed & 3) - 2);
                break;
            case 0xfa:
                int left = reader.Read(), right = reader.Read();
                a[0] = AddDelta(a[2], (left >> 4) - 8);
                a[1] = AddDelta(a[3], (left & 15) - 8);
                a[2] = AddDelta(a[0], (right >> 4) - 8);
                a[3] = AddDelta(a[1], (right & 15) - 8);
                break;
            case 0xfb:
                for (int i = 0; i < a.Length; i++) a[i] = reader.Read();
                break;
        }
    }

    private static int PopDelta(ref ulong bits, int width)
    {
        int result = (int)(bits & ((1UL << width) - 1)) - (1 << (width - 1));
        bits >>= width;
        return result;
    }

    private static void DecodeQoyColor(ref ChunkReader reader, int tag, scoped Span<byte> yuv, ref int run)
    {
        if (tag is 0xfc or 0xfd)
        {
            yuv[0] = yuv[2];
            yuv[1] = yuv[3];
            if (tag == 0xfd)
            {
                int size = reader.Read();
                run = size < 128 ? size + 1 : (((size & 127) << 8) | reader.Read()) + 129;
            }
            return;
        }
        if (tag == 0xfe)
        {
            for (int i = 0; i < yuv.Length; i++) yuv[i] = reader.Read();
            return;
        }

        var (yBits, cbBits, crBits, extraBytes) = tag switch
        {
            < 0x80 => (3, 2, 1, 1),
            < 0xc0 => (4, 3, 3, 2),
            < 0xe0 => (5, 5, 4, 3),
            < 0xf0 => (6, 6, 6, 4),
            < 0xf8 => (8, 6, 5, 5),
            _ => throw new InvalidDataException("Invalid QOY color operation."),
        };
        ulong bits = (uint)tag;
        for (int i = 0; i < extraBytes; i++) bits = (bits << 8) | reader.Read();
        yuv[5] = AddDelta(yuv[5], PopDelta(ref bits, crBits));
        yuv[4] = AddDelta(yuv[4], PopDelta(ref bits, cbBits));
        int d3 = PopDelta(ref bits, yBits), d2 = PopDelta(ref bits, yBits);
        int d1 = PopDelta(ref bits, yBits), d0 = PopDelta(ref bits, yBits);
        yuv[0] = AddDelta(yuv[2], d0);
        yuv[1] = AddDelta(yuv[3], d1);
        yuv[2] = AddDelta(yuv[0], d2);
        yuv[3] = AddDelta(yuv[1], d3);
    }

    private static byte ClampByte(int value) => (byte)Math.Clamp(value, 0, 255);

    internal static LegacyRasterFrame DecodeQoy(ReadOnlySpan<byte> bytes)
    {
        var reader = new ChunkReader(ReadQuiteOkHeader(bytes, true, out int width, out int height, out int count, out bool alpha));
        var pixels = new int[count];
        Span<byte> yuv = stackalloc byte[6];
        Span<byte> a = stackalloc byte[4];
        yuv.Clear();
        a.Fill(255);
        int run = 0;
        for (int y = 0; y < height; y += 2)
        {
            for (int x = 0; x < width; x += 2)
            {
                if (run == 0)
                {
                    int tag = reader.Read();
                    if (alpha && tag is >= 0xf8 and <= 0xfb)
                    {
                        DecodeQoyAlpha(ref reader, tag, a);
                        tag = reader.Read();
                    }
                    else a.Fill(a[2]);
                    DecodeQoyColor(ref reader, tag, yuv, ref run);
                }
                else
                {
                    yuv[0] = yuv[2];
                    yuv[1] = yuv[3];
                    a.Fill(a[2]);
                    run--;
                }

                int cb = yuv[4] - 128, cr = yuv[5] - 128;
                int r = (11_760_828 * cr) >> 23, b = (14_864_613 * cb) >> 23;
                int g = (2_886_822 * cb + 5_990_607 * cr) >> 23;
                for (int col = 0; col < 2 && x + col < width; col++)
                    for (int row = 0; row < 2 && y + row < height; row++)
                    {
                        int sample = 2 * col + row;
                        int luma = yuv[sample];
                        pixels[(y + row) * width + x + col] =
                            Argb(ClampByte(luma + r), ClampByte(luma - g), ClampByte(luma + b), a[sample]);
                    }
            }
        }
        reader.Finish(run);
        return new(width, height, pixels);
    }
}

internal static partial class LegacyRasterEncoder
{
    private static readonly (byte Tag, int Y, int Cb, int Cr, int ExtraBytes)[] QoyDiffLayouts =
        [(0, 3, 2, 1, 1), (0x80, 4, 3, 3, 2), (0xc0, 5, 5, 4, 3), (0xe0, 6, 6, 6, 4), (0xf0, 8, 6, 5, 5)];

    private static void WriteQuiteOkHeader(Stream output, int width, int height, bool yuv, bool alpha)
    {
        Span<byte> header = stackalloc byte[14];
        (yuv ? "qoyf"u8 : "qoif"u8).CopyTo(header);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], width);
        BinaryPrimitives.WriteInt32BigEndian(header[8..], height);
        header[12] = alpha ? (byte)4 : (byte)3;
        header[13] = 0;
        output.Write(header);
    }

    private static bool HasAlpha(int[] pixels)
    {
        foreach (int pixel in pixels)
            if ((uint)pixel >> 24 != 255) return true;
        return false;
    }

    internal static void EncodeQoi(Stream output, int width, int height, int[] pixels)
    {
        WriteQuiteOkHeader(output, width, height, false, HasAlpha(pixels));
        Span<int> index = stackalloc int[64];
        index.Clear();
        int previous = unchecked((int)0xff000000), run = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            int pixel = pixels[i];
            if (pixel == previous)
            {
                run++;
                if (run == 62 || i == pixels.Length - 1)
                {
                    output.WriteByte((byte)(0xc0 | (run - 1)));
                    run = 0;
                }
                continue;
            }
            if (run != 0)
            {
                output.WriteByte((byte)(0xc0 | (run - 1)));
                run = 0;
            }
            int slot = (((pixel >> 16) & 255) * 3 + ((pixel >> 8) & 255) * 5 +
                (pixel & 255) * 7 + (int)((uint)pixel >> 24) * 11) & 63;
            if (index[slot] == pixel)
                output.WriteByte((byte)slot);
            else
            {
                index[slot] = pixel;
                WriteQoiPixel(output, previous, pixel);
            }
            previous = pixel;
        }
        output.Write([0, 0, 0, 0, 0, 0, 0, 1]);
    }

    private static void WriteQoiPixel(Stream output, int previous, int pixel)
    {
        bool alphaChanged = (uint)pixel >> 24 != (uint)previous >> 24;
        if (!alphaChanged)
        {
            int dr = unchecked((sbyte)((pixel >> 16) - (previous >> 16)));
            int dg = unchecked((sbyte)((pixel >> 8) - (previous >> 8)));
            int db = unchecked((sbyte)(pixel - previous));
            if (dr is >= -2 and <= 1 && dg is >= -2 and <= 1 && db is >= -2 and <= 1)
            {
                output.WriteByte((byte)(0x40 | ((dr + 2) << 4) | ((dg + 2) << 2) | (db + 2)));
                return;
            }
            int red = dr - dg, blue = db - dg;
            if (dg is >= -32 and <= 31 && red is >= -8 and <= 7 && blue is >= -8 and <= 7)
            {
                output.WriteByte((byte)(0x80 | (dg + 32)));
                output.WriteByte((byte)(((red + 8) << 4) | (blue + 8)));
                return;
            }
        }
        output.WriteByte(alphaChanged ? (byte)0xff : (byte)0xfe);
        output.WriteByte((byte)(pixel >> 16));
        output.WriteByte((byte)(pixel >> 8));
        output.WriteByte((byte)pixel);
        if (alphaChanged) output.WriteByte((byte)((uint)pixel >> 24));
    }

    internal static void EncodeQoy(Stream output, int width, int height, int[] pixels)
    {
        bool alpha = HasAlpha(pixels);
        WriteQuiteOkHeader(output, width, height, true, alpha);
        Span<byte> block = stackalloc byte[6];
        Span<byte> a = stackalloc byte[4];
        Span<byte> previous = stackalloc byte[6];
        previous.Clear();
        byte previousAlpha = 255;
        for (int y = 0; y < height; y += 2)
        {
            for (int x = 0; x < width; x += 2)
            {
                int sumR = 0, sumG = 0, sumB = 0;
                for (int col = 0; col < 2; col++)
                    for (int row = 0; row < 2; row++)
                    {
                        int pixel = pixels[Math.Min(y + row, height - 1) * width + Math.Min(x + col, width - 1)];
                        int r = (pixel >> 16) & 255, g = (pixel >> 8) & 255, b = pixel & 255;
                        int sample = 2 * col + row;
                        block[sample] = (byte)((1_254_097 * r + 2_462_056 * g + 478_151 * b) >> 22);
                        a[sample] = (byte)((uint)pixel >> 24);
                        sumR += r;
                        sumG += g;
                        sumB += b;
                    }
                block[4] = (byte)Math.Clamp((134_217_728 - 44_233 * sumR - 86_839 * sumG + (sumB << 17) + (1 << 19)) >> 20, 0, 255);
                block[5] = (byte)Math.Clamp((134_217_728 + (sumR << 17) - 109_757 * sumG - 21_315 * sumB + (1 << 19)) >> 20, 0, 255);
                if (alpha)
                {
                    bool uniform = a[0] == a[1] && a[1] == a[2] && a[2] == a[3];
                    if (!uniform)
                    {
                        output.WriteByte(0xfb);
                        output.Write(a);
                    }
                    else if (a[0] != previousAlpha)
                    {
                        output.WriteByte(0xf8);
                        output.WriteByte(a[0]);
                    }
                    previousAlpha = a[2];
                }
                WriteQoyColor(output, previous, block);
                block.CopyTo(previous);
            }
        }
        output.Write([255, 255, 255, 255, 255, 255, 255, 255]);
    }

    private static void WriteQoyColor(Stream output, ReadOnlySpan<byte> previous, ReadOnlySpan<byte> block)
    {
        if (block[0] == previous[2] && block[1] == previous[3] && block[2..].SequenceEqual(previous[2..]))
        {
            output.WriteByte(0xfc);
            return;
        }

        Span<int> luma = [
            unchecked((sbyte)(block[0] - previous[2])), unchecked((sbyte)(block[1] - previous[3])),
            unchecked((sbyte)(block[2] - block[0])), unchecked((sbyte)(block[3] - block[1]))];
        int cb = unchecked((sbyte)(block[4] - previous[4]));
        int cr = unchecked((sbyte)(block[5] - previous[5]));
        foreach (var (tag, yBits, cbBits, crBits, extraBytes) in QoyDiffLayouts)
        {
            int yBias = 1 << (yBits - 1), cbBias = 1 << (cbBits - 1), crBias = 1 << (crBits - 1);
            if ((uint)(cb + cbBias) >= 2u * cbBias || (uint)(cr + crBias) >= 2u * crBias ||
                (uint)(luma[0] + yBias) >= 2u * yBias || (uint)(luma[1] + yBias) >= 2u * yBias ||
                (uint)(luma[2] + yBias) >= 2u * yBias || (uint)(luma[3] + yBias) >= 2u * yBias)
                continue;
            ulong packed = 0;
            foreach (int delta in luma) packed = (packed << yBits) | (uint)(delta + yBias);
            packed = (packed << cbBits) | (uint)(cb + cbBias);
            packed = (packed << crBits) | (uint)(cr + crBias);
            output.WriteByte((byte)(tag | (int)(packed >> (extraBytes * 8))));
            for (int i = extraBytes - 1; i >= 0; i--) output.WriteByte((byte)(packed >> (8 * i)));
            return;
        }
        output.WriteByte(0xfe);
        output.Write(block);
    }
}
