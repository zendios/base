using System.Reflection;
using NUnit.Framework;

/// <summary>
/// ZpasReorganize leaves alone what a move would break: assets loaded by name (Resources/), SDK and build files directly
/// under Assets/ (keystore, Firebase configs), StreamingAssets, TextMesh Pro, editor folders and Base's Splash templates.
/// On V98 (hand-made folders) the plan without these rules moved the keystore, GoogleService-Info.plist,
/// google-services.json, StreamingAssets and the TMP shaders into Art/Commons.
/// </summary>
public class ZpasReorganizeTests
{
    private static bool Stays(string path) => (bool)typeof(Base.Tools.ZpasReorganize)
        .GetMethod("StaysInPlace", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { path });

    [TestCase("Assets/com.zendios.game.keystore")]
    [TestCase("Assets/GoogleService-Info.plist")]
    [TestCase("Assets/google-services.json")]
    [TestCase("Assets/InputSystem_Actions.inputactions")]
    [TestCase("Assets/StreamingAssets/data.bin")]
    [TestCase("Assets/TextMesh Pro/Shaders/TMP_SDF.shader")]
    [TestCase("Assets/Editor Default Resources/CrashlyticsSettings.asset")]
    [TestCase("Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset")]
    [TestCase("Assets/Resources/BallSO_00.asset")]
    [TestCase("Assets/Game/Editor/Tool.cs")]
    [TestCase("Assets/Scenes/00_SplashScreen_Portrait.unity")]
    [TestCase("Assets/Production/Art/x.png")]
    public void Kept(string path) => Assert.IsTrue(Stays(path));

    [TestCase("Assets/Texture2D/ball.png")]
    [TestCase("Assets/AudioClip/click.wav")]
    [TestCase("Assets/Scenes/Gameplay.unity")]
    [TestCase("Assets/Lines/Prefabs/Ball.prefab")]
    public void Moved(string path) => Assert.IsFalse(Stays(path));
}
