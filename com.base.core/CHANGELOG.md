# Changelog (com.base.core)

## [1.12.4] - 2026-12-31
### Upgrade from 1.12.3
1. Set `com.base.core` to 1.12.4 in `Packages/manifest.json`.
2. Optional, on Unity 6000.7: update DOTween Pro to 1.0.450 (DOTween 1.3.055) from the Asset Store. Base does not include DOTween.

### Fixed
- A project with Unity Localization did not compile (`CS0012` in `BaseTexts.cs`: `AsyncOperationHandle<>` is defined in
  `Unity.ResourceManager`): `Base.Data` references that assembly now. Projects without Unity Localization are not affected.

### Changed
- Tested with DOTween 1.3.055 / DOTween Pro 1.0.450 (were 1.3.045 / 1.0.435).

## [1.12.3] - 2026-12-30
### Upgrade from 1.12.2
1. Set `com.base.core` to 1.12.3 in `Packages/manifest.json`.
2. Move every Firebase / Google Ads key event, audience, funnel and dashboard that uses an old name below to the new one.
   A Google Ads campaign that optimises on a renamed event gets no more conversions until its key event is changed.

### Changed
- **Event and user property names in proper snake_case, spelling fixed.** Firebase starts a new history under the new name; change the
  reports and audiences that use an old one:

  | Before | Now |
  |---|---|
  | `ad_<type>_loadrequest`, `loadavailable`, `loadnotavailable`, `loadtimeout` | `ad_<type>_load_request`, `load_available`, `load_not_available`, `load_time_out` |
  | `ad_<type>_showrequest`, `showsuccess`, `showfailed`, `shownotavailable`, `nottime` | `ad_<type>_show_request`, `show_success`, `show_failed`, `show_not_available`, `not_time` |
  | `ad_appopen_...`, `ad_rewardinter_...`, `ad_ingame_...` | `ad_app_open_...`, `ad_reward_inter_...`, `ad_in_game_...` |
  | user properties `winstreak`, `losestreak` | `win_streak`, `lose_streak` |
  | `ad_manganger_init`, `..._true`, `..._false` | `ad_manager_init`, `..._true`, `..._false` |
  | `dofetchremotedata_<status>` (`nointernet`, `timeout`, `unkownerror`...) | `fetch_remote_data_<status>` (`no_internet`, `time_out`, `unknown_error`...) |
  | `ad_recover_initretry`... | `ad_recover_init_retry`... |
  | `iau_check_updatenotavailable`... | `iau_check_update_not_available`... |
  | `iau_update_<error>`, `iau_update_request_<error>` (`errorapinotavailable`...) | the words apart (`error_api_not_available`...) |
- `FirebaseStatus.UnkownError` is now `UnknownError`.
- Not renamed: `ad_<type>_show`, `_close`, `_click`, `ad_inter_<n>_times`, `ad_reward_<n>_times`, revenue events, parameter names
  and the values of `ad_state` / `ad_format`.

### Notes
- A Firebase project takes 25 user properties and never frees a name. Base sends 24: a project that already has
  `winstreak` and `losestreak` goes to 26 with the new names, and Firebase ignores what is over 25.

## [1.12.2] - 2026-12-30
### Upgrade from 1.12.1
Set `com.base.core` to 1.12.2 in `Packages/manifest.json`. Nothing else to do.

### Changed
- `iap_failed` sends `reason` (Unity's `PurchaseFailureReason` in snake_case: `payment_declined`, `product_unavailable`...). A player who
  closes the store's sheet is now `iap_cancelled`, no longer `iap_failed`, so `iap_failed` drops after the upgrade. To see
  the reasons in Firebase reports, register `reason` as an event-scoped custom dimension.

### Fixed
- `iap_<status>_<product>` lost the product when its id has no dot (`iap_show_`): `remove_ads` is sent as
  `iap_show_remove_ads`.

## [1.12.1] - 2026-12-29
### Upgrade from 1.12.0
Set `com.base.core` to 1.12.1 in `Packages/manifest.json`. Nothing else to do. A game whose own prefab still shows an old
English sentence of Base ("Not now", "Remove ADs"...) keeps it as it is: type the new wording to have it translated.

### Added
- **Everything Base shows to players is translated (18 languages)**: also the welcome / privacy popup, the review popup, the
  "Remove ads" buttons, the banner background and the labels on native full-screen ads ("Next", "Reward in 5s"), which
  follow the device's language like the ad itself. The "Ad" badge stays. Debug notices stay in English.
- **The fonts of the device** (Unity 6000.7+, `TMP_Settings.useOSFontFallbacks`, on by default): a character the game's font
  lacks comes from the phone, so Russian, Japanese, Korean, Chinese, Thai and Hindi need no font in the build. A character
  the phone lacks too, or an older Unity: the sentence is shown in English.
- Hindi and Thai letters are joined and stacked with TextMeshPro's Advanced Text Generator (experimental in Unity), on
  Base's labels only.
- `BaseTexts.SetText(label, text)`, `BaseTexts.OnLanguageChanged`, and the component `BaseTextLabels`: translates the labels
  under it that show one of Base's sentences, again at every change of language.

### Changed
- **Shorter, plainer sentences**: "No Internet connection!", "No ad available. Try again later.", "Loading ad...",
  "Update now for the best experience!", "Thank you!". The privacy text is about half as long. Wording typed in
  Base > Hub > Texts is kept.
- The privacy popup grows with its text; a longer translation ran under the button.

### Fixed
- Japanese, Chinese and Korean text that wraps threw a NullReferenceException in TextMeshPro when TMP Settings has no line
  breaking files. Base uses its own rules then.
- Unity Localization: Base no longer waits for it. Asking for the language in the Splash loaded Localization on the main
  thread; until it is ready Base uses the device's language (when ticked) or English.
- The toast showed long sentences cut ("...") in ADsManager_Portrait. It shows them whole, smaller when they are wider
  than the screen.
- Build Check: a missing AdMob App ID or Firebase file is reported again when the SDK is installed without its `USE_` symbol.
- `admobFont SDF` and `gameFont SDF` may use more than one atlas texture: with several languages in one session the single
  one got full, and the next letters were missing or came from another font.
- `BaseTextSettings` is looked for once, not at every sentence, in a game that has none.

### Notes
- Checked on a Pixel 5 (Android 14): the notices and popups in 18 languages with the phone's fonts, the notice when the
  game is opened offline, the native rewarded ad in Hindi. The iOS labels of native ads are not compiled yet.
- `admobFont` has no Polish letters such as "Ę" and "ź": they come from another font and look a little heavier.
- `PopupInAppReview`: call the store's review card (`InAppReview`), do not open the popup with the stars. Apple forbids
  custom review prompts (5.6.1), Google forbids a question before its card.

## [1.12.0] - 2026-12-29
### Upgrade from 1.11.x
1. Set `com.base.core` to 1.12.0 in `Packages/manifest.json`. A game in English only has nothing else to do.
2. A game in several languages with its own language menu: call `BaseTexts.SetLanguage("vi")` at start and at every change.
   With Unity Localization nothing to call. Otherwise tick the game's languages in Base > Hub > Texts.

### Added
- **Base speaks the game's language.** Every sentence Base shows (ad notices, purchases, restore, the update popup, daily
  login) has a translation in 18 languages: English, Vietnamese, Spanish, Portuguese, French, German, Italian, Russian,
  Turkish, Indonesian, Japanese, Korean, Chinese (simplified, traditional), Thai, Polish, Malay, Hindi. The language is, in
  this order: `BaseTexts.SetLanguage(code)`; the selected locale of Unity Localization; the device's language when it is
  ticked in Base > Hub > Texts; English. A language the notice's font cannot draw stays in English (no empty boxes).
- **Base > Hub > Texts**: the sentences as a table, one column per language of the game. A changed cell is saved in
  `Assets/Resources/BaseTextSettings.asset`, so a Base update keeps it. The tab warns when the font has no glyphs for a
  language.
- `AdToast.ShowNotice(BaseText)`, `BaseTexts.Get(BaseText)`: the same sentences for the game's own code.

### Changed
- Players read a plain sentence instead of the SDK's error: "No ad right now. Please try again later." (was "Ad load
  FAILED: ..." / "Ad show FAILED: ..."), "Purchase not completed." (was "Purchase FAILED: ..."). Debug mode still shows the
  error. After a purchase: "Thank you for your support!".
- `AdBase.noticeOnAdBrake` / `noticeOnAdClose` are properties (they follow the language).
- The Splash shows "Loading..." instead of its technical steps in a language other than English.

### Fixed
- **A rewarded button tapped before the ads SDK is initialized (the game was opened offline) now tells the player why**:
  "No Internet connection! Please check...". The loading notice only flashed for 0.3 s. Interstitials stay silent; the
  SDK still initializes on its own when the connection is back.

## [1.11.0] - 2026-12-29
### Upgrade from 1.10.x
1. Set `com.base.core` to 1.11.0 in `Packages/manifest.json`, and `com.google.ads.mobile` to 11.8.0 when the game lists it.
2. Open every popup of the game: each one needs a button that closes it, because the back key no longer does.
3. Code that closes a popup with `UIManager.Back()` calls `UIManager.ClosePopup()` instead.
4. Delete a line that sets `AdZativeSettings.routeBackKeyToAd` (removed).
5. Windows: type the keystore passwords once in Base > Hub > Android Signing.

### Added
- **Base > Hub > Android Signing** (Windows): type the keystore and alias passwords once per game and computer. Base
  checks them against the game's keystore, keeps them encrypted for the Windows user in `%USERPROFILE%\.android-signing`
  (never in the project) and fills them in at every Editor start, batch builds included. Unity forgets them when it
  closes. Passwords typed in Player Settings still win; on a Mac nothing changes.
- **A finished build warns about every SDK that is off or not configured** (Base > Hub > Build Check, the log, and a dialog
  in the Editor, development builds included). Only the platform being built is checked (App ID, ad unit IDs, privacy URL
  and Firebase file were Android's, or both platforms', before):
  - AdMob, AdZative, Firebase (Analytics, Remote Config, Crashlytics each), AppsFlyer, Unity IAP not installed; In-App
    Review / Update on Android are only logged.
  - `USE_*` scripting symbols against the SDKs, both ways: an SDK installed without its symbol (the game's `#if USE_...`
    code is silently not in the build) and a symbol without its SDK. Also for Notifications and Firebase Messaging.
  - No AdMob App ID, the Standard Android SDK instead of Next-Gen, no `google-services.json` / `GoogleService-Info.plist`,
    empty AppsFlyer `devKey` or iOS `appId`, Unity IAP without any product; a release build also gets the problems of
    IAP Config.
  - The dialog lists up to 20 problems, errors first (8 before). The build still never stops.

### Changed
- **AdMob 11.8.0** (was 11.7.0): GMA Next-Gen 1.7.0 on Android, GMA iOS 13.13.0. It fixes an iOS crash when an ad error
  or response info is read after its native object was released. Next-Gen 1.7.0 sends coarse location with ad requests
  by default when the player granted ACCESS_COARSE_LOCATION.
- AdZative: the Android SDK version added when EDM did not resolve is 1.7.0 (was 1.4.0), the same as AdMob 11.8.0.
- **The back key no longer closes a popup.** `UIPopup.OnBack` does nothing (and the screen below does not get the key):
  a popup closes only through its own buttons or code. Check that every popup of the game has a button that closes it.
  `UIManager.Back()` does nothing either while a popup is open: use `UIManager.ClosePopup()`. Screens keep the back key
  (previous screen, pause, "Quit?").
- **The back key does nothing while a fullscreen ad shows.** A native ad (AdZative) closes only through its ✕ / Next
  buttons, and `UIManager.HandleBack` ignores the key under any fullscreen ad. Before, Back under a native rewarded
  also closed the popup below: the revive popup called Lose while the ad still played.

### Removed
- `AdZativeSettings.routeBackKeyToAd` (no effect any more; a game that sets it in code deletes the line), and
  `handleBack` of the Android and iOS native ad plugins.

### Fixed
- **A game callback that throws no longer freezes the game after an ad.** An exception in the callback of `ShowInter`
  (AdMob and native) when the ad closed skipped the clean-up: the game stayed at timeScale 0 without sound, and no later
  interstitial showed. The exception is logged and the ad flow goes on.
- **`AdsManager.CheckAvailable(..., loadIfNotAvaiable: true)` no longer loads in an endless loop.** A screen that calls
  it on every `AdBase.OnAnyStateChanged` made each failed load start the next one: offline that sent thousands of
  `ad_reward_loadrequest` / `ad_reward_loadnotavailable` per player (v19). The check starts no load offline, nor within
  10 s of a failed one; the retries and the network recovery still load.

## [1.10.3] - 2026-12-21
### Changed
- **A popup no longer closes on a tap outside.** `closeOnTapOutside` and its handler are gone from `UIPopup`: the dim
  background only blocks taps. A popup closes through its own buttons or the back key. A stray tap on the background
  skipped the revive (Lose + interstitial) and claimed x1 on the result instead of "x2 with Ad". A game that wants the
  old behaviour puts a Button on its `PopupBackground` that calls `Close()`.
- `UIPopupBase.closeButton` is no longer filled with the first Button of the popup when it is empty: drag the X /
  Back / Cancel button in. The first Button could be a buy button (the sample shop's "Welcome Bundle" closed the shop).
  A popup saved before keeps the button it has.
- UI sample, `UIPopupResult`: "x2 with Ad" was its close button (picked by itself), so a tap closed the popup and
  granted x1 before the ad ended; the rewarded x2 never came. It has no close button now (Claim, x2 or the back key).
- UI sample, names by kind: `UIPopupIAP` → `UIPopupShop`, `UIPopupGarage` → `UIScreenGarage` (now a `UIScreen`: it
  is a place, opened with `UIScreenGarage.Show()` / `UIManager.ShowScreen`, left with Back). The sample `Header` has a
  Back arrow on the left (`Button_Back`) instead of the X on the right. A game that copied the sample keeps its copy.

### Added
- `Button_Back` (UI/Prefabs): a `Button_Icon` variant like `Button_Close`, with the back arrow (`ic_back`).
- Architecture.md 5: what is a screen and what is a popup, and their names.


## [1.10.2] - 2026-12-21
### Added
- **AppsFlyer `af_purchase`** for every granted purchase (`af_revenue` = the store's price, `af_currency`,
  `af_content_id`, `af_quantity`, `af_order_id`): IAP revenue was not sent to AppsFlyer. A game that already sends its
  own purchase event to AppsFlyer (or uses the Purchase Connector) removes it, or revenue counts twice.
- IAP events print to the log with Debug Mode on (`Firebase iap_success ...`, `AppsFlyer af_purchase ...`).

### Changed
- **Firebase 14.3.0** (was 14.2.0): the version Base > Hub > Setup installs and the one Base is tested with.

### Fixed
- IAP events (`iap_show`, `iap_click`, `iap_success`, `iap_failed`) send `placement` (the button's name): it was
  worked out and never sent.
- **One gate for Firebase names.** Every event, parameter and user property of Base goes to Firebase through
  `FirebaseManager` (`Send`, `Param`, `SetUser`), where the name becomes lower case with only a-z, 0-9 and `_` (every
  other character is sent as `_`, not only space and `-`). Before, `iap_*`, `resource_earn`, `resource_spend`,
  `level_up`, the ad / revenue events and `SetUser` went round the rule: `iap_<status>_<product>` of a product id ending
  in `RemoveAds` was sent with capitals. A test fails when Base calls Firebase anywhere else. Parameters a game builds
  itself for `LogEvent(name, Parameter[])` are sent as the game named them.
- `ad_placement` (the placement name typed in the Inspector) and `lose_by` are sent in lower case with `_`, like the
  other text values of Base. A game with capitals or spaces in them sees the new spelling from this version on.
- `LogLevelUp` before the player's data is loaded warns and sends nothing (it threw).

## [1.10.1] - 2026-12-14
### Added
- **Base > Hub > IAP Config: Get Data From Buttons / Set Data To Buttons.** Set writes each product's rewards of
  IAPSettings into the own list of every IAPButtonExtent with the same Product ID (prefabs, open scenes, Build Settings
  scenes), so the Inspector of a button shows what a purchase grants. Get goes the other way: it adds a product for
  every purchase button (IAPButtonExtent, Unity's codeless button, any component with a `productId` text field), fills
  empty rewards from the button and asks before it replaces rewards that are already in IAPSettings.

### Changed
- IAP Config: the buttons that show other rewards than IAPSettings are one Warning row with one **Set** button (it was
  one Info row per product, titled with the product name only, with a "Use button's" button that overwrote IAPSettings
  with the button's old list). "Take" is now "Get". A button's list is compared by type and amount (it has no item id).
- Setup > Status shows IAP as one row ("N things to check in IAP Config", details on hover, one Open IAP button); notes
  alone are not a row. "Fix N issues" no longer counts or runs the buttons that only open a tab or a file.
- "Import into IAPSettings" only shows while the game still has an old catalog or old packs.

### Fixed
- `Documentation~/UpgradeOldGame.md`, step 2 of "From Base 1.9.x": the old line to delete is `com.zen.plugins.adzative`
  (1.10.0 said `com.base.adzative`, which must stay out of the manifest but is not an old package).

## [1.10.0] - 2026-12-14
- **Base is one package again: `com.base.core`** (+ `com.base.adzative`, the native ad plugin). com.zen.data and
  com.zen.ads are inside it (`Runtime/Data`, `Runtime/Ads`, `Editor/AdsEditor`, `Plugins`); com.zen.core and
  com.zen.plugins.adzative are renamed. The four packages always shipped at one version, so nothing could be updated
  alone, and their assets pointed at each other across packages (13 files), so none worked alone.
- **Assemblies are `Base.Data`, `Base.Ads`, `Base.Core`** (were Zen.*; also Base.Core.Editor, Base.Ads.Editor,
  Base.Bootstrap, Base.Samples.*). Still three, still one way: data never calls the ads.
- GUIDs, namespaces, class names, serialized fields and saves are unchanged.
- `AdConfig`: the privacy policy and terms URLs have no default (was a studio URL every game inherited); Build Check
  warns while they are empty. Component menu "Base/AdZative Slot".
- **Android library**: Java package `com.base.adzative` (was com.zen.plugins.adzative), resources and layouts `adz_*`
  (were `zen_*`), styles `Adz*`. `AdZativeLayoutStyle` members are `AdzBanner`, `AdzMrec`... (were `Zen*`); their
  numbers are the same, so prefabs, assets and Remote Config values keep their layout. iOS layout names follow.
- The old `com.zen.*` lines are taken out of `Packages/manifest.json` by Base (and by the Base Installer).
- Native: thread and request agent names no longer carry the studio name (Android and iOS).
- `UpgradeOldGame.md` starts with "First: find and remove every older Base" (the checklist of what an older install
  leaves); README and AGENTS.md point to it.
- `UpgradeOldGame.md`, section 7: old sound / music volumes, the old `HapticFeedback` component, Unity version tested.
- Test `PackageLayoutTests`: no old package folder, package name or assembly name left; every `Packages/com.base...`
  path written in code exists.

### Added
- UI sample: **garage** (`UIPopupGarage`, laid out as a strip along the bottom): tabs (`Toggle` + `ToggleGroup`), a
  scrolling list (`UIItemListView`, `UIScrollToElement`, `UIScrollEdgeEffect`) and one button for the selected item.
  `UIPopupGarage.Show(tab)` opens it on a tab; `startTab` sets the default one. Rules in `GarageShop` (tested).
- `UIAnim` (Base.dll): one animation can slide, fade and scale together (`fadeWithSlide`, `scaleIn`, `scaleOut`;
  defaults = the old behaviour, existing prefabs do not change). Own code: `Evaluate(show, progress)` driven by one
  DOTween tween. A view shown again after a scaled hide gets its scale back.
- `UIAnim` **preview in the Editor**: Show / Hide / Reset and a speed (1x, 0.5x, 0.25x) at the top of the Inspector
  play the animation without Play mode, with the `playWithParent` children; the last frame stays until Reset, and
  nothing is changed in the prefab or the scene (Base.Editor.dll, `UIAnimPreview`).
- Scroll lists in Base.dll (`zen-base/Extend/Transform`), horizontal and vertical with one setup:
  `UIScrollEdgeEffect` (items past the start / end markers shrink, fade and slide out; the axis is the line between
  the two markers), `UIScrollToElement` (`ScrollTo` / `ScrollToIndex` glide an item onto an anchor, optional snap),
  `UIItemListView<TView, TData>` (data list bound to reused item views, one selected). From the list views of V02
  (`UIItemBaseListView`, `UIVehicleListView`, `PopupStageLevel`: the same effect written three times, X axis only).
  Architecture.md, "Scroll lists". Tests: `UIScrollTests`.

### Changed
- A "Rate" button calls `InAppReview.OpenStorePage()` (UI sample Settings): the in-app review card has a quota and may
  show nothing from a button. `ShowInAppReview()` stays for the request after a win. iOS needs `AdConfig.appId`.
- SDK versions Base installs (Hub > Setup): Meta adapter 3.20.3, AppLovin 8.8.0, Unity Ads 3.23.0, ironSource 4.10.0,
  Mintegral 2.3.0, Pangle 7.3.1, Unity IAP 5.6.2. `androidx.datastore` 1.3.0 (was 1.1.1; it needs minSdk 24 and
  Kotlin stdlib 2.2; checked in a Gradle build of the sample with Unity 6000.7, not yet in a game).
- The Welcome screen (Terms of Service, Privacy Policy, ACCEPT) is off by default: `AdSplash.showWelcomePopup`. It was
  shown to every user at first start on Android and iOS; neither GDPR, US state laws nor Apple ask for it (the UMP
  consent form and ATT are what they ask for). Turned on, it is `UMP.IEShowWelcome()`, once per install, and no longer
  writes the ATT status. Its "Powered by Usercentrics" line is gone (Base uses Google UMP).
- Native app open: the "Continue to app" bar, before it can close, is dimmed with `AdZativeTiming.dimmedAlpha` (0.4),
  the value the locked ✕ of native interstitials and rewarded ads already used. It was a fixed 0.6 in the Android and
  iOS code, so with `closeLockedSec` the bar went 0.6, 0.4, 1.
- Android library build: Gradle 9.9.4, Android Gradle Plugin 9.5.3; `minCompileSdk` stays 1.

### Removed
- **The Data sample is gone; the UI sample is the only sample.** Scene `98_DataSample`, its screen, its save sections
  and its legacy-save example are removed. The garage of the UI sample is now the example of game data on Base: three
  `SampleGarageDatas` assets (cars, wheels, paints), bought with coins or rewarded ads, saved by Base. A game that
  imported the Data sample keeps its copy in `Assets/Samples`; the package no longer lists it.
- `Base.SafeArea` (Runtime/Extensions/Layout). Use Unity's `UnityEngine.UI.SafeArea` (uGUI 2.6+). The Base one
  replaced any left inset by a fixed 3.5 % and any right inset by 2.5 % whatever the device's cutout, so the layout
  moved between Landscape Left and Landscape Right and a deep cutout covered the UI; it did not follow a change of
  `Screen.safeArea` alone. `LoadingSlider` (top + bottom) and the sample's `UIScreenGame` (all edges, centred
  horizontally) use Unity's. **Upgrade**: a game object that had `Base.SafeArea` shows a missing script: remove it and
  add Safe Area (Architecture.md, "Safe area").
- UI sample: the unfinished Daily Login popup (`UIPopupDailyLogin`, `UIDailyLoginCell`, `DailyLogin_Cell`) and its
  button on `UIScreenMain`. `DailyLogin` (Runtime) and `DailyLoginDatas` are unchanged: a game shows its own calendar.
- `LeaderboardManager` (`Runtime/Extensions/LeaderBoard`): nothing in Base used it. A game that calls it keeps its own
  copy of the class.

### Fixed
- `UIManager`: a screen loaded from Resources that is the start screen (its UIAnim has `playAnimAtStart`) stayed
  hidden the second time it was shown, with "Coroutine couldn't be started because the game object is inactive": the
  home did not come back after a game. Test `ALoadedStartScreen_OpensAgainAfterAnotherScreen`.
- UI sample: `SampleUIFlow` shows the screens and popups as the GameState changes (without it the scene stayed empty);
  `UIPopupResult` no longer writes to a title its prefab does not have; the message popup's text names no studio.
- `UIAnim` (Base.dll), every screen and popup:
  - a popup shown while another one was still showing (0.25 s) stayed on screen with status `IsHide` and could not be
    closed. `UIAnim.Show` no longer refuses because of another view; `UIManager` owns the order;
  - a popup shown again while it was hiding was deactivated, and destroyed, by the hide it interrupted. The hide is now
    cancelled (its callbacks do not run); a hide callback that shows the view again keeps it;
  - `UIAnim.Destroy()` destroys now (was 0.5 s later: a `Show` in that time reused a popup about to disappear).
    `UIAnim.isDestroying`, read by `UIPopupBase<T>.Show`;
  - `UIAnimManager.GetPosBy` in a scene without a `UIAnimManager` uses the view's root canvas (was a caught
    NullReferenceException logged as an error on every slide, and no slide).
- `InAppReview`: after the second request the "no more" value was read as a win count, so a request that failed (no
  Play Store, offline) came back after every win and no interstitial was shown any more. Requests are at 3 wins, at 6,
  then never again.
- `InAppUpdate`, forced update (`GameConfig.forceVersion`): the popup now shows even when Google Play offers no update
  to this device (rollout, no Play Store, iOS) and its button then opens the store page (`AdsManager.OpenStorePage`).
  Before, the player went on into the game. The status line shows sentences for the player, not error codes.
- Ads popups and banners (`PopupAgeSelector`, `PopupInAppUpdate`, `PopupInAppReview`, `PopupPrivacyPolicy`,
  `AdBannerRemoveADs`, `Admob_Banner_Default`) and `ui_ads_atlas_common` pointed at a sprite deleted in 1.9.x; they use
  the new `ui_ads_button_spr_background`.

### Upgrade (from 1.9.x)
`Documentation~/UpgradeOldGame.md`, first section: manifest (scope `com.base`, one line `com.base.core`, no
`com.zen.*` line), the game's asmdef references `Zen.*` -> `Base.*`, asset paths `Packages/com.zen.*` ->
`Packages/com.base.core`, the game's own privacy URLs in
`Resources/AdConfig`, `AdZativeLayoutStyle.Zen*` -> `Adz*` in code, the proguard keep rule. Before anything: remove
every older Base (same file, "First: find and remove every older Base").

## [1.9.9] - 2026-12-13
- **Native ad slot size (`AdZativeSlotFitter`)**:
  - `Fit Mode`, as in AspectRatioFitter: Width Controls Height (default, as before), Height Controls Width, Fit In
    Parent, Envelope Parent. The media keeps `mediaAspect` and the fixed rows keep their dp in all of them.
  - The slot is resized when the screen density or the canvas scale changes with its own rect unchanged (a
    foldable switching screens, the Device Simulator opened or closed); it kept the old height until now.
  - dp use the density of the device shown by the Device Simulator, not the computer's (preview a slot there).
  - Test: `chromeDp` and `sidePaddingDp` of the MREC prefabs equal the values of `zen_mrec.xml` in `AdZative.aar`.

## [1.9.8] - 2026-12-13
- **Export test package on macOS** no longer packs a `._` file next to every file (tar wrote the files' extended
  attributes; they showed up in a game as "Android templates missing: .\_AndroidManifest.xml…" in Hub > Setup). Setup
  also skips dot-files in the templates folder.
- **Android build fixes the manifest Unity generates** (`com.zen.ads/Editor/AndroidBuildPostProcess.cs`, after
  Gradle generation; Unity drops these values from `Assets/Plugins/Android/AndroidManifest.xml`):
  - the Unity activity handles `colorMode`, `fontWeightAdjustment`, `grammaticalGender`, `assetsPaths`,
    `resourcesUnused` itself (each up to the build's compileSdk): Android no longer recreates it, which closed the
    game on Unity 6 (e.g. bold font turned on);
  - an activity locked to portrait or landscape declares `android.hardware.screen.portrait` / `.landscape` with
    `required="false"`: Google Play no longer hides the game from devices without that orientation. Free rotation
    declares nothing.
- **AppsFlyer 7 conversion data arrives**: `AppsFlyerHelper` adds the SDK's `AppsFlyer` component (it receives the
  native `onRPCEvent` callbacks), registers the conversion listener, and starts on session ready (5 s fallback), in
  the order of the SDK's BasicIntegration.md. Logs only in Debug Mode; unused `UserId` removed.
- Tests: `AndroidBuildPostProcessTests` (orientation feature, configChanges).
- **v09b report on 1.9.7** (`BASE_1.9.8_PLAN.md` in the zen repo):
  - the ads debug column (Flow dropdown, "Test All Ads") no longer shows to every player: `DebugMode.prefab` targets
    its show / hide events again, and changing debug mode no longer shows the group again;
  - a placement with no ad unit ID loads Google test IDs only in development builds (and the Editor); a release build
    shows no ad there and no "Test ads" notice. Build Check now runs at the end of the build (log, and a dialog in the
    Editor) and lists such placements as a warning; it never stops the build;
  - old saves: a failed backup of the old file stops saving for that session (the only copy is never overwritten);
    `save_legacy_migrated` reports `result: no_handler` when the game has no `OnLegacySaveLoaded`;
  - `AdConfig.urlPrivacyPolicy` returns the Android URL on Android;
  - the README install example shows the released version (set by `tools/zen-release.sh`);
  - `UpgradeOldGame.md`: screenshots before / after, Base prefab values to keep, `LoadAd` → `ReloadAd` (required), `_Thumb`
    thumbnails, confetti assets, and a table of the cases met on real games.
  - `AdZativeSlotFitter` reads the density of the simulated device (`UnityEngine.Device.Screen.dpi`): the MREC height
    in the Device Simulator is the device's; `RenameAssetWindow.ValidateCli` / `RenameCli` no longer close an open
    Editor (exit code only in batch mode);
  - Tests: `PrefabEventTargetTests` (a UnityEvent call with no target in any Base prefab), `DataManagerBackupTests`.
- The zen project is on Unity 6000.7.0f1; the packages still need 6000.6 (assets are saved without 6.7-only fields).

## [1.9.7] - 2026-12-09
- **Base > Hub > Setup > Unused packages reads more uses** (a Fable 5.2 audit on V19):
  - a package needed only by packages removed too is unused ("needed only by X, removed too"); the reason shown for
    a package in use is its own use, not a package that goes;
  - baked occlusion (Umbra), LightProbeGroup (TetGen), Unity Analytics switched on in Project Settings, and an
    assembly named in a string of the game's code (`Type.GetType`, reflection) count as uses;
  - any asset of a package referenced from the game counts (prefab, shader, material...), not only its scripts;
    Project Settings and materials, animations, sprite atlases are read too;
  - a reference an asmdef makes only through a versionDefine (InputSystem → XR) is optional: listed unused, not
    ticked;
  - binary assets not read and plugin DLLs whose modules are not known are now shown.

## [1.9.6] - 2026-12-09
- **Purchase buttons check their product again when it can change:** after a grant, after Restore purchases, when the
  save loads and when a button shows (a shop opens). A button Base hid (offer dates, an owned Non-Consumable) comes
  back when the product is sold again; a button the game hid stays hidden. 1.9.5 hid only at Start and only the
  buttons of the product just bought: the full-price button of a bought sale stayed buyable, and Remove Ads / VIP
  buttons stayed after a restore.
  A game that opens a popup whose only purchase button may be hidden (an offer that starts today) calls
  `IAPManager.RefreshButtonsSoon()`.
- **`IAPManager.Purchase` refuses a product past its offer dates or already owned** (toast), for a button still on
  screen.
- **Base > Hub > IAP Config, Link:** a sale row links to the most expensive row with the same rewards. With three such
  rows (2.99, 1.99, 0.99) 1.9.5 could link 0.99 to 1.99, itself a sale, and the 0.99 product granted nothing.
- **A sale row of another type than its full-price row is an error** (with a fix): a Consumable sale of a
  Non-Consumable Remove Ads was granted but never restored or hidden.
- **`{value}` compares with packs that give the currency alone:** a bundle (Remove Ads + 50 gems) made every gem pack
  look +150%.
- **IAP Config:** "Add product" no longer copies Sale Of and the dates of the last row; opening the tab no longer
  rounds a price that is not a store price point; more price points (0.49, 3.49, 4.49, 8.99, 149.99, 199.99) and the
  exact price in the open row; no "Use button's" fix on a sale row (it would have changed the full-price rewards);
  Import does not fill the own list of a sale row.
- **Product ids compare trimmed** (lookup and Sale Of); `Rewards.IsOwned` no longer logs an error for an item without
  an id.

## [1.9.5] - 2026-12-09
- **IAP sale rows name their full-price product** (`IAPProduct.saleOf`) instead of copying its rewards: the sale grants
  the full-price rewards (`IAPProduct.Rewards`), so a change is made in one place. Base > Hub > IAP Config finds the
  rows that still copy the rewards of a pricier row and links them with one **Link** (what a purchase grants stays
  the same). Learned from the shop discounts of a restored game (a discount id points to its pack).
- **Badge numbers:** `{sale}` (the discount against the full price) and `{value}` (how much more per USD than the
  smallest pack of the same currency) in `IAPProduct.badge`: `"-{sale}%"` shows `-50%`, `"+{value}%"` shows `+99%`;
  a badge whose number is 0 is hidden. `IAPSettings.Badge / ValuePercent`, `IAPProduct.SalePercent`.
- **Limited offers:** `IAPProduct.startDate` / `endDate` (UTC, `yyyy-MM-dd`, both days included, empty = always). The
  product's `IAPButtonExtent` hides outside them; the Hub reports unreadable or reversed dates.
- **A Non-Consumable the player already owns hides its buttons** (`IAPProduct.IsOwned`: every reward is Remove Ads,
  VIP or an owned item, and the player has it), at start and right after the purchase. Consumables never hide.
- **IAP Config: the USD price is a dropdown of the store price points** (0.99 … 99.99, with the x.49 of half-price
  sales); a price that is not one of them is kept.
- **IAP Config / Setup: one row for the products without a purchase button** instead of one row each (a game that sells
  from code listed every product).
- **The Hub no longer lags on IAP Config:** `CurrencyManager`'s currency names searched the scene and the prefabs on
  each call in the Editor (500 ms per repaint with 23 products); the CurrencyManager found is kept until the scene or
  the project changes.

## [1.9.4] - 2026-12-07
- **Splash of the wrong orientation: a warning, and Replace keeps the game's settings.** 1.9.2 reported it as an error
  that hid the other Splash checks, and Replace put a fresh template in with only the build code: the DataManager lost
  its `GameDatasConfig` and old ItemDatas list. Replace now carries the DataManager's `gameDatasConfig`, `itemDatas`
  and build code to the new Splash, does not run on a scene with unsaved changes, and leaves open scenes open. Other
  changes made on the old Splash are not copied: it stays on disk, out of the Build Settings, to compare.
- **`SplashOrientationTests` leave the project as they found it.** They wrote the test orientation and build code into
  `ProjectSettings.asset` and saved over `Assets/Scenes/00_SplashScreen_Portrait.unity` (zen-unity has one); two of
  them failed in zen-unity. Player Settings, Build Settings and that scene are now put back.
- **`Documentation~/Analytics.md`:** what Base logs by itself, what the game must log (levels, level up, resources)
  and how to check it in DebugView, for developers and AI agents.
- **Level events take the names of the event sheet: `level_play` is now `level_start`, `level_quit` is now
  `level_exit`.** No game code changes (`FirebaseManager.LogLevel` picks the name, `LevelEventName` returns it). In
  Firebase the old and new names are two events: dashboards and funnels that span the upgrade read both.
- **AppsFlyer in-app events from the sheet:** `ad_interstitial` and `ad_rewarded` (`value` = ads shown so far) on every
  show success, and `level_win_10`, `level_win_20` … `level_win_990` (`value` = level) on `LogLevel(GameState.Win)`.
  Only with `USE_APPSFLYER`; they do not wait for Firebase.
- **`ad_impression_revenue` carries `ad_format` and `ad_source`,** as the ad state events do.
- **`resource_earn` / `resource_spend` from `CurrencyManager` are right and complete.** They sent the item name as
  `placement`, the fixed `item_name` `video_rewarded__suggesst_booster` on every earn, `level` 0, a negative `value`
  for spends, and only amounts above 100 Soft / 10 Hard. Now every change is sent, `item_name` = the `itemName`
  passed, `level` = the level being played, `value` positive. More `resource_*` events than before, and their
  `item_name` is not comparable with older data.
- **`LogResourceEarn` / `LogResourceSpend`: `placement`, `reason` and `level` are optional** (`FirebaseManager` and
  `AnalyticsManager`); a parameter not passed is not sent. The earn default was the example text above.
- **Install source from AppsFlyer.** `ua_network` (`media_source`, `organic` for organic installs), `ua_campaign`,
  `ua_adgroup` and `ua_creative` are now filled from AppsFlyer's conversion data (Base never filled them), and the event
  `ua_attribution` is sent once per install with the full names and `ua_campaign_id`, `ua_channel`. Register them as
  custom dimensions in GA to see them in reports.
- **Fewer user properties: Firebase records at most 25 per project.** `ad_total` (= `ad_interstitial` + `ad_rewarded`),
  `totalLose` (≈ `total_play` - `total_win`) and `ua_tracker_name` (AppsFlyer has none) are no longer sent; the fields
  stay in the save. Base sends 24. Values are cut at 36 characters, Firebase's limit (was 40, so longer values were
  dropped).
- Hub > Release and the README name all four packages (Export test package said three, the README "both").

## [1.9.3] - 2026-12-07
- **1.9.2 released again, through the release tools.** Same code as 1.9.2: 1.9.2 was tagged by hand, so it has no
  GitHub Release or Base Installer, and OpenUPM's build of `com.zen.core` 1.9.2 timed out (the other three packages
  built). Use 1.9.3; the notes of 1.9.2 below apply.
- The 1.9.2 note on ZpasReorganize listed the wrong asset kinds; corrected below.

### Upgrade from 1.9.1
Same as 1.9.2 (below), with all four `com.zen.*` at 1.9.3.

## [1.9.2] - 2026-12-07
- **Old JSON saves keep the game's data.** A game whose old `Assets/Base` saved readable JSON (`SaveJson`, e.g. V98,
  V13) loaded into the new `GameData` without error, and every field the new `GameData` lacks (`playerProfile`,
  `statistics`, `achievements`...) was dropped at the next save. A save without the top-level `sections` key (written
  by every Base since 1.5.0) is now an older Base's: the DataManager raises `OnLegacySaveLoaded` with its JSON, as for
  a BinaryFormatter save, keeps the file as `.gd.legacy` and saves in the new format at once. The game needs no code
  of its own to read the old file. `save_legacy_migrated` gets a `source` parameter (`binary` / `json`).
  Tests: `SaveLoadTests` (no save, this Base's save, old JSON save, old binary save, damaged file, key detection).
- **The save of the previous build is kept.** On the first load of a new build (`versionCurrent` changes) the
  DataManager copies the save file to `<file>.gd.v<previous build code>` before anything is saved, and keeps the
  `DataManager.VersionBackups` (2) newest. If a build ships a bug that loses data, a fix can read it back from there.
  Tests: `SaveLoadTests.NewBuild_*`, `OldJsonSave_AlsoBackedUpByVersion`.
- **iOS archive strips the binary again.** Base 1.6.0 - 1.9.1 set `STRIP_INSTALLED_PRODUCT`, `COPY_PHASE_STRIP` and
  `DEPLOYMENT_POSTPROCESSING` to `NO` in every target and in the Podfile hook: UnityFramework shipped unstripped
  (V98: 138 MB instead of 73 MB). `iOSBuildPostProcess` now sets `STRIP_INSTALLED_PRODUCT = YES`, keeps the dSYM
  (`dwarf-with-dsym`, made before stripping, so crash reports still symbolicate) and, for an 'Append' build, removes the
  old `NO` lines from the project and the Podfile hook. `COPY_PHASE_STRIP` stays as Unity's template has it.
  Resource bundles of pods are moved to the app target (iOS 27 SDK crash with Unity 2022, from V98).
  Tests: `iOSBuildPostProcessTests`.
- **The Splash matches the game's orientation.** Setup took every `AutoRotation` game for landscape, so a portrait-only
  game (V98, Z02, Z03) got the landscape Splash. A game is portrait when its default orientation is Portrait /
  PortraitUpsideDown, or when it auto-rotates to portrait only. A Splash of the wrong orientation is an Error with
  **Replace**: the right template is put first in the Build Settings with the same build code, the old scene leaves the
  list and stays on disk. Tests: `SplashOrientationTests`.
- **ZpasReorganize keeps SDK, build and by-name files in place.** On a project with hand-made folders (V98) its plan
  moved the keystore, `GoogleService-Info.plist`, `google-services.json`, StreamingAssets and the TextMesh Pro shaders
  into `Art/Commons`. It now leaves alone every `Resources/`, `Editor/` and `StreamingAssets/` folder, TextMesh Pro,
  files directly under `Assets/`, Base's Splash templates, and every asset of a kind it does not sort (data,
  ScriptableObjects, SDK configs, shaders). It still sorts scenes, scripts under `Assets/Scripts`, audio, fonts,
  sprite atlases and art (textures, sprites, clips, controllers, override controllers, materials, meshes, prefabs).
  Tests: `ZpasReorganizeTests`.

Checked on V98 (Unity 6000.6.7f1, iPhone 13 Pro Max, build 261205103): an old JSON save (build 261205101) and a 1.9.1
save (build 261205102) load with every field (level, board, VIP, boosters); `.gd.legacy` and `.gd.v<build>` are
byte-identical to the original files; a second launch converts nothing. EditMode tests: 249/249.

### Upgrade from 1.9.1
1. Update the packages (all four `com.zen.*` to 1.9.2). Nothing to change in the game's code: a game that reads its
   old data in `DataManager.OnLegacySaveLoaded` now gets it for old JSON saves too. Subscribe before the DataManager
   loads (`[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]`).
2. Base > Hub > Setup: a Splash of the wrong orientation shows **Replace** (portrait-only games: V98, Z02, Z03).
3. iOS: the next export (Replace or Append) strips UnityFramework on archive; no Xcode setting to change. Check the
   archive size: about half of a 1.9.1 build.
4. New files next to the save, in `persistentDataPath`: `<file>.gd.legacy` (an old save, once) and up to two
   `<file>.gd.v<build>`. Do not delete them in a "clear data" step that should keep the player's progress.

## [1.9.1] - 2026-12-05
- **Safer upgrade from 1.8.x: no step can lose a save or stop the game.**
  - A game's own `Resources/GameDatasConfig` (not derived from `GameDatasConfigBase`) is no longer an error: it stays
    as it is, and Set up creates Base's config in `Assets/Settings/BaseGameDatasConfig.asset`, which the DataManager
    points to. Deriving is optional.
  - Setup no longer says unregistered ItemDatas "would be lost": it is an Info. Saves are by asset name and Base keeps
    the save entries of ItemDatas it does not know (they come back once registered).
  - The DataManager warns at load when the save holds items of an ItemDatas no config lists
    (`[DataManager] Saved items "<name>" ...`): the value is kept, not loaded.
  - Set up does not run while the Splash is open with unsaved changes (it saved the scene, changes included).

### Upgrade from 1.8.x
1. Update the packages. The game runs as before: the old `DataManager.itemDatas` list is still read.
2. Base > Hub > Setup > **Set up** (Splash closed or saved): moves the list into the GameDatasConfig, points the
   DataManager to it. Saves are unchanged.
3. Play from the Splash: no `[DataManager] Saved items` warning in the Console.

## [1.9.0] - 2026-12-05
- **One place for the game's static data: `Resources/GameDatasConfig`.** New `GameDatasConfigBase` (ScriptableObject,
  `itemDatas` list); a game that needs more fields derives its own `GameDatasConfig` from it. The DataManager points to
  it (`gameDatasConfig`, loaded from Resources when empty; `DataManager.Config`). The old `DataManager.itemDatas` list is
  hidden and still read until moved: **Base > Hub > Setup > Set up** creates the asset, moves the list into it and
  points the DataManager to it. Saves are by asset name: no save conversion. A game's own `Resources/GameDatasConfig`
  not derived from `GameDatasConfigBase` is reported (derive it). Register adds new ItemDatas to the config.
- **Splash order: ATT, Data, UMP, Firebase + Remote Config, AppsFlyer, ads.** Firebase now starts before AppsFlyer and
  the ads SDK: events and user properties sent before it was ready were dropped (`is_Non_Organic` from the AppsFlyer
  conversion data, `ad_manganger_init`). The user properties set while the save loads (`is_new`, versions, `session`)
  are sent again once Firebase is ready (`UserDataBase.SendStartUserProperties`). AppsFlyer no longer holds the Splash
  for its conversion data (up to 2.5 s); the ads SDK inits in the background (`AdsManager.StartInit`, was up to 6.8 s),
  the FTUE interstitial still waits for it as before. Loading texts unchanged.
- **Banner / MREC hidden only while an app open is on screen.** They followed the load cycle of every app open
  placement: hidden on each background load of an app open (the banner blinked), and shown again over an AdZative app
  open on screen when the AdMob app open answered no fill (V02D, Pixel 5, Base 1.8.0). New `AppOpenOnScreen`
  (`IsShowing`, `OnChanged`): on from `Show` to `Close` / `ShowFailed` / destroyed, over all placements; `AdmobBanner`
  and `AdZative` listen to it. An AdZative ad hidden by the game (`Hide()`) still waits for `Resume()`.
  `AdBase.OnAppOpenStateChanged` is kept for games that listen to it. New edit mode tests `AppOpenOnScreenTests`.

## [1.8.1] - 2026-12-05
- **No error when the player leaves during the Splash.** `DataManager` saved on pause / quit before the save was
  loaded, and `Save` logged `DataManager IsLoaded: False` as an error. It now saves on pause / quit only
  once the save is loaded; a `Save` call from the game still logs the error (V02D, Base 1.8.0).

## [1.8.0] - 2026-12-05
- **A banner destroyed while it loads (app open) loads again afterwards.** The app open destroys the banner; a load in
  flight then never answered and stayed "in flight": every reload after the app open was skipped ("Reload skipped: a
  load is still in flight (None)") and a new screen did not help either: the banner stayed empty until the app restarted
  (V02D, Pixel 5). `DestroyAd` now ends the load, the waterfall stops at a destroyed ad instead of asking the next ID,
  and a new screen also reloads over a load older than 60 s.
- **AdZative layouts by their file name.** `AdZativeLayoutStyle` is generated from the `res/layout/zen_*.xml` of
  `AdZative.aar` (`./gradlew :plugins:generateUnityLayouts`, run by `exportToUnity`): `Default` (the layout of the
  format), `Custom`, and one entry per layout, shown with its file name (`zen_banner`, `zen_banner_media`, `zen_mrec`,
  `zen_appopen`, `zen_inter_media_top`, `zen_inter_media_center`). A layout keeps its number; a layout added to the AAR
  takes the next one, a removed one leaves the enum and its number is never given again (a slot that kept it shows
  `Default`, as does a layout of another format). Saved values keep their meaning (1 = old Style1, 2 = old Style2).
  - A banner on a layout with a MediaView (`zen_banner_media`) follows Video Mode; `zen_banner` still blocks video.
  - **Renamed / removed:** `Style1` → `Default`, `Style2` → `ZenInterMediaCenter`; `AdZativeSlotConfig.BuiltInLayouts`,
    `StyleCount` and `AdZative.LayoutStyleCount` (no caller) gave way to `AdZativeSlotConfig.Layout`, `HasMedia`,
    `DefaultLayout` and `AdZative.LayoutName`. New edit mode tests `AdZativeLayoutTests`.
- **Base.Ads review (`BASE_ADS_AUDIT_2026_12.md`, 23 items).**
  - **Banner / MREC (AdMob):** shown again after an app open (it stayed hidden until the next reload); a reload with the
    same ad unit and width refreshes the `BannerView` in place (no empty strip while it loads); a fill after its step
    timed out is kept and a late error no longer spends a second retry; reload after an impression follows Remote Config
    `adBannerReload`, at least 30 s.
  - **AdZative banner / MREC:** an app open hides the ad and shows it again on close (it destroyed the ad and its cache
    and asked a new one every time the player came back); a disabled object hides its native view (an MREC of a closed
    popup stayed on screen) and shows it again on enable; `OnValidate` no longer activates the object; screen density
    read once per screen size; the SDK wait polls twice a second.
  - **After an app open (AdMob and AdZative):** only an ad that was on screen (or loaded to be shown meanwhile) comes
    back, an empty banner loads; an MREC the game had not shown no longer pops up after every app open (Pixel 5), and
    nothing loaded during the app open shows over it.
  - **Offline:** `LoadAd` stops at the internet check (`AdBase.LoadStarted`): no request sent by the subclasses. A
    flapping network recovers at most every 10 s (`AdsRecovery.MinNetworkBackSeconds`).
  - **Init / consent:** resume after an offline start inits through `AdsManager` (preload and pending `LoadAds` run);
    the splash runs its second init only with consent; the privacy-form callback runs on the main thread; the UMP
    continue button keeps one listener.
  - **Smaller:** `isCanShow` of inter / reward / app open only checks (it set `Exception` and logged `ad_*_exception`);
    `forceShow` no longer shifts `LastTimeShowAd` for the next interstitial; VIP and Remove Ads are read together; a
    duplicate placement logs an error instead of stopping the network watch; `DestroyAd` runs once on destroy; an inline
    `LoadShow` does not wait for the next reload; the Ads Test panel lifts only an open dropdown.

## [1.7.1] - 2026-12-04
- **AdZative app open (Android): a slimmer top bar.** `zen_appopen` (portrait and landscape): padding 8 / 2 / 2 / 2 dp
  instead of 12 / 4 / 12 / 4 dp, its two text lines 12 sp instead of 16 / 14 sp. `AdZative.aar` rebuilt.
- **A native banner that gets a video ad loads again instead of staying empty.** The unit's video ad (`video_blocked`:
  `zen_banner` has no MediaView) was not counted as a failure and the banner waited for the plugin's `ad_ready`, which
  never came: the video ad still filled the pool, so it never refilled (V02D, Pixel 5: empty for minutes). At the last
  ID of the waterfall the banner now asks again (3, 6, 9 s; the plugin drops the cached video ads and loads a new one),
  then counts it as a failure (`ScheduleRetry`). A new screen, a recovery or a loaded ad resets both budgets.

## [1.7.0] - 2026-12-04
- **A paid order is delivered once, by `IAPManager`, with or without a button.** Each `IAPButtonExtent` used to
  listen to the store itself: two live buttons of one product granted twice, and an order paid while the app was
  closed was lost or waited for the shop to be opened. `IAPManager` now owns the store events; the button only shows
  its product and calls `IAPManager.Purchase(productId, this)` (a game can call it without a button).
  - Rewards come from the product (`IAPSettings.products`), so an order the store delivers at launch is granted
    there and then; an old game whose rewards are on the buttons gets it when a button of the product appears.
  - `UserData.grantedOrders` keeps the 30 newest transaction ids: an order granted and saved but not confirmed (the app
    died in between) is only confirmed the next time, not granted again. Old saves load with an empty list.
  - A Booster / Item reward whose id is in no `ItemDatas` stops the whole order: nothing granted, not confirmed (the
    store refunds it), toast and error log. Before, the order was confirmed and the player got nothing.
  - Restore gives back only Remove Ads / VIP of **Non-Consumable** products (and the Remove Ads product), on every
    launch and from `RestorePurchases`; before, any purchase found in the store turned ads off. The store is
    connected again on focus and on a purchase when the first connect failed.
  - New: `IAPManager.Purchase`, `OnOrderGranted(productId)`, `OnGrantProductReward(productId, Reward)`.
    `OnGrantReward(button, reward)`, `TryGrant`, `OnPurchaseSuccess`, `IAPButtonExtent.OnPurchaseStarted` stay.
    **Removed:** public `IAPButtonExtent.OnPurchaseConfirmed(ConfirmedOrder)` (no caller in Base; use `OnOrderGranted`).
  - Unity's codeless IAP button (or any `UnityEngine.Purchasing` component) next to `IAPButtonExtent` on one object
    is disabled when the button wakes, with an error log: one click bought twice and a Cancel on one store sheet still
    granted the other (found in a game whose pack buttons carried both). IAP Config lists them as errors to remove from
    the prefabs. New edit mode tests `IapOrdersTests`.
- **A scene or prefab with a purchase button is no longer "modified" on every load**: the edit mode preview of
  `IAPButtonExtent` (name, price, rewards of its product) marked every child Graphic dirty each time the button was
  loaded or the scripts reloaded, so Unity asked to save the scene on every Play and build. It now marks only what it
  changed, and does not run while entering Play or building.
- **Wait for a popup to close**: `yield return UIManager.ShowPopupAndWait<UIPopupX>();` shows the popup and goes on
  when it is hidden again, however it was closed (button, back key, `CloseAllPopups`); `view.WaitHidden()` does the
  same for a view that is already open. A flow such as "not enough coins -> shop -> check again" reads top to bottom
  in one coroutine.
- **A kept popup that opens again is drawn on top** (`Show(destroyOnHide: false)`): it went to the top of
  UIManager's stack (back key closed it first) but stayed under a popup created after it. `UIPopupBase<T>.Show` now
  moves it to the last sibling, like a new popup.
- New edit mode tests `UIManagerTests` (screen history, back key, popup stack, events).
- **IAP in one file and one Hub tab.** `Resources/IAPSettings` now lists the game's products (`products`: one
  `IAPProduct` each: `name`, `productId`, `productType`, `priceUsd`, `rewards`, `badge`, `icon`, `isOffer`; the store
  product id is the key, `IAPManager.GetProduct(productId)`) next to the Remove Ads product; `IAPManager` registers
  them with the store, `IAPButtonExtent` takes name, USD price and rewards from them. New tab **Base > Hub > IAP
  Config**: where the file is, Remove Ads, a row per product, checks, Google Play CSV. The Unity IAP Catalog window and
  the menu Base > IAP > Sync Catalog from Packs are no longer needed (the menu is gone; Remove Ads left the Ad Config
  tab). Upgrade: nothing breaks, a game keeps its `IAPProductCatalog.json` / `IAPPackDatas` while `products` is
  empty. **Import into IAPSettings** in the tab collects the products from the old catalog (id, type, price), the old
  `IAPPackDatas` (rewards, badge, icon) and the game's purchase buttons (id and the rewards a button holds itself; prefabs
  and Build Settings scenes): it adds what is missing, fills what is empty, never changes a value, a prefab or a scene.
  The tab then checks IAPSettings against the buttons and the old catalog, a fix on each row: a button whose product is
  not listed (**Add**), a product whose rewards are still on a button (**Take**), buttons that disagree, a product that
  grants nothing; **Delete old catalog** removes the file Base no longer reads (Base never writes the catalog). The Ad
  Config and Ad IDs tabs show their file too.
- **Remove Ads is a row of the product table**: the row whose Product ID ends with `remove.ads` is the product the
  Remove ADs buttons of banners / MRECs sell (`IAPSettings.RemoveAdsProductId`); no such row = `<package name>.remove.ads`.
  The separate Remove Ads field is gone from the tab (`removeAdsProductId` is still read by a game that lists no
  product, and is overruled by a row). Checks with a Fix: the row is not Non-Consumable, its rewards lack Remove Ads
  (a purchase would leave the ads on), two rows end with `remove.ads`.
- **IAPSettings alone makes Remove Ads a store product**: `IAPManager` registers the Remove Ads product id of
  IAPSettings (Non-Consumable) even when the game's product list does not have it (before, the banner / MREC
  "Remove ADs" buttons had no product and did nothing). The product still has to exist in Google Play / App Store.
- A product without rewards leaves the button's own `rewards` list in charge (before: nothing granted); once the
  product has rewards in IAPSettings the button's list is not used (the button's Inspector says which one applies).
- **A purchase button whose product the store does not have is no longer dead**: Unity IAP opens no purchase flow and
  reports nothing for it (product missing in IAPSettings or the store console, or not fetched: offline).
  `IAPButtonExtent` now logs the product id as an error and shows "This item is not available right now.".
- **AdZative banner and MREC prefabs keep their layout in a game's canvas** (broken in 1.6.0: the package split saved
  them with the zeros Unity writes for a root Canvas, so the banner was 0 wide and the MREC sat in the bottom-left
  corner unless the scene overrode it). Banner and Banner_Portrait stretch along the bottom again, the MRECs are
  centered with their width (960 / 848); the banner now sets its own anchors and pivot in code, and
  AdPrefabLayoutTests holds the values.
- Ad prefabs: the root canvases read Scale 1 in the Inspector again (Unity had saved them as 0, the value it writes for
  a RectTransform driven by its Canvas). Hub > Release sets them back before every export and release
  (`CanvasRootScale.FixAll`), and tools/zen-release.sh refuses a release that still has one.
- Sound effects import as mono, 22050 Hz, Vorbis quality 0.7 (were stereo, 44100 Hz, quality 1).
- `gameFont SDF` and `admobFont SDF`: Clear Dynamic Data On Build on, so glyphs typed in the editor no longer ship.
- Raycast Target off on 9 graphics that take no touch (popup header, descriptions, stat rows, countdown, star icon).

## [1.6.0] - 2026-12-02
- **Base is four packages**, one per layer, each depending only on the ones below: **com.zen.data** (save,
  DataManager, GameConfig, Firebase / Analytics / Remote Config, currency data, rewards, IAP, missions, daily login,
  achievements, notifications, settings, vibration, DebugMode, AdToast, Base.dll), **com.zen.ads** (AdsManager, AdMob,
  AdZative, splash, UMP, ATT, AppsFlyer, Taichi, review / update, ads debug panel), **com.zen.core** (UI, screens and
  popups, HUD, audio, FX, layout, the Hub) and com.zen.plugins.adzative. A game keeps one line, com.zen.core: it
  brings the other three. Namespaces, class names, serialized fields and GUIDs are unchanged, so scenes, prefabs and
  saves load as before; code that loaded a moved asset by path uses its new package path.
- Data never calls the ads: Missions counts a watched rewarded ad through `Missions.ReportAdWatched()` (the ads call
  it), a purchase button raises `IAPButtonExtent.OnPurchaseStarted` (the ads hold interstitials), the daily-login x2
  reward shows its ad through `DailyLogin.ShowRewardedAd` (set by the ads).
- **USE_FIREBASE, USE_IN_APP_PURCHASE, USE_IN_APP_REVIEW, USE_IN_APP_UPDATE, USE_NOTIFICATIONS and USE_APPSFLYER
  (AppsFlyer 7+) are kept in Player Settings** for Android / iOS / Standalone while their SDK is installed, and removed
  when it is not: a game's own `#if USE_...` code was compiled out on platforms whose symbols were missing.
- `AdZativeSlotFitter` (new) sizes a native slot so its media keeps an aspect ratio on every screen: height =
  (width - side padding) / ratio + the layout's fixed rows in dp. `AdZative_Mrec_Default` uses it (16:9) instead of an
  AspectRatioFitter on the whole slot, which squeezed the media to about 3.4:1. `zen_mrec.xml` has a fixed 40dp header.
- Removed what was left of the old ads system: `AdIdData` and `AdBase.adIdData` (`AdIds` is the only source of ad
  IDs), `AdZative`'s old prefab fields (`forceImage`, `layoutName`) and its no-op `CheckCtrMetaToEnableClick` /
  `SetEnableCloseAd`. Copy the IDs of an old `AdIdData` asset into `AdIds` before updating.
- Hub: the Status section comes first, every button says what it does (verb + object) and looks like a button, the
  window opens as a utility window (one title), information rows use a neutral icon, Update / Roll back moves all four
  Base packages, DOTween has an Update button (opens its Asset Store page), editor tools (IDE, Android Logcat, Test
  Framework, Pipeline...) are never listed as unused packages, the Splash check skips ItemDatas the game saves itself.
- Tested SDK versions: AdMob 11.7.0, EDM 2.2.0, iOS Ad Support 1.3.0, DOTween 1.3.045, Meta 3.20.2, Liftoff 5.8.0,
  Unity IAP 5.6.0, AppsFlyer 7.0.42, Firebase 14.2.0.
- The nested Remove Ads object of `AdBannerBackground` / `AdZative_Mrec_Default` has its name back
  (`AdBannerRemoveADs`, it was `com.v09.remove.ads`).

## [1.5.2] - 2026-12-01
- `ScreenUtils` tablet cap measures a canvas unit with the CanvasScaler's own match mode (Expand, Shrink, Match),
  not always as Expand: a Shrink canvas on a screen of another aspect was under-measured and its UI grew past
  `tabletMaxScale` (V02D's GUIPortrait on an unfolded Galaxy Z Fold, fixed in the game on 2026-11-26 and lost when
  the game moved to the package in 1.5.0).
- `ScreenMetrics.Dpi` is the physical DPI on Android (DisplayMetrics xdpi / ydpi, re-read when the screen size changes,
  e.g. fold / unfold): `Screen.dpi` follows the display size setting (360 instead of 420 on a Fold set to "smaller"),
  so millimetres were ~15% off and the cap shrank ordinary phones. dp keep the logical density: new
  `ScreenMetrics.DensityDpi`, used by `DpToPixels` / `DpToUnits`.
- README / Architecture.md: current reference sizes (1920×960 / 960×1920) and `tabletMaxScale` default (1.0).
- Tests/Editor/ScreenFitTests.

## [1.5.1] - 2026-11-27
- DataManager no longer writes its bundleVersion into Player Settings from the package's prefab asset: importing or
  updating Base set the game's Android version code / iOS build number to Base's own 260600100 (found on V02D with
  1.5.0 and again with 1.5.1), below the released code. Only a DataManager in a scene (the game's splash) with a
  bundleVersion above 0 syncs it.
- Ads recover without restarting the app (found on V02D: a game started offline, or whose Wi-Fi came back from the
  quick settings, showed no ad for the whole session; banners stayed empty after three failed loads):
  - `AdsManager` polls the connection (realtime, 1 s): offline → online runs the missing UMP check, `IEInit` and the
    session preload, gives every placement a new retry budget and reloads the empty banner / MREC on screen; online
    with the SDK still not initialized retries every 20 s. `AdsManager.OnAdsRecovered` event, analytics
    `ad_recover_networkback` / `ad_recover_initretry`.
  - UMP: an answer that arrives after the splash stopped waiting (6.8 s) starts the ads.
  - Banner / MREC: `LoadTimeOut` and `Exception` count as empty (game state changes reload them), a load timeout
    schedules a retry, a game state change resets the banner's retry budget.
  - AdZative: a native video ad dropped by the built-in banner layout (`video_blocked`) does not spend a retry; the
    plugin's `ad_ready` loads an empty inline slot; an AdZative disabled while waiting for the SDK sets itself up again
    on `OnEnable` (it never subscribed to the plugin events); a slot asked to load before the SDK was ready loads once
    it is.
  - `ADMOB.OnApplicationPause` was never called (the ADMOB component is on no prefab); `UMP.OnApplicationPause` stays
    the background retry.
  - A reload while a load is still in flight no longer resets the state: the answer was ignored and the banner stayed
    "still loading" with no request (Pixel 5, two reload triggers 0.25 s apart); a load silent for 60 s counts as over.
  - Tests/Editor/AdsRecoveryTests; Documentation~/Ads.md 7.5 lists the device checks.
- Base Installer pre-flight: on an old game (Assets/Base, or an AdMob / EDM .unitypackage import, or any asset under
  Assets sharing a GUID with the packages) it leaves manifest.json alone, writes Base-Installer-Report.md at the
  project root (the assets the package replaces by folder and file, the files in Assets/Base that are the game's own,
  the steps) and waits in Assets/BaseInstaller until the project is clean (menu Base > Installer: check and install).
  BaseGuids.txt in the installer holds both packages' GUIDs (build.sh). Batchmode / CI entry
  `-executeMethod Base.Installer.BaseInstaller.Install` (exit code 1 when it stops). Found on V02D: the installer on a
  branch with Assets/Base gave 288 "GUID conflicts ... will be ignored" and ~90 CS0246 in Zen.Core, with the Hub
  (and its Old installs > Remove) never compiling.
- Zen.Bootstrap (compiles without DOTween / Zen.Core): the package next to the old Assets/Base is reported every reload
  and a dialog once per session offers UpgradeOldGame.md or to take the two Base packages out of manifest.json again.

## [1.5.0] - 2026-11-16
- Rewarded ads: one result per ShowReward (RewardResult). A network that sends Close before the reward (AdMob reports
  the reward one frame later) gets up to 1 s for the reward; the callback runs once with ShowSuccess, Close or the
  failure, never twice. Nothing at all for 120 s = ShowNotAvailable.
- FTUE: when the ads SDK is not initialized by the Splash timeout, the AdmobInterOpen is loaded once it is
  (AdsManager.LoadAds); ShowInter shows a ready InterOpen before any other interstitial.
- Splash: a toast says when the build uses test ads ("Test IDs is ON in AdConfig" or "<n> ad placements have no ID in
  AdIds"); AdmobBase.IsOnFallbackTestId. New projects can build with test IDs.
- GameSettings.OnQualityChanged (applied level) and AutoQualityLevel; QualityListener turns objects on from a quality
  level up and others below it. Sample UI: quality labels in the settings popup.
- AdBannerSpace keeps the bottom of UIManager > Contents clear of the banner; the banner sets its height before it
  loads (AdZative, AdmobBanner) and 0 with Remove Ads / VIP.
- Splash state flow: one scene goes to Main; Main + a game scene goes straight into the game, whose GameManager calls
  Ready. ScreenUtils gives a Canvas without a camera the scene's UI_Camera (else Camera.main).
- Build Check only reports (warnings), never fails a build.
- Tests/Editor: RewardResult (reward before / after close, skip, failures, timeout).
- AGENTS.md: a Managers table (what each manager does, where it lives) and a Pitfalls list (Splash contents, revive at
  WaitLose, Remove Ads / Restore components, popup rules, GameSettings only, asset names); the Splash holds the
  EventSystem, a game scene has none.
- HapticFeedback -> HapticManager, a static class (PlayImpact, IsOn; same PlayerPrefs key): its own toggle and the
  HapticFeedback prefab are gone (the setting is GameSettings.VibrationOn).
- SFXSampleManager / SFXPoolReturn follow GameSettings.SoundOn / SoundVolume like SoundManager; a source goes back to
  the pool when nothing plays, Set(Vector3) plays once (it played twice), the release time accounts for the pitch.
- Sample UI: MonManager removed; GameFlow.Lose opens UIPopupRevive while revives are left, else ends the game.
- No more hooks between parts (left from when Base was split into packages; it is one assembly): ZenStore,
  ZenStoreIAP, ZenToast, FirebaseZenBackend, IZenAnalytics / IZenRemote and their Backend properties are gone.
  Remove Ads: a RemoveAdsButton on any button (it adds the IAPButtonExtent; hidden without Unity IAP and once ads are
  removed). Restore: RestorePurchasesButton (iOS) -> IAPManager.RestorePurchases. Shop: CurrencyManager.OpenShop.
  A purchase holds interstitials through AdsManager.DelayAdsForPurchase. Notices: AdToast.ShowNotice (log while no
  ADsManager is loaded).
- No "Zen" prefix in the API: ZenAnalytics -> AnalyticsManager, ZenRemote -> RemoteConfigManager (both call
  FirebaseManager), ZenNotifications -> NotificationManager, ZenAdIds -> AdIds, ZenIapSettings -> IAPSettings,
  ZenUpdateChecker -> UpdateChecker; editor ZenHub -> BaseHub, ZenBuildCheck -> BuildCheck, ZenSetupIssue ->
  SetupIssue, ZenSetupUtil -> SetupUtil, IZenSetupModule -> ISetupModule, IZenHubTab -> IHubTab (same script GUIDs).
  Game assets: Resources/ZenAdIds.asset -> AdIds.asset, Resources/ZenIapSettings.asset -> IAPSettings.asset,
  Assets/ZenProfiles -> Assets/Profiles: Base > Hub > Setup (Core) renames them, Build Check blocks a release build
  until then.
- UIPopup: a tap on the dim background (PopupBackground, outside the panes of ContentAnim) does what the back key does
  (closeOnTapOutside, on by default).
- AdSplash loads a second game scene only when its index is in the Build Settings: AdSplash.prefab had index 3, which
  threw in GetSceneByBuildIndex and left the splash loading screen over the game (landscape ADsManager); now 0.
  Templates~/00_SplashScreen.unity (landscape) gets the GameStateManager the portrait one has.
- Sample UI: GameFlowTestPanel (replaces GameFlowDebugButtons) is the flow test panel, styled like Test All Ads and
  always shown in the scene (no Debug Mode): Play, Mode, Pause, Win, Lose, Next, Restart, Home, a state log. The
  Settings popup's UIAnim was disabled (it never showed on its first open).
- Sample UI replaces samples Racing and Scenes: Samples~/UI (scene 99_SampleScene) runs every GameState with flow
  buttons (no gameplay; Casual / Racing results), home, in-game screen, result, revive
  (countdown), pause, settings, shop (the shop UI moved here from the package: UIPopupIAP sets ZenStore.OpenShop),
  daily login, missions, achievements; game-end interstitial after a skipped revive and a closed result. Samples~/Data
  kept. Neither ships a Splash, a catalog or Build Settings changes.
- Splash in the package: Templates~/00_SplashScreen(_Portrait).unity (empty itemDatas); Base > Hub > Setup creates it at
  Build Settings index 0 and adds the game's ItemDatas to its DataManager. Base > Play From Splash (editor, on by
  default): Play always starts at the Splash and AdSplash comes back to the scene that was open.
- Audio: SoundManager / MusicManager (Runtime/Audio, prefab AudioManager in the Splash) follow GameSettings, which adds
  SoundVolume / MusicVolume / Quality (saved). HapticFeedback.PlayImpact is silent while vibration is off.
- UIManager shows a screen loaded from Resources with OpenAtStart (its UIAnim hid it in Start). ZenStoreIAP no longer
  sets ZenStore.OpenShop (the game's shop does); UIManagerDebug opens the shop through it. AdSplash loses an
  unguarded `using UnityEditor` that broke player builds.
- Sample Racing replaces sample Features: Samples~/Racing (scene 96_RacingSample) is self-contained (home, garage,
  daily login, missions, achievements, settings popups, VehicleDatas, NotificationDatas) with a README; scene
  97_FeaturesSample, SampleDebugPanel and the editor builders are gone (the prefabs are the source now).
- Sample Racing (Assets/SampleRacing, scene 96_RacingSample): a whole game in one scene. Core
  gameplay (GameManager → PlayerManager / BotManager / TrackManager → controllers, pools, RaceConfig) only tells
  GameStateManager; the HUD, the popups (revive, result, offer, garage) and MonManager (revive at WaitLose,
  interstitial after a result, IAP pack offers by player segment) listen. Racing datas (GAME_DESIGN_SAMPLE_DATAS.md 4),
  IAP packs (IAPPackDatas), racing events reported mid-race. The splash scenes' DataManager uses the racing datas.
- Documentation~/Gameplay.md: the game structure for new games; GameState.md: revive at WaitLose, not after Lose.
- Missions.OnCompleted(MissionData, isAchievement): a daily mission or an achievement just reached its target, even
  in the middle of a game (toast, sound); the reward is still claimed from its popup.
- IAPPackDatas / IAPPackData (Runtime/IAP): the game's IAP packs as data (productId, List<Reward> rewards, badge,
  icon, isOffer), registered in DataManager.itemDatas. IAPManager.GetPack(id); IAPButtonExtent.packId takes the product
  and rewards from the pack (empty = its own list, as before). IAPManager.TryGrant grants Booster / Item rewards with an
  id through Rewards.Grant; OnGrantReward only gets what Base cannot grant. A product with no reward is not confirmed.
- GameCounters (Runtime/DataManager): Base counts games in UserData from GameStateManager (Play not after Pause /
  Revive → totalPlay, Win → totalWin + winStreak, Lose → totalLose + loseStreak), so adInterOnPlay and InAppReview work
  without game code. GameCounters.IsEnabled = false for a game that counts by itself. Sample Features no longer counts.
- AdZative: Remove Ads / VIP no longer deactivate the native rewarded (AdZative_Reward_Default): a Remove Ads player
  lost the rewarded fallback with adRewardFlow Both and every rewarded ad with OnlyNative.
- Documentation~/Ads.md: ads, Remove Ads, VIP and IAP rewards for agents and games (every AdConfig key, the
  interstitial / app open decision, what UserData counts and what the game must count, diagrams, checklist).
- ZenNotifications (Runtime/Notifications, needs com.unity.mobile.notifications: define USE_NOTIFICATIONS): local
  reminders for Daily Login and Daily Missions (GAME_DESIGN_SAMPLE_DATAS.md section 14). Offer after claiming login
  day 1, 3 or 7 (at most 3), OS dialog only after the player accepts; NotificationPlanner schedules on leaving the game
  (today 20:00 when rewards wait, day +1, +3, +7 at the usual hour, quiet 21:30–08:00, nothing after day +7);
  NotificationDatas holds the texts; a tapped reminder opens its popup (TakeRoute); save section "notifications",
  Remote Config push_enabled; logs push_prompt, push_permission, push_scheduled, push_open, push_converted.
- Rewards.Describe(reward): "150 coins", "50 gems", the booster or item name.
- FirebaseManager (USE_FIREBASE_MESSAGE) no longer asks the notification permission at start (iOS asks only once):
  ZenNotifications asks after the player's consent.
- Sample Features: "Remind me / Not now" in UIPopupDailyLogin, Reminders toggle in UIPopupSettings, the home
  screen opens the popup of a tapped reminder (held during a run), Push 10s and Reset Push debug buttons,
  Datas/NotificationDatas.
- Documentation~/GameState.md: GameStateManager states, event rules, listeners in Base, UI by state, pitfalls.
- Tests/Editor: NotificationPlanner (days, one a day, rewards waiting, quiet hours, usual hour, offer rule).
- GameSettings (Runtime/GameSettings): sound and music (saved in the save file, section "settings") and vibration
  (HapticFeedback.IsOn), with OnSoundChanged / OnMusicChanged / OnVibrationChanged for the game's audio manager; a
  change logs settings_change {setting, on}.
- ZenStore.RestorePurchases: restores the player's purchases (Remove Ads) from the store; the IAP part sets it,
  IAPButtonExtent.Restore calls it.
- Sample "Features" (Samples~/Features, scene 97_FeaturesSample): home screen UIScreenHome (Play, Settings, Shop,
  "Quit?" on back), settings popup UIPopupSettings (sound / music / vibration, privacy, rate, restore, remove ads,
  version), Toggle_Base and a Rotate debug button. One prefab per view for portrait and landscape: a popup stays within
  1000 x 1000, screens use anchors + SafeArea (OrientationLayout on the title). The UI is meant to be copied into the
  game and restyled.
- DailyLogin (Runtime/DailyLogin): one reward per calendar day along the daily login calendar (days, resetOnMiss,
  adDouble, showOnHome), starting again after the last day; saved in section "daily_login"; Claim (CurrencyManager,
  fly FX) and ClaimDouble (rewarded ad "daily_login_x2"); OnClaimed; Remote Config dailyLogin_enabled; logs
  daily_login_claim {day, cycle, currency, amount, doubled}. CurrencyManager.HasInstance.
- Sample Features: UIPopupDailyLogin (calendar of UIDailyLoginCell, Claim, x2 with Ad), Daily Login button with a
  "reward waiting" dot on the home screen, which opens the calendar by itself; Resources/DailyLoginConfig (7 days);
  Base > Samples > Daily Login: Make Today Claimable (Play mode). Sample menus moved from Tools/Zen Samples to Base/Samples.
- UIScreen: the scene's start screen (UIAnim playAnimAtStart) now runs its OnShow / OnShown hooks too (they only ran
  for screens opened by UIManager.ShowScreen).
- DailyMissions (Runtime/DailyMission): each day missionsPerDay missions from Resources/DailyMissionConfig (in order
  or pickRandom, the same list on every device for the same day), progress in section "daily_mission", reset on the
  first read of a new day; Report(eventKey, amount), Claim(id, from), Today, HasClaimable, NextReset, OnChanged,
  ResetToday (debug). Base reports play / win / lose (GameStateManager), watch_ad (rewarded ad shown) and earn_soft
  (soft currency gained); Remote Config dailyMission_enabled; logs daily_mission_claim {id, event, target, currency,
  amount}.
- Sample Features: UIPopupDailyMission (UIDailyMissionRow / DailyMission_Row: title, progress bar, x/y, reward, Claim
  / DONE, "Reset in hh:mm:ss"), Missions button with a "reward ready" dot on the home screen,
  Resources/DailyMissionConfig (5 missions, 3 a day), Base > Samples > Daily Mission: New Day (Play mode).
- Datas instead of Resources configs: DailyLoginDatas, DailyMissionDatas and AchievementDatas are ItemDatas assets in
  DataManager.itemDatas (DailyLoginConfig and DailyMissionConfig are removed). Reward {type, id, amount} for every
  reward and Rewards.Grant: Soft / Hard, Booster (adds to the item count), Item (owns the item, CurrencyType.Item = 6).
  x2 for an ad only for coins and boosters (DailyLogin.CanClaimDouble). daily_login_claim and daily_mission_claim log
  type (and id) instead of currency.
- Missions.Report(eventKey, amount) replaces DailyMissions.Report and also feeds Achievements; Missions.Event* replace
  DailyMissions.Event*; Base also reports unlock_item for an Item reward.
- Achievements (Runtime/Achievement): lifetime counter per event key, groups and tiers (lowest unclaimed tier shown),
  Visible, Progress, CanClaim, Claim; save section "achievement"; Remote Config achievement_enabled; logs
  achievement_claim.
- DailyLogin and DailyMissions: moving the device clock back no longer opens a new day.
- Base.dll: IItemDatas.Find / ItemDatas.Find (exact id, null when missing; GetById falls back to current).
- Sample Features: endless-runner data from GAME_DESIGN_SAMPLE_DATAS.md (7-day login with coins, gems and boosters,
  15 daily missions, 5 achievement groups × 3 tiers, boosters, characters) registered on the DataManager of the sample
  and of the splash scenes; UIPopupAchievements and an Achievements button; Play runs a fake run; SampleDebugPanel
  (Boost, Buy Hero).
- Tests/Editor: Rewards, Achievements, x2 rule, clock moved back; GameSettings (defaults, events, save round trip), DailyLogin (first claim, once a day, next day,
  calendar restart, missed day with and without reset), DailyMissions (day list in order and random, rotation on a
  new day, report up to the target, claim once, save round trip, reset).

## [1.4.0] - 2026-10-30
- UMP consent screen title: "Welcome to <product name>" (was "Welcom").
- AdToast auto-hide runs on real time: after a rewarded AdMob ad the "Thanks for watching" toast stayed up to
  ~0.75 s after the ad closed (its timer was frozen while the ad set timeScale 0), forever if the game kept timeScale 0.
- FirebaseManager.LogEvent (report B16 from the Stickman remaster):
  - the caller's dictionary is no longer changed; a "session" key it already has, or the same dictionary sent twice,
    no longer throws and drops the event.
  - Event and parameter names longer than 40 characters are cut to 40 with a warning (was 29 + "...", a name Firebase
    rejects, so the event was lost). Shorter names are unchanged (lower case, "_" for space and "-").
  - Text values are sent as given, up to 100 characters (were lower-cased, spaces to "_", cut at 40): values in
    reports change from this version. bool is sent as 1 / 0 (was "True" / "False").
  - At most 25 parameters (Firebase's limit), with a warning naming those not sent.
  - "session" on every event: also LogEvent without parameters and LogEvent(name, Parameter[]) (do not add it there).
- FirebaseManager.LogLevel(GameState, string levelId, int levelIndex, ...) for levels with a text id; levelParameter
  takes the level name.
- Tests/Editor (Zen.Core.Tests.Editor): EditMode tests for the LogEvent parameters; zen-unity lists com.zen.core in
  testables.

## [1.3.0] - 2026-10-28
- Unity 6000.6.7f1 or newer is required (package.json unity 6000.6 / unityRelease 7f1, also com.zen.plugins.adzative);
  dependencies ugui 2.6.0, Input System 1.20.1. Base.dll / Base.Editor.dll built against the 6000.6.7f1 assemblies
  (zen-base/libs adds UnityEngine.ScriptingModule: PreserveAttribute moved there). Notes and the check list for the
  owner: UNITY66_UPGRADE.md at the repo root.
- Android Minimum API Level 26 (Unity 6.6 drops 25): Setup (Core) flags a lower level, Set 26.
- Gradle templates follow Unity 6.6: Android Gradle Plugin 9.1.1, no jniDebuggable in the launcher debug build type.
- ShortcutManager (Android app shortcuts, zen-shortcuts.aar) removed; to be rewritten.
- Export test package and the DOTween install use AssetPackage.Package.Export / Import (AssetDatabase.ExportPackage /
  ImportPackage are obsolete on 6.6); the export still needs no Unity organization ID.
- ZPAS tools run headless (from the Stickman Dismounting remaster): `RenameAssetWindow.ValidateCli` (CI naming gate,
  `Logs/Zpas/naming.csv`, exit 1 while names fail), `RenameAssetWindow.RenameCli` (dry run, `-zpasApply` renames only
  rows whose suggestion passes and whose old name is in no .cs file), `ZpasAudit.Run` (names with the Rename Assets
  rules + folder casing + import settings; an automatic Android format that resolves to ASTC passes),
  `ZpasReorganize.Run` (type folders -> `Assets/Production/<Type>/<Feature>`, plan first, `-zpasApply` moves with
  GUIDs kept). Rename Assets treats AssetRipper type folders (`Texture2D`, `AudioClip`, `GameObject`...) and
  `Production` / `Art` as type folders when it finds the Parent.
- Docs: ZPAS §3 / §5 / §6 name these tools (the `NamingValidator` it described is `ValidateCli`), when mipmaps stay on,
  and what an ASTC override really saves; Architecture §5 describes the `Button_*` structure and how an old game's
  button moves onto it.
- AdZative app open in the AdMob app open style (Android and iOS): a white card over the game dimmed by a 40% scrim
  (was the interstitial "media top" layout on a dark screen). Portrait: media, icon, headline, attribution, pill CTA;
  landscape: card 60% of the width, media left, details right. The "Continue to app" bar sits above the card and no
  longer covers ad assets; before closeAfterSec it is dimmed (0.6) and inactive, the "Continue in N s" text is gone.
- AdZative layouts (Android and iOS), from the UI/UX review on iPhone 13 Pro Max and Galaxy A12; the top bar (pod
  label, countdown, Next, close) is unchanged:
  - Banner: secondary text #B3FFFFFF (was #86868686, 2.2:1, now 9.9:1); landscape CTA #1A73E8 like portrait and MREC
    (was #03A9F4, 2.6:1); landscape advertiser and store in the secondary colour, stars in the shared star yellow.
    Android uses the colour tokens instead of hard-coded values.
  - Green CTA (media centre) #188038 (was #1E8E3E, 4.2:1, now 5.0:1).
  - Media top, portrait (interstitial, rewarded, app open): media + details centred vertically. A short creative
    (square image, 16:9 video) left up to half the screen empty above it. Android MediaFrame app:zenHugHeight, iOS
    AdZativeMediaAlignHug (was AdZativeMediaAlignBottom).
  - Media centre, landscape: the left column is centred vertically; the spacer between the stars and the body is gone.
  - iOS: a store row with no store / price takes no height (Android wrap_content); it took the free height and left a
    gap above the CTA (measured 80 pt).
  - MREC: light grey (#F1F3F4) behind a creative narrower than the media area.
- Unity 6000.4.8f1 or newer is required (package.json unity / unityRelease, also com.zen.plugins.adzative): iOS 27
  SDK builds must use the UIScene life cycle, which no public Unity 2022.3 has. Dependencies: ugui 2.0.0 (TextMeshPro
  is part of it, com.unity.textmeshpro is gone), Input System 1.19.0.
- AppsFlyer 7.0.3 (Setup > SDKs tested version): enableDebug / init / start awaited in sequence; the 6.x calls and the
  APPSFLYER_7 define are gone. AppsFlyer 7 has no ATT wait: Base asks ATT before AppsFlyer starts (AdSplash).
- Android templates (Editor/AndroidTemplates~) are Unity 6's (AGP 9.0.0, Gradle 9.1); the AGP 7.4.2 overrides (R8
  8.1.56 classpath, androidx.browser 1.8.0, suppressUnsupportedCompileSdk) are gone; -Xss16m (R8 on Meta Audience
  Network) and the Jetifier ignore list stay.
  The main template keeps androidx.multidex:multidex (the manifest's MultiDexApplication): without it the app
  crashed at launch (ClassNotFoundException), measured on a Galaxy A12.
- iOSBuildPostProcess: the Podfile hook (pods at the Player Settings iOS version, dSYM, no stripping) runs at order 45,
  after EDM writes the Podfile (40) and before pod install (50). At 10 it found no Podfile, pods kept iOS 12 / 13 and
  Xcode 27 refused to build them.
- iOS 17.0 minimum: Setup (Core) flags a lower iOS Target minimum version (Set 17.0); the Podfile hook, the Xcode
  targets, Info.plist and the frameworks follow it.
- Setup (Core) flags TextMesh Pro shaders from before Unity 6 in Assets/TextMesh Pro/Shaders (TMP 3.x vertex layout:
  UV packed in texcoord1, scale in texcoord1.y): on Unity 6 text drawn with them is invisible (admobFont SDF uses
  TMP_SDF, so every ButtonTestAd label disappeared). Update copies only the shaders of uGUI's TMP Essential Resources
  over them (same GUIDs); TMP Settings and fonts stay.
- Setup (Core) flags Android Gradle templates older than Base's (Android Gradle Plugin major below the one in
  AndroidTemplates~): Replace copies the old ones to Assets/Plugins/Android/OldTemplates~ and puts Base's in their place
  (manifests and proguard stay). Missing templates are still copied as before.
- Firebase: when the Firebase app cannot be created (no or wrong GoogleService-Info.plist / google-services.json),
  FirebaseManager stops after Analytics instead of throwing on GetSessionIdAsync, which ended AdSplash's coroutine and
  left the game on the splash screen.
- iOSBuildPostProcess: framework Info.plists are only rewritten when they ask for a newer iOS than the app (the
  ITMS-90208 case, e.g. UMP's 100.0); lower ones stay untouched (signed vendor bundles, some not writable from Unity).
  Binary plists are read through plutil (macOS) and one unreadable plist no longer stops the others.
- AdZative iOS layouts measured against the approved Android ones (zen_banner, zen_banner_media, zen_mrec,
  zen_inter_media_top / center, zen_appopen): the banner icon was stretched to 167 x 60 when the ad had no advertiser
  (the badge + stars line locked the text column); stars are ratingBarStyleSmall (Material star, 16 cells, 80 x 16,
  step 0.1; were 64 x 12); badge / CTA / stars give way before fixed sizes; Android margins kept when a neighbour is
  missing (icon, body, store, CTA); no-media ads pack to the top; landscape media ratio and media-center split as on
  Android; Android line heights (includeFontPadding); MREC and fullscreen CTAs full width without a constraint
  conflict; top bar ✕ without the extra 8; app open Continue card reaches the screen edge and still takes taps while
  counting down. Layout margins no longer grow with the safe area (a landscape banner under the Dynamic Island had
  its marginStart 4 turned into 31). Measured in portrait and landscape on the iOS 27 simulator.
- AdZative iOS media Crop (Base's default) fills the MediaView: GADMediaView kept its inner image view on aspect fit,
  so images were letterboxed whatever the slot asked. Fullscreen ads: the native ad view and every asset stay in the safe
  area (AdChoices visible in its corner; the AdMob validator rejects assets outside the native ad view); the screen
  strip next to the media of the "media top" layouts (notch / Dynamic Island) takes the media's grey, not black. App open
  "Continue" card: corners evenly rounded (radius at most half its height, as Android clamps it).
- Setup lists iOS 14 Advertising Support (com.unity.ads.ios-support 1.2.0) as required: ATTHelper / AppsFlyerHelper use
  it, an iOS build did not compile without it. AppsFlyer older than 7.0.0 stops the build with an error that points to
  Setup (Base calls the 7.x API only).
- Setup / iOSBuildPostProcess read an iOS version without a minor part ("16", "12"): the minimum-version check missed
  it, and frameworks declaring one had their plist rewritten.
- AdZative media at the creative's aspect ratio (Android and iOS): full-screen layouts and the MREC hold ad_media in
  a frame (MediaFrame / AdZativeMediaFrame) that takes the space the media took; the media inside is sized to
  MediaContent.aspectRatio, as large as fits, so the whole creative shows (a 1.91:1 image lost 64% of its width in
  portrait, a 1:1 image half its height in the MREC). Media top: next to the details; media center, landscape, MREC:
  centred. The MREC and every layout keep their size (the Unity rect is unchanged). No aspect ratio: fills as before.
- AdZative landscape interstitial / rewarded layouts (Android layout-land, iOS): the native ad view starts below the
  top bar (marginTop = zen_top_bar_height), as the layouts' own comment said; the countdown / Next / ✕ no longer sit
  over the ad's assets.
- Android landscape media-center layout: the row no longer centres its children vertically. With the media's
  marginBottom 16dp, LinearLayout put the media 15 px above the native ad view, and the AdMob validator flagged
  "Advertiser assets outside native ad view" (Galaxy A12).
- AdZative_Inter_Default: closeLockedSec 1 (was 10): ✕ / Next stay dimmed and locked 1 s after the countdown when the
  player's CTR is low.
- AdZative test IDs (AdConfig useIdTest): a slot that allows video tries Google's native video test ID first, then the
  image one. The image ID came first and always filled, so the Fallback waterfall never reached the video ID.
- AdZative fullscreen top bar chips (pod label, countdown, Next, ✕) on Android and iOS: #80000000 instead of
  #33FFFFFF. The bar sits on the media and, with the media cropped, white chips vanished on a light creative.
- AdZative banner / MREC: a "show_failed" with reason not_ready (the ad was taken by another slot sharing the ad unit,
  e.g. banner and MREC both on the Google test ID) no longer destroys the slot; the plugin keeps it waiting and shows
  the next ad itself. Before, the banner stayed empty until the game state changed.
- AppsFlyerHelper waits up to 2.5 s for the conversion data callback as intended (the loop never ran).
- Base > Hub > Release > Export test package packs with tar (UPM tarball layout) instead of Client.Pack, which needs a
  Unity organization ID on Unity 6000.4.
- Base.dll / Base.Editor.dll built against the Unity 6000.4.8f1 assemblies (zen-base/libs, no TextCoreModule).
- Unity 6.4 deprecations: UIManager finds itself with FindAnyObjectByType, the ads debug panels call FindObjectsByType
  without a sort mode, TMP textWrappingMode, DONumber tweens use the text object as their id.
- AdZative on iOS: com.zen.plugins.adzative ships an Objective-C plugin (Plugins/iOS/AdZative, source in zen-ios) with
  the same slots, layouts, events and payloads as the Android AAR: banner / MREC, interstitial, app open, rewarded,
  pods, host-driven ✕ / Next / countdown. IOSAdZativeBridge (DllImport) behind IAdZativeBridge; AdZativeIosBuild makes
  the sources iOS-only with -fobjc-arc and links Network.framework. Base AdZative runs on iOS too (it answered
  LoadNotAvailable before); test mode (AdConfig useIdTest) uses Google's iOS native test IDs, dp -> Canvas units use
  the plugin's pixels per point. Not yet built or run on an iPhone.
- AdmobBanner on iOS: GetScreenScale / GetScreenNativeScale / GetIsDownsampling are implemented again
  (Runtime/Ads/Plugins/iOS/AdmobBannerScreen.m); they left with the old ZativeAd framework and an iOS build could not
  link.
- AdZative pools (Android and iOS): a pool whose expired ads were purged inside fill() could send a second request
  (two load_request) while the first was in flight.
- AdMob 11.6.0 (Base and AdZative depend on it). It brings Unity's External Dependency Manager
  (com.unity.external-dependency-manager, Unity registry) instead of Google's EDM4U, which becomes a disabled stub
  (Firebase's dependency on it is still met). Setup > SDKs lists "EDM (Unity)" 2.1.1 in place of EDM4U.
- Unity IAP 5.4.4 tested. Firebase pinned to 14.0.0 (Base compiles against it).
- A game without Firebase is asked once per editor session to integrate it: Install Firebase / Later / Not in this
  game (remembered per project; Base > Hub > Setup can still install it). AdMob, which Base needs, is already asked for.
- Setup > SDKs: the newest Firebase is the newest firebase-unity-sdk tag whose four archives are on dl.google.com
  (a tag can come before the archives), so Update never points at a version that cannot be downloaded.
- Old games keep their players' data: a save written by an older Base with BinaryFormatter (same <package>.gd file)
  was unreadable since 1.2.8, and the next save overwrote it. DataManager now reads it without BinaryFormatter
  (LegacySaveReader, MS-NRBF to JSON with the old field names), copies userData (currency, VIP, Remove Ads, counters),
  keeps the original as .gd.legacy, raises DataManager.OnLegacySaveLoaded(json) for the game's own data and saves JSON
  at once. Any other unreadable save is kept as .gd.unreadable instead of being overwritten. Analytics events
  save_legacy_migrated, save_legacy_failed, save_unreadable.
- ISaveSection + DataManager.RegisterSection: the game saves its own data (levels, cars, extra player fields...) in
  Base's save file under its own key, without editing the package. GameData.GetSection / SetSection.
- Data sample (Package Manager > Base > Samples > Data, scene 98_DataSample): characters and vehicles as ItemDatas,
  per-item upgrades and extra player fields as ISaveSection, a legacy save handler, a custom UIPopupBase popup;
  Tools > Zen Samples > Write Legacy Save writes an old-format save to try the migration.
- Documentation~/UpgradeOldGame.md: steps to move a game from Assets/Base to the packages without losing saves.
- Unity 6: CurrencyManager compiles (no [SerializeField] on the static SoftName / HardName properties).
- ItemBase.resoucePath / prefabInResource are public: a game's ItemBase subclasses could not read them.
- GameMode left Base: each game has its own modes, so the game declares its own GameMode enum (keep its numbers).
  FirebaseManager.LogLevel takes any enum as mode.
- Setup (Ads): error when Google Mobile Ads builds the Standard Android SDK; AdZative needs Next-Gen (native ads
  failed on device with NoClassDefFoundError ...ads.mobile.sdk). Fix all selects Next-Gen in GoogleMobileAdsSettings.

## [1.2.9] - 2026-10-12
- AdMob is required by Base and by its native ads: com.zen.plugins.adzative now depends on com.google.ads.mobile 11.5.0
  (installing AdZative alone also brings AdMob). USE_ADMOB is set in the scripting symbols while the AdMob SDK is in the
  project (package or the old Assets/GoogleMobileAds import), like USE_ADZATIVE, so AdZative and the game see it too;
  without the SDK the symbol is removed and Base offers to install AdMob 11.5.0; the package next to the old import
  (two GoogleMobileAds.dll) is reported.
- TMP Essential Resources are imported silently when the project has none (no "TMP Importer" window); the same call
  as its "Import TMP Essentials" button, for TextMesh Pro 3.x and the ugui 2.0 of Unity 6.

## [1.2.8] - 2026-10-09
- Documentation~/Skills: the ZPAS standard (zen-unity-asset-standard) and the ZEN rules (zen-unity-rules) ship
  inside the package; the release stops when one is missing.
- ZPAS names: the parent (nearest folder that is not a type folder) is always in the name, a number only when there are
  several variants, part -> type -> property; atlases ui_<parent>_atlas_<function>; audio starts with sfx / bgm.
- Assets renamed to ZPAS (GUIDs kept, references unchanged): Ads images / materials / animations / atlas
  (ui_ads_*, ads_*_mat, ads_*_ani, ui_ads_atlas_common), CurrencyManager (currency_manager_soft_currency_*),
  FX moved into Runtime/FXManager (ConfettiFX, WeatherFX, SmokeFX) with confetti_fx_*, weather_fx_*, smoke_fx_* names,
  Button_IAP -> IAPButtonExtent.
- Base > Rename Assets (Editor): statistics of the folders to fix (third-party SDK folders skipped), a suggested ZPAS
  name per asset, names still used in code flagged, click a name to select the asset, rename the selected ones (GUIDs stay).
- Fixes from the project review: AdmobAppOpen no longer subscribes its static delegate to itself (handlers ran twice);
  AdsManager unsubscribes the DebugMode handler it subscribed (it used a new lambda); VersionInfo subscribes to
  DataManager.OnLoaded in OnEnable and unsubscribes in OnDisable. Base: the BinaryFormatter save / load paths
  (FileData.Save / SaveAsync / Load, DataManagerBase.Save / SaveAsync / Load) are removed; save data is JSON only.
  ClearAllData deletes the save file and the item trial times, and keeps PlayerPrefs (SDK and user settings);
  DataManager overrides it (virtual), so a game that reset everything through PlayerPrefs.DeleteAll must delete its own keys.
- Project: unused packages removed (timeline, visualscripting, ide.vscode); InputSystem_Actions is no longer the
  project-wide actions asset.
- CurrencyManager: a second one in the same scene is removed (warning), the newest scene's HUD is the active one,
  events are unsubscribed on destroy. GameConfig is documented as a plain class (no stray CreateAssetMenu).
  Prefabs Admob_Mrec_Open / AdZative_Mrec_Open for PlacementType *MrecOpen. Sample scenes: GameStateManager in the
  splash scene, CurrencyManager under UIManager in the sample scene.
- Docs for developers and AI agents: AGENTS.md (rules, API map; Base > Hub > Setup copies it to the game's project
  root), Documentation~/Architecture.md (managers, API, examples), Documentation~/ZPAS.md (naming / folder standard).

## [1.2.7] - 2026-10-09
- Fix: 1.2.5 and 1.2.6 on OpenUPM had no Base.dll / Base.Editor.dll (a global *.dll gitignore left them out of the
  public repo), so a new project got hundreds of "type not found" errors (GameState, AdType, UIAnim...). Publish now
  force-adds the packages and stops when a DLL is missing. Use 1.2.7 or later.
- New project defaults: the Android Resolver (EDM4U) auto-resolution is off without the "Enable Android
  Auto-resolution?" prompt (Base Installer and Base write it once; a choice made later stays). After DOTween is imported,
  Base sets its modules: Audio, Sprites, UI on; Physics, Physics2D, UI Toolkit off.
- Base Installer is downloaded from GitHub Releases (github.com/zendios/base/releases, latest:
  releases/latest/download/Base-Installer.unitypackage); Publish creates the release with the CHANGELOG notes.
- UI framework (shipped in 1.2.6): UIManager (screens with history, popup stack, toast, message, back key; every step
  virtual), UIView / UIScreen / UIPopup / `UIPopupBase<T>`, UIPopupMessage (title, message, confirm / cancel),
  UIManagerDebug prefab (test buttons made of ButtonTestAd).
- ZPAS names (shipped in 1.2.6): PopupBase -> UIPopupBase, PopupMessage -> UIPopupMessage, PopupIAP -> UIPopupIAP;
  prefabs Button_*, Canvas_Base*, Popup_*, Icon_Base, Text_Base, UI_Camera; sprites ui_common_* / ui_iap_*.
- UIAnim (shipped in 1.2.6): Fade In / Fade Out always use Parent Position (the view no longer shows pushed to the
  bottom edge); the Inspector hides Position Start / Position Out for Fade.

## [1.2.6] - 2026-10-08
- Easier install: Base's assemblies and DLLs need the DOTWEEN symbol (no compile errors without DOTween); the
  Zen.Bootstrap editor assembly adds DOTWEEN when DOTween is there, or offers to download and import the latest free
  DOTween from dotween.demigiant.com. Publish also puts installer/Base-Installer(-x.y.z).unitypackage in
  github.com/zendios/base: dragged into a project it adds OpenUPM (com.zen, com.google) and Base to manifest.json.
- Package Manager names: com.zen.core is "Base", com.zen.plugins.adzative is "Base Native Ad".

## [1.2.5] - 2026-10-07
- DOTween: Base needs only DOTween.dll (DOTween free or Pro in Assets), no ASMDEF: AdToast's slider tween uses
  DOTween.To instead of the UI module's DOValue and Zen.Core no longer references DOTween.Modules. Setup > Status
  requires DOTween (error + Asset Store link when missing); DOTween Pro stays a by-hand addition.
- Public release: Base > Hub > Release > Publish pushes zen, then mirrors com.zen.core and com.zen.plugins.adzative into
  the public github.com/zendios/base (MIT, tag x.y.z) that OpenUPM builds (tools/base-publish.sh). Games install
  "com.zen.core": "x.y.z" with the OpenUPM scope com.zen, no GitHub account. AdZative now has the same version as
  Base Core (tools/zen-release.sh sets both). Setup adds the com.zen scope with the OpenUPM registry and, for an
  OpenUPM install, lists / updates / rolls back the OpenUPM versions (notes from the public CHANGELOG); git URL
  installs keep working with zen/x.y.z tags. Release shows whether OpenUPM has the published version.

## [1.2.4] - 2026-10-06
- Zen > Hub > Ad IDs: one set of IDs only (the A/B/C ID sets are removed).
- ZenAdIds: Entries rows labelled with their placement.
- Zen > Hub tabs: Ad Config, Ad IDs, Build Check. The IAP tab is the Remove Ads section of Ad Config.
- Ad IDs: Android / iOS tabs (the build target's opens first). "Paste from clipboard" reads Google Sheet rows
  (`native_` = AdZative, app_open / banner / inter / mrec / reward, default / open / in_app, tier high / medium /
  low / all, date suffix ignored; enum names still work) into the open tab; rows of one placement are joined in
  waterfall order.
- The Native Timing tab is removed: pod size and full-screen timing are set on each AdZative prefab (Remote Config
  key = placement name still overrides them; the Remote Config template export reads them from the prefabs).
- AdZative inspector shows only its type's fields: Banner Strip (background, offsets, sizes, root rects) for a banner,
  full-screen timing for interstitial / rewarded / app open, pod size for interstitial / rewarded.
- AdBase.adIdData is hidden in the inspector (IDs live in ZenAdIds; a value already set still overrides).
- **Base > Hub** is the only menu (Zen menus renamed Base): tabs Setup, Ad Config, Ad IDs, Build Check, and Release in
  zen-unity. Removed: Zen > Setup (now the Setup tab), Zen > Check for Updates (button in Setup; the daily check
  stays), Zen > Screen Check, Zen > AdZative > Settings, and the Assets > Create > Zen menus (the Hub creates the
  assets).
- Setup: every released version with its CHANGELOG notes; Update to / Roll back to moves the two Zen entries of
  manifest.json to that tag.
- Release > Export test package: packs com.zen.core (version x.y.z-test.<date>) and com.zen.plugins.adzative into
  Builds/packages (ignored by git) with Client.Pack, to install in a game with file: entries before releasing.
  Nothing is committed, tagged or pushed. A test .tgz install is not update-checked. The same button also exports a
  .unitypackage (Packages/com.zen.core + com.zen.plugins.adzative, imported as embedded packages).
- Hub typography: three text styles only, Title (bold 12), Body (12) and Note (10), plus Body in yellow / green /
  grey for status (ZenHub.Title / Body / Note / Warn / Good / Muted).
- Release notes come from the changes too: the commits that touched zen-unity/Packages, zen-base or tools since
  the current version's release (tag zen/x.y.z, or its "Zen packages x.y.z" commit) fill the notes when [Unreleased]
  is empty. Each commit has a tick (housekeeping ones such as "Stop tracking..." start unticked); "Write notes"
  turns the ticked ones into short lines grouped by area (the part before ": ", e.g. Setup: SDKs: ..., Ad IDs: ...).
- Release (zen-unity only): version + notes (prefilled from [Unreleased]) -> CHANGELOG, then tools/zen-release.sh
  (Base.dll, samples / templates, version, commit, local tag); Push sends the branch and the tag.
  tools/zen-release.sh no longer needs python (perl sets the version).
- Hub buttons use the standard editor styles (toolbars, mini Fix buttons).
- Setup > SDKs: every SDK of a Base game pinned to the version Base was tested with, from its official source
  (OpenUPM: AdMob 11.5.0, EDM4U 1.2.189, mediation adapters Meta 3.20.1 (ticked by default), Liftoff, AppLovin, Unity Ads,
  ironSource, Mintegral, Pangle, In-App Review 1.8.4, In-App Update 1.8.5; github.com/AppsFlyerSDK tag v6.17.900;
  Unity registry: IAP 5.4.3; dl.google.com: Firebase 13.17.0 .tgz). Install required + selected, Use <tested>,
  Check latest versions + Update (not tested yet), and Old installs: .unitypackage copies to remove (to the trash).
  The latest versions are checked by itself once per editor session (Refresh asks again; Unity IAP from the Unity
  registry too); the table is one compact row per SDK, mediation folded to its installed / ticked adapters.
- Setup > Unused packages: Scan lists the manifest's packages and built-in modules the game does not use (no compiled
  assembly of the game or of a package references them, no scene / prefab / asset holds their components or scripts,
  no installed package depends on them); Remove selected backs manifest.json up (Restore puts it back). Base's own
  packages and the SDKs are never listed.

## [1.2.3] - 2026-10-05
- **Zen > Hub**, the game's Zen data in one window:
  - Ad IDs: one table for the 16 placements (Android / iOS, several IDs = waterfall), bulk paste from a sheet or
    the AdMob console, red cells for malformed / test / other-account IDs, duplicate warnings.
  - Ad Config: every field, highlighted when it differs from the package default (Reset), presets (package
    defaults, Test, the game's own saved presets in Assets/ZenProfiles/AdConfig), Firebase Remote Config template
    export (all Zen keys, one JSON per native placement).
  - Native Timing: pod size and full-screen timing of every AdZative prefab in one table; "Variant" makes an
    editable Prefab Variant of a read-only package prefab; Copy JSON = that placement's Remote Config value.
  - IAP: the Remove Ads product in use and whether the IAP catalog has it.
  - Build Check: Test IDs on, malformed / test / other-account ad IDs, no AdMob App ID, Firebase without
    google-services.json. A release (non-Development) build stops on these errors.
- Game settings in the project's root Assets/Resources (no Assets/ZenSettings).

## [1.2.2] - 2026-10-05
- Update notice: once a day (and Zen > Check for Updates) the editor lists the repository's zen/* tags; when a newer
  Zen Core exists, Zen > Setup opens with the new CHANGELOG sections and an "Update to x.y.z" button that moves
  com.zen.core and com.zen.plugins.adzative in manifest.json to that tag. Uses the machine's git access; embedded /
  local copies (zen-unity) are not checked.
- Test All Ads popup: drag handle at the top left, minimize / expand / close at the top right.

## [1.2.1] - 2026-10-02
- No token check any more: TokenManager / TokenSettings removed from Base.dll and Base.Editor.dll, with
  TokenManager.prefab and the game's Resources/TokenAsset. DataManager loads the save and GameStateManager starts for
  any package id.
- AppsFlyerHelper.IEInit stub for games without AppsFlyer; DebugMode no longer imports UnityEngine.WSA (Android builds).

## [1.2.0] - 2026-10-02
- One package again: com.zen.ads, com.zen.iap and com.zen.firebase merged into com.zen.core (Runtime/Ads, Runtime/IAP,
  Runtime/Firebase; assemblies Zen.Core / Zen.Core.Editor). All GUIDs kept. Ads is always present (DebugMode holds
  the ads debug column); IAP / Firebase / AppsFlyer / Play review & update stay optional through versionDefines.
- Install: com.zen.core + com.zen.plugins.adzative only. Zen > Setup lists and installs the optional SDKs.
- Test All Ads popup: minimize / expand / close icons and a drag handle.
- `ScreenUtils`: Expand with one reference resolution per orientation, rotation event, tablet size cap (replaces the
  aspect-ratio table that cut 15-24% of the UI on 20:9 phones, foldables and tablets). `OrientationLayout`,
  `ScreenMetrics` (mm / dp / canvas units), **Zen > Screen Check**.

## [1.1.0] - 2026-10-02
- Base split into four packages by dependency: core, ads, iap, firebase (+ com.zen.plugins.adzative). All GUIDs kept.
- Game data out of the packages: ad unit IDs in `ZenAdIds` (one row per PlacementType), `AdConfig` and
  `ZenIapSettings` in the game's `Assets/ZenSettings/Resources`. `PlacementType` is fixed; the enum generator is gone.
- `AdConfig.Instance` replaces `DataManager.AdConfig`; missing asset = class defaults.
- Services in core: `ZenAnalytics`, `ZenRemote` (Remote Config keys unchanged), `ZenStore`, `ZenToast`.
- `DataManager.itemDatas` saves any game's `ItemDatas` by asset name (`IItemDatas` in Base.dll); Booster / Outfit
  removed from Base, old saves move once.
- Remove ADs button of banners / MRECs (com.zen.iap) buys `<package name>.remove.ads`, or `ZenIapSettings.removeAdsProductId`
  (must end with `remove.ads`); hidden without com.zen.iap.
- `USE_*` symbols come from the installed packages (asmdef versionDefines).
- **Zen > Setup** window; Android templates shipped in core; splash / sample scenes as a sample of com.zen.ads.
- Test All Ads debug panel (Force Ads, every placement), full-screen native ads, native timing per prefab.

## [1.0.0] - 2026-09-28
- Base is a package (package.json at Assets/Base) with assembly definitions Zen.Base / Zen.Base.Ads.Editor.
- Includes the audit P0 fixes (branch fix/p0-audit).
