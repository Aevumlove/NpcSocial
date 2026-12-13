using System;
using ExposureUnnoticed2.ObjectUI.InGameMenu;
using ExposureUnnoticed2.Scripts.Base;
using UnityEngine;
using UnityEngine.UI;

namespace NpcSocial
{
    public static class SocialOverlay
    {
        private static GameObject root;
        private static SocialOverlayView view;
        internal static CursorLockMode SavedLock;
        internal static bool SavedVisible;
        private static bool closedInGameMenuOnOpen;
        internal static float SuppressGameInputUntil;

        public static bool IsOpen
        {
            get { return root != null; }
        }

        public static bool ShouldSuppressGameInput
        {
            get { return IsOpen || Time.unscaledTime < SuppressGameInputUntil; }
        }

        public static bool IsViewingContact(string contactId)
        {
            if (view == null || !IsOpen) return false;
            return view.IsViewingContact(contactId);
        }

        public static bool IsViewingRoom(string roomId)
        {
            if (view == null || !IsOpen) return false;
            return view.IsViewingRoom(roomId);
        }

        public static bool IsTyping()
        {
            if (view == null || !IsOpen) return false;
            return view.IsInputFocused();
        }

        public static void ShowToast(string message)
        {
            if (view != null && IsOpen)
            {
                view.ShowToast(message);
            }
        }

        public static void Tick()
        {
            if (view != null) view.Tick();
        }

        public static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public static void Open()
        {
            OpenToContact(null);
        }

        public static void OpenToContact(string contactId)
        {
            if (!EnsureOpen()) return;
            if (view != null && !string.IsNullOrEmpty(contactId))
            {
                view.OpenChatByContactId(contactId);
            }
        }

        public static void OpenToAlbum(string photoId)
        {
            if (!EnsureOpen()) return;
            if (view != null)
            {
                view.OpenAlbum(photoId);
            }
        }

        public static void OpenFeedWithPhoto(string channel, SocialPhoto photo)
        {
            if (!EnsureOpen()) return;
            if (view != null)
            {
                view.OpenFeedWithPhoto(channel, photo);
            }
        }

        private static bool EnsureOpen()
        {
            if (root != null) return true;

            try
            {
                SavedLock = Cursor.lockState;
                SavedVisible = Cursor.visible;

                bool menuWasOpen = false;
                InGameMenuView menu = InGameMenuView.Instance;
                if (menu != null)
                {
                    try { menuWasOpen = menu.currentState == InGameMenuView.State.Show; } catch { }
                    try { menu.MenuClose(); }
                    catch (Exception menuError) { Plugin.Log.LogWarning("NpcSocial: menu close failed: " + menuError.Message); }
                }
                closedInGameMenuOnOpen = menuWasOpen;

                root = new GameObject("NpcSocialOverlay");
                UnityEngine.Object.DontDestroyOnLoad(root);

                Canvas canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 5100;

                CanvasScaler scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                root.AddComponent<GraphicRaycaster>();

                view = new SocialOverlayView(root);
                view.Begin(null);

                try { CursorController.SetVisible(true); } catch { }
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;

                InputPatchExtras.EnsureDeferredManagedPatches();
                Plugin.Log.LogInfo("NpcSocial: overlay opened");
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: overlay open failed: " + e.Message);
                Close();
                return false;
            }
        }

        public static void RefreshIfOpen()
        {
            if (view != null && IsOpen)
            {
                view.RefreshAll();
            }
        }

        public static void Close()
        {
            SuppressGameInputUntil = Time.unscaledTime + 0.18f;
            if (view != null)
            {
                try { view.Dispose(); }
                catch (Exception e) { Plugin.Log.LogWarning("NpcSocial: overlay dispose failed: " + e.Message); }
                view = null;
            }
            if (root == null) return;
            GameObject old = root;
            root = null;
            UnityEngine.Object.Destroy(old);

            bool menuShowing = false;
            try
            {
                InGameMenuView menu = InGameMenuView.Instance;
                menuShowing = menu != null && menu.currentState == InGameMenuView.State.Show;
            }
            catch
            {
            }

            if (!menuShowing)
            {
                if (!closedInGameMenuOnOpen && SavedVisible)
                {
                    try { CursorController.SetVisible(true); } catch { }
                    Cursor.visible = true;
                    Cursor.lockState = SavedLock;
                }
                else
                {
                    try { CursorController.SetVisible(false); } catch { }
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
            closedInGameMenuOnOpen = false;

            Plugin.Log.LogInfo("NpcSocial: overlay closed");
        }
    }
}
