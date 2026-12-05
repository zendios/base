using System.Linq;
using Base;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>The game's static data in one asset, Resources/GameDatasConfig (com.zen.core 1.9.0).</summary>
public class GameDatasConfigTests
{
    [Test]
    public void ItemDatas_AreTheItemDatasOfTheList()
    {
        var config = ScriptableObject.CreateInstance<GameDatasConfigBase>();
        var daily = ScriptableObject.CreateInstance<DailyLoginDatas>();
        var other = ScriptableObject.CreateInstance<GameDatasConfigBase>();   // not an ItemDatas: skipped
        try
        {
            var so = new SerializedObject(config);
            var list = so.FindProperty("itemDatas");
            list.arraySize = 3;
            list.GetArrayElementAtIndex(0).objectReferenceValue = daily;
            list.GetArrayElementAtIndex(1).objectReferenceValue = other;
            list.GetArrayElementAtIndex(2).objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();

            CollectionAssert.AreEqual(new IItemDatas[] { daily }, config.ItemDatas.ToArray());
        }
        finally
        {
            Object.DestroyImmediate(config);
            Object.DestroyImmediate(daily);
            Object.DestroyImmediate(other);
        }
    }

    [Test]
    public void DataManager_HidesTheOldListAndPointsToTheConfig()
    {
        var go = new GameObject("DataManager", typeof(DataManager));
        try
        {
            var so = new SerializedObject(go.GetComponent<DataManager>());
            Assert.IsNotNull(so.FindProperty("gameDatasConfig"), "pointer to the GameDatasConfig");
            Assert.IsNotNull(so.FindProperty("itemDatas"), "old list kept for games not set up yet (Setup moves it)");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
