using System;
using SFM_custom_mission_v2.UI;
using UnityEngine;
using UnityEngine.Events;

namespace NpcSocial
{
    public class SocialApp : App
    {
        public override Window InitializeWindow()
        {
            return null;
        }

        public override GameObject CreateButton(GameObject parent, float size)
        {
            Color background = new Color(0.20f, 0.62f, 0.78f);
            UnityAction action = SafeAction(SocialOverlay.Open);
            try
            {
                return PluginGUI.CreateButton(
                    parent,
                    "NpcSocialMainMenuButton",
                    size,
                    0.2f,
                    background,
                    Color.white,
                    Textures.Get("messenger_icon"),
                    action,
                    size * 0.3f);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: icon load failed, using blank icon: " + e.Message);
                return PluginGUI.CreateButton(
                    parent,
                    "NpcSocialMainMenuButton",
                    size,
                    0.2f,
                    background,
                    Color.white,
                    (Sprite)null,
                    action,
                    size * 0.3f);
            }
        }

        private static UnityAction SafeAction(Action action)
        {
            try
            {
                return UnityActionFactory.From(action);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: UnityAction conversion failed: " + e.Message);
                return null;
            }
        }
    }
}
