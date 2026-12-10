# Integrating Modern Image Formats into GMPDT

This document describes how the implementation in this repository is
integrated into [GMPDT-Open](https://github.com/lowonopsec/GMPDT-Open) and
how to reproduce a compatible build.

## Baseline

- GMPDT-Open commit:
  `6ff6d9a0c2ff08fbd4cf15a1535c91a4b147eb83`
  (“Support drag-and-drop install for codecs, plugins, brushes, and
  palettes”, released as `unified-6ff6d9a`).
- The local integration history used for the packaged builds is two commits
  on top of a tree-identical baseline:
  `613b0a4` “Add modern image format codec pack” and `a733848` “Complete the
  modern codec pack with bounded native workers”.
  [`GMPDT-modern-codec-pack.patch`](../GMPDT-modern-codec-pack.patch) is the
  binary-safe diff of those two commits against the baseline
  (`git diff --binary <baseline> HEAD`, 34 files) and applies cleanly to the
  public baseline.

## Apply the patch

From a GMPDT-Open checkout at the baseline commit:

```sh
git apply GMPDT-modern-codec-pack.patch
```

The patch is authoritative for files that this repository carries as full
copies for reference — project files, `DocumentIo.cs`, `MainWindow.axaml.cs`,
the Avalonia workflow, the release-assembly scripts and
`docs/CODEC-PACKS.md` — because it records the exact change against the
baseline. The new codec and worker sources are also present under `src/`
here, identical to the files the patch adds:

- `src/Gmpdt.Core/QuiteOkRasterCodecs.cs` — QOI and QOY readers/writers.
- `src/Gmpdt.Core/JpegLsRasterCodec.cs` — JPEG-LS via CharLS.Managed.
- `src/Gmpdt.Core/Jpeg2000RasterCodec.cs` — JPEG 2000 via CoreJ2K.
- `src/Gmpdt.Core/JpegXRasterCodecs.cs` — JPEG XR via SharpAstro.Jxr,
  JPEG XL via SharpAstro.Jxl.
- `src/Gmpdt.Core/NativeImageCodecWorker.cs` — bounded bridge to the
  native workers (BPG, FLIF, FUIF, HTJ2K, HEIC, AVIF).
- `src/Gmpdt.Core/ImageCodecPack.cs` — the pack registry extended with the
  thirteen modern codec IDs.
- `src/native-codecs/` — C++ worker entry points (`main.cpp`, `raster.cpp`,
  `heif.cpp`, `fuif.cpp`, `worker.hpp`).

## Build the native workers

Requirements: Python 3.12 or later and Zig 0.15.2. The setup script
downloads the pinned Zig archive, verifies its SHA-256 hash, and runs
`scripts/build-native-image-codecs.py`, which downloads the pinned upstream
archives (libbpg, FLIF, FUIF, OpenJPEG, libheif and the PhotoSauce libheif
runtime package), verifies each SHA-256 hash recorded in that script and in
`licenses/native/SOURCE-ARCHIVES.txt`, and compiles:

- `gmpdt-image-codecs` — BPG, FLIF, HTJ2K and HEIC/AVIF decoding and FLIF
  encoding, plus the `libheif` runtime library (`heif.dll` on Windows,
  `libheif.so` on Linux).
- `gmpdt-fuif-codec` — FUIF decoding and encoding.

```powershell
# Windows worker (win-x64), from the GMPDT-Open root after applying the patch:
.\scripts\setup-native-image-codecs.ps1 -Rid win-x64 `
  -WorkDir <work-dir> -Output <worker-output-dir>
```

For `linux-x64`, pass `-Rid linux-x64` (the script runs under PowerShell on
either host; the Linux Zig archive is used for the Linux worker).

## Build GMPDT

Build or publish the desktop project with the worker output directory
available as `GmpdtNativeCodecAssets` — for example the
`GMPDT_NATIVE_CODEC_ASSETS`/`GmpdtNativeCodecAssets` property wired by the
patch in `src/Gmpdt.Desktop/Gmpdt.Desktop.csproj` and the
`avalonia-cross-platform.yml` portable job. Without the assets, the six
native formats are unavailable at runtime and GMPDT hides them; the seven
managed formats (QOI, QOY, JPEG-LS, JPEG XL, JPEG XR, JP2, J2K) work
without native workers.

Then install `modern-image-formats.gmpdtcodecs` in the built editor via
drag-and-drop or **Settings → Plugins → Image Codec Packs… → Install
Pack…**, and use **File → Open** / **File → Export**.

## Tests

- `tests/ModernCodecPackTests.cs` (in `tests/Gmpdt.UiTests/` in GMPDT)
  checks pack installation, per-format round trips with exact pixels (or the
  documented colour conversion), rejection of oversize/overrun QOI/QOY
  headers, and decoding of the independently encoded reference samples in
  `samples/` (16 × 12 RGB ramp encoded with FFmpeg; every pixel is checked).
- FLIF/FUIF round trips run when the native workers are installed.
- BPG, HTJ2K, HEIC and AVIF import tests run when the
  `GMPDT_NATIVE_CODEC_FIXTURES` environment variable points at a directory
  containing `reference.bpg`, `reference.jph`, `reference.heic` and
  `reference.avif` fixtures; without it those cases are skipped by design.

## Compatibility verification

- The patch applies cleanly (`git apply --check`) to a pristine checkout of
  the public baseline `6ff6d9a`.
- The manifest uses the existing codec-pack schema (`schemaVersion: 1`,
  `name`, unique `codecs` IDs); the public release's parser accepts the
  schema but rejects the new IDs until a build containing them is used —
  which is why the releases of this repository ship compatible builds.
- The packaged Windows/Linux builds in this repository's releases were built
  from the baseline tree plus the two integration commits above; each
  archive's `BUILD-INFO.txt` records the integration commit (`a733848`) and
  its `PACKAGE-FILES.txt`/`third-party-notices/` cover every redistributed
  file in the archive.
