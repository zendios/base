using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Base.Tools
{
    /// <summary>
    /// Root canvases of Base's own prefabs back to scale 1 on disk. A root Canvas drives its RectTransform, and Unity saves
    /// driven values as 0: a prefab saved in Prefab Mode gets "Scale 0, 0, 0" written on its root, which is what a game
    /// then reads in the Inspector of the package prefab (and what applies if that canvas is ever nested).
    /// Called by Base > Hub > Release before every export and release; tools/zen-release.sh refuses a release that has one.
    /// Not automatic on save: rewriting a prefab that is open in Prefab Mode makes Unity ask to save or discard it.
    /// </summary>
    public static class CanvasRootScale
    {
        private static readonly string[] Roots = { "Packages/com.base.", "Assets/Samples/Base/" };

        /// <summary>Sets every root canvas saved with scale 0 back to 1 in the Base prefabs. Returns the prefabs changed.</summary>
        public static List<string> FixAll()
        {
            var changed = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Packages", "Assets/Samples/Base" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (IsBasePrefab(path) && Fix(path))
                    changed.Add(path);
            }
            return changed;
        }

        private static bool IsBasePrefab(string path)
        {
            foreach (string root in Roots)
                if (path.StartsWith(root))
                    return true;
            return false;
        }

        private static bool Fix(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || !HasZeroScaleRootCanvas(asset))
                return false;
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (var canvas in contents.GetComponentsInChildren<Canvas>(true))
                    if (canvas.isRootCanvas && canvas.transform.localScale == Vector3.zero)
                        canvas.transform.localScale = Vector3.one;
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
            return true;
        }

        private static bool HasZeroScaleRootCanvas(GameObject prefab)
        {
            foreach (var canvas in prefab.GetComponentsInChildren<Canvas>(true))
                if (canvas.isRootCanvas && canvas.transform.localScale == Vector3.zero)
                    return true;
            return false;
        }
    }
}
