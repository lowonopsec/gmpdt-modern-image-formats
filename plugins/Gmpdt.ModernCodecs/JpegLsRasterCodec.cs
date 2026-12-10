// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Buffers.Binary;
using System.IO;
using CharLS.Managed;

namespace Gmpdt.ModernCodecs;

internal static partial class LegacyRasterDecoder
{
    internal static LegacyRasterFrame DecodeJpegLs(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 4 || bytes[0] != 0xff || bytes[1] != 0xd8)
            throw new InvalidDataException("Invalid JPEG-LS header.");

        var decoder = new JpegLSDecoder(bytes.ToArray(), readHeader: true);
        var frame = decoder.FrameInfo;
        int count = PixelCount(frame.Width, frame.Height);
        int channels = frame.ComponentCount;
        int precision = frame.BitsPerSample;
        if (channels is not (1 or 3) || precision is < 2 or > 16)
            throw new InvalidDataException("JPEG-LS requires one grayscale or three RGB channels with 2–16 bits per sample.");

        int sampleBytes = precision <= 8 ? 1 : 2;
        byte[] source = new byte[checked(count * channels * sampleBytes)];
        if (decoder.GetDestinationSize() != source.Length)
            throw new InvalidDataException("Unexpected JPEG-LS sample layout.");
        decoder.Decode(source);
        for (int channel = 0; channel < channels; channel++)
            if (decoder.GetMappingTableId(channel) != 0)
                throw new InvalidDataException("JPEG-LS sample mapping tables are unsupported.");

        bool planar = decoder.GetInterleaveMode() == InterleaveMode.None;
        var pixels = new int[count];
        int step = planar ? count : 1;
        int maximum = (1 << precision) - 1;
        for (int i = 0; i < count; i++)
        {
            int first = planar ? i : i * channels;
            byte red = JpegLsSample(source, first, sampleBytes, maximum);
            byte green = channels == 1 ? red : JpegLsSample(source, first + step, sampleBytes, maximum);
            byte blue = channels == 1 ? red : JpegLsSample(source, first + 2 * step, sampleBytes, maximum);
            pixels[i] = Argb(red, green, blue);
        }
        return new(frame.Width, frame.Height, pixels);
    }

    private static byte JpegLsSample(byte[] source, int sample, int sampleBytes, int maximum)
    {
        int value = sampleBytes == 1 ? source[sample] :
            BitConverter.IsLittleEndian ? BinaryPrimitives.ReadUInt16LittleEndian(source.AsSpan(sample * 2)) :
            BinaryPrimitives.ReadUInt16BigEndian(source.AsSpan(sample * 2));
        if (value > maximum) throw new InvalidDataException("JPEG-LS sample exceeds its declared precision.");
        return (byte)((value * 255 + maximum / 2) / maximum);
    }
}

internal static partial class LegacyRasterEncoder
{
    internal static void EncodeJpegLs(Stream output, int width, int height, int[] pixels)
    {
        var rgb = new byte[checked(pixels.Length * 3)];
        for (int i = 0; i < pixels.Length; i++)
        {
            rgb[i * 3] = (byte)(pixels[i] >> 16);
            rgb[i * 3 + 1] = (byte)(pixels[i] >> 8);
            rgb[i * 3 + 2] = (byte)pixels[i];
        }
        var encoded = JpegLSEncoder.Encode(rgb, new FrameInfo(width, height, 8, 3), InterleaveMode.Sample);
        output.Write(encoded.Span);
    }
}
