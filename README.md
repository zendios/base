# Base for Unity games

Base is four packages, one per layer; a game adds **com.zen.core** and gets the other three with it:

| Package | What | Depends on |
|---|---|---|
| `com.zen.data` | Base Data: save (DataManager, JSON + AES, old saves read), GameConfig, Firebase (Analytics, Remote Config, Crashlytics), currency, rewards, IAP, missions, daily login, achievements, notifications, settings, vibration | - |
| `com.zen.ads` | Base Ads: AdsManager (AdMob + the AdZative native waterfall), splash, UMP, ATT, AppsFlyer, review / update | com.zen.data |
| `com.zen.core` | Base: UI (UIManager, screens, popups, HUD), audio, FX, layout, Base > Hub | com.zen.data, com.zen.ads |
| `com.zen.plugins.adzative` | Base Native Ad: the native ad plugin (Android / iOS) | - |

Unity 6000.6.7f1 or newer, Android API 26+, iOS 17+.

## Install in a new game

1. Download [Base-Installer.unitypackage](https://github.com/zendios/base/releases/latest/download/Base-Installer.unitypackage)
   ([all versions](https://github.com/zendios/base/releases)) and drag it into the project. It adds OpenUPM and Base
   to `Packages/manifest.json`, then removes itself. Without DOTween, Base offers to install the free DOTween.
2. **Base > Hub > Setup**: press **Install missing SDKs**, then **Fix N issues**.
3. **Base > Hub > Ad IDs**: the game's ad unit IDs. Put `google-services.json` / `GoogleService-Info.plist` under
   `Assets`.

By hand instead of the installer, `Packages/manifest.json`:

```json
{
  "scopedRegistries": [
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": [ "com.google", "com.zen" ] }
  ],
  "dependencies": {
    "com.zen.core": "1.7.1"
  }
}
```

## Upgrade a game

- **A game on Base packages (1.x):** Base > Hub > Setup > **Update to** moves all four packages to the new version.
  Nothing in `Assets/Resources` changes; Setup then lists any new settings. Read the
  [CHANGELOG](com.zen.core/CHANGELOG.md) first.
- **A game with the old `Assets/Base` copy:** the installer does not install next to it; it writes
  `Base-Installer-Report.md` (what to move and delete) and installs once `Assets/Base` is gone. Follow
  [UpgradeOldGame.md](com.zen.core/Documentation~/UpgradeOldGame.md) step by step.

**Players' data:** an upgrade replaces the save code. Before shipping, install the version that is on the store,
play it (currency, Remove Ads, progress), install the new build **over** it and check that everything is still there.
Never ship before that test passes.

## Test a build of Base before it is released

Point the four packages at local `.tgz` files (Base > Hub > Release > Export test package, or `tar` of each package
folder), every Base line in `Packages/manifest.json`:

```json
"com.zen.data": "file:D:/path/com.zen.data.tgz",
"com.zen.ads": "file:D:/path/com.zen.ads.tgz",
"com.zen.plugins.adzative": "file:D:/path/com.zen.plugins.adzative.tgz",
"com.zen.core": "file:D:/path/com.zen.core.tgz",
```

## Unity Pipeline (required to integrate or upgrade Base)

Install the Unity Pipeline package in the game before integrating or upgrading Base: it lets the Unity CLI (and an AI
agent) read and drive the open Editor, which is how an integration is checked (compile state, the RectTransform a
prefab really has in the game's canvas, Play from Splash) instead of by screenshots.

```
unity pipeline install --project-path <game folder> --version 1.0.1
```

Click the Editor once so it resolves the package, then `unity status --project-path <game folder>` must say `ready`.
It adds one line to `Packages/manifest.json` (`"com.unity.pipeline": "1.0.1"`) and is an editor-only package.

## Notes

- Do not add `USE_*` symbols by hand: Base keeps them in Player Settings (Android / iOS / Standalone) from the SDKs
  that are installed, so the game's `#if USE_FIREBASE` code works on every platform.
- Never edit the packages in a game: extend them (prefab variants, `Assets/Resources` settings, subclasses).

## License

MIT, see [LICENSE](LICENSE).
