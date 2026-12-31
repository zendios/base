# Base Core (com.base.core)

Zen Base for Unity games in **one package**, `com.base.core`: Base.dll, DataManager (save / load, ItemDatas), UI popups,
currency, extensions, vibration, **ads** (AdsManager, AdMob + AdZative native placements, AdConfig, AdIds, UMP,
ATT, Taichi, in-app review / update, splash, debug tools), **IAP** (IAPManager, IAPButtonExtent, UIPopupShop),
**Firebase** (Analytics, Remote Config, Crashlytics), screens (ScreenUtils) and **Base > Hub**.
`com.base.adzative` (native ads plugin, built from zen-android) is its only Zen companion.

Requires **Unity 6000.6.7f1** or newer (iOS 27 SDK needs the UIScene life cycle, which Unity 2022.3 public releases
lack) and an iOS Target minimum version of **17.0** and Android Minimum API Level **26** (Base > Hub > Setup sets them).
Required SDKs: uGUI 2.6 (TextMeshPro included), Input System, AdMob (`com.google.ads.mobile`, OpenUPM), DOTween (free) or DOTween Pro in Assets/Plugins/Demigiant (no ASMDEF needed).
Optional SDKs switch their part on when installed and off when missing, without compile errors:
Unity IAP (`USE_IN_APP_PURCHASE`), Firebase (`USE_FIREBASE`), AppsFlyer (`USE_APPSFLYER`), Play Review
(`USE_IN_APP_REVIEW`), Play App Update (`USE_IN_APP_UPDATE`). Do not add these symbols by hand: Base keeps them in Player Settings (Android / iOS / Standalone) while their SDK is in the project and removes them when it is gone, so the game's own `#if USE_...` code sees the same symbols as Base (like USE_ADMOB and USE_ADZATIVE).
The code of an optional SDK sits under its symbol, so a missing SDK only turns its calls into
no-ops. Base is one package, com.base.core, in three assemblies that depend one way: Base.Data <- Base.Ads <- Base.Core (com.base.adzative, the native ad plugin, comes with it).

**Docs:** [AGENTS.md](AGENTS.md) (rules for AI agents and new developers),
[Documentation~/Architecture.md](Documentation~/Architecture.md) (managers, API, examples),
[Documentation~/ZPAS.md](Documentation~/ZPAS.md) (naming and folder standard). Base > Hub > Setup (Fix all) copies
`AGENTS.md` to the game's project root so Claude / Cursor / Copilot read it.

## Install in a new game (or an old one)

**A game that had any older Base** (`Assets/Base`, `com.zen.*` packages, SDKs imported as .unitypackage, an older
native ad plugin): check and remove it first, [UpgradeOldGame.md](Documentation~/UpgradeOldGame.md) "First: find and
remove every older Base". Never install a new Base next to an older one.

**Fastest:** drag [Base-Installer.unitypackage](https://github.com/zendios/base/releases/latest/download/Base-Installer.unitypackage)
(every version: [Releases](https://github.com/zendios/base/releases))
into the project (it adds OpenUPM and Base to manifest.json, then removes itself); without DOTween, Base offers to
install the latest free DOTween from dotween.demigiant.com. Then step 2 below.
An old game (`Assets/Base`, or an AdMob / EDM .unitypackage import) is not touched: the installer writes
`Base-Installer-Report.md` at the project root (what the package replaces, which files in `Assets/Base` are the game's
own) and waits in `Assets/BaseInstaller`; clean up as in [Coming from Assets/Base](#coming-from-assetsbase-comzenbase-10)
and Base installs on the next reload (menu Base > Installer: check and install). CI:
`-batchmode -quit -executeMethod Base.Installer.BaseInstaller.Install` (exit code 1 when it stops). By hand:

1. `Packages/manifest.json`: Base from OpenUPM (Google publishes AdMob there too), no GitHub account needed.
   com.base.core brings com.base.adzative at the same version; it is the only line a game adds:
   ```json
   {
     "scopedRegistries": [
       { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": [ "com.google", "com.base" ] }
     ],
     "dependencies": {
       "com.base.core": "1.12.4"
     }
   }
   ```
   The packages come from the public github.com/zendios/base (MIT), built by OpenUPM. Without OpenUPM:
   `https://github.com/zendios/base.git?path=/com.base.core#1.12.4` and the same for
   `/com.base.adzative`.
2. **Base > Hub > Setup > SDKs**: tick what the game uses (required: AdMob, EDM (Unity's External Dependency Manager); mediation: Meta by default;
   AppsFlyer, In-App Review, In-App Update, Unity IAP, Firebase) and press **Install missing SDKs**. Every SDK
   comes at the version Base was tested with, from its official source: OpenUPM (AdMob, mediation adapters, Play
   plugins), github.com/AppsFlyerSDK (upm branch), the Unity registry (IAP, EDM),
   dl.google.com (Firebase .tgz). **Check for new versions** shows newer ones (Update, not tested yet); **Use x.y.z**
   goes back to the tested version. An old game also gets **Old installs**: .unitypackage copies (Assets/GoogleMobileAds,
   ExternalDependencyManager, Firebase, AppsFlyer, GooglePlayPlugins, Base) to remove. **Unused packages > Find unused packages** lists the
   packages and built-in modules nothing uses (compiled code, scenes / prefabs / assets, package dependencies);
   **Remove selected** keeps a manifest.json.bak for **Restore**.
3. DOTween is required: without it Base stays off (its assemblies need the DOTWEEN symbol, so no compile errors) and a
   dialog offers to download and import the latest free DOTween (official site); DOTween found but no DOTWEEN symbol:
   Base adds the symbol. DOTween Pro only if
   the game uses its features; it is paid, so add it by hand (Base never ships it). No ASMDEF step: Base uses only
   DOTween.dll.
4. **Base > Hub > Setup**: press **Fix N issues**, then fill the ad IDs (Base > Hub > Ad IDs; a placement with no ID
   shows Google test ads in a development build and **no ad in a release build**: Build Check lists it at the end of the build)
   and put `google-services.json` under `Assets`. The Remove ADs product id is `<package name>.remove.ads`
   (e.g. `com.studio.mygame.remove.ads`): create that product in the IAP catalog / stores, or set another id ending in
   `remove.ads` in `IAPSettings`.
5. Splash: **Base > Hub > Setup > Create** (Build Settings index 0) and **Set up** (`Assets/Resources/GameDatasConfig.asset`, the
   game's static data, that its DataManager points to; a list of ItemDatas left on an old DataManager moves there). Base > Play From Splash starts every Play there. Samples (UI flow, Data): **Package Manager > Base > Samples**.

## Base > Hub

The only Base menu. Tabs: **Setup** (packages and SDKs with Install, the game's missing settings with Fix / Fix all,
the released versions with their notes: update or roll back), **Ad Config** (changes from the defaults highlighted,
presets, Remote Config template export, Remove Ads product vs the IAP catalog), **Ad IDs** (Android / iOS tabs, the
build target's first; "Paste from clipboard" takes Google Sheet rows like
`native_inter_default_high_220926  ca-app-pub-.../...`, rows of one placement joined in waterfall order high, medium,
low, all), **Android Signing** (Windows: type the two keystore passwords once per game and computer, checked against the
keystore and kept encrypted outside the project; every later build is signed), **Texts** (Base's sentences, a column per language of the game), **Build Check** (SDKs that are off or not configured, test or wrong ad IDs; every build lists them when it is done, and never stops) and, in zen-unity only, **Release**.
Native pod size and timing are set on each AdZative prefab.

## Who owns what

Values are taken from the highest layer that has them.

| Layer | Where | Owner | On a package update |
|---|---|---|---|
| 4. Remote Config | Firebase console | the live-ops team | n/a |
| 3. Game settings | `Assets/Resources` (AdIds, AdConfig, IAPSettings, BaseTextSettings, prefab variants), `Assets/Plugins/Android` | the game | never touched |
| 2. Package defaults | field values in code, Google test IDs | the package | new fields start at their default, old values stay |
| 1. Code and original prefabs | `Packages/com.base.core` (read-only) | the package | replaced by the new version |

- **Ad IDs**: one row per `PlacementType` in `AdIds`, the only source of ad IDs. A placement without an ID loads
  Google's test ID (warning).
- **AdConfig**: `AdConfig.Instance` = the game's `Resources/AdConfig`, else the class defaults; `AdConfigRemote`
  applies Remote Config on top. Remote keys never change between versions.
- **Prefabs**: use them as they are, or make a **Prefab Variant** in the game and change only what you need; the
  variant keeps receiving the package's changes.

## Extend instead of editing the package

- Ads: subclass `AdBase` / `AdmobBase`, listen to `AdBase.OnAnyStateChanged`...
- Remote Config keys of the game: `RemoteConfigManager.OnCollectDefaults += d => d["myKey"] = 3;` and read them in
  `RemoteConfigManager.OnFetched` with `RemoteConfigManager.GetInt("myKey", 3)`.
- Analytics: `AnalyticsManager.LogEvent("my_event", new Dictionary<string, object> { { "level", 3 } })`.
- Game items (skins, boosters...): `class SkinDatas : ItemDatas<SkinData>`, add the asset to `GameDatasConfig`;
  it is saved by asset name. `DataManager.Get<SkinDatas>()` returns it.
- Player data: subclass `UserDataBase`.
- The game's own save data (levels, cars, extra player fields): implement `ISaveSection` (key + JSON) and call
  `DataManager.RegisterSection(section)` from a `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]`
  method. It is saved in Base's save file under its key.
- Last resort: copy the package folder into the game's `Packages/` (embedded) to patch it; it then stops updating.

## Screens: every ratio, portrait and landscape

- Put `ScreenUtils` on each root canvas (CanvasScaler: Scale With Screen Size). With **Expand** the design area
  (`landscapeReference` 1920×960 / `portraitReference` 960×1920) is always fully visible, and the extra space of a
  20:9 phone, a tablet or a foldable goes to the free axis. Anchor UI to the edges / corners so it uses that space;
  put HUD and buttons under a `SafeArea`.
- The reference switches when the device rotates; `ScreenUtils.OnOrientationChanged(bool portrait)` tells your code.
- `OrientationLayout` on any element: save its pose for portrait and for landscape (position, size, anchors, active).
- `tabletMaxScale` (default 1.0; 1.3 = at most 30% bigger) caps the physical size of a canvas unit against a ~65 mm
  wide phone. It is measured with the scaler's own match mode (Expand, Shrink, Match) and the physical DPI, so a
  Shrink canvas on an unfolded foldable and a phone set to a smaller display size are sized right (1.5.2).
- `ScreenMetrics`: physical `Dpi` (mm), `DensityDpi` (dp), mm / dp ↔ pixels ↔ canvas units (`DpToUnits(48, canvas)` =
  minimum touch target).

## Update and rollback

Each game checks once a day for a newer `zen/*` tag (also **Check for updates** in Base > Hub > Setup). When there is
one, Base > Hub opens on Setup. Pick any released version there (its CHANGELOG notes show under it) and press
**Update to** / **Roll back to**: every Base entry of `manifest.json` (com.base.core, com.base.adzative) moves to that version. Nothing in
`Assets/Resources` changes; Setup then lists any new settings.

## Coming from `Assets/Base` (com.zen.base 1.0)

Full steps, including the save migration test: [Documentation~/UpgradeOldGame.md](Documentation~/UpgradeOldGame.md).

1. Delete `Assets/Base` **first**, then install the packages, then **Base > Hub > Setup > Fix all**. The package ships the
   same files with the same GUIDs as `Assets/Base`: installed next to it, Unity ignores the package's copies and Base
   never compiles (the installer refuses that state and lists what to move; Base itself says so if it got in anyway and
   offers to leave manifest.json again).
2. Copy the ID lists of the old ad ID assets (Admob_Inter_Default..., open them as text) into their `AdIds` rows; move your `AdConfig.asset` into
   `Assets/Resources` (keep its .meta).
3. Code: `DataManager.AdConfig` -> `AdConfig.Instance`, `FirebaseManager.LogEvent` / `SetUser` / `LogIAP` /
   `LogResourceEarn` / `LogResourceSpend` -> `AnalyticsManager.*`,
   `FirebaseRemote` -> `RemoteConfigManager` (keys unchanged). Leave the `USE_*` symbols to Base: it sets them in Player Settings for every platform from the installed SDKs.
4. `BoosterDatas` / `OutfitDatas` left Base: keep your own classes with those names and add their assets to
   `GameDatasConfig`; existing saves move into them on the first load.
5. Players' saves: a game released with an older Base saved with BinaryFormatter. The first launch of the new build
   converts that file (userData is copied by field name, the original stays as `<package>.gd.legacy`) and raises
   `DataManager.OnLegacySaveLoaded(json)`. Subscribe to it (BeforeSceneLoad) and copy the game's own data out of the
   JSON, e.g. `JsonUtility.FromJsonOverwrite(json, myOldShape)`, where `myOldShape` has the old field names. Test with
   a real save file from the released build.

## Developing the packages

zen-unity uses it as an embedded package (`zen-unity/Packages/com.base.core`), so it is edited in place.
`zen-base/build.sh` builds Base.dll into `com.base.core/Plugins`; `tools/zen-release.sh <version>` refreshes the
samples / templates, sets the version, commits and tags `zen/<version>`.
**Base > Hub > Release** does it from the editor: the version's notes go into CHANGELOG.md (prefilled from
[Unreleased]), then the script runs.
**Publish** runs `tools/base-publish.sh <version>`: pushes zen and tag zen/<version>, then mirrors the two packages
into the public github.com/zendios/base (README / LICENSE from tools/base-public) with tag <version>, which OpenUPM
builds.
