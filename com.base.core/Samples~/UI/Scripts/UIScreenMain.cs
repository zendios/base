using Base;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Home of the UI sample: Play starts a game (GameStateManager.Load: SampleUIFlow shows the game screen, which counts down);
/// Garage, Settings, Shop, and "Quit?" on the back key at the root. Anchors + SafeArea, so one prefab fits portrait and landscape.
/// </summary>
public class UIScreenMain : UIScreen
{
    [SerializeField] private Button playButton;
    [SerializeField] private Button garageButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button shopButton;

    protected override void Awake()
    {
        base.Awake();
        playButton.onClick.AddListener(() => GameStateManager.Load());
        garageButton.onClick.AddListener(() => UIScreenGarage.Show());
        settingsButton.onClick.AddListener(() => UIPopupSettings.Show());
        shopButton.onClick.AddListener(() => CurrencyManager.OpenShop?.Invoke());
    }

    private void OnEnable() => UIManager.OnBackAtRoot += AskQuit;

    private void OnDisable() => UIManager.OnBackAtRoot -= AskQuit;

    protected override void OnShow()
    {
        shopButton.gameObject.SetActive(CurrencyManager.OpenShop != null);   // no IAP in the game: no shop
    }

    private static void AskQuit() =>
        UIManager.Message("Quit?", "Your progress is saved.", onConfirm: Application.Quit, confirmLabel: "Quit", cancelLabel: "Stay");
}
