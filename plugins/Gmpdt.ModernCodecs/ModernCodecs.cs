// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using Gmpdt.Codecs;

namespace Gmpdt.ModernCodecs;

/// <summary>Entry point discovered by the GMPDT codec host.</summary>
public sealed class ModernCodecPlugin : ICodecPlugin
{
    public void Initialize(PluginContext context) =>
        NativeImageCodecWorker.Configure(context.NativeDirectory);

    public IReadOnlyList<IImageCodec> Codecs { get; } = new IImageCodec[]
    {
        new QoiCodec(), new QoyCodec(), new JpegLsCodec(), new JpegXlCodec(), new JpegXrCodec(),
        new Jp2Codec(), new J2kCodec(), new BpgCodec(), new FlifCodec(), new FuifCodec(),
        new JphCodec(), new HeicCodec(), new AvifCodec(),
    };
}

internal static class ModernFrameConversion
{
    public static CodecImage ToCodecImage(LegacyRasterFrame frame, CodecLimits limits)
    {
        var rgba = new byte[frame.Argb.Length * 4];
        for (int i = 0, o = 0; i < frame.Argb.Length; i++, o += 4)
        {
            int p = frame.Argb[i];
            rgba[o] = (byte)(p >> 16);
            rgba[o + 1] = (byte)(p >> 8);
            rgba[o + 2] = (byte)p;
            rgba[o + 3] = (byte)((uint)p >> 24);
        }
        return new CodecImage(frame.Width, frame.Height, rgba, limits);
    }

    public static int[] ToArgb(CodecImage image)
    {
        var argb = new int[image.Width * image.Height];
        for (int i = 0, o = 0; i < argb.Length; i++, o += 4)
            argb[i] = unchecked((int)((uint)image.Rgba[o + 3] << 24 | (uint)image.Rgba[o] << 16 | (uint)image.Rgba[o + 1] << 8 | image.Rgba[o + 2]));
        return argb;
    }

    public static byte[] EncodeWith(Action<Stream, int, int, int[]> encode, CodecImage image, CodecLimits limits)
    {
        using var output = new MemoryStream();
        encode(output, image.Width, image.Height, ToArgb(image));
        var bytes = output.ToArray();
        limits.ValidateEncoded(bytes);
        return bytes;
    }
}

internal abstract class ModernCodec : IImageCodec
{
    public abstract string Id { get; }
    public abstract string DisplayName { get; }
    public abstract IReadOnlyList<string> Extensions { get; }
    public virtual IReadOnlyList<string> ExportExtensions => CanEncode ? Extensions : Array.Empty<string>();
    public virtual bool CanDecode => true;
    public virtual bool CanEncode => true;
    public virtual AlphaHandling Alpha => AlphaHandling.Preserve;
    public virtual string? ConversionNote => null;
    public abstract CodecImage Decode(ReadOnlyMemory<byte> data, CodecLimits limits);
    public virtual byte[] Encode(CodecImage image, CodecLimits limits) =>
        throw new NotSupportedException("This codec supports import only.");

    protected CodecImage DecodeFrame(Func<LegacyRasterFrame> decode, CodecLimits limits) =>
        ModernFrameConversion.ToCodecImage(decode(), limits);
}

internal sealed class QoiCodec : ModernCodec
{
    public override string Id => "qoi";
    public override string DisplayName => "Quite OK Image";
    public override IReadOnlyList<string> Extensions => new[] { ".qoi" };
    public override string ConversionNote => "8-bit RGB + alpha; transparency is preserved.";
    public override CodecImage Decode(ReadOnlyMemory<byte> data, CodecLimits limits)
    { limits.ValidateInput(data); return DecodeFrame(() => LegacyRasterDecoder.DecodeQoi(data.Span), limits); }
    public override byte[] Encode(CodecImage image, CodecLimits limits) =>
        ModernFrameConversion.EncodeWith(LegacyRasterEncoder.EncodeQoi, image, limits);
}

internal sealed class QoyCodec : ModernCodec
{
    public override string Id => "qoy";
    public override string DisplayName => "Quite OK YCbCr420A";
    public override IReadOnlyList<string> Extensions => new[] { ".qoy" };
    public override string ConversionNote => "8-bit YCbCr 4:2:0 with alpha. Converting RGB and sharing chroma between pixels can change colors.";
    public override CodecImage Decode(ReadOnlyMemory<byte> data, CodecLimits limits)
    { limits.ValidateInput(data); return DecodeFrame(() => LegacyRasterDecoder.DecodeQoy(data.Span), limits); }
    public override byte[] Encode(CodecImage image, CodecLimits limits) =>
        ModernFrameConversion.EncodeWith(LegacyRasterEncoder.EncodeQoy, image, limits);
}

internal sealed class JpegLsCodec : ModernCodec
{
    public override string Id => "jls";
    public override string DisplayName => "JPEG-LS";
    public override IReadOnlyList<string> Extensions => new[] { ".jls" };
    public override AlphaHandling Alpha => AlphaHandling.CompositeOnWhite;
    public override string ConversionNote => "Lossless 8-bit RGB. Transparency is composited onto white.";
    public override CodecImage Decode(ReadOnlyMemory<byte> data, CodecLimits limits)
    { limits.ValidateInput(data); return DecodeFrame(() => LegacyRasterDecoder.DecodeJpegLs(data.Span), limits); }
    public override byte[] Encode(CodecImage image, CodecLimits limits) =>
        ModernFrameConversion.EncodeWith(LegacyRasterEncoder.EncodeJpegLs, image, limits);
}

internal sealed class JpegXlCodec : ModernCodec
{
    public override string Id => "jxl";
    public override string DisplayName => "JPEG XL";
    public override IReadOnlyList<string> Extensions => new[] { ".jxl" };
    public override AlphaHandling Alpha => AlphaHandling.CompositeOnWhite;
    public override string ConversionNote => "Lossless 8-bit RGB. Transparency is composited onto white.";
    public override CodecImage Decode(ReadOnlyMemory<byte> data, CodecLimits limits)
    { limits.ValidateInput(data); return DecodeFrame(() => LegacyRasterDecoder.DecodeJpegXl(data.Span), limits); }
    public override byte[] Encode(CodecImage image, CodecLimits limits) =>
        ModernFrameConversion.EncodeWith((s, w, h, p) => LegacyRasterEncoder.WriteJpegX(s, w, h, p, xr: false), image, limits);
}

internal sealed class JpegXrCodec : ModernCodec
{
    public override string Id => "jxr";
    public override string DisplayName => "JPEG XR";
    public override IReadOnlyList<string> Extensions => new[] { ".jxr" };
    public override string ConversionNote => "8-bit RGB + alpha; transparency is preserved.";
    public override CodecImage Decode(ReadOnlyMemory<byte> data, CodecLimits limits)
    { limits.ValidateInput(data); return DecodeFrame(() => LegacyRasterDecoder.DecodeJpegXr(data.Span), limits); }
    public override byte[] Encode(CodecImage image, CodecLimits limits) =>
        ModernFrameConversion.EncodeWith((s, w, h, p) => LegacyRasterEncoder.WriteJpegX(s, w, h, p, xr: true), image, limits);
}

internal sealed class Jp2Codec : ModernCodec
{
    public override string Id => "jp2";
    public override string DisplayName => "JPEG 2000 (JP2 container)";
    public override IReadOnlyList<string> Extensions => new[] { ".jp2" };
    public override AlphaHandling Alpha => AlphaHandling.CompositeOnWhite;
    public override string ConversionNote => "Lossless 8-bit RGB. Transparency is composited onto white.";
    public override CodecImage Decode(ReadOnlyMemory<byte> data, CodecLimits limits)
    { limits.ValidateInput(data); return DecodeFrame(() => LegacyRasterDecoder.DecodeJpeg2000(data.Span, true), limits); }
    public override byte[] Encode(CodecImage image, CodecLimits limits) =>
        ModernFrameConversion.EncodeWith((s, w, h, p) => LegacyRasterEncoder.EncodeJpeg2000(s, w, h, p, container: true), image, limits);
}

internal sealed class J2kCodec : ModernCodec
{
    public override string Id => "j2k";
    public override string DisplayName => "JPEG 2000 (raw codestream)";
    public override IReadOnlyList<string> Extensions => new[] { ".j2k" };
    public override AlphaHandling Alpha => AlphaHandling.CompositeOnWhite;
    public override string ConversionNote => "Lossless 8-bit RGB. Transparency is composited onto white.";
    public override CodecImage Decode(ReadOnlyMemory<byte> data, CodecLimits limits)
    { limits.ValidateInput(data); return DecodeFrame(() => LegacyRasterDecoder.DecodeJpeg2000(data.Span, false), limits); }
    public override byte[] Encode(CodecImage image, CodecLimits limits) =>
        ModernFrameConversion.EncodeWith((s, w, h, p) => LegacyRasterEncoder.EncodeJpeg2000(s, w, h, p, container: false), image, limits);
}

internal abstract class NativeDecodeOnlyCodec : ModernCodec
{
    public override bool CanEncode => false;
    public override CodecImage Decode(ReadOnlyMemory<byte> data, CodecLimits limits)
    {
        limits.ValidateInput(data);
        return DecodeFrame(() => NativeImageCodecWorker.Decode(Id, data.Span), limits);
    }
}

internal sealed class BpgCodec : NativeDecodeOnlyCodec
{
    public override string Id => "bpg";
    public override string DisplayName => "Better Portable Graphics (first frame)";
    public override IReadOnlyList<string> Extensions => new[] { ".bpg" };
}

internal sealed class FlifCodec : ModernCodec
{
    public override string Id => "flif";
    public override string DisplayName => "Free Lossless Image Format (still)";
    public override IReadOnlyList<string> Extensions => new[] { ".flif" };
    public override string ConversionNote => "8-bit RGB + alpha; transparency is preserved.";
    public override CodecImage Decode(ReadOnlyMemory<byte> data, CodecLimits limits)
    { limits.ValidateInput(data); return DecodeFrame(() => NativeImageCodecWorker.Decode(Id, data.Span), limits); }
    public override byte[] Encode(CodecImage image, CodecLimits limits) =>
        NativeImageCodecWorker.Encode(Id, image.Width, image.Height, ModernFrameConversion.ToArgb(image));
}

internal sealed class FuifCodec : ModernCodec
{
    public override string Id => "fuif";
    public override string DisplayName => "Free Universal Image Format (still)";
    public override IReadOnlyList<string> Extensions => new[] { ".fuif", ".fui" };
    public override string ConversionNote => "8-bit RGB + alpha; transparency is preserved.";
    public override CodecImage Decode(ReadOnlyMemory<byte> data, CodecLimits limits)
    { limits.ValidateInput(data); return DecodeFrame(() => NativeImageCodecWorker.Decode(Id, data.Span), limits); }
    public override byte[] Encode(CodecImage image, CodecLimits limits) =>
        NativeImageCodecWorker.Encode(Id, image.Width, image.Height, ModernFrameConversion.ToArgb(image));
}

internal sealed class JphCodec : NativeDecodeOnlyCodec
{
    public override string Id => "jph";
    public override string DisplayName => "High-Throughput JPEG 2000";
    public override IReadOnlyList<string> Extensions => new[] { ".jph" };
}

internal sealed class HeicCodec : NativeDecodeOnlyCodec
{
    public override string Id => "heic";
    public override string DisplayName => "HEIC (primary image)";
    public override IReadOnlyList<string> Extensions => new[] { ".heic" };
}

internal sealed class AvifCodec : NativeDecodeOnlyCodec
{
    public override string Id => "avif";
    public override string DisplayName => "AVIF (primary image)";
    public override IReadOnlyList<string> Extensions => new[] { ".avif" };
}
