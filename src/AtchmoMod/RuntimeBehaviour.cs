using System;
using UnityEngine;

namespace AtchmoMod
{
    /// <summary>
    /// Small probe MonoBehaviour used to see whether Unity still delivers Update/LateUpdate/OnGUI to
    /// runtime-created objects (the game loads its reset scene in single mode right after boot, which
    /// stopped messages on BepInEx's own manager object).
    /// </summary>
    internal sealed class RuntimeBehaviour : MonoBehaviour
    {
        public static RuntimeBehaviour Instance;
        public int UpdateCount;
        public int LateUpdateCount;
        public int OnGuiCount;
        public int TickCount;
        public Action OnTick;
        public Action OnDrawGui;
        public Action<float> OnUpdateDelta;

        public static RuntimeBehaviour Create(string name)
        {
            var go = new GameObject(name);
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<RuntimeBehaviour>();
            return Instance;
        }

        private void Update()
        {
            UpdateCount++;
            if (OnUpdateDelta != null)
            {
                OnUpdateDelta(Time.unscaledDeltaTime);
            }

            DesktopMenu.Update();
            VideoMenu.Update();
            UiFixes.Tick();
            VideoSettings.Tick();
            BottomConsole.Update();
            FpsOverlay.Update();
            Hud.Update();
            GameHooks.Sync();
        }

        private void LateUpdate()
        {
            LateUpdateCount++;
            GameHooks.Sync();
            if (OnTick != null)
            {
                TickCount++;
                OnTick();
            }
        }

        private void OnGUI()
        {
            OnGuiCount++;
            if (OnDrawGui != null)
            {
                OnDrawGui();
            }
        }
    }
}
