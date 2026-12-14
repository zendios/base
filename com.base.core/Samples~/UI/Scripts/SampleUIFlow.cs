using Base;
using UnityEngine;

/// <summary>
/// The UI of the sample follows the GameState: Main shows UIScreenMain, Load shows UIScreenGame, Pause shows
/// UIPopupPause, Win / Lose show UIPopupResult. The sample has no gameplay, so it also walks the states a game walks
/// itself: Load → Init → Ready (UIScreenGame counts 3-2-1, then Play), Revive → Play, Next / Restart → Load.
/// One object in the scene. In a game, keep the UI part and let the gameplay call GameStateManager.
/// </summary>
public class SampleUIFlow : MonoBehaviour
{
    private void OnEnable() => GameStateManager.OnGameStateChanged += OnGameStateChanged;

    private void OnDisable() => GameStateManager.OnGameStateChanged -= OnGameStateChanged;

    private void Start()
    {
        if (GameStateManager.CurrentState == GameState.Main)   // the Splash set Main before this scene was loaded
            UIManager.ShowScreen<UIScreenMain>(false);
    }

    private void OnGameStateChanged(GameState current, GameState last, object data)
    {
        switch (current)
        {
            case GameState.Main:
                UIManager.ShowScreen<UIScreenMain>(false);
                break;
            case GameState.Load:
                UIManager.ShowScreen<UIScreenGame>(false);
                Then(() => GameStateManager.Init());
                break;
            case GameState.Init:
                Then(() => GameStateManager.Ready());
                break;
            case GameState.ReviveContinue:
            case GameState.ReviveCheckPoint:
                Then(() => GameStateManager.Play());
                break;
            case GameState.Pause:
                UIPopupPause.Show();
                break;
            case GameState.Play:
                if (last == GameState.Pause)
                    UIPopupPause.Hide();
                break;
            case GameState.Win:
            case GameState.Lose:
                UIPopupResult.ShowFor(data as GameResult ?? new GameResult { isWin = current == GameState.Win });
                break;
            case GameState.Next:
            case GameState.Restart:
                UIManager.CloseAllPopups();
                Then(() => GameStateManager.Load());
                break;
            default:
                break;
        }
    }

    // The next state starts after every listener has seen this one.
    private static void Then(System.Action next) => UnityMainThreadDispatcher.Enqueue(next);
}
