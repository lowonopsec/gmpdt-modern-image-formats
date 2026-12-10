# Modern Image Formats for GMPDT

The **Modern Image Formats** codec package for [GMPDT](https://github.com/lowonopsec/GMPDT-Open).
Version 2.0.0 is a genuine modular codec package (schemaVersion 2): a
`.gmpdtcodecs` ZIP containing the actual codec implementations in
`plugins/Gmpdt.ModernCodecs/` (managed codecs plus native workers under
`runtimes/<rid>/native/`), built against the codec SDK in `sdk/`.
Codecs run out-of-process in GMPDT's codec worker — see GMPDT's
`docs/CODEC-IPC.md` for the protocol and the exact isolation guarantees
(process isolation with OS resource limits, not a complete sandbox;
network/read limits are documented there).

**Requires GMPDT 2.0.0 or later.** GMPDT 1.x cannot install this package;
2.0 detects your old manifest-only install and offers migration to this
package in Settings → Plugins → Image Codec Packs.

## Install

Download `gmpdt-modern-image-formats.gmpdtcodecs` from the
[v2.0.0 release](https://github.com/lowonopsec/gmpdt-modern-image-formats/releases/tag/v2.0.0)
(or the GMPDT Exchange listing), verify it against `SHA256SUMS.txt`, then
drag it onto GMPDT (2.0.0+) or use
**Settings → Plugins → Image Codec Packs… → Install Pack…** and confirm
the publisher/license/codec list. Only install packages you trust —
codec packages contain executable code.

## Formats

| Codec | Extensions | Open | Export |
| --- | --- | --- | --- |
| `qoi` | `.qoi` | RGB/RGBA | lossless 8-bit RGB/RGBA |
| `qoy` | `.qoy` | YCbCr 4:2:0 + alpha | 8-bit YCbCr 4:2:0 (shared chroma can shift colors) |
| `jls` | `.jls` | JPEG-LS gray/RGB ≤16-bit | lossless 8-bit RGB |
| `jxl` | `.jxl` | JPEG XL stills (bundled profiles) | lossless 8-bit RGB |
| `jxr` | `.jxr` | JPEG XR integer layouts | 8-bit RGB/RGBA |
| `jp2` / `j2k` | `.jp2` `.j2k` | JPEG 2000 ≤16-bit | lossless 8-bit RGB |
| `bpg` | `.bpg` | first frame (+alpha) | import only |
| `flif` | `.flif` | FLIF still | lossless RGBA |
| `fuif` | `.fuif .fui` | FUIF still | lossless RGBA |
| `jph` | `.jph` | HTJ2K ≤16-bit | import only |
| `heic` / `avif` | `.heic` `.avif` | primary still (+alpha) | import only |

Export writes a flattened copy and never overwrites the imported
original. Limits: 32 MiB input, 16,384 px/side, 16,777,216 px total.

## Building

Plugin sources are in `plugins/Gmpdt.ModernCodecs/` (managed) and
`src/native-codecs/` (C++ workers; build with
`scripts/setup-native-image-codecs.ps1`, which downloads pinned,
hash-verified upstream archives and Zig 0.15.2). The canonical package
builder is `scripts/build-codec-packages.py` in the GMPDT repository.
`plugins/Gmpdt.SampleCodecs/` is a complete third-party sample codec
(`example.xyz`) showing how to build your own package against `sdk/`;
its built package is attached to the release for trying the flow.
`make_thumbnail.py` regenerates `thumbnail.png`; `samples/` holds the
independently-encoded reference fixtures used by the GMPDT tests.

## License

GPL-3.0-or-later for first-party code — see [LICENSE](LICENSE).
Managed/native dependencies carry their own open-source licenses; see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and `licenses/`.
