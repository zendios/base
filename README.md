# Base for Unity games

Base is one package; a game adds **com.base.core**:

| Package | What |
|---|---|
| `com.base.core` | Base: save and data, Firebase, IAP, ads (AdMob + the AdZative native waterfall), UI, audio, FX, Base > Hub |
| `com.base.adzative` | Base Native Ad: the native ad plugin (Android / iOS), brought by com.base.core |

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
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": [ "com.google", "com.base" ] }
  ],
  "dependencies": {
    "com.base.core": "1.10.0"
  }
}
```

## Upgrade a game

- **A game on Base packages (1.x):** Base > Hub > Setup > **Update to** moves Base to the new version. From 1.9.x (four `com.zen.*` packages) follow the first section of UpgradeOldGame.md once.
  Nothing in `Assets/Resources` changes; Setup then lists any new settings. Read the
  [CHANGELOG](com.base.core/CHANGELOG.md) first.
- **A game with the old `Assets/Base` copy:** the installer does not install next to it; it writes
  `Base-Installer-Report.md` (what to move and delete) and installs once `Assets/Base` is gone. Follow
  [UpgradeOldGame.md](com.base.core/Documentation~/UpgradeOldGame.md) step by step.

**Players' data:** an upgrade replaces the save code. Before shipping, install the version that is on the store,
play it (currency, Remove Ads, progress), install the new build **over** it and check that everything is still there.
Never ship before that test passes.

## Test a build of Base before it is released

Point the two packages at local `.tgz` files (Base > Hub > Release > Export test package, or `tar` of each package
folder), every Base line in `Packages/manifest.json`:

```json
"com.base.adzative": "file:D:/path/com.base.adzative.tgz",
"com.base.core": "file:D:/path/com.base.core.tgz",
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
