# Changelog

## [3.1.0] - 2026-12-07

### Changed

- **Embedded Stash Native SDK [3.1.0](https://github.com/stashgg/stash-native/releases/tag/3.1.0)** (`StashNativeCodeLink-3.1.0.aar`, `StashNativeCodeLink.xcframework`). Requires `gg.stash.unity` 3.1.0.
- **The scanner passes only the linking code** from a webshop linking QR code to `OnQrCodeScanned`. Other QR codes keep the scanner open with "Not valid linking code", which `StashNativeScannerConfig.invalidCodeText` replaces.

### Fixed

- iPhone Duo: the scanner's camera preview is upright on the unfolded display, and the scanner's close button and callout span the full width.


## [3.0.0] - 2026-11-17

First release. Adds QR code account linking (`OpenScanner`) to `gg.stash.unity` 3.0.0, bundling [StashNativeCodeLink 3.0.0](https://github.com/stashgg/stash-native/releases/tag/3.0.0). See the package README for camera setup and Android dependencies.


