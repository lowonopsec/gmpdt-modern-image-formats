// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;

namespace Gmpdt.ModernCodecs;

// Internal frame used by the moved codec implementations (ARGB pixels).
internal sealed record LegacyRasterFrame(int Width, int Height, int[] Argb);

internal static partial class LegacyRasterDecoder
{
    internal const int MaxBytes = 32 * 1024 * 1024;
    internal const int MaxSide = 16384;
    internal const int MaxPixels = 16 * 1024 * 1024;

    internal static int PixelCount(long width, long height)
    {
        if (width < 1 || height < 1 || width > MaxSide || height > MaxSide || width * height > MaxPixels)
            throw new InvalidDataException($"Image dimensions exceed the codec limit ({MaxSide} per side, {MaxPixels:N0} pixels).");
        return (int)(width * height);
    }

    internal static int Argb(byte r, byte g, byte b, byte a = 255) =>
        unchecked((int)((uint)a << 24 | (uint)r << 16 | (uint)g << 8 | b));
}
