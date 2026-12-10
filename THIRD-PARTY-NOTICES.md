# Third-party notices

This pack's first-party code is GPL-3.0-or-later (see [LICENSE](LICENSE)).
The components below are redistributed or downloaded at build time under
their own licenses. Full texts are in [`licenses/`](licenses/) unless the
row links to the file inside the packaged release.

## Managed components (src/Gmpdt.Core)

| Component | Used for | License | Notice |
| --- | --- | --- | --- |
| CharLS.Managed 0.9.0 | JPEG-LS (`.jls`) decode/encode | BSD-3-Clause | `licenses/managed/CharLS.Managed-0.9.0-LICENSE.md` |
| CoreJ2K 2.3.3.91 | JPEG 2000 (`.jp2`, `.j2k`) decode/encode | BSD-3-Clause (CSJ2K/Sjofn LLC) | `licenses/managed/CoreJ2K-2.3.3.91-LICENSE.txt` |
| SharpAstro.Jxl 3.24.1241, SharpAstro.Codecs.Abstractions, SharpAstro.Color.Icc | JPEG XL (`.jxl`) | Unlicense | `licenses/managed/SharpAstro.*-UNLICENSE` |
| SharpAstro.Jxr 3.24.1241 | JPEG XR (`.jxr`) | Unlicense | `licenses/managed/SharpAstro.Jxr-3.24.1241-UNLICENSE` |
| QOY reference format (Chainfire qoy) | QOY wire format and colour conversion followed by `QuiteOkRasterCodecs.cs` | MIT | `licenses/managed/QOY-LICENSE.txt` |

QOI support is an original implementation in `QuiteOkRasterCodecs.cs`; no
QOI library is redistributed.

## Native workers (src/native-codecs)

`scripts/build-native-image-codecs.py` downloads each archive below,
verifies its SHA-256 hash, and compiles the listed sources with Zig 0.15.2.
The pinned URLs and hashes are recorded in
`licenses/native/SOURCE-ARCHIVES.txt`.

| Component | Pinned upstream | Used for | License | Notice |
| --- | --- | --- | --- | --- |
| libbpg 0.9.8 (Fabrice Bellard) | `libbpg-0.9.8.tar.gz` | BPG decode | MIT | `licenses/native/libbpg-LICENSE.txt` |
| FFmpeg libavcodec/libavutil (bundled in the libbpg archive) | HEVC decoder sources compiled by the build script | BPG decode | LGPL-2.1-or-later | See `libbpg-LICENSE.txt`; upstream headers state the terms. No x265 code is compiled. |
| FLIF reference implementation | FLIF-hub/FLIF @ `770442c` | FLIF still decode/encode | LGPL-3.0-or-later (the `libflif_dec` decoder is also under Apache-2.0) | `licenses/native/FLIF-LICENSE*.txt` |
| FUIF (Cloudinary) | cloudinary/fuif @ `49ff10b` | FUIF still decode/encode | MIT | `licenses/native/FUIF-LICENSE.txt` |
| OpenJPEG 2.5.4 | uclouvain/openjpeg @ `6c4a29b` | HTJ2K (`.jph`) decode | BSD-2-Clause | `licenses/native/OpenJPEG-LICENSE.txt` |
| libheif 1.23.5 | strukturag/libheif @ `413e2a8` | HEIC/AVIF decode | LGPL-3.0-or-later | `licenses/native/libheif-COPYING.txt` |
| PhotoSauce NativeCodecs libheif 1.23.5-preview1 (prebuilt runtime library used by the packaged Windows/Linux builds) | NuGet `photosauce.nativecodecs.libheif` | HEIC/AVIF runtime `heif.dll` / `libheif.so` | LGPL-3.0-or-later (libheif) | `licenses/native/PhotoSauce-libheif-*.txt` |

## Toolchain (build-time only, not redistributed)

| Component | Version | Purpose | Note |
| --- | --- | --- | --- |
| Zig | 0.15.2 | Compiles the native workers | Downloaded by `scripts/setup-native-image-codecs.ps1`; archive SHA-256 is verified in that script. Zig is a build tool and is not included in release artifacts. |
| Python | 3.12+ | Runs `scripts/build-native-image-codecs.py` | Build-time only. |

## No proprietary dependencies

Every redistributed component above is available under an open-source
license that permits redistribution, and every source archive used to build
the native workers is pinned by URL and SHA-256 in
`licenses/native/SOURCE-ARCHIVES.txt`. No component requires a purchase,
subscription, account or API credit to download, build or redistribute.
