using System;
using System.Collections.Generic;
using UnityEngine;
using UserClient;

namespace AtchmoMod
{
    /// <summary>
    /// Lightweight live-stage actor discovery for the free camera (select / jump / orbit).
    /// It only tracks the active character root transforms of the current LiveScene; it never modifies models.
    /// </summary>
    internal static class LiveActors
    {
        private sealed class Slot
        {
            public Transform Root;
            public string Name;
            public Renderer[] Renderers;
        }

        private static LiveSetup _sessionSetup;
        private static int _sessionId;
        private static readonly List<Slot> _slots = new List<Slot>();

        public static int LiveSessionId => _sessionId;
        public static int ActorCount => _slots.Count;

        private static LiveSetup GetLiveSetup()
        {
            LiveSceneManager mgr = SingletonMonoBehaviour<LiveSceneManager>.Instance;
            return mgr == null ? null : mgr.liveSetup;
        }

        public static void Tick()
        {
            try
            {
                LiveSetup ls = GetLiveSetup();
                bool changed = ls != _sessionSetup || (ls == null && _slots.Count > 0);
                if (!changed)
                {
                    return;
                }

                _slots.Clear();
                _sessionSetup = ls;
                _sessionId++;
                if (ls == null)
                {
                    return;
                }

                Transform models = ls.ModelsRoot != null ? ls.ModelsRoot.transform : null;
                if (models == null)
                {
                    return;
                }

                foreach (Transform child in models)
                {
                    if (child == null)
                    {
                        continue;
                    }

                    GameObject go = child.gameObject;
                    if (!go.activeSelf || go.name.StartsWith("Root_", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    SkinnedMeshRenderer[] smrs = child.GetComponentsInChildren<SkinnedMeshRenderer>(false);
                    if (smrs.Length == 0)
                    {
                        continue;
                    }

                    _slots.Add(new Slot
                    {
                        Root = child,
                        Name = go.name,
                        Renderers = child.GetComponentsInChildren<Renderer>(false)
                    });
                }

                var names = new List<string>();
                foreach (Slot s in _slots)
                {
                    names.Add(s.Name);
                }

                Plugin.Log.LogInfo($"[Actors] live session #{_sessionId}: actors={_slots.Count} [{string.Join(", ", names)}]");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[Actors] Tick failed: " + e);
            }
        }

        public static Transform GetActor(int index)
        {
            return index >= 0 && index < _slots.Count ? _slots[index].Root : null;
        }

        public static string GetActorName(int index)
        {
            return index >= 0 && index < _slots.Count ? _slots[index].Name : null;
        }

        public static Vector3 GetActorCenter(int index)
        {
            if (index < 0 || index >= _slots.Count)
            {
                return Vector3.zero;
            }

            Slot slot = _slots[index];
            if (slot.Renderers != null)
            {
                bool any = false;
                Bounds b = new Bounds();
                foreach (Renderer r in slot.Renderers)
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    if (!any)
                    {
                        b = r.bounds;
                        any = true;
                    }
                    else
                    {
                        b.Encapsulate(r.bounds);
                    }
                }

                if (any)
                {
                    return b.center;
                }
            }

            return slot.Root != null ? slot.Root.position + Vector3.up * 1.0f : Vector3.zero;
        }
    }
}
