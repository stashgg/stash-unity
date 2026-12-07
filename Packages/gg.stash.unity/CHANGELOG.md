# Changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/).


## [3.1.0] - 2026-12-07

### Changed

- **Embedded Stash Native SDK [3.1.0](https://github.com/stashgg/stash-native/releases/tag/3.1.0)** (`StashNative-3.1.0.aar`, `StashNative.xcframework`).
- **The scan callback receives only the linking code.** `OnQrCodeScanned` and the `OpenScanner` scan callback get the `code` value from a webshop linking QR code, either the shop's linking page URL or the game's deep link. Other QR codes do not fire the callback: the scanner stays open and shows "Not valid linking code". If your game extracts the code from the scanned URL itself, use the callback's value as the code directly.
- The Editor scanner simulation follows the same rules: paste a QR code's content, and Scan delivers its linking code or shows the invalid code text.

### Added

- `StashNativeScannerConfig.invalidCodeText` sets the message shown for a QR code that is not a linking code. Default: "Not valid linking code". The Stash Test App sample has a field for it in the scanner settings.

### Fixed

- iPhone Duo: the scanner's camera preview is upright on the unfolded display, and the scanner's close button and callout span the full width.


## [3.0.0] - 2026-11-17

Stash for Unity 3.0.0 wraps the new [Stash Native 3.0.0](https://github.com/stashgg/stash-native/releases/tag/3.0.0). This is a breaking update from 2.x.

### Highlights

- Responsive checkout card for phones, tablets and foldables, with portrait checkout in landscape games.
- QR code account linking in the new optional `gg.stash.unity.codelink` package.
- One `StashNative` API with a per-call callback for every way a checkout can end.
- Two new samples: QuickStart and the Stash Test App.

### Upgrading

Requires Unity 2022.3, iOS 15 and compileSdk 34. See [Migrating from 2.x](https://github.com/stashgg/stash-unity#migrating-from-2x) for the API changes.


## [2.3.1] - 2026-09-03

### Changed

- **Embedded Stash Native SDK [2.3.1](https://github.com/stashgg/stash-native/releases/tag/2.3.1)** (`StashNative-2.3.1.aar`, `StashNative.xcframework`).
- **New-window navigations** in checkout WebViews (anchor `target="_blank"` or `window.open`, main frame or iframe) now open in the external browser instead of being dropped — http/https via the system browser, other schemes via the existing deeplink handling. The checkout stays presented. Handled inside the embedded SDK; no Unity wrapper API change.
- **Deeplink interception** extended to sub-frames, not just the main frame. Android parses `intent://` URIs with `browser_fallback_url` / Play Store fallback; iOS offers user-tapped https links to a claiming app as universal links; both degrade gracefully when no app is installed. Handled inside the embedded SDK; no Unity wrapper API change.

### Added

- **`StashNative.SetInspectableWebViewsEnabled(bool)`** and **`IsInspectableWebViewsEnabled`**: opt-in flag that makes checkout WebViews inspectable (Safari Web Inspector on iOS 16.4+, `chrome://inspect` on Android) for QA/debug builds and automated UI tests. Off by default; do **not** enable in production. Call before opening any checkout. Wraps the new native `StashNativeCard.setInspectableWebViewsEnabled(...)` API.

### Removed

- **Android**: Google Pay WebView redirect handling (`checkGooglePayRedirect` / `openGooglePayInBrowser` and the `GOOGLE_PAY_*` constants). No public API change.

### Fixed

- **Android**: checkout WebView content is never darkened — force-dark / algorithmic darkening is now disabled unconditionally instead of keyed to the host theme, fixing near-invisible third-party (Adyen secured-field) input text in device dark mode. The checkout self-themes via the `theme=` URL parameter.
- **Android/iOS**: expanded card height is clamped to the real content box, fixing the scroll bug and a keyboard-triggered expand that shrank the card below its collapsed height. Covers phone and tablet, including rotation and drag-release snap-back.
- **Android**: phone sheet height ceilings subtract bottom insets and intersect with the root-layout content box, closing a race where `expand()` ran before the first insets dispatch; `expand()` is capped so the card can never grow past 100%.
- **Android**: `clampRatio` guarded against NaN/Infinity (parity with iOS `stashClampRatio`); scheme / provider-detection string matching uses `Locale.ROOT` to avoid Turkish-locale mismatches.


## [2.3.0] - 2026-07-28

### Changed

- **Embedded Stash Native SDK [2.3.0](https://github.com/stashgg/stash-native/releases/tag/2.3.0)** (`StashNative-2.3.0.aar`, `StashNative.xcframework`). No wrapper API changes.
- **`StashNativeCardConfig.Default`**: landscape phone ratios updated to match native 2.3.0 (`cardWidthRatioLandscape` `0.9` → `0.7`, `cardHeightRatioLandscape` `0.6` → `0.9`).
- **Sample**: `StashLinkGenerator` now authenticates with versioned HMAC (`x-stash-hmac-signature`) using **App ID** + **ingress API key** instead of the deprecated `X-Stash-Api-Key` header. Set both fields on the sample component (Studio → Project Settings). Failures also surface the API response body.

### Added

- **Web SDK**: `window.stash_sdk.openLink(url)` opens a URL in the external browser with no callbacks and no dismissal (terms and misc links). Handled inside the embedded SDK; no Unity wrapper API change.
- **Deeplink handling** in checkout WebViews: main-frame navigations to custom schemes no longer dismiss the card (iOS) or show an error page (Android). URLs containing `stash-pay/success`, `stash-pay/failure`, or `stash-pay/cancel` run the standard payment success / failure / close flows; every other deeplink is handed to the OS and the checkout stays presented. Handled inside the embedded SDK; no Unity wrapper API change.

### Fixed

- Stability pass across both platforms (callback integrity, reentrancy, network grace, Android entry animation / keep-alive / low-RAM / cookies, iOS theme query / sizing / `window.open`). Upstream SDK fixes; no Unity wrapper API change.


## [2.2.4] - 2026-06-24

### Changed

- **Embedded Stash Native SDK [2.2.4](https://github.com/stashgg/stash-native/releases/tag/2.2.4)** (`StashNative-2.2.4.aar`, `StashNative.xcframework`). No wrapper API changes.

### Added

- **Web SDK**: the checkout page can now call `window.stash_sdk.onProcessingCompleted()` to reverse `onPurchaseProcessing()` — re-enabling card dismissal (swipe, backdrop / overlay tap, back button, and `window.close()`) and fading the drag handle back in — when a purchase that called `onPurchaseProcessing()` finishes or is cancelled without auto-closing the card. After it runs, `IsPurchaseProcessing` reads `false` again. Handled inside the embedded SDK; no Unity wrapper API change (no-op when no processing state is active).

## [2.2.3] - 2026-06-17

### Changed

- **Embedded Stash Native SDK [2.2.3](https://github.com/stashgg/stash-native/releases/tag/2.2.3)** (`StashNative-2.2.3.aar`, `StashNative.xcframework`). No wrapper API changes.

### Fixed

- **iOS**: `CloseBrowser` and deeplink dismissal now fully reset presentation state. A `SFSafariViewController` dismissed programmatically previously left the SDK's internal "presented" guard set, so the next `OpenCard`/`OpenModal` silently did nothing (no UI, no callback); the guard now also self-heals if left stale with no presentation on screen (upstream SDK fix; no wrapper API change).
- **Android**: pre-API-30 devices no longer push the card off-screen when the soft keyboard opens; a keyboard detector keeps the focused input visible above the keyboard (upstream SDK fix; no wrapper API change).
- **Android**: `OnDialogDismissed` now fires when `autoClose` is `false`.
- **Android**: `OpenCard` and `OpenModal` now emit `OnPageLoaded`; previously only the legacy popup WebView path reported page load.

## [2.2.1] - 2026-06-02

### Added

- **Embedded Stash Native SDK [2.2.1](https://github.com/stashgg/stash-native/releases/tag/2.2.1)** (`StashNative-2.2.1.aar`, `StashNative.xcframework`).
- **`autoClose`** on **`StashNativeCardConfig`** and **`StashNativeModalConfig`** (`bool`, default `true`). When `false`, the card/modal stays open after the payment success/failure callback (callbacks still fire immediately) until closed by the page, user, or host.

### Fixed

- **Android**: card no longer shifts off-screen when the soft keyboard opens; it now resizes to keep the focused input visible above the keyboard (upstream SDK fix; no wrapper API change).

## [2.2.0] - 2026-05-26

### Changed

- **Embedded Stash Native SDK [2.2.0](https://github.com/stashgg/stash-native/releases/tag/2.2.0)** (`StashNative-2.2.0.aar`, `StashNative.xcframework`).
- **Android**: `OnBrowserClosed` now fires out of the box with the default `UnityPlayerActivity` — no `AndroidManifest.xml` edits required. The SDK now owns the Chrome Custom Tabs `startActivityForResult` lifecycle internally via an invisible proxy activity (`StashNativeBrowserProxyActivity`, declared in the AAR manifest and auto-merged into your app). The `ACTION_VIEW` fallback (when `androidx.browser` is not on the classpath) continues to use lifecycle-based detection.

### Removed

- **Android (breaking)**: `StashNativeUnityActivity` — the optional `UnityPlayerActivity` subclass introduced in 2.1.4 is no longer needed and has been removed. If you previously opted in by setting `android:name="com.stash.popup.StashNativeUnityActivity"` in your project's `AndroidManifest.xml`, revert that to `com.unity3d.player.UnityPlayerActivity` (or your own activity).
- **Android (breaking)**: `StashNativeCardUnityBridge.onActivityResult(...)` — the upstream `StashNativeCard.onActivityResult` and `REQUEST_CODE_CUSTOM_TAB` symbols no longer exist in stash-native 2.2.0; the bridge no longer exposes a forwarder. If your project forwards `onActivityResult` to the bridge from a custom activity, remove that call.

### iOS

- xcframework bumped to 2.2.0; no API changes.

## [2.1.4] - 2026-05-12

### Added

- **Embedded Stash Native SDK [2.1.4](https://github.com/stashgg/stash-native/releases/tag/2.1.4)** (`StashNative-2.1.4.aar`, `StashNative.xcframework`).
- **`OnBrowserClosed`** (`Action`): fires when the external browser (Chrome Custom Tabs on Android / `SFSafariViewController` on iOS) is closed after `OpenBrowser` or an external payment redirect.
- **Android**: `StashNativeUnityActivity` — optional drop-in replacement for `UnityPlayerActivity` that forwards `onActivityResult` to the SDK, giving more reliable `OnBrowserClosed` delivery for Chrome Custom Tabs. Opt in by setting `android:name="com.stash.popup.StashNativeUnityActivity"` in your project's `AndroidManifest.xml`. The `ACTION_VIEW` fallback still uses lifecycle-based detection and works without it.

## [2.1.3] - 2026-04-09

### Fixed

- Unity warning “A meta data file (.meta) exists but its folder 'Packages/gg.stash.unity/Samples~' can't be found”: `package.json` declared a sample at `Samples~/StashSample`, but that folder was not in the repository (only `Samples~.meta` was). Added the missing `Samples~/StashSample` assets so the folder exists in version control and Package Manager sample import works.

### Changed

- Removed root `Samples~.meta`. Unity does not import assets under paths containing `~`, so that meta made **Samples~** show up in the Project window as an empty folder even though the sample files exist on disk. **Window > Package Manager > Samples > Import** is still how you add the sample to `Assets/`; the files are not meant to appear under the embedded package tree.

## [2.1.2] - 2026-04-09

### Changed

- Improved iOS forced rotation.

## [2.1.1] - 2026-04-02

### Changed

- **Embedded Stash Native SDK [2.1.1](https://github.com/stashgg/stash-native/releases/tag/2.1.1)** (`StashNative-2.1.1.aar`, `StashNative.xcframework`).

### Breaking Notes

- **`StashNativeModalConfig`**: removed `showDragBar` (no longer present in native modal config).
- **Payment success**: `OnPaymentSuccess` and per-call `successCallback` are now `Action<string>` — optional order payload from checkout (may be null or empty).

### Added

- **`OnExternalPayment`** (`Action<string>`): fired when checkout continues outside the app (GPay, Klarna, crypto, etc.).
- **`backgroundColor`** on **`StashNativeCardConfig`** and **`StashNativeModalConfig`** (optional hex string; null/empty keeps native default theme).
- **Android keep-alive**: `SetKeepAliveEnabled`, `SetKeepAliveConfig` / **`StashNativeKeepAliveConfig`** — short foreground service during external browser flows ([stash-native README](https://github.com/stashgg/stash-native/blob/main/README.md)).

## [2.0.0] - 2025-03-16

### Changed

- **UPM (Unity Package Manager) support**: Package restructured for full UPM compatibility. Content moved from `Assets/Stash.Native/` to `Packages/gg.stash.unity/` with standard layout: `Runtime/`, `Editor/`, `Plugins/`, `Samples~/`.
- Added assembly definitions (`Stash.Unity`, `Stash.Unity.Editor`) for compilation isolation.
- Samples are now importable via Package Manager (Window > Package Manager > Stash for Unity > Samples).

### Installation

- **Git URL**: Add package from git URL: `https://github.com/stashgg/stash-unity.git?path=Packages/gg.stash.unity`
- **manifest.json**: Add `"gg.stash.unity": "https://github.com/stashgg/stash-unity.git?path=Packages/gg.stash.unity"` to dependencies.
