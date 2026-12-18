using System;
using ExposureUnnoticed2.Master.Clothes;
using ExposureUnnoticed2.Master.Stage;
using ExposureUnnoticed2.Object3D.NPC.Script;
using ExposureUnnoticed2.Object3D.Player.Scripts;
using ExposureUnnoticed2.ObjectUI.InGame.MessagePanel;
using Il2CppSystem.Collections.Generic;
using SFM_custom_mission_v2;
using UnityEngine;

namespace NpcSocial
{
    internal static class ExposureHelper
    {
        public static bool IsCoveredByClosedOuterwear()
        {
            try
            {
                bool hasOuter = PlayerData.clothes == ClothesType.Coat || PlayerData.clothes == ClothesType.Hoodie;
                if (!hasOuter) return false;
                bool closedA = PlayerData.clothesA == PlayerStateModel.ClothesState.CloseA;
                bool closedB = PlayerData.clothesB == PlayerStateModel.ClothesState.CloseB
                    || PlayerData.clothesB == PlayerStateModel.ClothesState.None;
                return closedA && closedB
                    && !PlayerData.isshowingoff
                    && !PlayerData.isecstasy
                    && !PlayerData.isbukkake;
            }
            catch
            {
                return false;
            }
        }

        public static ExposedParts GetEffectiveExposedParts()
        {
            if (IsCoveredByClosedOuterwear()) return ExposedParts.None;
            try
            {
                ExposedParts raw = PlayerData.exposed;
                if (!PlayerData.iscrouch)
                {
                    // SFM_custom_mission_v2 always sets HipCrouch when skirt/no-casual is worn even while standing
                    raw = (ExposedParts)((int)raw & ~(int)ExposedParts.HipCrouch);
                }
                return raw;
            }
            catch
            {
                return ExposedParts.None;
            }
        }

        public static bool IsPlayerActuallyExposed()
        {
            if (IsCoveredByClosedOuterwear()) return false;
            try
            {
                return GetEffectiveExposedParts() != ExposedParts.None
                    || PlayerData.isshowingoff
                    || PlayerData.isbukkake
                    || PlayerData.isecstasy;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsCameraFacingBackOfPlayer(Vector3 camPos, Vector3 playerPos)
        {
            try
            {
                Vector3 fwd = PlayerData.rotation * Vector3.forward;
                fwd.y = 0f;
                Vector3 toCam = new Vector3(camPos.x - playerPos.x, 0f, camPos.z - playerPos.z);
                if (fwd.sqrMagnitude < 0.0001f || toCam.sqrMagnitude < 0.0001f) return false;
                return Vector3.Dot(fwd.normalized, toCam.normalized) < -0.15f;
            }
            catch
            {
                return false;
            }
        }
    }

    public static class WitnessPaparazziDirector
    {
        private static readonly System.Random Rng = new System.Random();

        private static float cooldown = 30f;
        private static float watchedExposureTimer;

        public static void Tick(float dt)
        {
            if ((Plugin.EnableWitnessPosts != null && !Plugin.EnableWitnessPosts.Value)
                || (Plugin.PauseBackgroundEvents != null && Plugin.PauseBackgroundEvents.Value))
            {
                watchedExposureTimer = 0f;
                return;
            }

            if (cooldown > 0f)
            {
                cooldown = Math.Max(0f, cooldown - dt);
            }

            StageType stage;
            bool exposed = false;
            bool watchedOrNoticed = false;
            bool blockedState = false;
            bool masked = false;
            string exposedPart = "";

            try
            {
                stage = PlayerData.stage;
                blockedState = stage == StageType.None
                    || stage == StageType.Apart
                    || PlayerData.gameover
                    || PlayerData.stagechanged
                    || PlayerData.anysex
                    || PlayerData.sexmode
                    || SocialOverlay.IsOpen
                    || PhotoCameraDirector.IsCapturing
                    || NpcManager.Instance == null;
                if (blockedState || ExposureHelper.IsCoveredByClosedOuterwear())
                {
                    watchedExposureTimer = 0f;
                    return;
                }

                VisualExposureSnapshot ve = VisualExposureBridge.GetSnapshot();
                if (ve.Active)
                {
                    if (!ve.SeeingAny)
                    {
                        watchedExposureTimer = Math.Max(0f, watchedExposureTimer - dt * 0.5f);
                        return;
                    }
                    exposed = true;
                    watchedOrNoticed = true;
                    string veParts = ve.DescribeVisibleParts();
                    exposedPart = !string.IsNullOrEmpty(veParts) ? veParts : L.T("露出", "exposure");
                }
                else
                {
                    ExposedParts effExposed = ExposureHelper.GetEffectiveExposedParts();
                    exposed = ExposureHelper.IsPlayerActuallyExposed();
                    watchedOrNoticed = PlayerData.iswatched
                        || (NpcManager.Instance != null
                            && (NpcManager.Instance.IsWatchingStranger
                                || NpcManager.Instance.IsSomeOnePlayerFound
                                || NpcManager.Instance.IsRiseStrange));
                    exposedPart = effExposed != ExposedParts.None ? effExposed.ToString() : L.T("露出", "exposure");
                }
                masked = PlayerData.IsActiveEyeMask();
            }
            catch
            {
                watchedExposureTimer = 0f;
                return;
            }

            if (!exposed || !watchedOrNoticed)
            {
                watchedExposureTimer = Math.Max(0f, watchedExposureTimer - dt * 0.5f);
                return;
            }

            if (cooldown > 0f) return;

            Vector3 playerPosSnapshot;
            try { playerPosSnapshot = PlayerData.position; }
            catch { return; }

            Vector3 witnessPos;
            string witnessGender;
            if (!FindActiveWitness(playerPosSnapshot, out witnessPos, out witnessGender))
            {
                watchedExposureTimer = Math.Max(0f, watchedExposureTimer - dt * 0.5f);
                return;
            }

            watchedExposureTimer += dt;
            if (watchedExposureTimer < 1.6f)
            {
                return;
            }

            watchedExposureTimer = 0f;
            if (Rng.Next(100) >= 55)
            {
                cooldown = 25f;
                return;
            }

            cooldown = 210f;
            TryCaptureAndPost(stage, exposedPart, masked, witnessPos, witnessGender);
        }

        private static void TryCaptureAndPost(StageType stage, string exposedPart, bool masked, Vector3 witnessPos, string witnessGender)
        {
            Vector3 playerPos = Vector3.zero;
            bool daytime = true;
            try
            {
                playerPos = PlayerData.position;
                daytime = PlayerData.isdaytime;
            }
            catch
            {
                return;
            }

            Vector3 targetPt = new Vector3(playerPos.x, playerPos.y + 0.98f, playerPos.z);
            Vector3 lowTarget = new Vector3(playerPos.x, playerPos.y + 0.72f, playerPos.z);
            Vector3 camPos;
            if (!TryPickUnobstructedCameraPos(playerPos, targetPt, lowTarget, true, witnessPos, out camPos))
            {
                cooldown = 45f;
                return;
            }

            Vector3 lookVec = targetPt - camPos;
            if (lookVec.sqrMagnitude < 0.05f) return;
            Quaternion lookRot = Quaternion.LookRotation(lookVec);

            PhotoCaptureResult capRes;
            string err;
            if (!PhotoService.CaptureFromPoseEx(camPos, lookRot, 48f, 4f / 3f, out capRes, out err) || capRes == null)
            {
                return;
            }

            string relPath = capRes.RelPath;
            bool backShot = ExposureHelper.IsCameraFacingBackOfPlayer(camPos, playerPos);
            bool faceHidden = masked || backShot;
            string hiddenReason = masked ? "eyemask" : (backShot ? "back" : "");

            if (Plugin.WitnessAutoMosaicFace != null && Plugin.WitnessAutoMosaicFace.Value && !backShot && capRes.PlayerInFrame)
            {
                float fu = capRes.FaceVisible ? capRes.FaceU : 0.5f;
                float fv = capRes.FaceVisible ? capRes.FaceV : 0.72f;
                float fr = capRes.FaceVisible ? capRes.FaceRadius : 0.085f;
                string mosaicPath, mosaicErr;
                if (PhotoService.CreateFaceMosaicCopy(relPath, fu, fv, fr, out mosaicPath, out mosaicErr))
                {
                    relPath = mosaicPath;
                    faceHidden = true;
                    if (string.IsNullOrEmpty(hiddenReason)) hiddenReason = "mosaic";
                }
            }

            string stageDisplay = StageNames.Display(stage.ToString());
            string timeText = daytime ? L.T("白天", "daytime") : L.T("夜晚", "nighttime");
            string faceNote = hiddenReason == "eyemask"
                ? L.T("戴着眼罩", "wearing an eye mask")
                : (hiddenReason == "back" ? L.T("背面拍摄未露正脸", "back view, face hidden") : (hiddenReason == "mosaic" ? L.T("面部已打码", "face blurred") : L.T("正面未遮脸", "front view, face visible")));
            string fallbackMeta = L.T(
                timeText + "在" + stageDisplay + "被路人偷拍到的现场露出画面（" + exposedPart + "，" + faceNote + "）",
                "Candid " + timeText + " shot by a passerby at " + stageDisplay + " (" + exposedPart + ", " + faceNote + ")");

            try
            {
                MessagePanelView.AddMessage(L.T("【街拍警觉】似乎有路人举起手机朝你拍了一张……", "[Street Alert] A passerby seems to have raised their phone and snapped a photo of you..."), MessagePanelView.MessageType.Log);
            }
            catch
            {
            }

            Plugin.Log.LogInfo("NpcSocial: witness candid photo captured at " + stageDisplay + " faceHidden=" + faceHidden + " reason=" + hiddenReason + " gender=" + witnessGender);
            ChatService.PublishWitnessCandidPostAsync(relPath, fallbackMeta, stageDisplay, daytime, exposedPart, witnessGender, faceHidden, hiddenReason, SocialOverlay.RefreshIfOpen);
        }

        private static bool HasClearLineOfSight(Vector3 eyePos, Vector3 playerPos)
        {
            try
            {
                Vector3 targetPt = new Vector3(playerPos.x, playerPos.y + 1.0f, playerPos.z);
                Vector3 diff = targetPt - eyePos;
                float dist = diff.magnitude;
                if (dist < 0.9f) return true;
                if (dist > 24f) return false;
                Vector3 dir = diff / dist;
                Vector3 rayOrigin = eyePos + dir * 0.45f;
                float rayLen = dist - 0.90f;
                if (rayLen <= 0.1f) return true;
                RaycastHit hit;
                if (Physics.Raycast(rayOrigin, dir, out hit, rayLen, ~4, QueryTriggerInteraction.Ignore))
                {
                    return false;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool FindActiveWitness(Vector3 playerPos, out Vector3 bestPos, out string bestGender)
        {
            bestPos = Vector3.zero;
            bestGender = Rng.Next(2) == 0 ? "male" : "female";
            float bestD2 = 484f; // max 22m
            bool found = false;

            bool hasActiveCompanion = false;
            Vector3 companionPos = Vector3.zero;
            try { hasActiveCompanion = NpcPresenceManager.TryGetActiveNpcPos(out companionPos); } catch { }
            VisualExposureSnapshot ve = VisualExposureBridge.GetSnapshot();
            bool bestIsVeSeeing = false;

            try
            {
                NpcManager mgr = NpcManager.Instance;
                if (mgr == null || mgr.ExistNpcList == null) return false;
                List<NpcController> list = mgr.ExistNpcList;
                int count = list.Count;
                for (int i = 0; i < count; i++)
                {
                    NpcController npc = list[i];
                    if (npc == null || !npc.IsAlive || !npc.IsExistObject || npc.GameObject == null || !npc.GameObject.activeInHierarchy) continue;
                    Vector3 p = npc.GameObject.transform.position;
                    if (Math.Abs(p.y - playerPos.y) > 3.5f) continue;

                    if (hasActiveCompanion)
                    {
                        float cdx = p.x - companionPos.x;
                        float cdz = p.z - companionPos.z;
                        if (cdx * cdx + cdz * cdz < 1.2f) continue;
                    }

                    float dx = p.x - playerPos.x;
                    float dz = p.z - playerPos.z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 < 2.25f || d2 > 484f) continue;

                    bool noticing = false;
                    try
                    {
                        noticing = npc.IsPlayerFound || npc.IsWatchingStranger || npc.IsRiseStrangeness || npc.StrangenessValue >= 0.25f;
                    }
                    catch
                    {
                        noticing = false;
                    }

                    bool veSeeingThis = false;
                    bool accepted = noticing;
                    if (ve.Active)
                    {
                        veSeeingThis = VisualExposureBridge.IsNpcVisuallySeeingPlayer(npc, 2.5f);
                        bool veNearMatch = ve.SeeingAny
                            && ve.NearestSeeingNpcDistance > 0.2f
                            && ve.NearestSeeingNpcDistance < 40f
                            && Math.Abs((float)Math.Sqrt(d2) - ve.NearestSeeingNpcDistance) <= 1.8f;
                        accepted = veSeeingThis || veNearMatch || noticing;
                    }
                    if (!accepted) continue;

                    if (bestIsVeSeeing && !veSeeingThis) continue;
                    if (!(veSeeingThis && !bestIsVeSeeing) && d2 >= bestD2) continue;

                    Vector3 eyePos = new Vector3(p.x, p.y + 1.52f, p.z);
                    try
                    {
                        if (npc.EyePosition != null) eyePos = npc.EyePosition.position;
                    }
                    catch
                    {
                    }
                    if (!HasClearLineOfSight(eyePos, playerPos)) continue;

                    bestD2 = d2;
                    bestPos = p;
                    bestIsVeSeeing = veSeeingThis;
                    found = true;
                    try
                    {
                        NpcAvatarComponent.AvatarType av = npc.stateModel.AvatarType;
                        bestGender = (av == NpcAvatarComponent.AvatarType.NewMale
                            || av == NpcAvatarComponent.AvatarType.PreviousMale
                            || av == NpcAvatarComponent.AvatarType.NewOji)
                            ? "male"
                            : "female";
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            return found;
        }

        private static bool TryPickUnobstructedCameraPos(
            Vector3 playerPos,
            Vector3 targetPt,
            Vector3 lowTarget,
            bool foundWitness,
            Vector3 witnessPos,
            out Vector3 chosenPos)
        {
            chosenPos = Vector3.zero;
            System.Collections.Generic.List<Vector3> candDirs = new System.Collections.Generic.List<Vector3>();
            System.Collections.Generic.List<float> candDists = new System.Collections.Generic.List<float>();

            if (foundWitness)
            {
                Vector3 toWitness = new Vector3(witnessPos.x - playerPos.x, 0f, witnessPos.z - playerPos.z);
                float witnessDist = toWitness.magnitude;
                if (witnessDist > 0.25f)
                {
                    Vector3 wDir = toWitness / witnessDist;
                    float idealDist = Math.Max(2.2f, Math.Min(5.2f, witnessDist - 0.85f));
                    candDirs.Add(wDir);
                    candDists.Add(idealDist);

                    float[] angles = new float[] { 28f, -28f, 58f, -58f, 95f, -95f };
                    for (int a = 0; a < angles.Length; a++)
                    {
                        candDirs.Add(RotateXZ(wDir, angles[a]));
                        candDists.Add(3.6f);
                    }
                }
            }

            try
            {
                Camera mainCam = Camera.main;
                if (mainCam != null)
                {
                    Vector3 camDir = new Vector3(
                        mainCam.transform.position.x - targetPt.x,
                        0f,
                        mainCam.transform.position.z - targetPt.z);
                    if (camDir.sqrMagnitude > 0.04f)
                    {
                        Vector3 baseCamDir = camDir.normalized;
                        candDirs.Add(baseCamDir);
                        candDists.Add(3.2f);
                        candDirs.Add(RotateXZ(baseCamDir, 22f));
                        candDists.Add(3.2f);
                        candDirs.Add(RotateXZ(baseCamDir, -22f));
                        candDists.Add(3.2f);
                    }
                }
            }
            catch
            {
            }

            if (candDirs.Count == 0)
            {
                Vector3 fallbackDir = new Vector3(0.4f, 0f, 0.9f).normalized;
                for (int k = 0; k < 4; k++)
                {
                    candDirs.Add(RotateXZ(fallbackDir, k * 90f));
                    candDists.Add(3.6f);
                }
            }

            float bestScoreDist = 0f;
            Vector3 bestPos = Vector3.zero;
            bool hasBest = false;
            int mask = ~4;

            for (int i = 0; i < candDirs.Count; i++)
            {
                Vector3 dir = candDirs[i];
                if (dir.sqrMagnitude < 0.01f) continue;
                dir = dir.normalized;
                float idealDist = candDists[i];

                Vector3 rayOrigin = targetPt + dir * 0.45f;
                Vector3 camDesired = new Vector3(
                    targetPt.x + dir.x * idealDist,
                    playerPos.y + 1.48f,
                    targetPt.z + dir.z * idealDist);
                Vector3 rayVec = camDesired - rayOrigin;
                float rayVecLen = rayVec.magnitude;
                if (rayVecLen < 0.1f) continue;
                Vector3 rayDir = rayVec / rayVecLen;
                float rayLen = rayVecLen + 0.35f;

                Vector3 safePos = camDesired;
                try
                {
                    RaycastHit hit;
                    if (Physics.Raycast(rayOrigin, rayDir, out hit, rayLen, mask, QueryTriggerInteraction.Ignore))
                    {
                        safePos = rayOrigin + rayDir * Math.Max(0f, hit.distance - 0.40f);
                    }
                }
                catch
                {
                }

                float clearDist = Vector3.Distance(targetPt, safePos);
                if (clearDist < 1.35f) continue;

                bool lowBlocked = false;
                try
                {
                    RaycastHit lowHit;
                    Vector3 lowOrigin = lowTarget + dir * 0.40f;
                    Vector3 lowVec = safePos - lowOrigin;
                    float lowLen = lowVec.magnitude;
                    if (lowLen > 0.25f)
                    {
                        if (Physics.Raycast(lowOrigin, lowVec / lowLen, out lowHit, lowLen - 0.15f, mask, QueryTriggerInteraction.Ignore))
                        {
                            lowBlocked = true;
                        }
                    }
                }
                catch
                {
                }

                if (clearDist >= 2.2f && !lowBlocked)
                {
                    chosenPos = safePos;
                    return true;
                }

                float score = lowBlocked ? (clearDist * 0.6f) : clearDist;
                if (!hasBest || score > bestScoreDist)
                {
                    hasBest = true;
                    bestScoreDist = score;
                    bestPos = safePos;
                }
            }

            if (hasBest)
            {
                chosenPos = bestPos;
                return true;
            }
            return false;
        }

        private static Vector3 RotateXZ(Vector3 v, float degrees)
        {
            float rad = degrees * (float)(Math.PI / 180.0);
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);
            return new Vector3(v.x * cos - v.z * sin, 0f, v.x * sin + v.z * cos);
        }
    }
}
