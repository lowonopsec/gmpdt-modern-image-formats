// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;
using Avalonia.Headless.XUnit;
using PaintClone;
using Xunit;

namespace Gmpdt.UiTests;

public sealed class ModernCodecPackTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "ModernCodecFixtures", name);
    private static readonly string[] Formats = ["qoi", "qoy", "jls", "jxl", "jxr", "jp2", "j2k"];
    private static readonly string[] NativeFormats = ["bpg", "flif", "fuif", "jph", "heic", "avif"];

    [AvaloniaFact]
    public void PackEnablesFileOpenAndExportWithoutChangingBuiltInFormats()
    {
        string folder = Directory.CreateTempSubdirectory("gmpdt-modern-codec-").FullName;
        try
        {
            var registry = new ImageCodecRegistry(folder);
            var pack = ImageCodecPack.ReadFile(Fixture("modern-image-formats.gmpdtcodecs"));
            Assert.Equal(Formats.Concat(NativeFormats).Order(StringComparer.Ordinal), pack.Codecs);
            Assert.False(DocumentIo.CanOpen("image.qoy", registry));
            Assert.True(registry.Install(pack));
            var installed = new ImageCodecRegistry(folder);
            foreach (string id in Formats)
            {
                string path = "image." + id;
                Assert.True(DocumentIo.CanOpen(path, installed));
                if (ImageCodecs.CanOpen(path)) continue;
                Assert.Contains("*." + id, installed.Patterns());
                Assert.Single(MainWindow.ExportTypes(installed), item => item.Patterns?.Contains("*." + id) == true);
                Assert.False(DocumentIo.CanSave("." + id));
            }
            installed.StartupDisabled = true;
            Assert.False(DocumentIo.CanOpen("image.qoy", installed));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [AvaloniaFact]
    public void InstalledNativeWorkersRoundTripFlatFlifAndFuif()
    {
        string fixtureDirectory = Environment.GetEnvironmentVariable("GMPDT_NATIVE_CODEC_FIXTURES");
        if (!NativeImageCodecWorker.Available("flif") && string.IsNullOrEmpty(fixtureDirectory) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GmpdtNativeCodecAssets"))) return;
        string folder = Directory.CreateTempSubdirectory("gmpdt-native-codec-").FullName;
        try
        {
            var registry = new ImageCodecRegistry(Path.Combine(folder, "settings"));
            registry.Install(ImageCodecPack.ReadFile(Fixture("modern-image-formats.gmpdtcodecs")));
            using var document = new Document(17, 13);
            var layer = Px.Make(17, 13);
            document.Layers.Add(new Layer(layer, "Native format test"));
            var pixels = Enumerable.Range(0, 17 * 13).Select(i =>
                LegacyRasterDecoder.Argb((byte)(3 * i), (byte)(7 * i), (byte)i, (byte)(i % 3 == 0 ? 99 : 255))).ToArray();
            Px.Set(layer, pixels);
            foreach (string id in new[] { "flif", "fuif" })
            {
                var path = Path.Combine(folder, "image." + id);
                Assert.True(DocumentIo.CanOpen(path, registry));
                DocumentIo.Export(document, layer, path, registry, overwrite: false);
                using var roundTrip = DocumentIo.Open(path, registry);
                Assert.Equal(pixels, Px.Get(roundTrip.Active.Bmp));
                Assert.Null(roundTrip.FilePath);
            }
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [AvaloniaFact]
    public void OpensExternalFilesWithNativeDecoders()
    {
        string fixtures = Environment.GetEnvironmentVariable("GMPDT_NATIVE_CODEC_FIXTURES");
        if (string.IsNullOrEmpty(fixtures)) return;
        string folder = Directory.CreateTempSubdirectory("gmpdt-native-import-").FullName;
        try
        {
            var registry = new ImageCodecRegistry(folder);
            registry.Install(ImageCodecPack.ReadFile(Fixture("modern-image-formats.gmpdtcodecs")));
            foreach (var (id, width, height) in new[] { ("bpg", 31, 32), ("jph", 20, 20),
                         ("heic", 451, 461), ("avif", 256, 256) })
            {
                string path = Path.Combine(fixtures, "reference." + id);
                Assert.True(DocumentIo.CanOpen(path, registry), id);
                using var document = DocumentIo.Open(path, registry);
                Assert.Equal((width, height), (document.W, document.H));
                Assert.Null(document.FilePath);
                Assert.DoesNotContain(MainWindow.ExportTypes(registry), type =>
                    type.Patterns?.Contains("*." + id) == true);
            }
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [AvaloniaFact]
    public void ImportsAndExportsEachCodecWithExactPixelsOrItsDocumentedConversion()
    {
        const int width = 19, height = 17;
        string folder = Directory.CreateTempSubdirectory("gmpdt-modern-codec-").FullName;
        try
        {
            var registry = new ImageCodecRegistry(Path.Combine(folder, "settings"));
            registry.Install(ImageCodecPack.ReadFile(Fixture("modern-image-formats.gmpdtcodecs")));
            foreach (string id in Formats)
            {
                using var doc = new Document(width, height);
                var image = Px.Make(width, height);
                doc.Layers.Add(new Layer(image, "Pattern"));
                var pixels = new int[width * height];
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        byte r = (byte)(x * 13), g = (byte)(y * 11), b = (byte)(x * 7 + y * 5);
                        byte a = (byte)((x + y) % 4 == 0 ? 128 : 255);
                        pixels[y * width + x] = id == "qoy"
                            ? LegacyRasterDecoder.Argb(r, r, r, a) : LegacyRasterDecoder.Argb(r, g, b, a);
                    }
                Px.Set(image, pixels);
                string path = Path.Combine(folder, "image." + id);
                if (ImageCodecs.CanOpen(path)) LegacyRasterEncoder.WriteFile(path, id, image);
                else DocumentIo.Export(doc, image, path, registry, overwrite: false);
                var frame = LegacyRasterDecoder.Decode(id, File.ReadAllBytes(path));
                Assert.Equal((width, height), (frame.Width, frame.Height));
                var expected = LegacyRasterEncoder.PreservesAlpha(id)
                    ? pixels : pixels.Select(LegacyRasterEncoder.OnWhite).ToArray();
                Assert.True(expected.SequenceEqual(frame.Argb), id + " round trip changed pixels");
                if (ImageCodecs.CanOpen(path)) continue;
                using var imported = DocumentIo.Open(path, registry);
                Assert.Null(imported.FilePath);
                Assert.Equal(expected, Px.Get(imported.Active.Bmp));
                using var flat = imported.CopyExportComposite();
                Assert.Throws<InvalidOperationException>(() => DocumentIo.Export(imported, flat, path, registry));
            }
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Theory]
    [InlineData("qoi")]
    [InlineData("jls")]
    [InlineData("jp2")]
    [InlineData("j2k")]
    public void ImportsIndependentlyEncodedRgbSamples(string id)
    {
        var frame = LegacyRasterDecoder.Decode(id, File.ReadAllBytes(Fixture("reference." + id)));
        Assert.Equal((16, 12), (frame.Width, frame.Height));
        for (int i = 0; i < frame.Argb.Length; i++)
        {
            int x = i % frame.Width, y = i / frame.Width;
            Assert.Equal(LegacyRasterDecoder.Argb((byte)(x * 15), (byte)(y * 19), (byte)(x * 7 + y * 3)), frame.Argb[i]);
        }
    }

    [Fact]
    public void QuiteOkReadersRejectAChunkOverrunOrAnOversizeHeader()
    {
        byte[] qoi = [.. "qoif"u8, 0, 0, 0, 1, 0, 0, 0, 1, 3, 0, 0xc1, 0, 0, 0, 0, 0, 0, 0, 1];
        Assert.Throws<InvalidDataException>(() => LegacyRasterDecoder.Decode("qoi", qoi));
        byte[] qoy = [.. "qoyf"u8, 0, 0, 0, 1, 0, 0, 0, 1, 3, 0, 0xfd, 0, 255, 255, 255, 255, 255, 255, 255, 255];
        Assert.Throws<InvalidDataException>(() => LegacyRasterDecoder.Decode("qoy", qoy));
        BinaryPrimitives.WriteUInt32BigEndian(qoy.AsSpan(4), uint.MaxValue);
        Assert.Throws<InvalidDataException>(() => LegacyRasterDecoder.Decode("qoy", qoy));
    }
}
