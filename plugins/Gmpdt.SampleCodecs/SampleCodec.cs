// SPDX-License-Identifier: GPL-3.0-or-later
// Sample third-party codec plugin: a deliberately tiny grayscale format
// ("XYZG": magic, little-endian width/height, then one gray byte per pixel).
// It exists to prove that entirely new codecs can be built, packaged and
// installed without modifying or rebuilding GMPDT. See docs/CODEC-SDK.md.
using System;
using System.Collections.Generic;
using System.IO;
using Gmpdt.Codecs;

namespace Gmpdt.SampleCodecs;

public sealed class SampleCodecPlugin : ICodecPlugin
{
    public void Initialize(PluginContext context) { }

    public IReadOnlyList<IImageCodec> Codecs { get; } = new IImageCodec[] { new XyzCodec() };
}

internal sealed class XyzCodec : IImageCodec
{
    private static readonly byte[] Magic = { (byte)'X', (byte)'Y', (byte)'Z', (byte)'G' };

    // Namespaced third-party ID: the "example" namespace is owned by this
    // package's publisherId ("example") and cannot collide with or
    // impersonate the official bare codec IDs.
    public string Id => "example.xyz";
    public string DisplayName => "Sample Grayscale (XYZ)";
    public IReadOnlyList<string> Extensions => new[] { ".xyz" };
    public bool CanDecode => true;
    public bool CanEncode => true;
    public AlphaHandling Alpha => AlphaHandling.CompositeOnWhite;
    public string ConversionNote => "8-bit grayscale. Color and transparency are converted to gray on white.";

    public CodecImage Decode(ReadOnlyMemory<byte> data, CodecLimits limits)
    {
        limits.ValidateInput(data);
        var bytes = data.Span;
        if (bytes.Length < 12 || !bytes[..4].SequenceEqual(Magic))
            throw new InvalidDataException("Not an XYZ grayscale image.");
        int width = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]);
        int height = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]);
        int count = limits.PixelCount(width, height);
        if (bytes.Length != 12 + count)
            throw new InvalidDataException("XYZ grayscale data length does not match its header.");
        var rgba = new byte[count * 4];
        for (int i = 0, o = 0; i < count; i++, o += 4)
        {
            byte gray = bytes[12 + i];
            rgba[o] = rgba[o + 1] = rgba[o + 2] = gray;
            rgba[o + 3] = 255;
        }
        return new CodecImage(width, height, rgba, limits);
    }

    public byte[] Encode(CodecImage image, CodecLimits limits)
    {
        var output = new byte[12 + image.Width * image.Height];
        Magic.CopyTo(output, 0);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(4), image.Width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(8), image.Height);
        for (int i = 0, o = 0; i < image.Width * image.Height; i++, o += 4)
            output[12 + i] = image.Rgba[o]; // host composited onto white; take red as gray
        limits.ValidateEncoded(output);
        return output;
    }
}
