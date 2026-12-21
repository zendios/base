using Base;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[ExecuteInEditMode]
public class CurrencyManager : MonoBehaviour
{
    protected static CurrencyManager instance = null;

    /// <summary>A CurrencyManager (HUD) is in the scene: Add* show the fly FX; without one they do nothing.</summary>
    public static bool HasInstance => instance != null;

    /// <summary>Opens the game's shop (the "+" of the currencies, the debug menu): the game sets it, e.g. the UI
    /// sample's UIPopupShop. Null = no shop.</summary>
    public static System.Action OpenShop { get; set; }

    [SerializeField]
    protected Button softButton = null;
    [SerializeField]
    protected TextMeshProUGUI softLabel = null;
    [SerializeField]
    protected string softName = "Cash";
    public static string SoftName => Source != null ? Source.softName : "Cash";
    [Tooltip("Shown next to Soft amounts in the shop and rewards.")]
    [SerializeField]
    protected Sprite softIcon = null;
    [SerializeField]
    protected ParticleLookAt softParticle = null;
    [SerializeField]
    protected Transform softFXPos = null;
    protected static int SoftChanged = 0;

    protected static int totalSoft = 0;
    public static int TotalSoft
    {
        get
        {
            if (DataManager.UserData != null)
            {
                return DataManager.UserData.totalSoftCurrency;
            }
            return totalSoft;
        }
        set
        {
            if (DataManager.UserData != null && DataManager.UserData.totalSoftCurrency != value)
            {
                DataManager.UserData.totalSoftCurrency = value;
            }
            else
            {
                totalSoft = value;
            }
        }
    }

    public static int SoftEarned = 0;
    public static int HardEarned = 0;


    [Header("OPTION Hard Currency")]
    [SerializeField]
    protected Button hardButton = null;
    [SerializeField]
    protected TextMeshProUGUI hardLabel = null;
    [SerializeField]
    protected string hardName = "Token";
    public static string HardName => Source != null ? Source.hardName : "Token";
    [Tooltip("Shown next to Hard amounts in the shop and rewards.")]
    [SerializeField]
    protected Sprite hardIcon = null;
    [SerializeField]
    protected ParticleLookAt hardParticle = null;
    [SerializeField]
    protected Transform hardFXPos = null;



    protected static int HardChanged = 0;

    protected static int totalHard = 0;
    public static int TotalHard
    {
        get
        {
            if (DataManager.UserData != null)
            {
                return DataManager.UserData.totalHardCurrency;
            }
            return totalHard;
        }
        set
        {
            if (DataManager.UserData != null && DataManager.UserData.totalHardCurrency != value)
            {
                DataManager.UserData.totalHardCurrency = value;
            }
            else
            {
                totalHard = value;
            }
        }
    }



    /// <summary>One HUD per scene: the newest CurrencyManager is the one the static API talks to (an additively
    /// loaded scene's HUD replaces the previous scene's); a second one in the same scene is a mistake and is removed.</summary>
    private void Awake()
    {
        if (instance != null && instance != this && instance.gameObject.scene == gameObject.scene)
        {
            Debug.LogWarning($"[CurrencyManager] two in scene {gameObject.scene.name}: {name} removed, {instance.name} kept.");
            Destroy(gameObject);
            return;
        }
        instance = this;
        DataManagerOnLoaded();
        DataManager.OnLoaded += DataManagerOnLoaded;
        GameStateManager.OnGameStateChanged += OnGameStateChanged;
    }

    private void OnDestroy()
    {
        DataManager.OnLoaded -= DataManagerOnLoaded;
        GameStateManager.OnGameStateChanged -= OnGameStateChanged;
        if (instance == this)
            instance = null;
    }

    private void OnGameStateChanged(GameState current, GameState last, object data = null)
    {
        if (current == GameState.Main || current == GameState.Restart || current == GameState.Next || current == GameState.Init)
        {
            SoftEarned = 0;
            HardEarned = 0;

            if (current == GameState.Init || current == GameState.Main)
                DataManagerOnLoaded();
        }
    }

    private void DataManagerOnLoaded()
    {
        if (softLabel != null)
        {
            softLabel.text = "0";
            softLabel.DONumber(0, TotalSoft);
        }
        if (hardLabel != null)
        {
            hardLabel.text = "0";
            hardLabel.DONumber(0, TotalHard);
        }
    }

    private void Start()
    {
        if (softParticle != null)
        {
            //totalSoftParticle.transform.SetParent(null, false);
            softParticle.OnTarget += TotalSoftParticleOnTarget;
            softParticle.OnEmitDone += TotalSoftParticleOnEmitDone;
        }
        if (hardParticle != null)
        {
            //totalHardParticle.transform.SetParent(null, false);
            hardParticle.OnTarget += TotalHardParticleOnTarget;
            hardParticle.OnEmitDone += TotalHardParticleOnEmitDone;
        }

        if (softButton)
        {
            softButton.onClick.AddListener(() => OpenShop?.Invoke());
        }

        if (hardButton)
        {
            hardButton.onClick.AddListener(() => OpenShop?.Invoke());
        }
    }

    private void TotalSoftParticleOnTarget(int obj)
    {
        //Debug.Log("TotalSoftParticleOnTarget: " + obj);
        if (SoftChanged > 0)
            instance.softLabel.DONumber(TotalSoft - SoftChanged, TotalSoft);
        SoftChanged = 0;
    }

    private void TotalSoftParticleOnEmitDone(int obj)
    {
        //Debug.Log("TotalSoftParticleOnEmitDone: " + obj);
    }

    private void TotalHardParticleOnTarget(int obj)
    {
        //Debug.Log("TotalSoftParticleOnTarget: " + obj);
        if (HardChanged > 0)
            instance.hardLabel.DONumber(TotalHard - HardChanged, TotalHard);
        HardChanged = 0;

    }

    private void TotalHardParticleOnEmitDone(int obj)
    {
        //Debug.Log("TotalHardParticleOnEmitDone: " + obj);
    }

    // The CurrencyManager the names and icons come from: the running one; in the Editor without a game, the one of the
    // open scene, else the CurrencyManager prefab.
    private static CurrencyManager Source
    {
        get
        {
#if UNITY_EDITOR
            if (instance == null && !Application.isPlaying)
            {
                // the search costs milliseconds and editor windows ask on every repaint (Base > Hub > IAP Config):
                // found once, searched again only after the scene or the project changes
                if (!editorSourceFound)
                {
                    editorSource = FindEditorSource();
                    editorSourceFound = true;
                    UnityEditor.EditorApplication.hierarchyChanged -= ForgetEditorSource;
                    UnityEditor.EditorApplication.hierarchyChanged += ForgetEditorSource;
                    UnityEditor.EditorApplication.projectChanged -= ForgetEditorSource;
                    UnityEditor.EditorApplication.projectChanged += ForgetEditorSource;
                }
                return editorSource;
            }
#endif
            return instance;
        }
    }

#if UNITY_EDITOR
    private static CurrencyManager editorSource;
    private static bool editorSourceFound;

    private static void ForgetEditorSource() => editorSourceFound = false;

    private static CurrencyManager FindEditorSource()
    {
        var inScene = FindAnyObjectByType<CurrencyManager>(FindObjectsInactive.Include);
        if (inScene != null)
            return inScene;
        foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab CurrencyManager"))
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (prefab != null && prefab.TryGetComponent(out CurrencyManager found))
                return found;
        }
        return null;
    }
#endif

    /// <summary>The display name of a currency: SoftName / HardName; any other type: its enum name.</summary>
    public static string NameOf(CurrencyType type)
    {
        switch (type)
        {
            case CurrencyType.Soft: return SoftName;
            case CurrencyType.Hard: return HardName;
            default: return type.ToString();
        }
    }

    /// <summary>The icon of Soft / Hard (softIcon, hardIcon); null for any other type or when not set.</summary>
    public static Sprite IconOf(CurrencyType type)
    {
        var source = Source;
        if (source == null)
            return null;
        return type == CurrencyType.Soft ? source.softIcon : type == CurrencyType.Hard ? source.hardIcon : null;
    }

    public void AddSoftOnClick(int value)
    {
        AddSoft(value, "SoftOnClick", instance.softButton.transform);
    }

    public static void AddSoft(int value, string itemName, Transform from, Transform end = null, bool showFx = true)
    {
        if (value > 1000000)
        {
            Debug.LogWarning($"CurrencyManager.AddSoft {value} ({itemName}) blocked by the 1000000 cap. Purchases: use GrantFromPurchase.");
            return;
        }

        Add(value, itemName, CurrencyType.Soft, from, end, showFx);
    }

    public void AddHardOnClick(int value)
    {
        AddHard(value, "HardOnClick", instance.hardButton.transform);
    }

    public static void AddHard(int value, string itemName, Transform from, Transform end = null, bool showFx = true)
    {
        if (value > 1000)
        {
            Debug.LogWarning($"CurrencyManager.AddHard {value} ({itemName}) blocked by the 1000 cap. Purchases: use GrantFromPurchase.");
            return;
        }

        Add(value, itemName, CurrencyType.Hard, from, end, showFx);
    }

    /// <summary>
    /// Paid currency: no anti-cheat cap (a pack can be larger than AddSoft / AddHard allow) and written to UserData even
    /// when no CurrencyManager is in the scene (no FX then). Returns false when nothing could be granted.
    /// </summary>
    public static bool GrantFromPurchase(int value, CurrencyType currency, string itemName, Transform from, Transform end = null)
    {
        if (value <= 0 || (currency != CurrencyType.Soft && currency != CurrencyType.Hard) || DataManager.UserData == null)
            return false;

        if (instance != null)
        {
            Add(value, itemName, currency, from, end, from != null);   // no button (an order delivered at launch): no fly FX
        }
        else if (currency == CurrencyType.Soft)
        {
            DataManager.UserData.totalSoftCurrency += value;
            LogChange(value, "Soft", CurrencyType.Soft, itemName);
        }
        else
        {
            DataManager.UserData.totalHardCurrency += value;
            LogChange(value, HardName, CurrencyType.Hard, itemName);
        }
        return true;
    }

    // Every change is logged: resource_earn for a gain, resource_spend (positive value) for a cost. itemName goes to
    // item_name, the level being played to level.
    private static void LogChange(int value, string currencyName, CurrencyType currency, string itemName)
    {
        if (value == 0 || !AnalyticsManager.IsReady)
            return;
        int level = DataManager.UserData != null ? DataManager.UserData.currentLevel : 0;
        if (value > 0)
            AnalyticsManager.LogResourceEarn(value, currencyName, currency, reason: itemName, level: level);
        else
            AnalyticsManager.LogResourceSpend(-value, currencyName, currency, reason: itemName, level: level);
    }

    public static void Add(int value, string itemName, CurrencyType currency, Transform start, Transform end = null, bool showFx = true)
    {
        if (instance != null)
        {
            if (currency == CurrencyType.Soft)
            {
                LogChange(value, instance.softName, CurrencyType.Soft, itemName);

                SoftChanged = value;

                var current = TotalSoft;
                TotalSoft += value;

                if (TotalSoft < 0)
                    TotalSoft = 0;

                if (value > 0 || end != null)
                {
                    if (instance.softParticle != null && showFx)
                        instance.softParticle.Emit(start, end != null ? end : instance.softFXPos, SoftChanged);
                    else
                        instance.softLabel.DONumber(current, TotalSoft);
                }
                else
                {
                    instance.softLabel.DONumber(current, TotalSoft);
                }
            }
            else
            {
                LogChange(value, instance.hardName, CurrencyType.Hard, itemName);

                HardChanged = value;

                var current = TotalHard;
                TotalHard += value;

                if (TotalHard < 0)
                    TotalHard = 0;

                if (value > 0 || end != null)
                {
                    if (instance.hardParticle != null && showFx)
                        instance.hardParticle.Emit(start, end != null ? end : instance.hardFXPos, HardChanged);
                    else
                        instance.hardLabel.DONumber(current, TotalHard);
                }
                else
                {
                    instance.hardLabel.DONumber(current, TotalHard);
                }
            }
        }
    }

    public static int ConvertSortToHard(int price)
    {
        return Mathf.FloorToInt(price / 10);
    }

    public static int ConvertVIPToHard(int price)
    {
        return Mathf.FloorToInt(price * 100);
    }
}