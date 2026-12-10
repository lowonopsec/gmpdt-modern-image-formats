# Modern Image Formats for GMPDT

A codec pack for [GMPDT](https://github.com/lowonopsec/GMPDT-Open) that
enables thirteen newer image formats: JPEG XL, QOI, QOY, JPEG-LS, JPEG XR,
JPEG 2000 (JP2 and raw codestream), High-Throughput JPEG 2000 (HTJ2K), BPG,
FLIF, FUIF, HEIC and AVIF.

The installable pack is a single data-only JSON manifest,
[`modern-image-formats.gmpdtcodecs`](modern-image-formats.gmpdtcodecs). It
contains no executable code, external converter, command line, decoder path
or URL. It selects readers and writers by ID from a GMPDT build that already
contains them; this repository contains the complete implementation of those
readers, writers and native workers, plus the patch that integrates them
into GMPDT (see [Repository contents](#repository-contents)).

## Compatibility — read this first

A codec-pack manifest can only enable codecs that the running GMPDT build
already ships. The current public GMPDT release
(`unified-6ff6d9a`, commit
`6ff6d9a0c2ff08fbd4cf15a1535c91a4b147eb83`) supports codec packs and ships
the legacy formats, but it does **not** yet contain the modern codecs: on
that build, GMPDT rejects the modern IDs as unsupported.

Use one of these instead:

1. **The prebuilt builds in this repository's releases.** Each release
   provides Windows x64 and Linux x64 builds of GMPDT based on the public
   `6ff6d9a` release with this pack's implementation applied. They already
   include the manifest, the managed codecs and the native workers.
2. **Your own build.** Apply
   [`GMPDT-modern-codec-pack.patch`](GMPDT-modern-codec-pack.patch) to a
   GMPDT-Open checkout at `6ff6d9a`, build the native workers, then build
   GMPDT. Full steps are in [docs/INTEGRATION.md](docs/INTEGRATION.md).

## Installation

1. Download `modern-image-formats.gmpdtcodecs` from this repository (use the
   raw file, not the HTML page) or from the release assets. If a browser adds
   a `.txt` suffix, remove it.
2. In a compatible GMPDT build, drag the manifest onto the editor and
   confirm the format list, or install it through
   **Settings → Plugins → Image Codec Packs… → Install Pack…**.
3. Open images with **File → Open** and write copies with **File → Export**.

Installing or removing the pack never converts your files. Exports are
flattened still images written to a new path; GMPDT will not overwrite the
file you imported. Keep an editable copy (for example OpenRaster) for
layers and ongoing work.

## Supported formats

| Format | Extensions | Open (import) | Export |
| --- | --- | --- | --- |
| QOI (Quite OK Image) | `.qoi` | RGB or RGBA | Lossless 8-bit RGB/RGBA |
| QOY (Quite OK YCbCr 4:2:0 + alpha) | `.qoy` | YCbCr 4:2:0 with optional alpha | 8-bit YCbCr 4:2:0 with optional alpha; RGB conversion and shared chroma can change colours |
| JPEG-LS | `.jls` | Grayscale or RGB, 2–16 bits per sample | Lossless 8-bit RGB |
| JPEG XL | `.jxl` | Supported integer grayscale and RGB still images | Lossless 8-bit RGB |
| JPEG XR | `.jxr` | Supported integer grayscale, RGB and RGBA layouts | 8-bit RGB/RGBA |
| JPEG 2000 | `.jp2`, `.j2k` | Grayscale or RGB with full-resolution components, up to 16 bits per sample | Lossless 8-bit RGB, JP2 container or raw codestream |
| BPG | `.bpg` | First image frame, optional alpha | Import only |
| FLIF | `.flif` | Still image | Lossless 8-bit RGBA |
| FUIF | `.fuif`, `.fui` | Grayscale, gray-alpha, RGB or RGBA still image | Lossless 8-bit RGBA |
| HTJ2K (High-Throughput JPEG 2000) | `.jph` | Full-resolution grayscale or RGB components, up to 16 bits | Import only |
| HEIC | `.heic` | Primary still image, optional alpha | Import only |
| AVIF | `.avif` | Primary still image, optional alpha | Import only |

Notes and limits:

- Imported images open as flattened 8-bit images.
- JPEG XL support is limited to the bundled decoder's still-image profiles.
  Alpha-bearing JPEG XL, HDR editing and lossless reconstruction of an
  original JPEG stream are outside this pack. JPEG XR floating-point
  profiles are likewise outside this pack.
- Where a writer cannot preserve alpha, export composites onto white.
- Input limits match GMPDT's legacy pack: 32 MiB per file, at most 16,384
  pixels per side and 16,777,216 pixels in total.
- If a developer build already supplies one of these formats natively,
  GMPDT continues to use its existing codec.

## Releases and checksums

Release assets are the manifest, Windows and Linux builds with the modern
codecs integrated, the GMPDT integration patch, and `SHA256SUMS.txt`.

Verify a download before use:

```sh
# Linux / macOS
sha256sum -c SHA256SUMS.txt

# Windows (PowerShell)
Get-FileHash -Algorithm SHA256 .\GMPDT-modern-codecs-win-x64.zip
```

Compare the result with the matching line in `SHA256SUMS.txt`.

The Windows and Linux archives are framework-dependent GMPDT builds (a
.NET 10 runtime is required; see the GMPDT-Open release notes for the
runtime-included downloads). Extract the archive and run `GMPDT.exe`
(Windows) or `./GMPDT` (Linux) from the extracted `GMPDT` folder, then
install the manifest as described above. The archives are unsigned.

## Repository contents

| Path | Contents |
| --- | --- |
| `modern-image-formats.gmpdtcodecs` | The installable data-only manifest. |
| `GMPDT-modern-codec-pack.patch` | Binary-safe patch (including sample files) that integrates this pack into GMPDT-Open at `6ff6d9a`. This is the authoritative way to apply the changes to modified GMPDT files. |
| `src/Gmpdt.Core/` | Managed codec readers/writers (QOI/QOY, JPEG-LS, JPEG 2000, JPEG XR), the pack registry, the native-worker bridge, and the GMPDT core files they integrate with. |
| `src/native-codecs/` | C++ worker sources for BPG, FLIF, FUIF, HTJ2K (OpenJPEG) and HEIC/AVIF (libheif). |
| `scripts/` | `build-native-image-codecs.py` (pinned, hash-verified upstream archives built with Zig 0.15.2) and `setup-native-image-codecs.ps1` (downloads the pinned Zig toolchain). |
| `tests/` | `ModernCodecPackTests.cs`, the GMPDT UI test-suite tests for this pack. |
| `samples/` | Reference fixtures (`reference.qoi`, `.jls`, `.jp2`, `.j2k`), generated independently with FFmpeg from a 16 × 12 RGB ramp; the tests check every decoded pixel against that ramp. |
| `licenses/` | Managed and native third-party license texts. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). |
| `docs/INTEGRATION.md` | Applying the patch to GMPDT-Open, building the native workers and GMPDT, and running the tests. |
| `make_thumbnail.py`, `thumbnail.png` | Editable source and output for the pack artwork. Development script only; it is not part of the installable pack. |

## Building

Building a compatible GMPDT requires Python 3.12 or later and Zig 0.15.2 for
the six native-worker formats (BPG, FLIF, FUIF, HTJ2K, HEIC, AVIF); the
build script verifies the SHA-256 hash of every pinned upstream archive it
downloads. The worker output directory is passed to the GMPDT build as
`GmpdtNativeCodecAssets`.

```powershell
# From a GMPDT-Open checkout with GMPDT-modern-codec-pack.patch applied:
.\scripts\setup-native-image-codecs.ps1 -Rid win-x64 `
  -WorkDir <work-dir> -Output <worker-output-dir>
```

Then build GMPDT with `GmpdtNativeCodecAssets` set to `<worker-output-dir>`.
See [docs/INTEGRATION.md](docs/INTEGRATION.md) for the complete procedure,
including Linux and the test suite.

## License

This repository's original manifest, scripts, graphics and the GMPDT
integration code in `src/`, `scripts/` and `tests/` are licensed under the
GNU General Public License version 3 or later (**GPL-3.0-or-later**); see
[LICENSE](LICENSE). Individual files carry their SPDX identifier.

Third-party components are distributed under their own licenses — BSD,
MIT, Unlicense, LGPL and Apache terms apply to the managed and native
libraries listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md), with
full texts under [`licenses/`](licenses/). No proprietary dependency is
required to build or redistribute this pack.

## Related

- [GMPDT](https://github.com/lowonopsec/GMPDT-Open) — the editor this pack extends.
- [Legacy Image Formats](https://github.com/lowonopsec/gmpdt-legacy-image-formats) — the companion codec pack for SGI, Sun Raster, XWD, WBMP, DCX, AVS, MTV and HRZ.
