// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using SharpAstro.Codecs.Abstractions;
using SharpAstro.Jxl;
using SharpAstro.Jxr;

namespace Gmpdt.ModernCodecs;

internal static partial class LegacyRasterDecoder
{
    internal static LegacyRasterFrame DecodeJpegXl(ReadOnlySpan<byte> bytes) => DecodeJpegX<JxlImageDecoder>(bytes);

    internal static LegacyRasterFrame DecodeJpegXr(ReadOnlySpan<byte> bytes)
    {
        var file = JxrContainer.Read(bytes);
        PixelCount(file.Width, file.Height);
        CheckJpegXrCodestream(file.Codestream, file.Width, file.Height);
        if (file.AlphaCodestream is { } alpha) CheckJpegXrCodestream(alpha, file.Width, file.Height);
        return DecodeJpegX<JxrImageDecoder>(bytes);
    }

    private static void CheckJpegXrCodestream(byte[] bytes, uint width, uint height)
    {
        var reader = new BitReader(bytes);
        var header = ImageHeader.Read(ref reader);
        if ((long)header.WidthMinus1 + 1 != width || (long)header.HeightMinus1 + 1 != height)
            throw new InvalidDataException("JPEG XR container and codestream dimensions differ.");
        int tileCount = (header.NumVerTilesMinus1 + 1) * (header.NumHorTilesMinus1 + 1);
        if (tileCount > 4096) throw new InvalidDataException("JPEG XR contains too many tiles.");
    }

    internal static LegacyRasterFrame DecodeJpegX<T>(ReadOnlySpan<byte> bytes) where T : IImageDecoder
    {
        if (!T.TryReadInfo(bytes, out var info))
            throw new InvalidDataException("This JPEG XL or JPEG XR profile is unsupported or its header is invalid.");
        if (info.SampleFormat == SampleFormat.Float32)
            throw new InvalidDataException("Floating-point JPEG XL and JPEG XR need an HDR import workflow.");
        int count = PixelCount(info.Width, info.Height);
        var rgba = new byte[count * 4];
        if (!T.TryDecodeIntoRgba8(bytes, rgba))
            throw new InvalidDataException("This JPEG XL or JPEG XR image could not be decoded.");
        var pixels = new int[count];
        for (int i = 0, p = 0; i < count; i++, p += 4)
            pixels[i] = Argb(rgba[p], rgba[p + 1], rgba[p + 2], rgba[p + 3]);
        return new(info.Width, info.Height, pixels);
    }
}

internal static partial class LegacyRasterEncoder
{
    internal static void WriteJpegX(Stream output, int width, int height, int[] pixels, bool xr)
    {
        var red = new int[pixels.Length];
        var green = new int[pixels.Length];
        var blue = new int[pixels.Length];
        int[] alpha = xr && HasAlpha(pixels) ? new int[pixels.Length] : null;
        for (int i = 0; i < pixels.Length; i++)
        {
            red[i] = (pixels[i] >> 16) & 255;
            green[i] = (pixels[i] >> 8) & 255;
            blue[i] = pixels[i] & 255;
            if (alpha != null) alpha[i] = (int)((uint)pixels[i] >> 24);
        }
        if (alpha != null) output.Write(JxrImageCodec.EncodeRgba32(red, green, blue, alpha, width, height));
        else if (xr) output.Write(JxrImageCodec.EncodeRgb24(red, green, blue, width, height));
        else output.Write(JxlImageCodec.EncodeRgb24(red, green, blue, width, height));
    }
}
