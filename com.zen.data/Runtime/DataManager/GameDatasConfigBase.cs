using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Base
{
    /// <summary>
    /// The one place for the game's static data: Resources/GameDatasConfig. Holds the ItemDatas assets Base saves by
    /// asset name (skins, boosters, daily login, missions, achievements, reminders); a game that needs more (stages,
    /// gameplay settings) derives its own GameDatasConfig from this class. DataManager points to it (DataManager.Config).
    /// Base > Hub > Setup creates it and moves the old DataManager.itemDatas list into it.
    /// </summary>
    [CreateAssetMenu(fileName = "GameDatasConfig", menuName = "Base/Game Datas Config")]
    public class GameDatasConfigBase : ScriptableObject
    {
        /// <summary>Resources path of the asset (Assets/Resources/GameDatasConfig.asset).</summary>
        public const string ResourcePath = "GameDatasConfig";

        [SerializeField]
        [Tooltip("The game's ItemDatas assets (skins, boosters, daily login...): Base saves and loads them by asset name.")]
        protected List<ScriptableObject> itemDatas = new List<ScriptableObject>();

        /// <summary>The ItemDatas assets Base saves and loads.</summary>
        public IEnumerable<IItemDatas> ItemDatas => itemDatas.OfType<IItemDatas>();

        /// <summary>The asset at <see cref="ResourcePath"/>, or null.</summary>
        public static GameDatasConfigBase Load() => Resources.Load<GameDatasConfigBase>(ResourcePath);
    }
}
