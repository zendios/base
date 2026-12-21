using Base;
using Base.Ads;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Garage screen of the sample: a place the player stays in to browse and try items, so a Screen (UIManager history,
/// Back in the header returns to the screen before), not a popup. A strip along the bottom of the screen with the scrolling list and one button for the
/// selected item (select it, its price in coins, or ads watched / needed: GarageShop has the rules), the tabs (Cars,
/// Wheels, Paint) above its right end, the item's name at the top left and its preview in the middle. An item in use or
/// still locked has no button, only the line that says why. Each tab is one SampleGarageDatas asset: the sample of
/// game data on Base (a list of items, what the player owns and uses saved by Base). Prefab: Resources/UIScreenGarage,
/// loaded by UIManager.ShowScreen: the game copies it and replaces SampleGarageDatas with its own ItemDatas.
/// </summary>
public class UIScreenGarage : UIScreen
{
    [Tooltip("The Back button of the header: returns to the screen before (UIManager.Back).")]
    [SerializeField] private Button backButton;
    [Tooltip("One toggle per tab, in a ToggleGroup.")]
    [SerializeField] private Toggle[] tabs;
    [Tooltip("The tab the popup opens on: 0 = the first one.")]
    [SerializeField, Min(0)] private int startTab;
    [Tooltip("The items of each tab, in the order of the tabs.")]
    [SerializeField] private SampleGarageDatas[] datas;
    [SerializeField] private UIGarageListView list;
    [SerializeField] private TMP_Text nameText;
    [Tooltip("Stands for the 3D showroom of a real game: tinted with the colour of the selected item.")]
    [SerializeField] private Image preview;
    [Tooltip("Why there is no button: the item is in use, or what unlocks it.")]
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Button actionButton;
    [SerializeField] private Image actionIcon;
    [SerializeField] private TMP_Text actionText;
    [Tooltip("Icon of the button when the item is paid with rewarded ads.")]
    [SerializeField] private Sprite adIcon;

    private int tabIndex;

    /// <summary>Opens the garage screen (added to the history, so Back returns here from it).</summary>
    public static UIScreenGarage Show() => UIManager.ShowScreen<UIScreenGarage>();

    /// <summary>Opens the garage screen on this tab (0 = the first one).</summary>
    public static UIScreenGarage Show(int tab)
    {
        UIScreenGarage screen = Show();
        if (screen != null)
            screen.tabs[Mathf.Clamp(tab, 0, screen.tabs.Length - 1)].isOn = true;
        return screen;
    }

    protected override void Awake()
    {
        base.Awake();
        tabIndex = Mathf.Clamp(startTab, 0, tabs.Length - 1);
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            tabs[i].onValueChanged.AddListener(on =>
            {
                if (on)
                    ShowTab(index);
            });
        }
        list.OnCurrentChanged += OnItemSelected;
        actionButton.onClick.AddListener(OnAction);
        backButton.onClick.AddListener(() => UIManager.Back());
    }

    // A screen placed in the scene and shown by its UIAnim at start is not opened through Show(), so OnShow never
    // runs for it: it fills itself here, once the save is loaded.
    private void Start()
    {
        if (list.CurrentData != null)
            return;
        if (DataManager.IsLoaded)
            OnShow();
        else
            DataManager.OnLoaded += FillWhenLoaded;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        DataManager.OnLoaded -= FillWhenLoaded;
    }

    private void FillWhenLoaded()
    {
        DataManager.OnLoaded -= FillWhenLoaded;
        OnShow();
    }

    protected override void OnShow()
    {
        for (int i = 0; i < tabs.Length; i++)
            tabs[i].SetIsOnWithoutNotify(i == tabIndex);
        ShowTab(tabIndex);
    }

    private SampleGarageDatas Tab => datas[tabIndex];

    private void ShowTab(int index)
    {
        tabIndex = index;
        list.Show(Tab);
        RefreshAction();
    }

    private void OnItemSelected(SampleGarageItem item) => RefreshAction();

    private void RefreshAction()
    {
        SampleGarageItem item = list.CurrentData;
        if (item == null)
            return;

        var state = GarageShop.StateOf(item, item == Tab.current, GarageShop.Wins);
        nameText.text = item.name.ToUpperInvariant();
        preview.color = item.color;
        bool hasButton = state != GarageItemState.InUse && state != GarageItemState.Locked;
        actionButton.gameObject.SetActive(hasButton);
        statusText.gameObject.SetActive(!hasButton);
        switch (state)
        {
            case GarageItemState.InUse:
                statusText.text = "In use";
                break;
            case GarageItemState.Locked:
                statusText.text = "Win " + item.unlockPrice + " games to unlock (" + GarageShop.Wins + "/" + item.unlockPrice + ")";
                break;
            case GarageItemState.Owned:
                SetButton(null, "SELECT");
                break;
            case GarageItemState.BuySoft:
                SetButton(CurrencyManager.IconOf(CurrencyType.Soft), "BUY " + item.price);
                break;
            case GarageItemState.WatchAds:
                SetButton(adIcon, item.price <= 1 ? "FREE" : "WATCH " + item.isOwnerPay + "/" + item.price);
                break;
            default:
                break;
        }
    }

    private void SetButton(Sprite icon, string label)
    {
        actionIcon.sprite = icon;
        actionIcon.gameObject.SetActive(icon != null);
        actionText.text = label;
    }

    private void OnAction()
    {
        SampleGarageItem item = list.CurrentData;
        if (item == null)
            return;

        switch (GarageShop.StateOf(item, item == Tab.current, GarageShop.Wins))
        {
            case GarageItemState.Owned:
                Use(item);
                break;
            case GarageItemState.BuySoft:
                BuyWithSoft(item);
                break;
            case GarageItemState.WatchAds:
                WatchAd(item);
                break;
            default:
                break;
        }
    }

    private void BuyWithSoft(SampleGarageItem item)
    {
        if (CurrencyManager.TotalSoft < item.price)
        {
            AdToast.ShowNotice("Not enough " + CurrencyManager.SoftName);
            CurrencyManager.OpenShop?.Invoke();
            return;
        }
        CurrencyManager.AddSoft(-item.price, "garage_" + item.id, null);
        GarageShop.OwnBySoft(item);
        Use(item);
    }

    private void WatchAd(SampleGarageItem item)
    {
        SampleGarageDatas tab = Tab;
        AdsManager.ShowReward((type, state) =>
        {
            if (state != AdState.ShowSuccess)
                return;
            if (GarageShop.AddAdWatched(item))
                tab.current = item;
            Changed();
        }, "garage_" + item.id);
    }

    private void Use(SampleGarageItem item)
    {
        Tab.current = item;
        Changed();
    }

    // What the player owns or uses changed: save it and show it.
    private void Changed()
    {
        DataManager.Save(true);
        if (this == null)
            return;   // the screen was destroyed while the ad was on screen
        list.Refresh();
        RefreshAction();
    }
}
