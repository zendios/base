# Base for Unity games

- `com.zen.core`: Base.
- `com.zen.plugins.adzative`: Base Native Ad.

## Install

Download [Base-Installer.unitypackage](https://github.com/zendios/base/releases/latest/download/Base-Installer.unitypackage)
([all versions](https://github.com/zendios/base/releases)) and drag it into the Unity project. Then open
**Base > Hub > Setup**.

A game that still has the old `Assets/Base` copy (or an AdMob / EDM .unitypackage import): the installer does not
install, it writes `Base-Installer-Report.md` in the project root with what to move and delete first, and installs on
the next reload once that is done. Steps:
[UpgradeOldGame.md](https://github.com/zendios/base/blob/main/com.zen.core/Documentation~/UpgradeOldGame.md).

## License

MIT, see [LICENSE](LICENSE).
