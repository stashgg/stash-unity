# Stash for Unity [![Lint](https://github.com/stashgg/stash-unity/actions/workflows/lint.yml/badge.svg)](https://github.com/stashgg/stash-unity/actions/workflows/lint.yml) ![buildtest](https://github.com/stashgg/stash-unity/actions/workflows/main.yml/badge.svg)

<p align="left">
  <img src="https://github.com/stashgg/stash-native/raw/main/docs/assets/images/stash_unity_rounded.png" width="128" height="128" alt="Stash for Unity"/>
</p>

Unity wrapper for the [Stash Native SDK](https://stashgg.github.io/stash-native/) 3.1.0: Stash Pay checkout, pre-authenticated webshops and QR code account linking inside your Unity game on Android and iOS.

This README covers what is specific to Unity: installing the packages, the C# API, and Editor simulation. How the card, browser, scanner and callbacks behave is documented once, for every platform, in the native docs:

- [Checkout Card](https://stashgg.github.io/stash-native/usage/checkout-card.html)
- [In-Game Browser](https://stashgg.github.io/stash-native/usage/browser.html)
- [QR Code Linking](https://stashgg.github.io/stash-native/usage/codelink.html)
- [Callbacks](https://stashgg.github.io/stash-native/usage/callbacks.html)
- [Engine wrappers](https://stashgg.github.io/stash-native/architecture/engine-wrappers.html)

> **3.0.0 is a breaking update from 2.x.** See [Migrating from 2.x](#migrating-from-2x).

## Requirements

- Unity 2022.3 LTS or newer
- iOS 15.0+
- Android API 21+ (24+ on Unity 2022.3, see [Troubleshooting](TROUBLESHOOTING.md#android-gradle-fails-in-mergeextdexrelease-with-stackoverflowerror-on-unity-20223)), compileSdk 34+

Games built with Xcode 27 run on iOS 27 only from Unity 2022.3.72f1 or 6000.0.68f1 on, the first versions with Apple's required UIScene lifecycle ([Troubleshooting](TROUBLESHOOTING.md#ios-app-closes-at-launch-on-ios-27)). The sample project in this repository uses Unity 6000.0; the packages still support 2022.3.

## Installation

| Package | Git URL (Package Manager → **+** → *Add package from git URL*) |
|---------|------------------------------------------------------------------|
| **`gg.stash.unity`** (required) | `https://github.com/stashgg/stash-unity.git?path=Packages/gg.stash.unity` |
| **`gg.stash.unity.codelink`** (optional, QR scanner) | `https://github.com/stashgg/stash-unity.git?path=Packages/gg.stash.unity.codelink` |

The QR scanner package has its own camera setup and Android dependencies; see its [README](Packages/gg.stash.unity.codelink/README.md).

### Android dependencies

Stash Native needs AndroidX libraries Unity does not add by itself. Projects using the [External Dependency Manager](https://github.com/googlesamples/unity-jar-resolver) pick them up from the package's `Editor/StashNativeDependencies.xml`. Otherwise enable **Custom Main Gradle Template** (Player → Publishing Settings) and add to `dependencies { }` before `**DEPS**`:

```gradle
    implementation 'androidx.core:core:1.12.0'
    implementation 'androidx.webkit:webkit:1.11.0'
    implementation 'androidx.window:window:1.4.0'
    implementation 'androidx.window:window-java:1.4.0'
    implementation 'androidx.browser:browser:1.7.0'          // optional: Chrome Custom Tabs for OpenBrowser
```

The Unity bridge class is annotated `@Keep`; if your ProGuard setup strips annotations, add `-keep class com.stash.unity.** { *; }`.

### iOS

`StashNative.xcframework` is embedded by Unity's Xcode export; no setup needed.

### Samples

Package Manager → **Stash for Unity** → **Samples**:

- **QuickStart**: one button that opens a Stash checkout, with numbered comments on where your backend URL, options and purchase verification go. Start here.
- **Stash Test App**: every feature and option, mirroring the [native sample apps](https://stashgg.github.io/stash-native/usage/sample-apps.html). Add your App ID and ingress secret on the *Instances* tab to generate real links (test only; production links come from your backend).

## Usage

Generate checkout links on your backend ([integration guide](https://docs.stash.gg/guides/stash-pay/integration)), then open them through `StashNative.Instance`.

### Checkout card

```csharp
using Stash.Native;

StashNative.Instance.OpenCard(
    checkoutUrl,
    successCallback: order => VerifyAndGrant(order),   // verify on your backend before granting
    failureCallback: () => ShowError(),
    dismissCallback: () => RefreshShop());
```

- All callbacks and the config are optional.
- Each card ends with exactly one callback. Also pass `networkErrorCallback`, and `externalPaymentCallback` if you use browser-based payment methods. See [Callbacks](https://stashgg.github.io/stash-native/usage/callbacks.html).
- `OpenCard` returns `false` if a card or scanner is already open.
- Landscape game? Pass `config: new StashNativeCardConfig { orientationPreference = StashNativeOrientationPreference.Portrait }`.

### In-game browser

```csharp
StashNative.Instance.OpenBrowser(url);

// When your payment deep link arrives:
StashNative.Instance.CloseBrowser();     // closes the browser, raises OnBrowserDismissed
StashNative.Instance.DismissBrowser();   // iOS only: closes Safari without any callback
```

### QR code linking

Needs the [`gg.stash.unity.codelink`](Packages/gg.stash.unity.codelink/README.md) package.

```csharp
if (StashNative.Instance.IsScannerAvailable)
    StashNative.Instance.OpenScanner(code => LinkAccount(code));
```

### Good to know

- **Android pauses Unity while a card is open.** Callbacks raised during the card arrive after it closes.
- **Callbacks arrive on a GameObject named `StashNative`.** The singleton creates it for you.
- **A throwing callback doesn't break the others.** The exception is logged and reported on `OnNativeException`.

## API

The C# API mirrors the native SDK, so the native docs describe each call, option and event. Everything is on `StashNative.Instance`.

- **Checkout card**: `OpenCard(url, ...)` with an optional `StashNativeCardConfig`. See [opening the card](https://stashgg.github.io/stash-native/usage/checkout-card.html#open-the-card), [configuration](https://stashgg.github.io/stash-native/usage/checkout-card.html#configuration), [portrait checkout](https://stashgg.github.io/stash-native/usage/checkout-card.html#forcing-portrait-card) and the Android [backdrop](https://stashgg.github.io/stash-native/usage/checkout-card.html#portrait-backdrop-android) (`SetBackdropBytes`).
- **In-game browser**: `OpenBrowser`, `CloseBrowser`, `DismissBrowser`, and the Android keep-alive service (`SetKeepAliveEnabled`, `SetKeepAliveConfig`). See [opening the browser](https://stashgg.github.io/stash-native/usage/browser.html#open-the-browser), [handling results](https://stashgg.github.io/stash-native/usage/browser.html#handling-results) and [keep-alive](https://stashgg.github.io/stash-native/usage/browser.html#keep-alive-service-android).
- **QR code linking**: `OpenScanner` with an optional `StashNativeScannerConfig`, and `IsScannerAvailable`. The scan callback receives the linking code from a webshop QR code. See [opening the scanner](https://stashgg.github.io/stash-native/usage/codelink.html#open-the-scanner), [linking codes](https://stashgg.github.io/stash-native/usage/codelink.html#linking-codes), [configuration](https://stashgg.github.io/stash-native/usage/codelink.html#configuration) and [errors](https://stashgg.github.io/stash-native/usage/codelink.html#errors).
- **Callbacks**: pass them to `OpenCard` / `OpenScanner`, or subscribe to the matching `On...` events (`OnPaymentSuccess`, `OnCardDismissed`, `OnBrowserDismissed`, ...). See [Callbacks](https://stashgg.github.io/stash-native/usage/callbacks.html#order-of-events).
- **State and control**: `IsCurrentlyPresented`, `IsPurchaseProcessing`, `Dismiss`, `ResetPresentationState`, `SdkVersion`, `SetInspectableWebViewsEnabled`. See [checking state](https://stashgg.github.io/stash-native/usage/checkout-card.html#checking-state) and [WebView debugging](https://stashgg.github.io/stash-native/usage/checkout-card.html#webview-debugging).

Every member also has XML docs in `Runtime/StashNative.cs`, so your IDE shows the details inline.

## Unity Editor simulator

<div align="center">
  <img src="https://storage.googleapis.com/stash_sdk_demo/popup_editor.png" width="800px" /><br/>
  <em>Unity Editor Simulation</em>
</div>
</br>

In Play mode, `OpenCard()` opens the checkout in a preview window (macOS and Windows) with buttons to trigger payment and dismiss callbacks; `autoClose` and `allowDismiss` behave as on device. `OpenScanner()` opens a text field standing in for the camera: paste a QR code's content and press Scan, and it delivers the linking code or shows the invalid code text the way the device scanner does. `OpenBrowser()` opens the system browser.

## Migrating from 2.x

Removed and renamed members carry `[Obsolete(error: true)]`, so the compiler points at every call site.

**Removed**

- `OpenModal` and `StashNativeModalConfig`. Use `OpenCard`; the card now adapts to tablets and large screens.
- `OnOptinResponse`. The checkout page handles channel selection itself.
- `backgroundColor`. The checkout themes itself via the `theme=` URL parameter.

**Renamed**

- `OnDialogDismissed` is now `OnCardDismissed`.
- `OnBrowserClosed` is now `OnBrowserDismissed`.
- `forcePortrait = true` is now `orientationPreference = StashNativeOrientationPreference.Portrait`.

**Changed**

- Card sizing uses points instead of screen ratios: `preferredContentWidth`, `preferredContentHeight`, `maximumContentHeight`, `edgeMargin`. The `cardHeightRatioPortrait` and `tablet*Ratio*` fields are gone.
- `OnCardDismissed` no longer fires after a payment auto-close, a network error or an external-payment handoff. If you cleaned up in the dismiss callback, pass `networkErrorCallback` to `OpenCard` and handle the success and failure callbacks too.
- `OpenCard` returns `bool`, `false` when a card or scanner is already open. Existing calls still compile.
- Config types are classes, so `new StashNativeCardConfig { ... }` starts from the native defaults.
- The Android backdrop is set with `SetBackdropBytes(bytes)` instead of calling the native class through JNI.

**Requirements**

- Unity 2022.3, iOS 15 and compileSdk 34 are now the minimums.
- The AndroidX libraries listed under [Installation](#android-dependencies) are required, not optional.
- The native bridges were renamed to `StashNativeUnityBridge.java` and `StashNativeBridge.mm`. Delete any 2.x copies in `Assets/`.

## More

- [TROUBLESHOOTING.md](TROUBLESHOOTING.md): build issues on both platforms.
- [Stash Native SDK docs](https://stashgg.github.io/stash-native/) and [Stash Documentation](https://docs.stash.gg).
- Support: developers@stash.gg
