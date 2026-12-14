using System.Collections;
using Base;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The in-game screen of the sample (Resources/UIScreenGame): the 3-2-1 countdown at Ready, then the HUD with the pause
/// button. The controls are hidden at WaitWin / WaitLose (end animation, revive offer) and while loading.
/// Back key: pause / resume.
/// </summary>
public class UIScreenGame : UIScreen
{
    [Tooltip("The HUD and its buttons: shown only while playing or paused.")]
    [SerializeField] private GameObject controls;
    [SerializeField] private TMP_Text countdownText;
    [SerializeField] private Button pauseButton;

    private static readonly WaitForSecondsRealtime Second = new WaitForSecondsRealtime(1f);

    protected override void Awake()
    {
        base.Awake();
        pauseButton.onClick.AddListener(TogglePause);
    }

    private void OnEnable() => GameStateManager.OnGameStateChanged += OnGameStateChanged;

    private void OnDisable() => GameStateManager.OnGameStateChanged -= OnGameStateChanged;

    protected override void OnShow()
    {
        controls.SetActive(false);
        countdownText.gameObject.SetActive(false);
    }

    public override bool OnBack()
    {
        TogglePause();
        return true;   // never leaves the game by the back key
    }

    private void OnGameStateChanged(GameState current, GameState last, object data)
    {
        switch (current)
        {
            case GameState.Ready:
                StopAllCoroutines();
                StartCoroutine(Countdown());
                break;
            case GameState.Play:
            case GameState.Pause:
                controls.SetActive(true);
                break;
            default:
                controls.SetActive(false);   // Load, Init, WaitWin, WaitLose, Win, Lose...
                break;
        }
    }

    private void TogglePause()
    {
        if (GameStateManager.CurrentState == GameState.Play)
            GameStateManager.Pause();
        else if (GameStateManager.CurrentState == GameState.Pause)
            GameStateManager.Play();   // straight back, not through Resume: Missions would count a new game
    }

    private IEnumerator Countdown()
    {
        countdownText.gameObject.SetActive(true);
        for (int i = 3; i > 0; i--)
        {
            countdownText.text = i.ToString();
            yield return Second;
        }
        countdownText.gameObject.SetActive(false);
        GameStateManager.Play();
    }
}
