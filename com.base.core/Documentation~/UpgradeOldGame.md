# Upgrading a game that has Base in `Assets/Base`

For games made before Base was a package (`Assets/Base`, package.json `base` 0.0.1 or `com.zen.base` 1.0): sources
and the game's own code mixed in one folder, BinaryFormatter saves, global `GameState`. First done on V02D
(see its `Docs/base-upgrade-notes.md`); the same steps apply to every older game.

**Priority: no player loses data.** Never ship before the migration test below passes with a save from the released build.

## First: find and remove every older Base

Never install a new Base next to an older one. Two copies bring the same GUIDs and classes twice: Unity keeps one at
random, Base does not compile or half of it is the old code. Before installing, check each row and remove what is found
(commit first; the game's own files in `Assets/Base` are moved out, not deleted: section 1):

| Look for | Where | It is |
|---|---|---|
| `Assets/Base` | Project | The copy from before the packages (`base` 0.0.1 / `com.zen.base` 1.0) |
| `com.zen.core`, `com.zen.data`, `com.zen.ads`, `com.zen.plugins.adzative`, scope `com.zen` | `Packages/manifest.json` | Base 1.x up to 1.9.9 |
| `Packages/com.zen.*` folders, `file:` or git URL lines of Base | `Packages/` | An embedded or test copy |
| `Assets/GoogleMobileAds`, `Assets/ExternalDependencyManager`, `Assets/Firebase`, `Assets/AppsFlyer`, `Assets/GooglePlayPlugins` | Project | SDKs imported as .unitypackage (Base installs them as packages: Hub > Setup > Old installs) |
| `AdZative.aar`, `ZativeAd` framework, another native ad plugin of Base | `Assets/Plugins` | The native ad plugin before it was a package |
| `-keep class com.zen.plugins.**` | `Assets/Plugins/Android/proguard-user.txt` | Keep rule of the old Android library |
| `ZEN_NATIVE_ADS`, hand-added `USE_*` | Player Settings > Scripting Define Symbols | Symbols Base now sets itself |
| `Zen.Core`, `Zen.Data`, `Zen.Ads` | The game's `.asmdef` references | Assembly names up to 1.9.9 |

Only when every row is clean: install the new version, then Base > Hub > Setup until it shows no Error.

## From Base 1.9.x (four com.zen.* packages) to 1.10.0

Base is one package since 1.10.0: `com.base.core` (+ `com.base.adzative`). GUIDs, namespaces, class names and saves are
unchanged, so scenes, prefabs and players' data need nothing. Do these in order:

1. Commit; close Unity.
2. `Packages/manifest.json`: in the OpenUPM registry replace the scope `com.zen` by `com.base`; in `dependencies` delete
   every `com.zen.*` line (`com.zen.core`, `com.zen.data`, `com.zen.ads`, `com.zen.plugins.adzative`) and add
   `"com.base.core": "1.10.0"`. Delete `Packages/packages-lock.json` entries by letting Unity resolve (open the project).
3. The game's own `.asmdef` files that reference Base: rename `Zen.Data` / `Zen.Ads` / `Zen.Core` to `Base.Data` /
   `Base.Ads` / `Base.Core`. A game without asmdef has nothing to do.
4. Code that loads a Base asset by path: `Packages/com.zen.core/...` -> `Packages/com.base.core/...`,
   `Packages/com.zen.ads/Runtime/Ads/...` -> `Packages/com.base.core/Runtime/Ads/...`,
   `Packages/com.zen.data/Runtime/...` -> `Packages/com.base.core/Runtime/Data/...`.
5. `Resources/AdConfig`: set the game's own privacy policy and terms URLs (Base no longer has a default; Build Check
   warns while they are empty).
6. Code that names a layout: `AdZativeLayoutStyle.ZenMrec` -> `AdzMrec` (same for the others), a `customLayout`
   string `zen_...` -> `adz_...`. Values saved in prefabs, assets and Remote Config are numbers: nothing to change.
7. `Assets/Plugins/Android/proguard-user.txt`: `-keep class com.zen.plugins.** { *; }` -> `-keep class com.base.adzative.** { *; }`.
8. Base > Hub > Setup until it shows no Error, then the game's own gates, then a device run with a real save.

## 0. Before touching anything

1. Close the project in Unity. Work on a new branch.
2. **Make a save fixture with the released code**: an editor method that builds a mid-game `GameData` (currency, Remove
   Ads, owned / selected items, upgrades, level progress) and writes it the way the released build does
   (`FileData.Save` = BinaryFormatter, `SaveJson` = readable AES JSON) to `Docs/fixtures/legacy-save.gd`. Keep a real
   device save too (`/Android/data/<package>/files/<package>.gd`, iOS: `Documents/<bundle id>.gd` via
   `xcrun devicectl device copy from --domain-type appDataContainer`).
3. List the game's types that live in `Assets/Base`: compare each `.meta` GUID with the package's. Same GUID = the
   package replaces it; other GUID = the game's (data catalogues, UI, sounds, VFX) or an old Base file.
4. Read the old `DataManager`, `UserData`, `GameConfig`, `GameEnum`: they usually hold game fields and enums.
5. **Screenshot every screen and popup of the released build** (same device, same ratio). Base prefabs keep their
   GUIDs but some changed look or layout (CurrencyManager, LoadingSlider, AdToast, popups): after the upgrade, shoot
   the same screens and compare each pair; fix in the game's scene (override), never in the package.
6. **Note the values the game changed on Base prefabs** (`AdSplash.loadSceneGameIndex`, ...): the package prefab has
   the same GUID and Base's defaults, so the game's values are lost when `Assets/Base` goes. Put them back as overrides
   in the scene.
7. **Install Unity Pipeline** (`unity pipeline install --project-path <game folder> --version 1.0.1`, then open the
   project and check `unity status` says `ready`). Every check below that says "in the Editor" is read through it:
   compile state, the values a Base prefab has inside the game's canvas, Play from Splash.

## 1. Files

- Move the game's files to the game's folder (`git mv` with the `.meta`, or AssetDatabase.MoveAsset): GUIDs stay, every
  reference stays. Delete `Assets/Base`.
- Old Base files with no package twin and no use (old ads scripts, old DataManager, `FirebaseRemote`, `TokenAsset`):
  delete. Copy the IDs of the old ad ID assets (`Admob_*` / `Zative_*` in `Assets/Base/Ads/Resources`: open them as text, `ANDROID` / `IOS` lists) into `AdIds` first: Base no longer reads them.
- `AdConfig.asset` → `Assets/Resources` (keep its .meta).

## 2. Packages and symbols

- `Packages/manifest.json`: scope `com.base` on OpenUPM and one line, `com.base.core` (it brings com.base.adzative at the same
  version). Remove every `com.zen.*` line (Base up to 1.9.9): next to com.base.core they bring every GUID and class twice.
- Leave the `USE_*` symbols to Base: it adds them in Player Settings (Android / iOS / Standalone) while their SDK is installed and removes them when it is not, so a game's `#if USE_FIREBASE` works on every platform. Keep the game's own (e.g. `BCG_RCC`). `DOTWEEN` is needed (Base adds it
  when the Editor opens; add it yourself for a batchmode-only first compile).
- Firebase, AdMob, mediation: Base > Hub > Setup > SDKs, versions Base was tested with.

## 3. Data (the part that keeps players' progress)

Base's `UserData`, `GameConfig`, `GameData` are in the package: the game does not edit them. The game's data goes in:

| Old | New |
|---|---|
| game fields on `UserData` (level point, nitro...) | a `[Serializable]` class with **the same field names**, saved by an `ISaveSection` |
| `DataManager.StageDatas / VehicleDatas...` | a static class of the game (e.g. `GameDatas`) holding copies of the catalogues; its `ISaveSection` saves their save lists |
| game fields on `GameConfig` | the game's `GameDatasConfig : Base.GameDatasConfigBase` at `Resources/GameDatasConfig` (+ `RemoteConfigManager` for remote values, same keys) |
| ItemDatas listed on `DataManager.itemDatas` (Base before 1.9.0) | the `itemDatas` list of `Resources/GameDatasConfig`: Base > Hub > Setup > **Set up** moves them (saves are by asset name: nothing to convert) |
| a game's own `GameDatasConfig : ScriptableObject` (V02D) | nothing to change (1.9.1): Set up puts Base's list in `Assets/Settings/BaseGameDatasConfig.asset`. Optional, for one asset: derive it from `Base.GameDatasConfigBase` and remove its own `ResourcePath` |
| `GameMode` (game values) | the game's own enum with the **same numbers** (Base has a `GameMode` too: add `-nowarn:0436` to `Assets/csc.rsp`) |

Make the section's JSON use **the old GameData field names** (`stageDatas`, `vehicleDatas`, `userData`...): then
`DataManager.OnLegacySaveLoaded += section.FromJson` converts the old save with no extra code, whichever way the old
Base wrote it: a BinaryFormatter file, or a readable JSON file (no top-level `sections`; since 1.9.2, before that the
game fields of such a save were dropped). Base itself copies `userData` (currency, VIP, Remove Ads, counters), keeps
the old file as `<package>.gd.legacy` and rewrites the save in its own format at once, so the handler runs once.
**Without a handler the game's own data is not converted** (only Base's): Analytics `save_legacy_migrated` says
`result: no_handler` and the data stays only in `.gd.legacy`. Register the handler before the first release on the new
Base. If the old file cannot be backed up (storage full), Base does not save in that session and tries again at the
next launch.
Fields that were `protected` without `[SerializeField]` were saved by BinaryFormatter but not by JsonUtility: add
`[SerializeField]`. Register the section and the handler from
`[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]`.
Other files the game wrote with `FileData.Save` (BinaryFormatter): switch to `SaveJson` / `LoadJson` and fall back to
`LegacySaveReader.TryReadJson(File.ReadAllBytes(path), ...)` once.

## 4. Code

| Old | New |
|---|---|
| `GameState`, `GameStateManager`, `GameStateListener` (global) | namespace `Base`: add `using Base;` |
| `DataManager.AdConfig`, `AdsManager.Config` | `AdConfig.Instance` |
| `AdsManager.LoadInter(...)` | `StartCoroutine(AdsManager.IELoadInter(...))` |
| `AdsManager.InReview` | `DataManager.InReview` |
| `FirebaseManager.LogEvent`, `FirebaseRemote` | `AnalyticsManager.LogEvent`, `RemoteConfigManager` |
| `Base.Observer` (EventDispatcher) | removed: a C# `event` in the class that used it |
| `PopupBase / PopupMessage / PopupIAP` | `UIPopupBase<T> / UIPopupMessage / UIPopupShop` (sample) |
| `FirebaseManager.LogLevel(string mode)` | `LogLevel(Enum mode)` |

Older generations (`AdsManager.ShowInterstitial / ShowVideoReward`, `AdsToast`, `UIToast`): `ShowInter / ShowReward`
take `Action<AdType, AdState>` (**parameters swapped**), `AdToast`; `CurrencyManager.AddSoft` takes an
`itemName` second. Fix these one by one: a wrong argument order can still compile.

## 5. Scenes and prefabs

- Scripts of Base.dll that changed namespace lose their link (`GameStateManager`, `GameStateListener`): point the
  references to the `Base.*` class (re-add the component, or replace the script fileID in the YAML).
- Scripts that moved into the package with a new GUID (`IAPButtonExtent`, `IAPManager`): point them to the package
  script, then fill new fields (IAP: `productId` from the CodelessIAPButton).
- Splash: Base > Hub > Setup > Create. **Set DataManager.bundleVersion to the game's version code before
  saving**: its OnValidate writes it into Player Settings.
- Ad IDs: Base > Hub > Ad IDs (old asset `Admob_Inter_Default` → `AdmobInterDefault`, `Zative_*` → `AdZative*`).
- **Required:** UnityEvents of the old prefabs that call `LoadAd` on an ad (the old `PopupIAP`:
  `onShowCompleted → LoadAd`; search the game's prefabs and scenes for `m_MethodName: LoadAd`): change them to
  `ReloadAd`. `LoadAd` is one step of Base's waterfall, not an entry point: called alone, the ad's answer is dropped
  and the slot stays empty, with no log. Base keeps no path for old calls: the game moves to the current API.
- `ItemBase.thumbnail` loads `<resoucePath>/<id>` (old Base: `<id>_Thumb`): rename the sprites, or every item slot is
  empty (a LogError at run time only).
- Assets that Base took over with their GUID (the 8 Polygon Arsenal confetti files of `FXManager/ConfettiFX`): delete
  the game's copy; its references then point to Base's.
- Scan prefabs and build scenes for missing scripts (`GameObjectUtility.GetMonoBehavioursWithMissingScriptCount`) and
  compare with the original commit: only fix what the upgrade broke.

## 6. Done when

- Batchmode compile: 0 errors, no new warnings.
- Migration test with the fixture and a real save: every value (currency, Remove Ads, items, upgrades, progress), then
  save → load again.
- Every AdZative banner / MREC in the game's scenes read through Unity Pipeline: full width for the banner, the design
  width for the MREC (a width of 0 means the prefab root lost its anchors, or a scene override hides them).
- Base > Hub > Setup (Fix all) and Build Check clean; ads, IAP, Remove Ads tried in the Editor and on a device.
- On release, watch `save_legacy_migrated` / `save_legacy_failed` / `save_unreadable` in Analytics.

## 7. Cases met on real games

What went wrong once, what shows it, and where it is handled now. Add a row each time an upgrade meets a new one.

| Symptom | Cause | Handled by |
|---|---|---|
| The ads debug column (Flow dropdown, "Test All Ads") shows to every player (v09b) | `DebugMode.prefab` had no targets for its show / hide events (1.9.7) | Fixed in 1.9.8; test `PrefabEventTargetTests` |
| Players see test ads and the game earns nothing (v09b) | A placement with no ID in AdIds loaded Google test IDs in every build | 1.9.8: release builds show no ad there; Build Check warns at the end of the build |
| The shop MREC stays empty (v09b) | An old UnityEvent calls `LoadAd` outside the waterfall | Section 5: change it to `ReloadAd` (required) |
| Old players lose the game's own progress | No `OnLegacySaveLoaded` handler | Section 3; Analytics `result: no_handler` |
| The game opens on the home instead of the level (v09b) | `AdSplash.loadSceneGameIndex` set on the old prefab, lost with `Assets/Base` | Section 0 step 6 |
| Item slots are empty (v09b, 88 items) | Thumbnail name `<id>_Thumb` → `<id>` | Section 5 |
| Currency bar fills the screen (v09b) | `CurrencyManager.prefab` new layout, same GUID | Section 0 step 5 |
| The game closes when the player turns bold font on (Android, Unity 6) | Unity's activity lacks some `configChanges` and cannot be recreated | Base build hook (automatic, 1.9.8) |
| Play Console: "Required hardware feature declarations" (`screen.portrait`) | An activity locked to one orientation implies a required screen feature | Base build hook declares it optional (automatic, 1.9.8) |
| AppsFlyer conversion data never arrives (AppsFlyer 7) | No `AppsFlyer` component for the native callbacks, no conversion listener | `AppsFlyerHelper` (1.9.8) |
| Old players get sound and music back on after the update | Old Base kept the volumes in PlayerPrefs (`SoundManager`, `MusicManager`, floats 0-1); settings are now in the save | In the game's `OnLegacySaveLoaded` handler (runs once per old player): `GameSettings.SoundVolume = PlayerPrefs.GetFloat("SoundManager", 1f);` and the same for `MusicVolume` / `"MusicManager"` |
| A script error on old prefabs / scenes that hold the `HapticFeedback` component | They still hold the old `HapticFeedback` component; it is now the static `HapticManager` (no component) | Remove the component from the prefab / scene; call `HapticManager` from code |
| Which Unity | Base declares 6000.6; 1.9.8 and 1.9.9 were compiled, tested (EditMode) and built for Android on 6000.7.0f1 | Use 6000.6.7f1 or newer; 2022.3 is not supported |
