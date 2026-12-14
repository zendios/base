using Base;
using Base.Ads;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;
using System.Linq;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class DataManager : DataManagerBase
{
    [SerializeField]
    [Tooltip("The game's static data (Resources/GameDatasConfig): its ItemDatas are saved and loaded by asset name. " +
             "Empty: loaded from Resources.")]
    protected GameDatasConfigBase gameDatasConfig;

    // Before com.base.core 1.9.0 the ItemDatas were listed here. Still read, so a game not yet set up keeps its saved
    // items; Base > Hub > Setup moves them into the GameDatasConfig.
    [SerializeField, HideInInspector]
    protected List<ScriptableObject> itemDatas = new List<ScriptableObject>();

    private static GameDatasConfigBase loadedConfig;

    /// <summary>
    /// The game's GameDatasConfig: the one on the DataManager, else Resources/GameDatasConfig; null without a
    /// DataManager (as the ItemDatas were before).
    /// </summary>
    public static GameDatasConfigBase Config
    {
        get
        {
            if (instance == null)
                return null;
            if (instance.gameDatasConfig != null)
                return instance.gameDatasConfig;
            if (loadedConfig == null)
                loadedConfig = GameDatasConfigBase.Load();
            return loadedConfig;
        }
    }

    /// <summary>The game's ItemDatas assets: those of the GameDatasConfig, plus a list not yet moved there.</summary>
    public static IEnumerable<IItemDatas> ItemDatas
    {
        get
        {
            var config = Config;
            var fromConfig = config != null ? config.ItemDatas : Enumerable.Empty<IItemDatas>();
            var legacy = instance != null ? instance.itemDatas.OfType<IItemDatas>() : Enumerable.Empty<IItemDatas>();
            return fromConfig.Concat(legacy).Distinct();
        }
    }

    /// <summary>The registered ItemDatas asset of type T (e.g. DataManager.Get&lt;SkinDatas&gt;()), or null.</summary>
    public static T Get<T>() where T : ScriptableObject, IItemDatas => ItemDatas.OfType<T>().FirstOrDefault();

    [Header("Build Version for In Review"), SerializeField]
    protected int bundleVersion = 0;
    public static int BundleVersion
    {
        get
        {
            if (instance != null)
                return instance.bundleVersion;
            return 0;
        }
    }

    public void UpdateVersionInfo()
    {
#if UNITY_EDITOR
        // Only the game's own DataManager (an instance in its splash scene) owns the version code. The prefab asset in
        // the package carries Base's own number and is validated on every package import / update: it wrote 260600100
        // into the game's Player Settings (found on V02D 1.5.0 and 1.5.1), below the released code, so the build could
        // not be installed over the players' app.
        if (bundleVersion <= 0 || UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this) || !gameObject.scene.IsValid())
            return;

        // iOS.buildNumber is a free-form string ("" or "1.0.2"): int.Parse would throw and abort OnValidate/Load.
        if (!int.TryParse(PlayerSettings.iOS.buildNumber, out var iosBuildNumber))
            iosBuildNumber = -1;

        if (bundleVersion != iosBuildNumber || bundleVersion != PlayerSettings.Android.bundleVersionCode)
        {
            PlayerSettings.Android.bundleVersionCode = bundleVersion;
            PlayerSettings.iOS.buildNumber = bundleVersion.ToString();
        }

        EditorUtility.SetDirty(this);
#endif
    }

    public static bool IsForceUpdate
    {
        get
        {
            var config = GameConfig;
            if (config == null)
                return false;

            if (config.inAppUpdate == false && string.IsNullOrEmpty(config.forceVersion))
                return false;

            // Both strings are author-edited ("", "1.0-beta"): TryParse instead of throwing on every call.
            if (Version.TryParse(config.forceVersion, out Version newVersion) == false)
                return false;
            if (Version.TryParse(Application.version, out Version appVersion) == false)
                return false;

            if (newVersion > appVersion)
            {
                Debug.Log("IsForceUpdate: " + appVersion.ToString() + " --> " + newVersion.ToString());
                return true;
            }
            return false;
        }
    }

    public static bool InReview
    {
        get
        {
            if (instance == null || IsLoaded == false)
                return false;


            if (Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.OSXEditor)
                return false;

            if (GameConfig != null && GameConfig.bundleVersion < instance.bundleVersion)
            {
                Debug.LogWarning("!!! -------- GameConfig.bundleVersion: " + GameConfig.bundleVersion + " - " + instance.bundleVersion + " !!!");
                return true;
            }
            return false;
        }
    }

    protected static GameData gameData;
    public static GameData GameData
    {
        get
        {
            return gameData;
        }
        set
        {
            gameData = value;
        }
    }

    public static GameConfig GameConfig
    {
        get
        {
            if (gameData != null && gameData.gameConfig != null)
                return gameData.gameConfig;
            return null;
        }
        set
        {
            if (gameData != null)
                gameData.gameConfig = value;
        }
    }

    public static UserData UserData { get; set; }
    //public static CharacterDatas CharacterDatas = null;

    private static readonly List<ISaveSection> _sections = new List<ISaveSection>();

    /// <summary>
    /// Raised once, during load, when the save file was written by an older Base: a BinaryFormatter file
    /// (turned into JSON by LegacySaveReader) or the readable JSON of a game's old Assets/Base copy, which has no
    /// "sections" and keeps the game's own fields (playerProfile, statistics...) at the top level. The argument
    /// is that save as JSON with the old field names. Base has already copied userData and the old file is kept
    /// next to it as .gd.legacy; fill the game's own data from the JSON here (GameData.SetItems,
    /// GameData.SetSection or the registered sections directly). The save is rewritten in this Base's format at
    /// once, so the event is not raised again.
    /// </summary>
    public static event Action<string> OnLegacySaveLoaded;

    /// <summary>True when this session's data came from an older Base's save (OnLegacySaveLoaded was raised).</summary>
    public static bool IsLegacySaveMigrated { get; private set; }

    // The old save could not be backed up before it is converted: this session does not save, so the only copy stays
    // on disk and the next launch tries again.
    private static bool isSaveBlocked;

    public delegate void LoadedDelegate();
    public static event LoadedDelegate OnLoaded;
    [Space(10)]
    [SerializeField]
    [Tooltip("Event on data loaded")]
    protected UnityEvent onLoadCompleted = null;
    public static bool IsLoaded { get; private set; }

    protected static DataManager instance { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Statics survive Enter Play Mode when Domain Reload is disabled: without this the next session
        // starts with IsLoaded == true, the previous session's data and dead event subscribers.
        instance = null;
        gameData = null;
        UserData = null;
        IsLoaded = false;
        OnLoaded = null;
        _sections.Clear();
        OnLegacySaveLoaded = null;
        IsLegacySaveMigrated = false;
        isSaveBlocked = false;
    }

    /// <summary>
    /// Saves the game's own data in Base's save file (see ISaveSection). Register before the save loads;
    /// a section registered after loading is filled at once from the loaded save.
    /// </summary>
    public static void RegisterSection(ISaveSection section)
    {
        if (section == null || _sections.Contains(section))
            return;
        if (_sections.Any(x => x.SaveKey == section.SaveKey))
        {
            Debug.LogError("DataManager: save section key already registered: " + section.SaveKey);
            return;
        }

        _sections.Add(section);
        if (IsLoaded)
            ApplySection(section);
    }

    private static void ApplySection(ISaveSection section)
    {
        var json = GameData?.GetSection(section.SaveKey);
        if (json == null)
            return;
        try
        {
            section.FromJson(json);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        UpdateVersionInfo();
    }
#endif

    protected override void Awake()
    {
        if (instance == null)
        {
            base.Awake();
            instance = this;
            DontDestroyOnLoad(gameObject);
#if UNITY_EDITOR
            if (itemDatas.Count > 0)
                Debug.LogWarning("[DataManager] ItemDatas still listed on the DataManager: Base > Hub > Setup moves them " +
                                 "into Resources/GameDatasConfig.");
#endif
        }
        else
        {
            Destroy(gameObject);
        }
    }

    protected void Start()
    {
        // Destroy() is deferred to end of frame, so a duplicate still receives Start(): only the singleton loads.
        if (instance != this)
            return;

        if (loadOnStart && IsLoaded == false)
            StartCoroutine(Load());
    }

    private void OnApplicationPause(bool pause)
    {
        // Before the save is loaded there is nothing to keep: the player left during the Splash (Save would log an error).
        if (pause && saveOnPause && IsLoaded)
            Save(true);
    }

#if UNITY_EDITOR
    private void OnApplicationQuit()
    {
        if (IsLoaded)
            Save(false);
    }
#endif

    public static IEnumerator IELoad()
    {
        if (instance != null)
            yield return instance.Load();
    }

    protected IEnumerator Load()
    {
        if (IsLoaded)
        {
            OnLoaded?.Invoke();
            onLoadCompleted?.Invoke();
            yield break;
        }

        UpdateVersionInfo();

        GameConfig = new GameConfig();
        GameData = new GameData();
        UserData = new UserData();

        var data = LoadJson<GameData>(DebugMode.IsOn);
        string legacyJson = null;
        string legacySource = null;
        if (data == null && SaveFileExists())
        {
            data = LoadUnreadableSave(out legacyJson);
            legacySource = "binary";
        }
        else if (data != null)
        {
            legacyJson = ReadOldBaseJson();
            legacySource = "json";
        }

        if (data is GameData saveData)
        {
            GameData = saveData;

            // An older or corrupted save deserializes with a null userData: keep the fresh instance instead of crashing below.
            if (GameData.userData != null)
                UserData = GameData.userData;
            else
                GameData.userData = UserData;

            if (legacyJson != null)
                RaiseLegacySaveLoaded(legacyJson, legacySource);

            GameData.MoveLegacyItems(ItemDatas);
            foreach (var datas in ItemDatas)
                datas.UpdateFromSaveData(GameData.GetItems(datas.name));
            WarnUnregisteredItems();
            foreach (var section in _sections)
                ApplySection(section);
        }

        if (UserData.versionCurrent == 0)
        {
            UserData.isNew = true;
            UserData.versionCurrent = bundleVersion;
        }
        else if (UserData.versionCurrent != bundleVersion)
        {
            BackupVersionSave(UserData.versionCurrent);
            UserData.isNew = false;
            UserData.versionCurrent = bundleVersion;
        }
        UserData.Init();

        IsLoaded = true;
        // Write the migrated data as JSON at once: the old file is already kept as .gd.legacy.
        if (IsLegacySaveMigrated && !isSaveBlocked)
            Save(false);
        OnLoaded?.Invoke();
        onLoadCompleted?.Invoke();
        yield return null;
    }

    // Same path as FileData (Base.dll): persistentDataPath/<SAVEFILE>.gd, or the .tmp left by an interrupted save.
    private static string SaveFilePath => System.IO.Path.Combine(Application.persistentDataPath, SAVEFILE + ".gd");

    private static bool SaveFileExists()
    {
        var path = SaveFilePath;
        return System.IO.File.Exists(path) || System.IO.File.Exists(path + ".tmp");
    }

    /// <summary>
    /// The save file exists but is not this Base's JSON. An older Base's BinaryFormatter save is converted
    /// (userData copied, the JSON kept for OnLegacySaveLoaded); anything else is only backed up. Either way the
    /// original file is copied aside first, so the next save can never destroy the player's data.
    /// </summary>
    private GameData LoadUnreadableSave(out string legacyJson)
    {
        legacyJson = null;
        var path = SaveFilePath;
        if (!System.IO.File.Exists(path))
            path += ".tmp";

        byte[] bytes;
        try
        {
            bytes = System.IO.File.ReadAllBytes(path);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            return null;
        }

        if (!LegacySaveReader.TryReadJson(bytes, out var json, out var error))
        {
            var backup = BackupSaveFile(path, ".unreadable");
            if (backup == null)
                isSaveBlocked = true;
            Debug.LogError($"DataManager: save file unreadable ({error}), kept as {backup ?? "nothing (not saving)"}");
            AnalyticsManager.LogEvent("save_unreadable", new Dictionary<string, object> { { "error", error } });
            return null;
        }

        if (BackupSaveFile(path, ".legacy") == null)
            isSaveBlocked = true;
        var data = new GameData();
        try
        {
            JsonUtility.FromJsonOverwrite(json, data);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            AnalyticsManager.LogEvent("save_legacy_failed", new Dictionary<string, object> { { "error", ex.Message } });
            return null;
        }

        legacyJson = json;
        IsLegacySaveMigrated = true;
        Debug.Log("DataManager: older BinaryFormatter save converted to JSON");
        return data;
    }

    /// <summary>
    /// The readable JSON save of a game's old Assets/Base copy loads into GameData without error, but every
    /// field this GameData lacks (the game's own data) is dropped. Since com.base.core 1.5.0 the save always has a
    /// top-level "sections" key, so a save without it is an older Base's: returns its JSON for OnLegacySaveLoaded,
    /// after keeping the file as .gd.legacy. Null for this Base's saves, or when the file cannot be read again.
    /// </summary>
    private static string ReadOldBaseJson()
    {
        var path = SaveFilePath;
        if (!System.IO.File.Exists(path))
            path += ".tmp";
        try
        {
            var bytes = System.IO.File.ReadAllBytes(path);
            string json;
            using (var aes = System.Security.Cryptography.Aes.Create())
            using (var decryptor = aes.CreateDecryptor(FileData.GetKey(), FileData.GetIV()))
                json = System.Text.Encoding.UTF8.GetString(decryptor.TransformFinalBlock(bytes, 0, bytes.Length));

            if (HasTopLevelKey(json, "sections"))
                return null;

            if (BackupSaveFile(path, ".legacy") == null)
                isSaveBlocked = true;
            IsLegacySaveMigrated = true;
            Debug.Log("DataManager: older Base's JSON save (no sections) converted");
            return json;
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            return null;
        }
    }

    /// <summary>How many saves of earlier builds are kept (<file>.gd.v<build code>).</summary>
    public const int VersionBackups = 2;

    /// <summary>
    /// First load of a new build: copies the save the previous build wrote to <file>.gd.v<its build code>, before
    /// this build saves anything, and keeps only the VersionBackups newest. If a build ships a bug that loses
    /// data, a fix can read the player's data back from there.
    /// </summary>
    private static void BackupVersionSave(int previousBuild)
    {
        try
        {
            var path = SaveFilePath;
            if (!System.IO.File.Exists(path))
                path += ".tmp";
            if (!System.IO.File.Exists(path))
                return;
            System.IO.File.Copy(path, SaveFilePath + ".v" + previousBuild, true);

            var prefix = System.IO.Path.GetFileName(SaveFilePath) + ".v";
            var old = System.IO.Directory.GetFiles(System.IO.Path.GetDirectoryName(SaveFilePath), prefix + "*")
                .Select(f => (file: f, build: int.TryParse(System.IO.Path.GetFileName(f).Substring(prefix.Length), out var b) ? b : -1))
                .Where(x => x.build >= 0)
                .OrderByDescending(x => x.build)
                .Skip(VersionBackups);
            foreach (var x in old)
                System.IO.File.Delete(x.file);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
        }
    }

    /// <summary>True when the JSON object has this key at its first level (not inside a string or a nested object).</summary>
    internal static bool HasTopLevelKey(string json, string key)
    {
        var quoted = "\"" + key + "\"";
        int depth = 0;
        for (int i = 0; i < json.Length; i++)
        {
            char c = json[i];
            if (c == '"')
            {
                int start = i;
                for (i++; i < json.Length && json[i] != '"'; i++)
                    if (json[i] == '\\') i++;
                if (depth != 1 || string.CompareOrdinal(json, start, quoted, 0, quoted.Length) != 0 || i - start + 1 != quoted.Length)
                    continue;
                int j = i + 1;
                while (j < json.Length && char.IsWhiteSpace(json[j])) j++;
                if (j < json.Length && json[j] == ':')
                    return true;
            }
            else if (c == '{' || c == '[') depth++;
            else if (c == '}' || c == ']') depth--;
        }
        return false;
    }

    private static void RaiseLegacySaveLoaded(string json, string source)
    {
        // no_handler: the game has no OnLegacySaveLoaded, its own data stays only in .gd.legacy
        var result = OnLegacySaveLoaded == null ? "no_handler" : "ok";
        if (OnLegacySaveLoaded == null)
            Debug.LogWarning("DataManager: older save converted, but no OnLegacySaveLoaded handler: the game's own data is only in .gd.legacy");
        try
        {
            OnLegacySaveLoaded?.Invoke(json);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            result = ex.GetType().Name;
        }
        AnalyticsManager.LogEvent("save_legacy_migrated", new Dictionary<string, object> { { "result", result }, { "source", source } });
    }

    // Copies the file to <file><suffix>; an earlier backup with that name is never overwritten. Null when the copy failed.
    private static string BackupSaveFile(string path, string suffix)
    {
        var backup = path + suffix;
        if (System.IO.File.Exists(backup))
            backup += "-" + DateTime.UtcNow.Ticks;
        try
        {
            System.IO.File.Copy(path, backup);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            return null;
        }
        return backup;
    }

    /// <summary>
    /// Saves game data Asynchronously to avoid frame drops (Use for Checkpoints/Pause)
    /// </summary>
    /// <param name="async"></param>
    public static void Save(bool async)
    {
        if (instance == null)
        {
            Debug.LogError("DataManager NULL");
            return;
        }

        if (IsLoaded == false)
        {
            Debug.LogError("DataManager IsLoaded: " + IsLoaded);
            return;
        }

        if (GameData == null)
        {
            Debug.LogError("DataManager GameData NULL");
            return;
        }

        if (isSaveBlocked)
        {
            Debug.LogWarning("DataManager: not saving, the old save could not be backed up (it stays as it is)");
            return;
        }

        GameData.version = Application.version;
        GameData.timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        GameData.userData = UserData;

        foreach (var datas in ItemDatas)
            GameData.SetItems(datas.name, datas.saveList);
        foreach (var section in _sections)
            GameData.SetSection(section.SaveKey, section.ToJson());

        if (async)
        {
            instance.SaveJsonAsync<GameData>(GameData, (ex) =>
            {
                AdToast.ShowNotice(ex.Message);
                Debug.LogError("SaveJsonAsync IsLoaded: " + ex.Message);
            }, DebugMode.IsOn);
        }
        else
        {
            instance.SaveJson<GameData>(GameData, (ex) =>
            {
                AdToast.ShowNotice(ex.Message);
                Debug.LogError("SaveJson IsLoaded: " + ex.Message);
            }, DebugMode.IsOn);
        }
    }

    /// <summary>
    /// Saved items whose ItemDatas is not registered (not in the GameDatasConfig, or the asset was renamed) are kept in
    /// the save as they are, only not loaded: registering an asset of that name brings them back.
    /// </summary>
    private static void WarnUnregisteredItems()
    {
        var registered = new HashSet<string>(ItemDatas.Select(d => d.name));
        foreach (var save in GameData.itemDatas)
        {
            if (save != null && !string.IsNullOrEmpty(save.key) && !registered.Contains(save.key))
                Debug.LogWarning($"[DataManager] Saved items \"{save.key}\" have no ItemDatas in the GameDatasConfig: " +
                                 $"kept in the save, not loaded. Register the ItemDatas asset named \"{save.key}\".");
        }
    }

    public void UnlockAll()
    {
        UserData.totalSoftCurrency += 100000;
        UserData.totalHardCurrency += 1000;
        Save(true);

        AdToast.ShowNotice("Everything is unlocked!");
    }

    /// <summary>Deletes the save file and the trial times (stored in PlayerPrefs under each item's id).</summary>
    public override void ClearAllData()
    {
        base.ClearAllData();
        foreach (var itemDatas in ItemDatas)
            foreach (var item in itemDatas.saveList)
                if (!string.IsNullOrEmpty(item.id))
                    PlayerPrefs.DeleteKey(item.id);
        PlayerPrefs.Save();
    }

    public void ResetData()
    {
        ClearAllData();

        //TODO: Reset Data to build;
        //characterDatas.ResetData();

        UpdateVersionInfo();

        Debug.Log("ResetData DONE!");
    }
}

[Serializable]
public class GameData
{
    public GameData Clone()
    {
        return MemberwiseClone() as GameData;
    }

    public GameData()
    {
        this.version = Application.version;
        this.timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }

    // Meta data for version control (useful for future updates)
    public string version;
    public long timestamp;
    public UserData userData = new UserData { name = "YOU" };

    public GameConfig gameConfig = new GameConfig();

    /// <summary>Saved state of the game's ItemDatas assets, by asset name.</summary>
    public List<ItemDatasSave> itemDatas = new List<ItemDatasSave>();

    // Saves made before com.base.core 1.1.0 kept these two lists; MoveLegacyItems moves them into itemDatas once.
    public List<ItemData> boosterDatas = new List<ItemData>();
    public List<ItemData> outfitDatas = new List<ItemData>();

    /// <summary>The game's own data (ISaveSection), as JSON by key.</summary>
    public List<SectionSave> sections = new List<SectionSave>();

    public List<ItemData> GetItems(string key) => itemDatas.FirstOrDefault(x => x.key == key)?.items;

    /// <summary>The JSON saved under key by an ISaveSection, or null.</summary>
    public string GetSection(string key) => sections?.FirstOrDefault(x => x.key == key)?.json;

    public void SetSection(string key, string json)
    {
        sections ??= new List<SectionSave>();
        var save = sections.FirstOrDefault(x => x.key == key);
        if (save == null)
            sections.Add(save = new SectionSave { key = key });
        save.json = json;
    }

    public void SetItems(string key, List<ItemData> items)
    {
        var save = itemDatas.FirstOrDefault(x => x.key == key);
        if (save == null)
            itemDatas.Add(save = new ItemDatasSave { key = key });
        save.items = items;
    }

    /// <summary>Old saves: boosterDatas / outfitDatas go to the registered asset of type BoosterDatas / OutfitDatas.</summary>
    public void MoveLegacyItems(IEnumerable<IItemDatas> registered)
    {
        void Move(List<ItemData> legacy, string typeName)
        {
            var target = registered.FirstOrDefault(d => d.GetType().Name == typeName);
            if (legacy == null || legacy.Count == 0 || target == null || GetItems(target.name) != null)
                return;
            SetItems(target.name, legacy);
            legacy.Clear();
        }
        Move(boosterDatas, "BoosterDatas");
        Move(outfitDatas, "OutfitDatas");
    }
}

[Serializable]
public class ItemDatasSave
{
    public string key;
    public List<ItemData> items = new List<ItemData>();
}

[Serializable]
public class SectionSave
{
    public string key;
    public string json;
}
