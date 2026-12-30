# Analytics events: instructions for developers and AI agents

Read this before you integrate Base into a game, or before you add, rename or remove any analytics event.
It lists what Base already logs, what the game must log, and how to check it.

Reference sheet: "V19 - EVENT" (Stunt Bike Hero). This file describes what Base actually sends. Where the sheet and
Base differ, the name Base sends is the one that ends up in Firebase.

## 1. Rules

1. **Base logs ads, revenue, IAP, splash, rating, in-app update and the user properties by itself.** Do not log
   these events again from the game. Section 2 lists them.
2. **The game logs gameplay:** levels, user level up, and resources it changes without `CurrencyManager`. Use
   Base's functions (section 3), never `FirebaseAnalytics.LogEvent` directly. The functions add `session` and
   `login_day`, format names, and respect Firebase limits.
3. **Firebase drops events sent before it is initialized.** It does not queue them. The Splash initializes Firebase
   before the first scene (`AdSplash`), so log from the game's scenes, not from `Awake` of a Splash object.
   `AnalyticsManager.IsReady` tells whether events are recorded now.
4. **Names:**
   - lower case snake_case, at most 40 characters for an event or parameter name, at most 100 for a text value;
   - at most 25 parameters per event;
   - at most 25 user properties per project, name at most 24 characters, value at most 36. Firebase does not
     process the 26th, and a user property cannot be archived to free its place. Base sends 24: a game adds at
     most 1, and only after the owner agrees;
   - Base cuts longer names and logs a warning. A cut name is a different event, so keep names short.
5. **Never rename an event or parameter that is already live.** Dashboards and funnels break, and the history is
   split in two. Add a new event instead and keep the old one.
6. **Values:**
   - numbers as `int` / `long` / `float` (not text);
   - enums through `RegexToId()` (`PlayType.FirstTime` → `firsttime`);
   - spent amounts as positive numbers;
   - `item_name` written as `source__action` (earn) or `action__reason` (spend).
7. **Check every event in Firebase DebugView before release** (section 5).

## 2. What Base logs by itself (do not duplicate)

| Area | Events | Sent from |
|---|---|---|
| Ads, per state | `ad_<type>_<state>`, e.g. `ad_inter_load_request`, `ad_inter_load_available`, `ad_inter_load_not_available`, `ad_reward_show_request`, `ad_reward_show`, `ad_reward_show_success`, `ad_inter_show_not_available`, `ad_inter_close` | `AdBase.LogState`. Types: `inter`, `reward`, `reward_inter`, `banner`, `app_open`, `mrec`, `native`, `in_game`. The values of `ad_state` and `ad_format` stay joined (`loadrequest`, `rewardinter`) |
| Ad parameters | `ad_platform`, `ad_format`, `ad_unit_name`, `ad_source`, `ad_state`, `ad_placement`, `ad_item`, `internet`, `value`, `currency`, `session`, `level`, `login_day`, `ad_ctr`, plus `ad_load_time`, `ad_duration_time` (seconds) and `ad_error` when known | `AdBase.AdParameter` |
| Ad milestones | `ad_inter_<n>_times`, `ad_reward_<n>_times`, `ad_success_<n>_times` at n = 5, 10, 20, 30, 40, 50, 100, 150, 200, 300, 400, 500, 750, 1000 | `AdBase.LogMilestone` |
| Ad revenue | `ad_impression_revenue` (`value`, `currency`, `ad_format`, `ad_source`, `life_time_value`) on every paid impression; AppsFlyer `logAdRevenue` | `AdBase.LogImpressionData` |
| AppsFlyer ad count | `ad_interstitial`, `ad_rewarded` (`value` = shown so far) on every show success | `AdBase.LogAppsFlyerAdCount` |
| tROAS (Google Taichi) | `taichi_50` … `taichi_10` (`value`, `currency`, `taichi_tier`, `taichi_country`, `life_time_value`), thresholds per country from Remote Config | `TaichiManager` |
| IAP | `iap_<status>` and `iap_<status>_<product>` (status = show, click, success, failed, cancelled; `product_id`, `placement` = the button's name, `localized_price`, `iso_currency_code`; failed and cancelled also `reason` = Unity's `PurchaseFailureReason`: `payment_declined`, `product_unavailable`...; `cancelled` = the player closed the store's sheet). With Debug Mode on each one prints `Firebase iap_...` | `AnalyticsManager.LogIAP`, called by `IAPManager` and `IAPButtonExtent` |
| IAP revenue (AppsFlyer) | `af_purchase` (`af_revenue` = the store's price, `af_currency`, `af_content_id`, `af_quantity`, `af_order_id`) once per granted order; not for restored purchases | `AnalyticsManager.LogPurchase`, called by `IAPManager` |
| Currency | `resource_earn` / `resource_spend` for every Soft and Hard currency change through `CurrencyManager.Add` / `GrantFromPurchase`: `item_name` = the `itemName` passed, `level` = level being played, `value` positive | `CurrencyManager` |
| App flow | `ad_manager_init`, `load_scene_main`, `load_scene_game`, `active_scene_game`, `fetch_remote_data_*`, `ump_*`, `iau_*`, `rate_*`, `ad_recover_*` | Splash, UMP, in-app update, rating |
| User properties (24) | `is_new`, `version_install`, `version_current`, `session`, `current_level`, `total_play`, `total_time_play`, `total_win`, `win_streak`, `lose_streak`, `soft_currency`, `hard_currency`, `ad_interstitial`, `ad_rewarded`, `ad_banner`, `life_time_value`, `is_vip`, `is_removed_ads`, `is_non_organic`, `ab_testing`, `ua_network`, `ua_campaign`, `ua_adgroup`, `ua_creative` | `UserDataBase` setters. Write the `UserData` field; Base sends the property (name in lower case). `totalLose`, `adTotal` and `ua_tracker_name` are kept in the save but not sent |
| Install source | `ua_*` user properties from AppsFlyer conversion data: `media_source` (`organic` for organic installs), `campaign`, `af_adset`, `af_ad`. Event `ua_attribution` once per install with the full names (`ua_network`, `ua_campaign`, `ua_campaign_id`, `ua_adgroup`, `ua_creative`, `ua_channel`) | `AppsFlyerHelper.onConversionDataSuccess` |

So for ads, the game only passes a clear `itemName` (the reason, e.g. `level_end`, `x2_gold`). It goes to
`ad_item`. `AdsManager.ShowInter(callback, itemName)` and `AdsManager.ShowReward(callback, itemName)` do the rest.

## 3. What the game must log

### 3.1 Levels

Call `FirebaseManager.LogLevel` on every level state change. The event name follows the sheet
(`FirebaseManager.LevelEventName`):

| Moment | Call with `state` | Event |
|---|---|---|
| The level starts (the player can act) | `GameState.Play` | `level_start` |
| Won | `GameState.Win` | `level_win` |
| Lost | `GameState.Lose` | `level_lose` |
| Restarted from the level | `GameState.Restart` | `level_restart` |
| Left mid-level: Home from pause / settings, or `OnApplicationPause(true)` while playing | `GameState.Quit` | `level_exit` |

```csharp
// numbered level
FirebaseManager.LogLevel(GameState.Win, level: 12, mode: GameMode.Classic, play_type: PlayType.FirstTime,
    total_play: playIndex, total_lose: loseIndex,
    duration_play: secondsPlayed, item_cleared: cleared, duration_total: timeLimit, item_total: targets,
    player_rank: stars, lose_by: null, action_seq: "1,2,5,3");

// level with a text id (editor / community level)
FirebaseManager.LogLevel(GameState.Play, "level_jump_00042", levelIndex: 42, mode, PlayType.FirstTime, playIndex, loseIndex);
```

| Parameter | Meaning | Note |
|---|---|---|
| `level` | Level number | 0 when the level has no number |
| `level_name` | `level_000012` (numbered) or the text id | |
| `mode` | The game's own `GameMode` enum | Base has none: pass the game's enum |
| `play_type` | `PlayType`: `FirstTime`, `RestartAtWinScreen`, `RestartAtLoseScreen`, `RestartAtMainScreen`, `RestartAtSettingScreen`, `RestartAuto`, `Continue`… | Sheet values normal / replay / retry map to FirstTime / RestartAtWinScreen / RestartAt…Lose |
| `play_index` | How many times this level was played, this attempt included | The game keeps the count in its save |
| `lose_index` | How many times this level was lost before this attempt | Same |
| `duration_play` | Seconds actually played (pauses excluded) | End states only; sent when > 0 |
| `duration_total` / `duration_remain` | Time limit, and limit minus played | Only for timed levels |
| `item_total` / `item_cleared` | Targets in the level / done | Sent when > 0 |
| `player_rank` | Stars or rank | Sent when > 0 |
| `lose_by` | Why the player lost (`crash`, `time_out`…) | `level_lose` only |
| `action_seq` | The player's actions as ids, `"1,2,5,3"` (no spaces) | Optional. Keep it under 100 characters |

`GameState.Play` also sets `UserData.currentLevel`, which every ad event sends as `level`.
`GameState.Win` at level 10, 20 … 990 also sends the AppsFlyer event `level_win_<level>` (`value` = level).
Base 1.9.3 and older sent `level_play` / `level_quit`: in Firebase, read both names for dates across the upgrade.
Send the same `play_index` / `lose_index` on `level_start` and on the end event of the same attempt.

### 3.2 User level up

```csharp
FirebaseManager.LogLevelUp(userLevel);   // level_up: level, session, login_day
```

Call it once when the account level (XP) goes up. It is not the same as winning a level.

### 3.3 Resources

- **Soft / Hard currency:** change it with `CurrencyManager.Add(value, itemName, CurrencyType.Soft, from)`. Base logs
  `resource_earn` / `resource_spend` itself, so do not log it again. Pass a clear `itemName` (`daily_login__claim`,
  `buy_booster`): it becomes `item_name`.
- **Anything else** (boosters, hearts, keys, skins): log it yourself.

```csharp
FirebaseManager.LogResourceEarn(1, "hammer", CurrencyType.Booster, placement: "end_game",
    reason: "video_rewarded__x2_reward", level: currentLevel);
FirebaseManager.LogResourceSpend(1, "hammer", CurrencyType.Booster, placement: "in_game",
    reason: "use__stuck", level: currentLevel);
```

`placement`, `reason` and `level` are optional: what the game does not pass is not sent.

| Parameter | Value | Required |
|---|---|---|
| `value` | Amount, positive | Yes |
| `virtual_currency_name` | `gold`, `gem`, `hammer`… | Yes |
| `currency_type` | `CurrencyType`: `soft`, `hard`, `booster`, `skin`, `item` | Yes |
| `placement` | Screen: `home_screen`, `shop_popup`, `end_game`, `in_game` | No |
| `item_name` (the `reason` argument) | Earn `source__action` (`daily_login__claim`, `video_rewarded__x2_gold`); spend `action__reason` (`buy_booster`, `revive__time_out`) | No |
| `level` | Level being played; 0 is not sent | No |

### 3.4 Game-specific events

Use `AnalyticsManager.LogEvent("tutorial_step", new Dictionary<string, object> { { "step", 3 } })`.
Name every new event in the game's event sheet first: name, trigger, parameters, owner.

## 4. Show it on the dashboard

GA reports show a user property only after it is registered: GA > Admin > Data display > Custom definitions >
Create custom dimension, Scope **User**, User property = the name (e.g. `session`, `ua_campaign`). Reports show it
24–48 hours later; at most 25 user-scoped custom dimensions. The app version needs no registration: use GA's built-in
"App version" dimension. Long campaign names are cut at 36 characters in `ua_campaign`: read them from the
`ua_attribution` event parameters (register them as event-scoped custom dimensions).

## 5. Check before release

1. Turn on DebugView:
   - Android: `adb shell setprop debug.firebase.analytics.app <package>`;
   - iOS: Xcode scheme argument `-FIRDebugEnabled`.
2. Play one session: Splash → level start → win → level start → lose → restart → quit to Home.
   Then watch one interstitial and one rewarded ad, earn and spend each currency, and level up once.
3. In DebugView, check each event of sections 2 and 3:
   - it arrives once (not twice);
   - the parameters have the right types;
   - `session`, `login_day` and `level` are filled in.
4. In the AppsFlyer dashboard (test device), check that ad revenue arrives.
5. Write down what you checked and on which device. An event never checked in DebugView is not done.

## 6. For AI agents

- Before you write any `Log*` call, search the game for an existing call of the same event. Base may already send
  it (section 2).
- Do not invent event or parameter names. Take them from the game's event sheet, or ask the owner.
- Do not change names, value types or meanings of live events. Do not log inside per-frame code.
- Report every event you added with its trigger, parameters, and whether you checked it in DebugView.
