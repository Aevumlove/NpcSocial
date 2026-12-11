using System;
using System.Reflection;
using ExposureUnnoticed2.Master.Stage;
using ExposureUnnoticed2.ObjectUI.InGame.MessagePanel;
using SFM_custom_mission_v2;
using UnityEngine;
using UnityEngine.InputSystem;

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
        private static MethodInfo beginMethod3;

        private static bool capturing;
        private static bool keyPending;
        private static float keyDownAt;
        private static CameraReturnMode returnMode = CameraReturnMode.None;
        private static string returnTarget = "";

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

        public static bool IsPhotoModeAvailable()
        {
            return GetInstance() != null && beginMethod3 != null && stateField != null;
        }

        public static bool StartCamera(bool freeze, CameraReturnMode mode, string target, out string err)
        {
            err = "";
            if (PlayerData.stage == StageType.None || PlayerData.gameover)
            {
                err = "请先进入游戏场景后再使用拍照";
                return false;
            }
            if (capturing)
            {
                err = "正在拍照模式中";
                return false;
            }

            object inst = GetInstance();
            if (inst != null && beginMethod3 != null && stateField != null)
            {
                string st = stateField.GetValue(inst) as string;
                if (!string.IsNullOrEmpty(st) && st != "idle")
                {
                    err = "拍照模式当前忙碌（" + st + "）";
                    return false;
                }

                if (SocialOverlay.IsOpen) SocialOverlay.Close();

                Vector3 focus = PlayerData.position + new Vector3(0f, 1.15f, 0f);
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
                    returnMode = mode;
                    returnTarget = target ?? "";
                    Notify(freeze ? "进入相册拍照（时停）· 确认后自动存入相册并 AI 识图" : "进入相册拍照 · 确认后自动存入相册并 AI 识图");
                    return true;
                }
            }

            // Fallback cleanly to instant capture if PhotoMode plugin is unavailable
            string relPath, meta, snapErr;
            bool isNsfw;
            if (!PhotoService.CaptureSnapshot(out relPath, out meta, out isNsfw, out snapErr))
            {
                err = snapErr;
                return false;
            }

            SocialPhoto photo = BuildPhotoRecord(relPath, meta, isNsfw, 16f / 9f);
            SocialStore.AddPhoto(photo);
            NpcPresenceManager.NotifyPhotoTakenForDare(photo);
            ChatService.AnalyzeAlbumPhotoAsync(photo, delegate { SocialOverlay.RefreshIfOpen(); });
            ApplyReturnAction(mode, target ?? "", photo);
            return true;
        }

        public static void Tick(float dt)
        {
            if (PlayerData.stage == StageType.None || PlayerData.gameover)
            {
                capturing = false;
                keyPending = false;
                return;
            }

            if (capturing)
            {
                object inst = GetInstance();
                if (inst == null || stateField == null)
                {
                    capturing = false;
                    return;
                }

                string st = stateField.GetValue(inst) as string;
                if (st == "confirmed")
                {
                    stateField.SetValue(inst, "idle");
                    capturing = false;

                    Vector3 pos = posField != null ? (Vector3)posField.GetValue(inst) : PlayerData.position;
                    Quaternion rot = rotField != null ? (Quaternion)rotField.GetValue(inst) : Quaternion.identity;
                    float fov = fovField != null ? (float)fovField.GetValue(inst) : 60f;
                    float aspect = aspectField != null ? (float)aspectField.GetValue(inst) : (16f / 9f);

                    string relPath, meta, err;
                    bool isNsfw;
                    float finalAspect;
                    if (PhotoService.CaptureFromPose(pos, rot, fov, aspect, out relPath, out meta, out isNsfw, out finalAspect, out err))
                    {
                        SocialPhoto photo = BuildPhotoRecord(relPath, meta, isNsfw, finalAspect);
                        SocialStore.AddPhoto(photo);
                        NpcPresenceManager.NotifyPhotoTakenForDare(photo);
                        Notify("照片已存入相册，正在 AI 识图...");
                        ChatService.AnalyzeAlbumPhotoAsync(photo, delegate { SocialOverlay.RefreshIfOpen(); });
                        ApplyReturnAction(returnMode, returnTarget, photo);
                    }
                    else
                    {
                        Notify(string.IsNullOrEmpty(err) ? "拍照保存失败" : err);
                        ReopenOnCancelIfNeeded();
                    }
                    returnMode = CameraReturnMode.None;
                    returnTarget = "";
                }
                else if (st != "active")
                {
                    stateField.SetValue(inst, "idle");
                    capturing = false;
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

        private static SocialPhoto BuildPhotoRecord(string relPath, string meta, bool isNsfw, float aspect)
        {
            string compId = "";
            string compName = "";
            string cleanMeta = meta ?? "";
            try
            {
                if (NpcPresenceManager.IsActive && NpcPresenceManager.ActiveContact != null && NpcPresenceManager.DistanceSqToPlayer() < 144f)
                {
                    compId = NpcPresenceManager.ActiveContact.Id ?? "";
                    compName = NpcPresenceManager.ActiveContact.Name ?? "";
                    if (!string.IsNullOrEmpty(compName) && !cleanMeta.Contains("同框"))
                    {
                        cleanMeta = cleanMeta + "（与" + compName + "同框合照）";
                    }
                }
            }
            catch
            {
            }

            return new SocialPhoto
            {
                Id = "photo_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                ImagePath = relPath,
                StageDisplay = StageNames.Display(PlayerData.stage.ToString()),
                Daytime = PlayerData.isdaytime,
                IsNsfw = isNsfw,
                Aspect = aspect,
                Unix = SocialStore.NowUnix(),
                SceneMeta = cleanMeta,
                AiDescription = "",
                AiAnalyzed = false,
                AiStatus = ChatService.IsVisionEnabled() ? "AI 识图中..." : "未开启识图",
                CompanionId = compId,
                CompanionName = compName
            };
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
