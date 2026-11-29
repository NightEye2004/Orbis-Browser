# WebView2 Hosting PoC (P0 gate)

Minimal, disposable proof-of-concept for the Search-for-Windows architecture.
It is **not** the browser. No tab strip, chrome, history, bookmarks, or product
features. It exists only to answer: *which WebView2 hosting approach satisfies the
architecture requirements, and on which Windows versions?*

## Status in this workspace

> **Not built here.** The machine that produced this source has **no .NET SDK**
> (only the .NET 8 runtime) and no Windows App SDK runtime. WebView2 Evergreen
> Runtime **158.0.4370.45** is installed and Windows SDK 10.0.26100 is present.
> Build/run on a machine with **.NET 10 SDK** + WebView2 Runtime. The app is
> self-contained, so the Windows App SDK runtime is bundled (no separate install).

## Prerequisites (build machine)

- .NET 10 SDK (pinned by `global.json`: `10.0.100` feature band, roll-forward).
- Windows 10 1809 (build 17763) or later for the low test; Windows 11 for the high test.
- WebView2 Evergreen Runtime (any version >= 86; 158.x recommended).
- Windows SDK 10.0.26100 (or newer).

## Build & run

```powershell
# from Windows/experimental/WebView2HostingPoc
dotnet build -c Debug
dotnet run --project src/WebView2HostingPoc -c Debug
```

Or `./run-poc.ps1` (builds then runs).

Unpackaged + self-contained (`WindowsPackageType=None`,
`WindowsAppSDKSelfContained=true`): no MSIX install needed.

## What the UI does

Pick a host strategy, click **Create host**, then use the buttons:

| Button | Test |
|---|---|
| Cookie isolation | Two regular profiles (`poc-a`, `poc-b`); cookie set in A must be absent in B. |
| Same-name share | Two controllers on `poc-share`; cookie set in the first must be visible in the second. |
| Private isolation | Two unique-name InPrivate profiles isolated; two same-name InPrivate profiles share. |
| Suspend/Resume | `TrySuspendAsync` (sets IsVisible=false first) then `Resume`. |
| Dispose/Recreate | Dispose the controller, create it again on the same profile. |
| Focus/Keyboard | `MoveFocus(Programmatic)`; press Tab to enter/leave the page (manual). |
| Resize | Toggle placeholder width; bounds recomputed. |
| DPI report | `RasterizationScale` + `GetDpiForWindow`; move window across monitors. |
| Process info | `GetProcessInfos()` + per-PID working set / private bytes. |
| Run all tests | Runs every automated test and prints PASS/FAIL lines. |

The log pane records every result. The WebView renders over the placeholder
(airspace: XAML cannot draw on top of it).

## Hosting comparison (what the PoC proves)

| Capability | XAML `WebView2` | Windowed `CoreWebView2Controller` | Composition `CoreWebView2CompositionController` |
|---|---|---|---|
| Named profile / InPrivate | **No** (default only) | Yes | Yes |
| Input | control | OS-routed (free) | app forwards `SendMouseInput`/`SendPointerInput` |
| Focus / Tab | control | automatic (`MoveFocus`/`MoveFocusRequested`) | app-implemented |
| Accessibility | control | provided | app-implemented |
| Rendering | XAML (airspace) | child HWND (airspace) | visual tree (`RootVisualTarget`) |
| DPI/resize | control | `RasterizationScale`/`Bounds` | best control, app-managed |
| PoC verdict | proves limitation | **recommended** | renders; input not forwarded (documented) |

## Automated vs manual tests

Automated by the PoC (PASS/FAIL in the log):
- Cookie isolation (regular), same-name sharing, private isolation + same-name private sharing.
- Suspend/resume, dispose/recreate.
- Process enumeration + memory (working set vs private bytes).
- RasterizationScale reporting.

Manual (require a human + tools; cannot be automated here):
- **Keyboard focus / Tab order** — press Tab; confirm focus enters the page and Tab-out raises `MoveFocusRequested`.
- **DPI / multi-monitor** — drag the window between monitors with different scaling; watch `RasterizationScale` change and content re-render crisply.
- **Accessibility** — open **Accessibility Insights for Windows** (or Inspect.exe); confirm the WebView subtree is reachable (windowed hosting provides UIA; composition does not, by default).
- **Windows 10 1809** — run the same build on a 1809 VM/device; repeat all of the above.

## Effective minimum Windows version (independent of the TFM)

The TFM is `net10.0-windows10.0.19041.0` (compile-time). The **effective** floor is
set by the Windows App SDK, not the TFM:

- `TargetPlatformMinVersion` = `10.0.17763.0` (1809) in the csproj.
- `Package.appxmanifest` `TargetDeviceFamily MinVersion` = `10.0.17763.0` (MSIX variant).
- Windows App SDK 2.7.0 minimum supported OS = **Windows 10 1809 build 17763**
  (verified: `windows/apps/get-started/versioning-overview`).
- Verify independently:
  - Unpackaged: `dotnet run` on a 1809 machine must start (no App SDK API-not-supported exception).
  - MSIX: build a package and inspect the manifest:
    `MakeAppx pack /d <layout> /p poc.msix` then `MakeAppx unpack` and read
    `AppxManifest.xml` `TargetDeviceFamily/@MinVersion` = `10.0.17763.0`.
  - Runtime check: `AnalyticsInfo.VersionInfo` / `Environment.OSVersion` on 1809 vs 11.

## Results template (fill in on each OS)

### Windows 11 (build ____)
- Cookie isolation: PASS/FAIL — notes
- Same-name share: PASS/FAIL — notes
- Private isolation: PASS/FAIL — notes
- Suspend/resume/dispose/recreate: PASS/FAIL — notes
- Focus/Tab: PASS/FAIL — notes
- DPI/multi-monitor: PASS/FAIL — notes
- Accessibility (UIA): PASS/FAIL — notes
- Process info: ____ processes; Σ working set ____ MB; Σ private bytes ____ MB

### Windows 10 1809 (build 17763)
- (same list)

## Known limitations

- Composition host does **not** forward input in this PoC (visual hosting requires
  `SendMouseInput`/`SendPointerInput` + app-implemented accessibility). It proves
  creation/profile/bounds/rendering only.
- XAML host intentionally throws when a profile/InPrivate is requested, to prove
  the default-profile-only limitation.
- Same-name controllers intentionally share a session (that is the verified
  WebView2 behavior, not a bug).
- `Profile.Delete()` is asynchronous-at-exit; disk residue may briefly remain.
- No automated DPI/accessibility/multi-monitor/Win10 coverage in this environment.

## Recommendation

Adopt **manual windowed `CoreWebView2Controller`** (one per tab, single shared
environment) as the v1 host. It is the only mode that provides multi-profile +
InPrivate **and** free input/focus/accessibility. Defer
`CoreWebView2CompositionController` to a P5 spike, and only if rounded
corners/overlays/floating-video require it (accepting app-owned input + UIA).
Reject the XAML `WebView2` control for tabs (default-profile-only).

This recommendation is conditional on the P0 PoC passing on **both** Win10 1809
and Win11; until then it remains a gate, not a settled decision.