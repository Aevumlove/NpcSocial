using System;
using System.Reflection;
using ExposureUnnoticed2.Master.Stage;
using ExposureUnnoticed2.Object3D.Player.Scripts;
using ExposureUnnoticed2.ObjectUI.InGame.MessagePanel;
using SFM_custom_mission_v2;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NpcSocial
{
    public enum CameraReturnMode
    {
        None,
        OpenAlbumDetail,
        AttachFeed,
        SendToContact
    }

    public static class PhotoCameraDirector
    {
        private static bool bridgeChecked;
        private static Type pmType;
        private static FieldInfo instField;
        private static PropertyInfo instProp;
        private static FieldInfo stateField;
        private static FieldInfo posField;
        private static FieldInfo rotField;
        private static FieldInfo fovField;
        private static FieldInfo aspectField;
        private static FieldInfo heldBonesField;
        private static MethodInfo beginMethod3;

        private static bool capturing;
        private static bool capturingFrozen;
        private static bool keyPending;
        private static float keyDownAt;
        private static CameraReturnMode returnMode = CameraReturnMode.None;
        private static string returnTarget = "";

        private static GameObject flashRoot;
        private static Image flashImg;
        private static float flashTimer;
        private const float FlashDuration = 0.24f;

        public static bool IsCapturing
        {
            get { return capturing; }
        }

        private static void EnsureBridge()
        {
            if (bridgeChecked) return;
            bridgeChecked = true;
            try
            {
                Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < asms.Length; i++)
                {
                    Type t = asms[i].GetType("PhotoMode.PhotoModeBehaviour", false);
                    if (t != null)
                    {
                        pmType = t;
                        break;
                    }
                }
                if (pmType == null) return;

                BindingFlags statFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                BindingFlags instFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                instField = pmType.GetField("Instance", statFlags);
                instProp = pmType.GetProperty("Instance", statFlags);
                stateField = pmType.GetField("State", instFlags);
                posField = pmType.GetField("ResultPos", instFlags);
                rotField = pmType.GetField("ResultRot", instFlags);
                fovField = pmType.GetField("ResultFov", instFlags);
                aspectField = pmType.GetField("ResultAspect", instFlags);
                heldBonesField = pmType.GetField("heldBones", instFlags);
                beginMethod3 = pmType.GetMethod("Begin", instFlags, null, new Type[] { typeof(Vector3), typeof(float), typeof(bool) }, null);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial PhotoMode bridge init warning: " + e.Message);
            }
        }

        private static object GetInstance()
        {
            EnsureBridge();
            if (pmType == null) return null;
            try
            {
                if (instField != null) return instField.GetValue(null);
                if (instProp != null) return instProp.GetValue(null, null);
            }
            catch
            {
            }
            return null;
        }

        private static void TryDisablePlayerLookAt()
        {
            try
            {
                PlayerController pc = PlayerController.Instance;
                if (pc != null && pc.Pca != null && pc.Pca.LookAtController != null)
                {
                    pc.Pca.LookAtController.DisableAll();
                }
            }
            catch
            {
            }
        }

        private static void TryClearPhotoModeHeldBones(object inst)
        {
            try
            {
                if (inst == null || heldBonesField == null) return;
                object listObj = heldBonesField.GetValue(inst);
                if (listObj == null) return;
                MethodInfo clearM = listObj.GetType().GetMethod("Clear");
                if (clearM != null)
                {
                    clearM.Invoke(listObj, null);
                }
            }
            catch
            {
            }
        }

        public static bool IsPhotoModeAvailable()
        {
            return GetInstance() != null && beginMethod3 != null && stateField != null;
        }

        public static bool StartCamera(bool freeze, CameraReturnMode mode, string target, out string err)
        {
            err = "";
            if (!PhotoService.IsInPlayableScene() || PlayerData.gameover)
            {
                err = L.T("请先进入游戏场景后再使用拍照", "Enter a playable scene before using the camera");
                return false;
            }
            if (capturing)
            {
                err = L.T("正在拍照模式中", "Camera mode is already active");
                return false;
            }

            PhotoService.EnsureGameCameraReference();

            object inst = GetInstance();
            if (inst != null && beginMethod3 != null && stateField != null)
            {
                string st = stateField.GetValue(inst) as string;
                if (!string.IsNullOrEmpty(st) && st != "idle")
                {
                    err = L.T("拍照模式当前忙碌（" + st + "）", "Camera mode busy (" + st + ")");
                    return false;
                }

                if (SocialOverlay.IsOpen) SocialOverlay.Close();

                Vector3 basePos = PlayerData.position;
                try
                {
                    PlayerController pc = PlayerController.Instance;
                    if (pc != null) basePos = pc.transform.position;
                }
                catch
                {
                }
                Vector3 focus = basePos + new Vector3(0f, 1.10f, 0f);
                TryDisablePlayerLookAt();
                bool started = false;
                try
                {
                    object okObj = beginMethod3.Invoke(inst, new object[] { focus, 60f, freeze });
                    started = okObj is bool && (bool)okObj;
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("NpcSocial PhotoMode.Begin failed: " + e.Message);
                    started = false;
                }

                if (started)
                {
                    capturing = true;
                    capturingFrozen = freeze;
                    if (!freeze)
                    {
                        TryClearPhotoModeHeldBones(inst);
                    }
                    TryDisablePlayerLookAt();
                    returnMode = mode;
                    returnTarget = target ?? "";
                    Notify(freeze
                        ? L.T("进入相册拍照（时停）· 确认后自动存入相册并 AI 识图", "Album Camera (Frozen) · Confirm to save & run AI vision")
                        : L.T("进入相册拍照 · 确认后自动存入相册并 AI 识图", "Album Camera · Confirm to save & run AI vision"));
                    return true;
                }
            }

            // Fallback cleanly to instant capture if PhotoMode plugin is unavailable
            PhotoCaptureResult capRes;
            string snapErr;
            if (!PhotoService.CaptureSnapshotEx(out capRes, out snapErr) || capRes == null)
            {
                err = snapErr;
                return false;
            }

            TriggerShutterFlash();
            SocialPhoto photo = BuildPhotoRecord(capRes);
            SocialStore.AddPhoto(photo);
            NpcPresenceManager.NotifyPhotoTakenForDare(photo);
            ChatService.AnalyzeAlbumPhotoAsync(photo, delegate { SocialOverlay.RefreshIfOpen(); });
            ApplyReturnAction(mode, target ?? "", photo);
            return true;
        }

        public static void Tick(float dt)
        {
            TickShutterFlash(dt);
            if (!PhotoService.IsInPlayableScene() || PlayerData.gameover)
            {
                capturing = false;
                capturingFrozen = false;
                keyPending = false;
                return;
            }

            if (capturing)
            {
                object inst = GetInstance();
                if (inst == null || stateField == null)
                {
                    capturing = false;
                    capturingFrozen = false;
                    return;
                }

                string st = stateField.GetValue(inst) as string;
                if (st == "confirmed")
                {
                    stateField.SetValue(inst, "idle");
                    capturing = false;
                    capturingFrozen = false;

                    Vector3 pos = posField != null ? (Vector3)posField.GetValue(inst) : PlayerData.position;
                    Quaternion rot = rotField != null ? (Quaternion)rotField.GetValue(inst) : Quaternion.identity;
                    float fov = fovField != null ? (float)fovField.GetValue(inst) : 60f;
                    float aspect = aspectField != null ? (float)aspectField.GetValue(inst) : (16f / 9f);

                    PhotoCaptureResult capRes;
                    string err;
                    if (PhotoService.CaptureFromPoseEx(pos, rot, fov, aspect, out capRes, out err) && capRes != null)
                    {
                        TriggerShutterFlash();
                        SocialPhoto photo = BuildPhotoRecord(capRes);
                        SocialStore.AddPhoto(photo);
                        NpcPresenceManager.NotifyPhotoTakenForDare(photo);
                        Notify(L.T("照片已存入相册，正在 AI 识图...", "Photo saved to Album, running AI vision..."));
                        ChatService.AnalyzeAlbumPhotoAsync(photo, delegate { SocialOverlay.RefreshIfOpen(); });
                        ApplyReturnAction(returnMode, returnTarget, photo);
                    }
                    else
                    {
                        Notify(string.IsNullOrEmpty(err) ? L.T("拍照保存失败", "Failed to save photo") : err);
                        ReopenOnCancelIfNeeded();
                    }
                    returnMode = CameraReturnMode.None;
                    returnTarget = "";
                }
                else if (st == "active")
                {
                    TryDisablePlayerLookAt();
                }
                else
                {
                    stateField.SetValue(inst, "idle");
                    capturing = false;
                    capturingFrozen = false;
                    ReopenOnCancelIfNeeded();
                    returnMode = CameraReturnMode.None;
                    returnTarget = "";
                }
                return;
            }

            if (SocialOverlay.IsOpen || SocialOverlay.IsTyping())
            {
                keyPending = false;
                return;
            }

            Key key;
            if (!TryGetCameraKey(out key)) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            var kc = kb[key];
            if (!keyPending && kc.wasPressedThisFrame)
            {
                if (IsPhotoModeAvailable())
                {
                    object inst = GetInstance();
                    string st = stateField.GetValue(inst) as string;
                    if (st == "idle")
                    {
                        keyPending = true;
                        keyDownAt = Time.unscaledTime;
                    }
                }
                else
                {
                    string unused;
                    StartCamera(false, CameraReturnMode.None, "", out unused);
                }
            }
            else if (keyPending)
            {
                bool heldLong = kc.isPressed && (Time.unscaledTime - keyDownAt >= 0.35f);
                bool released = !kc.isPressed;
                if (heldLong || released)
                {
                    keyPending = false;
                    string unused;
                    StartCamera(heldLong, CameraReturnMode.None, "", out unused);
                }
            }
        }

        private static SocialPhoto BuildPhotoRecord(PhotoCaptureResult capRes)
        {
            string compId = "";
            string compName = "";
            string cleanMeta = capRes.Desc ?? "";
            try
            {
                if (NpcPresenceManager.IsActive && NpcPresenceManager.ActiveContact != null && NpcPresenceManager.DistanceSqToPlayer() < 144f)
                {
                    compId = NpcPresenceManager.ActiveContact.Id ?? "";
                    compName = NpcPresenceManager.ActiveContact.Name ?? "";
                    if (!string.IsNullOrEmpty(compName) && !cleanMeta.Contains("同框") && cleanMeta.IndexOf("co-photo", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        cleanMeta = cleanMeta + L.T("（与" + compName + "同框合照）", " (co-photo with " + compName + ")");
                    }
                }
            }
            catch
            {
            }

            string stageDisp;
            try
            {
                stageDisp = (PlayerData.stage == StageType.None && PlayerController.Instance != null)
                    ? L.T("公寓", "Apartment")
                    : StageNames.Display(PlayerData.stage.ToString());
            }
            catch
            {
                stageDisp = L.T("公寓", "Apartment");
            }

            return new SocialPhoto
            {
                Id = "photo_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                ImagePath = capRes.RelPath,
                StageDisplay = stageDisp,
                Daytime = PlayerData.isdaytime,
                IsNsfw = capRes.IsNsfw,
                Aspect = capRes.FinalAspect,
                Unix = SocialStore.NowUnix(),
                SceneMeta = cleanMeta,
                AiDescription = "",
                AiAnalyzed = false,
                AiStatus = ChatService.IsVisionEnabled() ? L.T("AI 识图中...", "AI analyzing...") : L.T("未开启识图", "Vision off"),
                CompanionId = compId,
                CompanionName = compName,
                PlayerInFrame = capRes.PlayerInFrame,
                FaceVisible = capRes.FaceVisible,
                FaceU = capRes.FaceU,
                FaceV = capRes.FaceV,
                FaceRadius = capRes.FaceRadius
            };
        }

        private static void TriggerShutterFlash()
        {
            if (Plugin.EnableShutterFlash != null && !Plugin.EnableShutterFlash.Value) return;
            try
            {
                if (flashRoot == null)
                {
                    flashRoot = new GameObject("NpcSocialShutterFlash");
                    UnityEngine.Object.DontDestroyOnLoad(flashRoot);

                    Canvas canvas = flashRoot.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 5900;

                    GameObject imgGo = new GameObject("FlashPanel");
                    RectTransform rt = imgGo.AddComponent<RectTransform>();
                    rt.SetParent(flashRoot.transform, false);
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;

                    flashImg = imgGo.AddComponent<Image>();
                    flashImg.color = new Color(1f, 1f, 1f, 0.85f);
                    flashImg.raycastTarget = false;
                }
                if (flashImg != null)
                {
                    flashImg.color = new Color(1f, 1f, 1f, 0.85f);
                }
                flashTimer = FlashDuration;
                flashRoot.SetActive(true);
            }
            catch
            {
            }
        }

        private static void TickShutterFlash(float dt)
        {
            if (flashTimer <= 0f || flashRoot == null || flashImg == null) return;
            flashTimer = Math.Max(0f, flashTimer - dt);
            float t = flashTimer / FlashDuration;
            flashImg.color = new Color(1f, 1f, 1f, 0.85f * t * t);
            if (flashTimer <= 0f)
            {
                flashRoot.SetActive(false);
            }
        }

        private static void ApplyReturnAction(CameraReturnMode mode, string target, SocialPhoto photo)
        {
            if (photo == null) return;
            if (mode == CameraReturnMode.OpenAlbumDetail)
            {
                SocialOverlay.OpenToAlbum(photo.Id);
            }
            else if (mode == CameraReturnMode.AttachFeed)
            {
                SocialOverlay.OpenFeedWithPhoto(target, photo);
            }
            else if (mode == CameraReturnMode.SendToContact)
            {
                SocialOverlay.OpenToContact(target);
                NpcContact npc = SocialStore.ContactById(target);
                if (npc != null)
                {
                    ChatService.SendAlbumPhoto(npc, photo, NpcPresenceManager.IsArrivedFor(npc.Id), SocialOverlay.RefreshIfOpen);
                }
            }
        }

        private static void ReopenOnCancelIfNeeded()
        {
            if (returnMode == CameraReturnMode.OpenAlbumDetail)
            {
                SocialOverlay.OpenToAlbum(null);
            }
            else if (returnMode == CameraReturnMode.AttachFeed)
            {
                SocialOverlay.OpenFeedWithPhoto(returnTarget, null);
            }
            else if (returnMode == CameraReturnMode.SendToContact)
            {
                SocialOverlay.OpenToContact(returnTarget);
            }
        }

        private static bool TryGetCameraKey(out Key key)
        {
            key = Key.P;
            if (Plugin.CameraKey == null || string.IsNullOrWhiteSpace(Plugin.CameraKey.Value)) return false;
            return Enum.TryParse<Key>(Plugin.CameraKey.Value.Trim(), true, out key);
        }

        private static void Notify(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            try
            {
                MessagePanelView.AddMessage(msg, MessagePanelView.MessageType.Log);
            }
            catch
            {
            }
        }
    }
}
