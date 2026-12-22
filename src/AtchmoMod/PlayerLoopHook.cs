using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace AtchmoMod
{
    /// <summary>
    /// Injects a callback at the end of the PlayerLoop "Update" phase. This runs every frame even when
    /// MonoBehaviours created earlier have been destroyed by the game's scene reload.
    /// </summary>
    internal static class PlayerLoopHook
    {
        private struct AtchmoModUpdate
        {
        }

        private static Action _callback;
        private static bool _installed;

        public static void Install(Action callback)
        {
            _callback = callback;
            if (_installed)
            {
                return;
            }

            try
            {
                PlayerLoopSystem root = PlayerLoop.GetCurrentPlayerLoop();
                var top = new List<PlayerLoopSystem>(root.subSystemList ?? new PlayerLoopSystem[0]);
                bool inserted = false;

                for (int i = 0; i < top.Count; i++)
                {
                    if (top[i].type != typeof(Update))
                    {
                        continue;
                    }

                    var sub = new List<PlayerLoopSystem>(top[i].subSystemList ?? new PlayerLoopSystem[0]);
                    bool already = false;
                    foreach (PlayerLoopSystem s in sub)
                    {
                        if (s.type == typeof(AtchmoModUpdate))
                        {
                            already = true;
                        }
                    }

                    if (!already)
                    {
                        sub.Add(new PlayerLoopSystem { type = typeof(AtchmoModUpdate), updateDelegate = Invoke });
                    }

                    PlayerLoopSystem update = top[i];
                    update.subSystemList = sub.ToArray();
                    top[i] = update;
                    inserted = true;
                    break;
                }

                if (!inserted)
                {
                    top.Add(new PlayerLoopSystem { type = typeof(AtchmoModUpdate), updateDelegate = Invoke });
                }

                root.subSystemList = top.ToArray();
                PlayerLoop.SetPlayerLoop(root);
                _installed = true;
                Plugin.Log.LogInfo("[Loop] PlayerLoop tick installed.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[Loop] could not install PlayerLoop tick: " + e);
            }
        }

        private static void Invoke()
        {
            Action cb = _callback;
            if (cb != null)
            {
                cb();
            }
        }
    }
}
