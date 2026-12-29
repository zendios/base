using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Base.Ads
{
    /// <summary>
    /// Marshals native callbacks (Android UI thread) onto Unity's main thread.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    internal sealed class AdZativeMainThread : MonoBehaviour
    {
        private static AdZativeMainThread _instance;
        private static readonly Queue<Action> Queue = new Queue<Action>();
        private static readonly object Lock = new object();
        private readonly List<Action> _batch = new List<Action>(16);

        internal static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject("[AdZativeSDK]");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<AdZativeMainThread>();
        }

        internal static void Enqueue(Action a)
        {
            lock (Lock) Queue.Enqueue(a);
        }

        internal static Coroutine Run(IEnumerator routine) => _instance.StartCoroutine(routine);
        internal static void Halt(Coroutine routine) => _instance.StopCoroutine(routine);

        private void Update()
        {
            lock (Lock)
            {
                while (Queue.Count > 0) _batch.Add(Queue.Dequeue());
            }
            for (int i = 0; i < _batch.Count; i++)
            {
                try { _batch[i](); }
                catch (Exception e) { Debug.LogException(e); }
            }
            _batch.Clear();
        }

        private void OnApplicationPause(bool pause) => AdZativeCloseTimer.OnAppPause(pause);
    }
}
