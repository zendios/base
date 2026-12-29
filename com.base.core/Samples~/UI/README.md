# UI sample

The UI of a casual game on Base, without gameplay, in scene `Scenes/99_SampleScene`: the home, the in-game screen and
the popups (result, revive, pause, settings, shop, garage). Copy what you need; your gameplay moves the game through
the states with `GameStateManager`.

## Run it

1. Base > Hub > Setup: the Splash must be at Build Settings index 0 (**Create**), with this sample's datas in the
   GameDatasConfig (**Add**). Put `99_SampleScene` at index 1.
2. Base > Hub > IAP Config > Import into IAPSettings: collects the packs of `Datas/IAPPackDatas` and the shop's buttons into
   `Assets/Resources/IAPSettings` (the sample ships no store settings; set the product ids to your package name).
3. Open `99_SampleScene` and press Play: Base > Play From Splash starts at the Splash (ATT, data, UMP, Firebase, ads)
   and comes back here.

## The states and their UI

`SampleUIFlow` (one object in the scene) shows the UI of each state. The sample has no gameplay and no test panel, so
it also walks Load → Init → Ready itself; a win or a loss comes from the game's own code
(`GameStateManager.Win(result)`, `WaitLose(result)`...).

| State | UI |
|---|---|
| Main | `UIScreenMain` (home: play, garage, settings, shop) |
| Load → Init → Ready | `UIScreenGame` (Resources): loading, then 3-2-1 |
| Play ↔ Pause | HUD (pause button, back key: pause only); `UIPopupPause` (Resume, Settings, Home) |
| WaitWin → Win | controls hidden, then `UIPopupResult` |
| WaitLose → ReviveContinue / Lose | controls hidden, `UIPopupRevive` (rewarded ad, countdown), else Lose → `UIPopupResult` |

`UIPopupResult` shows one `StatsItem` row per `GameResult.Row`, the stars and the total.

## The garage: game data on Base

`UIScreenGarage` (a screen: Back in its header returns to Home): three tabs, a scrolling list along the bottom, one
button for the selected item. `UIScreenGarage.Show(tab)` opens it on a tab; `startTab` on the prefab is the default one.

- Each tab is one `SampleGarageDatas` asset (an `ItemDatas<T>` of Base) listed in the GameDatasConfig: Base saves
  what the player owns and uses under the asset's name.
- `GarageShop` holds the rules, from the `ItemData` fields: owned → SELECT; `currencyType` Soft → BUY with coins,
  Ad → WATCH `price` rewarded ads; `unlock` Level → locked until the player has won `unlockPrice` games.
- The list: `UIItemListView` (binds one `UIGarageItem` per item), `UIScrollToElement` (the tapped item glides to the
  start), `UIScrollEdgeEffect` (items fade at the two ends).

## Ads

- Revive and "x2 with Ad": rewarded, buttons always shown (Ads.md 4.4).
- The interstitial of a game end (`GameEndAd`, only with `AdConfig.adInterOnComplete`): when the player skips the
  revive (before Lose) and when the result closes (before Main). `AdsManager` decides if it is time, so a second one
  right after the first, or after a rewarded ad, is skipped. Next / Restart show none.

## What is inside

| Folder | Content |
|---|---|
| `Scripts` | `SampleUIFlow` (state → UI), `GameResult`, `GameEndAd`, screens `UIScreenMain` / `UIScreenGame`, popups, the garage (`UIScreenGarage`, `UIGarageListView`, `UIGarageItem`, `GarageShop`, `SampleGarageDatas`), `SampleBoosterDatas` |
| `Resources` | Popups, `UIScreenGame` and `UIScreenGarage` (`UIManager` loads `Resources/<ClassName>`: keep the prefab name = the class name) |
| `Prefabs` | `Header`, toggles, `UIGarageItem`, the shop slots (`IAPButtonExtentExtra`, `IAPButtonExtendAdReward`, `IAPExtraItem`) |
| `Tests/Editor` | `GarageShopTests` |
| `Datas` | The garage (`VehicleDatas`, `WheelDatas`, `PaintDatas`: three assets of `SampleGarageDatas`, the example of game data on Base), IAP packs, boosters, daily login, daily missions, achievements, reminder texts |
| `Images` | Shop pictures and reward icons |

Needs: Base (`com.base.core`), DOTween, Input System. Sounds: `SoundManager` / `MusicManager` (AudioManager in the
Splash); vibration: `HapticManager`.
