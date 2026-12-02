# Base Ads (com.zen.ads)

The ads of Base: `AdsManager` over AdMob and the AdZative native waterfall, the splash (`AdSplash`), UMP consent, ATT,
AppsFlyer, Taichi, in-app review / update, the ads debug panel and `AdZativeSlotFitter`. Namespace `Base.Ads`.

Base is layered: **com.zen.data** (save, analytics, remote config, IAP) <- **com.zen.ads** <- **com.zen.core** (UI,
Hub). This package depends on com.zen.data and calls it directly. A game adds com.zen.core, which brings both.

Its prefabs also use a few com.zen.core / com.zen.data assets (`DebugMode.prefab`, `FPSCounter.prefab`, `SafeArea`,
`ScreenUtils`, the `admobFont` font).

Rules and API: com.zen.core `Documentation~/Ads.md` and `Documentation~/Architecture.md`.
