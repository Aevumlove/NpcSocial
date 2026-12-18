using System;
using ExposureUnnoticed2.Master.Stage;
using SFM_custom_mission_v2;
using SFM_custom_mission_v2.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NpcSocial
{
    public static class NpcBeaconHud
    {
        private static GameObject root;
        private static GameObject beaconPanel;
        private static Image beaconBorderImg;
        private static TextMeshProUGUI beaconText;
        private static GameObject bannerPanel;
        private static Image bannerBorderImg;
        private static TextMeshProUGUI bannerText;

        private static void EnsureCreated()
        {
            if (root != null) return;

            try
            {
                if (UiKit.Font == null)
                {
                    try
                    {
                        UiKit.Font = PluginFonts.Sans;
                        if (UiKit.Font == null) UiKit.Font = TMP_Settings.defaultFontAsset;
                    }
                    catch
                    {
                    }
                }

                root = new GameObject("NpcSocialBeaconHud");
                UnityEngine.Object.DontDestroyOnLoad(root);

                Canvas canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 4000;

                CanvasScaler scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                // Compact floating head nameplate / edge direction indicator
                beaconPanel = UiKit.CardPanel(root.transform, "NpcBeaconPill", new Color(0.06f, 0.05f, 0.09f, 0.46f), UiKit.Pink, 1.0f);
                beaconBorderImg = beaconPanel.GetComponent<Image>();
                if (beaconBorderImg != null) beaconBorderImg.raycastTarget = false;
                beaconText = UiKit.Text(beaconPanel.transform, "", 12f, UiKit.Ink, TextAlignmentOptions.Center);
                beaconText.raycastTarget = false;
                UiKit.Stretch(beaconText.gameObject, 6f, 1f, 6f, 1f);

                // Minimal top-right corner status chip
                bannerPanel = UiKit.CardPanel(root.transform, "NpcBanner", new Color(0.06f, 0.05f, 0.09f, 0.50f), UiKit.Purple, 1.0f);
                bannerBorderImg = bannerPanel.GetComponent<Image>();
                if (bannerBorderImg != null) bannerBorderImg.raycastTarget = false;
                UiKit.Anchor(bannerPanel, new Vector2(0.70f, 0.946f), new Vector2(0.988f, 0.982f), Vector2.zero, Vector2.zero);
                bannerText = UiKit.Text(bannerPanel.transform, "", 12.5f, UiKit.Ink, TextAlignmentOptions.Center);
                bannerText.raycastTarget = false;
                UiKit.Stretch(bannerText.gameObject, 8f, 1f, 8f, 1f);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: NpcBeaconHud init failed: " + e.Message);
                Cleanup();
            }
        }

        private static Camera FindActiveCamera()
        {
            Camera cam = null;
            try { cam = Camera.main; } catch { cam = null; }
            if (cam != null && cam.enabled && cam.gameObject.activeInHierarchy) return cam;

            try { cam = Camera.current; } catch { cam = null; }
            if (cam != null && cam.enabled && cam.gameObject.activeInHierarchy) return cam;
            return null;
        }

        public static void Tick()
        {
            bool shouldShow = false;
            try
            {
                shouldShow = (Plugin.ShowNpcHud == null || Plugin.ShowNpcHud.Value)
                    && NpcPresenceManager.IsActive
                    && NpcPresenceManager.Phase != VisitPhase.Intimate
                    && !SocialOverlay.IsOpen
                    && !PhotoCameraDirector.IsCapturing
                    && !PlayerData.gameover
                    && !PlayerData.anysex
                    && !PlayerData.sexmode
                    && PlayerData.stage != StageType.None;
            }
            catch
            {
                shouldShow = false;
            }

            if (!shouldShow)
            {
                if (root != null && root.activeSelf) root.SetActive(false);
                return;
            }

            Vector3 npcPos;
            if (!NpcPresenceManager.TryGetActiveNpcPos(out npcPos))
            {
                if (root != null && root.activeSelf) root.SetActive(false);
                return;
            }

            EnsureCreated();
            if (root == null) return;
            if (!root.activeSelf) root.SetActive(true);

            NpcContact contact = NpcPresenceManager.ActiveContact;
            string npcName = contact != null ? contact.Name : "NPC";
            VisitPhase phase = NpcPresenceManager.Phase;

            float distM;
            string dirHint;
            if (!NpcPresenceManager.TryGetActiveDistanceAndDir(out distM, out dirHint))
            {
                distM = 0f;
                dirHint = L.T("附近", "Nearby");
            }
            int distInt = (int)Math.Round(distM);

            bool arrivedOrFollow = phase == VisitPhase.Arrived || phase == VisitPhase.Following;
            bool isLookout = phase == VisitPhase.Lookout;
            Color accent = arrivedOrFollow ? UiKit.Ok
                : (isLookout ? UiKit.Purple : (phase == VisitPhase.Walking ? UiKit.Pink : UiKit.Line));
            Color softAccent = new Color(accent.r, accent.g, accent.b, 0.50f);
            if (beaconBorderImg != null) beaconBorderImg.color = softAccent;
            if (bannerBorderImg != null) bannerBorderImg.color = softAccent;

            bool hasActiveDare = !string.IsNullOrEmpty(NpcPresenceManager.ActiveDareType);
            bool needCornerBanner = phase == VisitPhase.Walking || phase == VisitPhase.Lookout || hasActiveDare || distM >= 8.0f;
            if (bannerPanel != null)
            {
                bannerPanel.SetActive(needCornerBanner);
            }

            if (needCornerBanner && bannerText != null)
            {
                string line;
                if (hasActiveDare)
                {
                    string progStr = NpcPresenceManager.ActiveDareType == "expose_hold"
                        ? (Math.Round(NpcPresenceManager.DareProgress, 1) + "/" + Math.Round(NpcPresenceManager.DareGoal, 0) + "s")
                        : (NpcPresenceManager.ActiveDareType == "walk_spot"
                            ? (Math.Round(NpcPresenceManager.DareProgress) + "/" + Math.Round(NpcPresenceManager.DareGoal) + "m")
                            : L.T("待拍照", "Take Photo"));
                    line = "<color=#ffcf8a>★ " + UiKit.Escape(NpcPresenceManager.ActiveDareDesc) + " (" + progStr + ")</color>";
                }
                else if (phase == VisitPhase.Lookout)
                {
                    string lkTxt = string.IsNullOrEmpty(NpcPresenceManager.LookoutStatusText)
                        ? L.T("四周安全", "All Clear")
                        : NpcPresenceManager.LookoutStatusText;
                    line = "<color=#a06bff>◉ " + L.T("望风中", "Lookout") + "</color> · " + UiKit.Escape(lkTxt);
                }
                else if (phase == VisitPhase.Walking)
                {
                    line = "<color=#ff5fa2>" + UiKit.Escape(npcName) + "</color> " + L.T("赶来中", "Walking") + " · " + distInt + "m (" + dirHint + ")";
                }
                else if (phase == VisitPhase.Leaving)
                {
                    line = UiKit.Escape(npcName) + L.T(" 离开中", " Leaving");
                }
                else
                {
                    line = "<color=#54d18b>" + UiKit.Escape(npcName) + "</color> · " + L.T("约 ", "~") + distInt + "m (" + dirHint + ")";
                }
                bannerText.text = line;
            }

            Camera cam = FindActiveCamera();
            if (beaconPanel != null && beaconText != null)
            {
                if (cam == null)
                {
                    beaconPanel.SetActive(false);
                    return;
                }

                Vector3 worldHead = npcPos + new Vector3(0f, 1.95f, 0f);
                Vector3 vp = cam.WorldToViewportPoint(worldHead);
                bool inFront = vp.z > 0.1f;
                bool inside = inFront && vp.x >= 0.04f && vp.x <= 0.96f && vp.y >= 0.06f && vp.y <= 0.90f;

                if (inside && distM < 4.8f && phase != VisitPhase.Lookout)
                {
                    beaconPanel.SetActive(false);
                    return;
                }

                float nx = vp.x;
                float ny = vp.y;
                if (!inFront)
                {
                    nx = 1f - nx;
                    ny = 1f - ny;
                }
                if (nx < 0.09f) nx = 0.09f;
                if (nx > 0.91f) nx = 0.91f;
                if (ny < 0.08f) ny = 0.08f;
                if (ny > 0.89f) ny = 0.89f;

                beaconPanel.SetActive(true);
                UiKit.Anchor(beaconPanel, new Vector2(nx, ny), new Vector2(nx, ny), new Vector2(-62f, -12f), new Vector2(62f, 12f));

                if (inside)
                {
                    if (phase == VisitPhase.Lookout)
                    {
                        beaconText.text = "<color=#a06bff>◉</color> " + UiKit.Escape(npcName);
                    }
                    else
                    {
                        beaconText.text = UiKit.Escape(npcName) + " " + distInt + "m";
                    }
                }
                else
                {
                    string arrow;
                    if (nx <= 0.12f) arrow = "◀ ";
                    else if (nx >= 0.88f) arrow = "▶ ";
                    else if (!inFront || ny <= 0.10f) arrow = "▼ ";
                    else arrow = "▲ ";

                    beaconText.text = "<color=#ffcf8a>" + arrow + "</color>" + UiKit.Escape(npcName) + " " + distInt + "m";
                }
            }
        }

        public static void Cleanup()
        {
            if (root != null)
            {
                try { UnityEngine.Object.Destroy(root); } catch { }
                root = null;
            }
            beaconPanel = null;
            beaconBorderImg = null;
            beaconText = null;
            bannerPanel = null;
            bannerBorderImg = null;
            bannerText = null;
        }
    }
}
