// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Gmpdt.ModernCodecs;

internal static class NativeImageCodecWorker
{
    private static string Folder = "";

    internal static void Configure(string folder) => Folder = folder;
    private static string ProgramPath(string id)
    {
        string name = id == "fuif" ? "gmpdt-fuif-codec" : "gmpdt-image-codecs";
        return Path.Combine(Folder, OperatingSystem.IsWindows() ? name + ".exe" : name);
    }

    internal static bool Handles(string id) => id is "bpg" or "flif" or "fuif" or "jph" or "heic" or "avif";

    internal static bool Available(string id) => Folder.Length > 0 && File.Exists(ProgramPath(id)) &&
        (id is not ("heic" or "avif") ||
         File.Exists(Path.Combine(Folder, OperatingSystem.IsWindows() ? "heif.dll" : "libheif.so")));

    internal static LegacyRasterFrame Decode(string id, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 4) throw new InvalidDataException("Incomplete codec image header.");
        return RunAsync(id, "decode", bytes.ToArray(), ReadFrame).GetAwaiter().GetResult();
    }

    internal static byte[] Encode(string id, int width, int height, int[] pixels)
    {
        int count = LegacyRasterDecoder.PixelCount(width, height);
        var input = new byte[8 + 4 * count];
        BinaryPrimitives.WriteInt32LittleEndian(input, width);
        BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(4), height);
        for (int i = 0, p = 8; i < count; i++, p += 4)
        {
            int pixel = pixels[i];
            input[p] = (byte)(pixel >> 16);
            input[p + 1] = (byte)(pixel >> 8);
            input[p + 2] = (byte)pixel;
            input[p + 3] = (byte)((uint)pixel >> 24);
        }
        return RunAsync(id, "encode", input, ReadEncoded).GetAwaiter().GetResult();
    }

    private static async Task<T> RunAsync<T>(string id, string operation, byte[] input,
        Func<Stream, CancellationToken, Task<T>> read)
    {
        if (!Handles(id) || !Available(id))
            throw new NotSupportedException("This GMPDT build does not include the worker for this codec.");
        var start = new ProcessStartInfo(ProgramPath(id))
        {
            WorkingDirectory = Folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(operation);
        start.ArgumentList.Add(id);
        start.Environment.Remove("LIBHEIF_PLUGIN_PATH");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var worker = Process.Start(start) ?? throw new IOException("The GMPDT codec worker could not start.");
        try
        {
            var write = WriteInput(worker.StandardInput.BaseStream, input, deadline.Token);
            var result = read(worker.StandardOutput.BaseStream, deadline.Token);
            var errors = worker.StandardError.BaseStream.CopyToAsync(Stream.Null, deadline.Token);
            await Task.WhenAll(write, result, errors, worker.WaitForExitAsync())
                .WaitAsync(deadline.Token).ConfigureAwait(false);
            if (worker.ExitCode != 0) throw new InvalidDataException($"Could not {operation} this {id.ToUpperInvariant()} image.");
            return await result.ConfigureAwait(false);
        }
        catch (OperationCanceledException ex)
        {
            throw new InvalidDataException("The codec exceeded its processing time limit.", ex);
        }
        catch (IOException ex)
        {
            throw new InvalidDataException($"The {id.ToUpperInvariant()} worker returned an incomplete image.", ex);
        }
        finally
        {
            if (!worker.HasExited)
            {
                try { worker.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) when (worker.HasExited) { }
            }
        }
    }

    private static async Task WriteInput(Stream stream, byte[] input, CancellationToken token)
    {
        using (stream) await stream.WriteAsync(input, token).ConfigureAwait(false);
    }

    private static async Task<LegacyRasterFrame> ReadFrame(Stream output, CancellationToken token)
    {
        var header = new byte[8];
        await output.ReadExactlyAsync(header, token).ConfigureAwait(false);
        int width = BinaryPrimitives.ReadInt32LittleEndian(header);
        int height = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
        var pixels = new int[LegacyRasterDecoder.PixelCount(width, height)];
        var row = new byte[width * 4];
        for (int y = 0; y < height; y++)
        {
            await output.ReadExactlyAsync(row, token).ConfigureAwait(false);
            for (int x = 0, p = 0; x < width; x++, p += 4)
                pixels[y * width + x] = LegacyRasterDecoder.Argb(row[p], row[p + 1], row[p + 2], row[p + 3]);
        }
        if (await output.ReadAsync(header.AsMemory(0, 1), token).ConfigureAwait(false) != 0)
            throw new InvalidDataException("Unexpected extra pixel data from the codec worker.");
        return new(width, height, pixels);
    }

    private static async Task<byte[]> ReadEncoded(Stream output, CancellationToken token)
    {
        using var encoded = new MemoryStream();
        var buffer = new byte[65536];
        int count;
        while ((count = await output.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
        {
            if (encoded.Length + count > LegacyRasterDecoder.MaxBytes)
                throw new InvalidDataException("Encoded image exceeds the codec pack byte limit.");
            encoded.Write(buffer, 0, count);
        }
        if (encoded.Length == 0) throw new InvalidDataException("The codec worker produced no output.");
        return encoded.ToArray();
    }
}
