using System;
using ExposureUnnoticed2.Master.Stage;
using HarmonyLib;
using SFM_custom_mission_v2;
using SFM_custom_mission_v2.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NpcSocial
{
    [HarmonyPatch(typeof(PluginGUI), "Update")]
    public static class TickPatch
    {
        private static float saveTimer;

        [HarmonyPostfix]
        public static void Postfix()
        {
            Action act;
            while (SocialRuntime.MainThread.TryDequeue(out act))
            {
                try
                {
                    act();
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("NpcSocial: main-thread action failed: " + e.Message);
                }
            }

            SocialOverlay.Tick();

            float dt = Time.unscaledDeltaTime;
            if (dt < 0f) dt = 0f;
            if (dt > 0.25f) dt = 0.25f;

            try
            {
                if (PlayerData.stage != StageType.None && !PlayerData.gameover && !SocialOverlay.IsTyping() && !PhotoCameraDirector.IsCapturing)
                {
                    if (WasToggleKeyPressed())
                    {
                        SocialOverlay.Toggle();
                    }
                }
            }
            catch
            {
            }

            NpcPresenceManager.Tick(dt);
            NpcBeaconHud.Tick();
            AmbientDirector.Tick(dt);
            WitnessPaparazziDirector.Tick(dt);
            PhotoCameraDirector.Tick(dt);

            saveTimer += dt;
            if (saveTimer >= 10f)
            {
                saveTimer = 0f;
                SocialStore.SaveIfDirty();
            }
        }

        private static bool WasToggleKeyPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || Plugin.ToggleKey == null) return false;
            string raw = Plugin.ToggleKey.Value;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            Key key;
            if (!Enum.TryParse<Key>(raw.Trim(), true, out key)) return false;
            return kb[key].wasPressedThisFrame;
        }
    }
}
