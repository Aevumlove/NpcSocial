using System;
using System.Reflection;
using ExposureUnnoticed2.Object3D.Camera;
using ExposureUnnoticed2.Object3D.Player.Scripts;
using ExposureUnnoticed2.Scripts.Base;
using HarmonyLib;
using UnityEngine;

namespace NpcSocial
{
    [HarmonyPatch(typeof(CursorController), "SetDisplayMouse")]
    public static class CursorSetDisplayPatch
    {
        [HarmonyPrefix]
        public static void Prefix(ref bool isDisplay)
        {
            if (SocialOverlay.IsOpen)
            {
                isDisplay = true;
            }
        }
    }

    [HarmonyPatch(typeof(BaseCameraController), "OnLateUpdate")]
    public static class CameraLockPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (SocialOverlay.IsOpen)
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(InputResolver), "Resolve")]
    public static class InputBlockPatch
    {
        [HarmonyPostfix]
        public static void Postfix(InputResolver __instance)
        {
            if (!SocialOverlay.ShouldSuppressGameInput) return;
            if (__instance == null || __instance.inputData == null) return;

            InputData d = __instance.inputData;
            d.Move = Vector3.zero;
            d.CameraMove = Vector2.zero;
            d.Jump = false;
            d.LightAttack = false;
            d.Dash = false;
            d.JustCrouch = false;
            d.MoveForwardOneHand = false;
            d.JustOpenClothesA = false;
            d.JustCloseClothesA = false;
            d.JustOpenClothesB = false;
            d.JustCloseClothesB = false;
            d.JustViewChange = false;
            d.JustMove = false;
            d.Interact = false;
            d.JustInteract = false;
            d.JustDrop = false;
            d.JustCancel = false;
            d.JustPee = false;
            d.JustBra = false;
            d.JustPants = false;
            d.JustSystemMenu = false;
            d.HoldCommonRingMenu = false;
            d.HoldSkillRingMenu = false;
            d.JustSlowSkill = false;
            d.JustOnaniNormal = false;
        }
    }

    [HarmonyPatch(typeof(ExposureUnnoticed2.Scripts.Base.InputManager), "IsDownFrame", new Type[] { typeof(ExposureUnnoticed2.Scripts.Base.InputManager.InputType) })]
    public static class InputManagerIsDownFramePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(ref bool __result)
        {
            if (SocialOverlay.ShouldSuppressGameInput && (Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ExposureUnnoticed2.Scripts.Base.InputManager), "IsDown", new Type[] { typeof(ExposureUnnoticed2.Scripts.Base.InputManager.InputType) })]
    public static class InputManagerIsDownPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(ref bool __result)
        {
            if (SocialOverlay.ShouldSuppressGameInput && (Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ExposureUnnoticed2.Scripts.Base.InputManager), "IsUpFrame", new Type[] { typeof(ExposureUnnoticed2.Scripts.Base.InputManager.InputType) })]
    public static class InputManagerIsUpFramePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(ref bool __result)
        {
            if (SocialOverlay.ShouldSuppressGameInput && (Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ExposureUnnoticed2.ObjectUI.InGameMenu.InGameMenuView), "Open")]
    public static class InGameMenuOpenBlockPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (SocialOverlay.ShouldSuppressGameInput && (Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ExposureUnnoticed2.ObjectUI.InventoryPanel.InventoryPanelView), "Open", new Type[] { typeof(Il2CppSystem.Action), typeof(int) })]
    public static class InventoryOpenBlockPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (SocialOverlay.ShouldSuppressGameInput && (Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ExposureUnnoticed2.ObjectUI.MissionMenuPanel.MissionMenuPanelView), "Open", new Type[] { typeof(Il2CppSystem.Action) })]
    public static class MissionMenuOpenBlockPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (SocialOverlay.ShouldSuppressGameInput && (Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(PlayerClothesAction), "OpenClothes", new Type[] { typeof(PlayerStateModel.CoatActionType) })]
    public static class PlayerOpenClothesBlockPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (SocialOverlay.ShouldSuppressGameInput && (Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(PlayerClothesAction), "CloseClothes", new Type[] { typeof(PlayerStateModel.CoatActionType) })]
    public static class PlayerCloseClothesBlockPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (SocialOverlay.ShouldSuppressGameInput && (Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(PlayerClothes), "DropClothes", new Type[] { typeof(UnityEngine.Transform) })]
    public static class PlayerDropClothesBlockPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (SocialOverlay.ShouldSuppressGameInput && (Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(PlayerClothes), "OnChangeClothes", new Type[] { typeof(ChangeEquipmentEvent) })]
    public static class PlayerChangeClothesBlockPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (SocialOverlay.ShouldSuppressGameInput && (Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value))
            {
                return false;
            }
            return true;
        }
    }

    internal static class InputPatchExtras
    {
        private static bool photoModePatched;
        private static bool cmv2Patched;
        private static bool cosplayTakeOffPatched;
        private static bool cosplayHiddenPatched;

        public static void TryPatchManagedThirdParty(Harmony harmony, ref int ok, ref int fail)
        {
            if (harmony == null) return;

            if (!photoModePatched)
            {
                try
                {
                    Type pmType = FindTypeInLoadedAssemblies("PhotoMode.PhotoModeBehaviour");
                    if (pmType != null)
                    {
                        MethodInfo updateMethod = AccessTools.Method(pmType, "Update");
                        MethodInfo prefixMethod = typeof(InputPatchExtras).GetMethod("ManagedVoidBlockPrefix", BindingFlags.Static | BindingFlags.NonPublic);
                        if (updateMethod != null && prefixMethod != null)
                        {
                            harmony.Patch(updateMethod, new HarmonyMethod(prefixMethod), null, null, null, null);
                            photoModePatched = true;
                            ok++;
                        }
                    }
                }
                catch (Exception e)
                {
                    fail++;
                    Plugin.Log.LogWarning("NpcSocial: optional PhotoMode patch skipped: " + e.Message);
                }
            }

            if (!cmv2Patched)
            {
                try
                {
                    Type cmType = FindTypeInLoadedAssemblies("SFM_custom_mission_v2.PluginMono");
                    if (cmType != null)
                    {
                        MethodInfo keyDownMethod = AccessTools.Method(
                            cmType,
                            "KeyDown",
                            new Type[] { typeof(BepInEx.Unity.IL2CPP.UnityEngine.KeyCode) });
                        MethodInfo prefixMethod = typeof(InputPatchExtras).GetMethod("ManagedKeyDownBlockPrefix", BindingFlags.Static | BindingFlags.NonPublic);
                        if (keyDownMethod != null && prefixMethod != null)
                        {
                            harmony.Patch(keyDownMethod, new HarmonyMethod(prefixMethod), null, null, null, null);
                            cmv2Patched = true;
                            ok++;
                        }
                    }
                }
                catch (Exception e)
                {
                    fail++;
                    Plugin.Log.LogWarning("NpcSocial: optional CMv2 KeyDown patch skipped: " + e.Message);
                }
            }

            TryPatchVoidUpdate(harmony, "CosplayAsCoat.TakeOffBehaviour", ref cosplayTakeOffPatched, ref ok, ref fail);
            TryPatchVoidUpdate(harmony, "CosplayAsCoat.HiddenPartsBehaviour", ref cosplayHiddenPatched, ref ok, ref fail);
        }

        private static void TryPatchVoidUpdate(Harmony harmony, string typeFullName, ref bool flag, ref int ok, ref int fail)
        {
            if (flag) return;
            try
            {
                Type t = FindTypeInLoadedAssemblies(typeFullName);
                if (t == null) return;
                MethodInfo m = AccessTools.Method(t, "Update");
                MethodInfo prefixMethod = typeof(InputPatchExtras).GetMethod("ManagedVoidBlockPrefix", BindingFlags.Static | BindingFlags.NonPublic);
                if (m != null && prefixMethod != null)
                {
                    harmony.Patch(m, new HarmonyMethod(prefixMethod), null, null, null, null);
                    flag = true;
                    ok++;
                }
            }
            catch (Exception e)
            {
                fail++;
                Plugin.Log.LogWarning("NpcSocial: optional patch skipped for " + typeFullName + ": " + e.Message);
            }
        }

        public static void EnsureDeferredManagedPatches()
        {
            if (Plugin.HarmonyInstance == null) return;
            if (Plugin.BlockGameShortcuts != null && !Plugin.BlockGameShortcuts.Value) return;
            if (photoModePatched && cosplayTakeOffPatched && cosplayHiddenPatched) return;

            bool prevPhoto = photoModePatched;
            bool prevTakeOff = cosplayTakeOffPatched;
            bool prevHidden = cosplayHiddenPatched;
            int ok = 0;
            int fail = 0;
            TryPatchManagedThirdParty(Plugin.HarmonyInstance, ref ok, ref fail);
            if ((!prevPhoto && photoModePatched) || (!prevTakeOff && cosplayTakeOffPatched) || (!prevHidden && cosplayHiddenPatched))
            {
                Plugin.Log.LogInfo("NpcSocial: deferred third-party patches applied (count=" + ok + ")");
            }
        }

        private static Type FindTypeInLoadedAssemblies(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return null;
            Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < asms.Length; i++)
            {
                try
                {
                    Type t = asms[i].GetType(fullName, false);
                    if (t != null) return t;
                }
                catch
                {
                }
            }
            return null;
        }

        private static bool ManagedVoidBlockPrefix()
        {
            if (SocialOverlay.ShouldSuppressGameInput && (Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value))
            {
                return false;
            }
            return true;
        }

        private static bool IsMouseBepInExKey(BepInEx.Unity.IL2CPP.UnityEngine.KeyCode key)
        {
            return key >= BepInEx.Unity.IL2CPP.UnityEngine.KeyCode.Mouse0
                && key <= BepInEx.Unity.IL2CPP.UnityEngine.KeyCode.Mouse6;
        }

        private static bool ManagedKeyDownBlockPrefix([HarmonyArgument(0)] BepInEx.Unity.IL2CPP.UnityEngine.KeyCode key, ref bool __result)
        {
            if (SocialOverlay.ShouldSuppressGameInput && (Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value) && !IsMouseBepInExKey(key))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }
}
