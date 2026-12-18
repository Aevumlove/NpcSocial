using System;
using System.Collections.Generic;
using ExposureUnnoticed2.Object3D.IngameManager;
using ExposureUnnoticed2.Object3D.InteractArea;
using ExposureUnnoticed2.Object3D.NPC.Script;
using ExposureUnnoticed2.Object3D.RoutePoint;
using ExposureUnnoticed2.ObjectUI.InGame.MessagePanel;
using ExposureUnnoticed2.ObjectUI.InGame.NpcDirectIconPanel;
using ExposureUnnoticed2.ObjectUI.InteractMenuPanel;
using ExposureUnnoticed2.Scripts.Base;
using ExposureUnnoticed2.Scripts.InGame;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SFM_custom_mission_v2;
using SFM_custom_mission_v2.Objects;
using UnityEngine;

namespace NpcSocial
{
    public enum VisitPhase
    {
        None,
        Walking,
        Arrived,
        Following,
        Lookout,
        Intimate,
        Leaving
    }

    public static class NpcPresenceManager
    {
        private static readonly System.Random Rng = new System.Random();

        public static NpcContact ActiveContact;
        public static VisitPhase Phase;

        public static string ActiveDareType = "";
        public static string ActiveDareDesc = "";
        public static float DareProgress;
        public static float DareGoal;
        public static string LookoutStatusText = "";

        private static Object_NPC activeNpc;
        private static Vector3 spawnPos;
        private static float phaseElapsed;
        private static float stuckCheckTimer;
        private static float lastDistSq;
        private static int stuckCount;
        private static bool chattedInPerson;
        private static float caughtExposedCooldown;

        private static Vector3 lastWalkSamplePos;
        private static float lookoutAlertCooldown;
        private static int lastLookoutTier = -1;
        private static float dateWalkAccum;
        private static float dateSpotCooldown;
        private static string lastDateSpotStage = "";
        private static NpcContact pendingFollowContact;
        private static float pendingFollowWait;
        private static string pendingDareType = "";
        private static string pendingDareDesc = "";
        private static float pendingDareProgress;
        private static float pendingDareGoal;
        private static bool phoneHeld;
        private static bool intimateSeen;
        private static float intimateElapsed;

        private static GameObject interactGo;
        private static InteractAreaController interactCtrl;
        private static Il2CppReferenceArray<InteractMenuItemModel> interactOptions;
        private static bool interactRegistered;

        public static bool IsActive
        {
            get { return Phase != VisitPhase.None && ActiveContact != null; }
        }

        public static bool IsActiveFor(string contactId)
        {
            return IsActive && ActiveContact != null && ActiveContact.Id == contactId;
        }

        public static bool IsArrivedFor(string contactId)
        {
            return (Phase == VisitPhase.Arrived || Phase == VisitPhase.Following || Phase == VisitPhase.Lookout) && ActiveContact != null && ActiveContact.Id == contactId;
        }

        public static string StatusTextFor(string contactId)
        {
            if (!IsActiveFor(contactId)) return "";
            if (Phase == VisitPhase.Walking) return L.T("正在赶来...", "Walking over...");
            if (Phase == VisitPhase.Arrived) return L.T("就在你身边", "Right beside you");
            if (Phase == VisitPhase.Following) return L.T("正在一起逛街", "Walking together");
            if (Phase == VisitPhase.Lookout) return L.T("正在帮我望风", "Keeping lookout");
            if (Phase == VisitPhase.Intimate) return L.T("亲密互动中", "Intimate");
            if (Phase == VisitPhase.Leaving) return L.T("正在离开", "Leaving");
            return "";
        }

        public static float DistanceSqToPlayer()
        {
            if (!IsActive || activeNpc == null || !activeNpc.IsAlive()) return 999999f;
            try
            {
                Vector3 npcPos = activeNpc.npc.GameObject.transform.position;
                Vector3 p = PlayerData.position;
                float dx = npcPos.x - p.x;
                float dz = npcPos.z - p.z;
                return dx * dx + dz * dz;
            }
            catch
            {
                return 999999f;
            }
        }

        public static bool TryGetActiveNpcPos(out Vector3 npcPos)
        {
            npcPos = Vector3.zero;
            if (!IsActive || activeNpc == null || !activeNpc.IsAlive()) return false;
            try
            {
                npcPos = activeNpc.npc.GameObject.transform.position;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void GetCameraAxesXZ(out Vector3 fwd, out Vector3 right)
        {
            fwd = new Vector3(0f, 0f, 1f);
            right = new Vector3(1f, 0f, 0f);
            try
            {
                Camera cam = Camera.main;
                if (cam == null) cam = Camera.current;
                if (cam != null)
                {
                    Vector3 f = cam.transform.forward;
                    f.y = 0f;
                    if (f.sqrMagnitude > 0.001f)
                    {
                        fwd = f.normalized;
                        right = new Vector3(fwd.z, 0f, -fwd.x);
                        return;
                    }
                }
            }
            catch
            {
            }
        }

        public static bool TryGetActiveDistanceAndDir(out float distMeters, out string dirHint)
        {
            distMeters = 0f;
            dirHint = L.T("附近", "Nearby");
            Vector3 npcPos;
            if (!TryGetActiveNpcPos(out npcPos)) return false;
            try
            {
                Vector3 p = PlayerData.position;
                Vector3 delta = new Vector3(npcPos.x - p.x, 0f, npcPos.z - p.z);
                distMeters = delta.magnitude;
                if (distMeters < 1.2f)
                {
                    dirHint = L.T("正眼前", "Right here");
                    return true;
                }
                Vector3 dir = delta / distMeters;
                Vector3 fwd, right;
                GetCameraAxesXZ(out fwd, out right);
                float df = Vector3.Dot(dir, fwd);
                float dr = Vector3.Dot(dir, right);
                if (df > 0.65f) dirHint = L.T("正前方", "Ahead");
                else if (df > 0.25f) dirHint = dr >= 0f ? L.T("右前方", "Front-right") : L.T("左前方", "Front-left");
                else if (df < -0.55f) dirHint = L.T("身后", "Behind");
                else if (df < -0.20f) dirHint = dr >= 0f ? L.T("右后方", "Back-right") : L.T("左后方", "Back-left");
                else dirHint = dr >= 0f ? L.T("右侧", "Right") : L.T("左侧", "Left");
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool SummonCloser(out string message)
        {
            message = "";
            if (!IsActive || ActiveContact == null || activeNpc == null || !activeNpc.IsAlive())
            {
                message = L.T("当前没有在场的联系人", "No contact is currently present");
                return false;
            }
            if (Phase == VisitPhase.Leaving)
            {
                message = L.T(ActiveContact.Name + " 正在离开", ActiveContact.Name + " is leaving");
                return false;
            }
            if (Phase == VisitPhase.Intimate)
            {
                message = L.T(ActiveContact.Name + " 正在亲密互动中", ActiveContact.Name + " is in an intimate moment");
                return false;
            }

            try
            {
                Vector3 p = PlayerData.position;
                Vector3 fwd, right;
                GetCameraAxesXZ(out fwd, out right);
                Vector3 target = new Vector3(p.x + fwd.x * 3.0f, p.y, p.z + fwd.z * 3.0f);

                activeNpc.ClearWaypoints();
                activeNpc.Warp(target, Quaternion.identity);
                FacePlayer(target, p);
                stuckCheckTimer = 0f;
                stuckCount = 0;
                phaseElapsed = 0f;

                if (Phase == VisitPhase.Walking)
                {
                    Phase = VisitPhase.Arrived;
                }
                if (Phase == VisitPhase.Arrived || Phase == VisitPhase.Lookout)
                {
                    activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TurnAround;
                    activeNpc.SetStopped(true);
                }
                else
                {
                    activeNpc.SetStopped(false);
                    activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;
                }

                CreateInteractArea(target);
                lastDistSq = 9f;
                message = L.T("已将 " + ActiveContact.Name + " 召到你身前，转过视角就能看到她", "Summoned " + ActiveContact.Name + " right in front of you");
                Notify(message);
                Plugin.Log.LogInfo("NpcSocial: summoned " + ActiveContact.Name + " to player");
                SocialOverlay.RefreshIfOpen();
                return true;
            }
            catch (Exception e)
            {
                message = L.T("召唤失败：", "Summon failed: ") + e.Message;
                return false;
            }
        }

        public static void ForceFollowIfArrived()
        {
            if (Phase == VisitPhase.Arrived && activeNpc != null && activeNpc.IsAlive())
            {
                OnChooseToggleFollow();
            }
        }

        public static bool TryInvite(NpcContact contact, out string reason)
        {
            return SpawnContactNpc(contact, false, out reason);
        }

        public static bool TryAutoEncounter(NpcContact contact)
        {
            string unused;
            return SpawnContactNpc(contact, true, out unused);
        }

        private static bool SpawnContactNpc(NpcContact contact, bool isAutoEncounter, out string reason)
        {
            reason = "";
            if (contact == null)
            {
                reason = L.T("未选择联系人。", "No contact selected.");
                return false;
            }
            if (IsActive)
            {
                reason = L.T("当前已有 " + ActiveContact.Name + " 在场，请先结束当前会面。", ActiveContact.Name + " is already here. Finish the current meetup first.");
                return false;
            }
            if (PlayerData.stage == ExposureUnnoticed2.Master.Stage.StageType.None ||
                PlayerData.stage == ExposureUnnoticed2.Master.Stage.StageType.Apart ||
                NpcManager.Instance == null)
            {
                reason = L.T("当前在公寓或非公共区域，请先出门到街区/便利店/公园后再邀约。", "Step outside to a public area (Street / Store / Park) before inviting.");
                return false;
            }
            if (PlayerData.stagechanged)
            {
                reason = L.T("场景正在切换中，请稍等一秒后再约。", "Stage is transitioning, please wait a second.");
                return false;
            }

            NpcAvatarComponent.AvatarType avatarType;
            if (!Enum.TryParse<NpcAvatarComponent.AvatarType>(contact.AvatarType, true, out avatarType))
            {
                avatarType = NpcAvatarComponent.AvatarType.NewFemale;
            }

            Vector3 spawn = isAutoEncounter
                ? PickWaypointBetween(64f, 400f, true)
                : PickWaypointInBands(16f, 196f, 196f, 625f, true);
            Object_NPC npcObj = null;
            try
            {
                npcObj = new Object_NPC(
                    avatarType,
                    spawn,
                    Quaternion.identity,
                    contact.Body,
                    contact.Hair,
                    contact.Face,
                    contact.Size);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: Create Object_NPC failed: " + e.Message);
                npcObj = null;
            }

            if (npcObj == null || !npcObj.IsAlive())
            {
                if (npcObj != null)
                {
                    try { npcObj.Destroy(); } catch { }
                }
                reason = L.T("当前场景无法生成角色，请换个室外或公共区域再试。", "Cannot spawn NPC in this scene. Try another outdoor/public area.");
                return false;
            }

            npcObj.IncRef();
            npcObj.SetCanGameOver(false);
            npcObj.SetSkipStrangeness(true);
            npcObj.ClearWaypoints();
            npcObj.AddWaypoint(PlayerData.position, false);
            npcObj.SetStopped(false);
            npcObj.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;

            try
            {
                NpcDirectionPanelView.Register(npcObj.npc);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: direction arrow register failed: " + e.Message);
            }

            Vector3 pNow = PlayerData.position;
            float sdx = spawn.x - pNow.x;
            float sdz = spawn.z - pNow.z;

            pendingFollowContact = null;
            pendingFollowWait = 0f;
            pendingDareType = "";
            pendingDareDesc = "";
            pendingDareProgress = 0f;
            pendingDareGoal = 0f;

            ActiveContact = contact;
            activeNpc = npcObj;
            spawnPos = spawn;
            Phase = VisitPhase.Walking;
            phaseElapsed = 0f;
            lastLookoutTier = -1;
            stuckCheckTimer = 0f;
            lastDistSq = sdx * sdx + sdz * sdz;
            stuckCount = 0;
            chattedInPerson = false;
            lastWalkSamplePos = pNow;
            lookoutAlertCooldown = 0f;
            lastLookoutTier = -1;
            dateWalkAccum = 0f;
            dateSpotCooldown = 25f;
            lastDateSpotStage = PlayerData.stage.ToString();
            phoneHeld = false;
            intimateSeen = false;
            intimateElapsed = 0f;
            ActiveDareType = "";
            ActiveDareDesc = "";
            DareProgress = 0f;
            DareGoal = 0f;

            string stageDisplay = StageNames.Display(PlayerData.stage.ToString());
            string distLog = Math.Round(Math.Sqrt(lastDistSq), 1) + "m";
            if (isAutoEncounter)
            {
                Notify(L.T(
                    "在" + stageDisplay + "偶遇了 " + contact.Name + "，正在朝你走来（约 " + distLog + "）",
                    "Bumped into " + contact.Name + " at " + stageDisplay + " — walking over (~" + distLog + ")"));
                Plugin.Log.LogInfo("NpcSocial: auto encounter " + contact.Name + " at " + stageDisplay + " dist=" + distLog + " ref=" + npcObj.refCount);
            }
            else
            {
                Notify(L.T(
                    contact.Name + " 正在赶来" + stageDisplay + "找你（约 " + distLog + "）",
                    contact.Name + " is heading to you at " + stageDisplay + " (~" + distLog + ")"));
                ChatService.TriggerSystemEventReply(contact, "invite_coming", stageDisplay, false, SocialOverlay.RefreshIfOpen);
                Plugin.Log.LogInfo("NpcSocial: spawned " + contact.Name + " at " + stageDisplay + " dist=" + distLog + " ref=" + npcObj.refCount);
            }
            return true;
        }

        public static void CancelOrEndEarly()
        {
            if (!IsActive) return;
            pendingFollowContact = null;
            pendingFollowWait = 0f;
            pendingDareType = "";
            pendingDareDesc = "";
            pendingDareProgress = 0f;
            pendingDareGoal = 0f;
            if (Phase == VisitPhase.Arrived || Phase == VisitPhase.Following || Phase == VisitPhase.Lookout)
            {
                FinishWithGoodbye();
                return;
            }
            string name = ActiveContact != null ? ActiveContact.Name : L.T("对方", "They");
            BeginLeaving(L.T(name + " 取消了这次碰面", name + " canceled the meetup"));
        }

        public static void Tick(float dt)
        {
            if (Phase == VisitPhase.None && pendingFollowContact != null)
            {
                TickPendingCrossStageFollow(dt);
                return;
            }
            if (Phase == VisitPhase.None) return;

            if (PlayerData.stagechanged || PlayerData.gameover || NpcManager.Instance == null || activeNpc == null || !activeNpc.IsAlive())
            {
                string reasonTag = PlayerData.stagechanged ? "stagechanged"
                    : (PlayerData.gameover ? "gameover"
                    : (NpcManager.Instance == null ? "NpcManager=null"
                    : (activeNpc == null ? "activeNpc=null" : "!IsAlive")));
                NpcContact prevContact = ActiveContact;
                string lostName = prevContact != null ? prevContact.Name : null;
                VisitPhase oldPhase = Phase;

                if (PlayerData.stagechanged && !PlayerData.gameover && oldPhase == VisitPhase.Following && prevContact != null)
                {
                    pendingFollowContact = prevContact;
                    pendingFollowWait = 0f;
                    pendingDareType = ActiveDareType ?? "";
                    pendingDareDesc = ActiveDareDesc ?? "";
                    pendingDareProgress = DareProgress;
                    pendingDareGoal = DareGoal;
                    CleanupAll(false);
                    Plugin.Log.LogInfo("NpcSocial: cross-stage follow pending for " + prevContact.Name);
                    return;
                }

                CleanupAll(false);
                Plugin.Log.LogInfo("NpcSocial: visit lost (" + reasonTag + ") oldPhase=" + oldPhase + " name=" + (lostName ?? ""));
                if (oldPhase != VisitPhase.Leaving && !string.IsNullOrEmpty(lostName))
                {
                    Notify(L.T("与 " + lostName + " 走散了", "Lost sight of " + lostName));
                    SocialOverlay.RefreshIfOpen();
                }
                return;
            }

            phaseElapsed += dt;
            if (caughtExposedCooldown > 0f) caughtExposedCooldown = Math.Max(0f, caughtExposedCooldown - dt);
            if (lookoutAlertCooldown > 0f) lookoutAlertCooldown = Math.Max(0f, lookoutAlertCooldown - dt);
            if (dateSpotCooldown > 0f) dateSpotCooldown = Math.Max(0f, dateSpotCooldown - dt);

            Vector3 npcPos = activeNpc.npc.GameObject.transform.position;
            Vector3 playerPos = PlayerData.position;
            float dx = npcPos.x - playerPos.x;
            float dz = npcPos.z - playerPos.z;
            float d2 = dx * dx + dz * dz;

            if (Phase == VisitPhase.Walking)
            {
                TrySetPhone(false);
                if (d2 < 12.25f)
                {
                    FacePlayer(npcPos, playerPos);
                    activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TurnAround;
                    activeNpc.SetStopped(true);

                    Phase = VisitPhase.Arrived;
                    phaseElapsed = 0f;
                    CreateInteractArea(npcPos);
                    Notify(L.T(ActiveContact.Name + " 已到达身边，靠近按交互键互动", ActiveContact.Name + " arrived — get close and interact"));
                    Plugin.Log.LogInfo("NpcSocial: " + ActiveContact.Name + " arrived (dist=" + Math.Round(Math.Sqrt(d2), 1) + "m)");
                    SocialOverlay.RefreshIfOpen();
                    return;
                }

                if (phaseElapsed > 150f)
                {
                    BeginLeaving(L.T(ActiveContact.Name + " 没能顺利赶到，先回去了", ActiveContact.Name + " couldn't reach you and headed back"));
                    return;
                }

                if (activeNpc.npc.stateModel.CurrentState == NpcStateModel.State.Idle ||
                    activeNpc.npc.stateModel.CurrentState == NpcStateModel.State.TurnAround)
                {
                    activeNpc.SetStopped(false);
                    activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;
                }

                stuckCheckTimer += dt;
                if (stuckCheckTimer >= 3f)
                {
                    stuckCheckTimer = 0f;
                    if (d2 > lastDistSq - 0.8f || d2 > 2500f)
                    {
                        stuckCount++;
                        if (stuckCount >= 2 || d2 > 2500f)
                        {
                            Vector3 closer = PickWaypointBetween(9f, 49f, true);
                            activeNpc.ClearWaypoints();
                            activeNpc.Warp(closer, Quaternion.identity);
                            activeNpc.AddWaypoint(playerPos, false);
                            activeNpc.SetStopped(false);
                            activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;
                            float cdx = closer.x - playerPos.x;
                            float cdz = closer.z - playerPos.z;
                            d2 = cdx * cdx + cdz * cdz;
                            stuckCount = 0;
                            Plugin.Log.LogInfo("NpcSocial: visitor stuck, warped closer (dist=" + Math.Round(Math.Sqrt(d2), 1) + "m)");
                        }
                        else
                        {
                            activeNpc.ClearWaypoints();
                            activeNpc.AddWaypoint(playerPos, false);
                            activeNpc.SetStopped(false);
                            activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;
                        }
                    }
                    else
                    {
                        stuckCount = 0;
                    }
                    lastDistSq = d2;
                }
            }
            else if (Phase == VisitPhase.Arrived)
            {
                if (d2 > 196f)
                {
                    TrySetPhone(false);
                    DestroyInteractArea();
                    Phase = VisitPhase.Walking;
                    phaseElapsed = 0f;
                    stuckCheckTimer = 0f;
                    stuckCount = 0;
                    lastDistSq = d2;
                    activeNpc.ClearWaypoints();
                    activeNpc.AddWaypoint(playerPos, false);
                    activeNpc.SetStopped(false);
                    activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;
                    Notify(L.T(ActiveContact.Name + " 正在赶过来追上你", ActiveContact.Name + " is catching up to you"));
                    SocialOverlay.RefreshIfOpen();
                    return;
                }
                if (d2 > 20f) TrySetPhone(true);
                else TrySetPhone(false);

                FacePlayer(npcPos, playerPos);
                UpdateInteractArea(npcPos, playerPos);
                CheckCaughtExposed(d2);
                TickActiveDare(dt, d2, playerPos);
                lastWalkSamplePos = playerPos;
                if (phaseElapsed > 900f)
                {
                    FinishWithGoodbye();
                }
            }
            else if (Phase == VisitPhase.Following)
            {
                TrySetPhone(false);
                if (d2 > 400f)
                {
                    Vector3 closer = PickWaypointBetween(16f, 81f, true);
                    activeNpc.Warp(closer, Quaternion.identity);
                    activeNpc.SetStopped(false);
                    activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;
                }
                else if (d2 > 16f)
                {
                    activeNpc.SetStopped(false);
                    activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;
                }
                else if (d2 < 7.84f)
                {
                    activeNpc.SetStopped(true);
                    FacePlayer(npcPos, playerPos);
                }

                UpdateInteractArea(npcPos, playerPos);
                CheckCaughtExposed(d2);
                TickActiveDare(dt, d2, playerPos);
                TickDateSpotWalk(playerPos);
                lastWalkSamplePos = playerPos;
                if (phaseElapsed > 900f)
                {
                    FinishWithGoodbye();
                }
            }
            else if (Phase == VisitPhase.Lookout)
            {
                TrySetPhone(false);
                if (d2 > 484f)
                {
                    DestroyInteractArea();
                    Phase = VisitPhase.Walking;
                    phaseElapsed = 0f;
                    stuckCheckTimer = 0f;
                    stuckCount = 0;
                    lastDistSq = d2;
                    activeNpc.ClearWaypoints();
                    activeNpc.AddWaypoint(playerPos, false);
                    activeNpc.SetStopped(false);
                    activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;
                    Notify(L.T(ActiveContact.Name + " 结束望风，正赶过来追上你", ActiveContact.Name + " stopped lookout and is catching up"));
                    SocialOverlay.RefreshIfOpen();
                    return;
                }
                activeNpc.SetStopped(true);
                FacePlayer(npcPos, playerPos);
                UpdateInteractArea(npcPos, playerPos);
                TickLookoutAlerts();
                TickActiveDare(dt, d2, playerPos);
                lastWalkSamplePos = playerPos;
                if (phaseElapsed > 900f)
                {
                    FinishWithGoodbye();
                }
            }
            else if (Phase == VisitPhase.Intimate)
            {
                TrySetPhone(false);
                intimateElapsed += dt;
                bool inSex = false;
                try { inSex = PlayerData.anysex || PlayerData.sexmode; } catch { }
                if (inSex)
                {
                    intimateSeen = true;
                }
                else if (intimateSeen || intimateElapsed > 25f)
                {
                    bool hadSex = intimateSeen;
                    intimateSeen = false;
                    intimateElapsed = 0f;
                    Phase = VisitPhase.Arrived;
                    phaseElapsed = 0f;
                    activeNpc.SetStopped(true);
                    activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TurnAround;
                    CreateInteractArea(npcPos);
                    if (hadSex && ActiveContact != null)
                    {
                        lock (SocialStore.Sync)
                        {
                            ActiveContact.Affection = Math.Min(100f, ActiveContact.Affection + 6f);
                            ActiveContact.Desire = Math.Min(100f, ActiveContact.Desire + 6f);
                            ActiveContact.Trust = Math.Min(100f, ActiveContact.Trust + 3f);
                            ActiveContact.AddMemory(L.T(
                                "在" + StageNames.Display(PlayerData.stage.ToString()) + "有过一次难忘的亲密时刻",
                                "Shared an unforgettable intimate moment at " + StageNames.Display(PlayerData.stage.ToString())));
                        }
                        SocialStore.SaveNow();
                        Notify(L.T("与 " + ActiveContact.Name + " 结束了一段亲密时光", "Finished an intimate moment with " + ActiveContact.Name));
                        ChatService.TriggerIntimateAfterglow(ActiveContact, StageNames.Display(PlayerData.stage.ToString()), true, SocialOverlay.RefreshIfOpen);
                    }
                    else if (ActiveContact != null)
                    {
                        Notify(L.T(ActiveContact.Name + " 停了下来，等你接下来的安排", ActiveContact.Name + " paused and is waiting for you"));
                    }
                    SocialOverlay.RefreshIfOpen();
                }
            }
            else if (Phase == VisitPhase.Leaving)
            {
                TrySetPhone(false);
                if (activeNpc.Finished() || phaseElapsed > 12f || d2 > 625f)
                {
                    CleanupAll(true);
                    SocialOverlay.RefreshIfOpen();
                }
            }
        }

        private static void TickPendingCrossStageFollow(float dt)
        {
            if (pendingFollowContact == null) return;
            try
            {
                if (PlayerData.gameover)
                {
                    pendingFollowContact = null;
                    pendingFollowWait = 0f;
                    pendingDareType = "";
                    pendingDareDesc = "";
                    pendingDareProgress = 0f;
                    pendingDareGoal = 0f;
                    return;
                }
                if (PlayerData.stagechanged || PlayerData.stage == ExposureUnnoticed2.Master.Stage.StageType.None) return;
                if (PlayerData.stage == ExposureUnnoticed2.Master.Stage.StageType.Apart)
                {
                    Notify(L.T("在公寓门口与 " + pendingFollowContact.Name + " 挥手道别了", "Waved goodbye to " + pendingFollowContact.Name + " at the apartment entrance"));
                    pendingFollowContact = null;
                    pendingFollowWait = 0f;
                    pendingDareType = "";
                    pendingDareDesc = "";
                    pendingDareProgress = 0f;
                    pendingDareGoal = 0f;
                    return;
                }
                if (NpcManager.Instance == null) return;

                pendingFollowWait += dt;
                if (pendingFollowWait < 0.85f) return;

                NpcContact c = pendingFollowContact;
                pendingFollowContact = null;
                pendingFollowWait = 0f;

                NpcAvatarComponent.AvatarType avType;
                if (!Enum.TryParse<NpcAvatarComponent.AvatarType>(c.AvatarType, true, out avType))
                {
                    avType = NpcAvatarComponent.AvatarType.NewFemale;
                }

                Vector3 spawn = PickWaypointInBands(9f, 64f, 64f, 196f, true);
                Object_NPC npcObj = null;
                try
                {
                    npcObj = new Object_NPC(avType, spawn, Quaternion.identity, c.Body, c.Hair, c.Face, c.Size);
                }
                catch
                {
                    npcObj = null;
                }
                if (npcObj == null || !npcObj.IsAlive())
                {
                    if (npcObj != null) { try { npcObj.Destroy(); } catch { } }
                    pendingDareType = "";
                    pendingDareDesc = "";
                    pendingDareProgress = 0f;
                    pendingDareGoal = 0f;
                    Notify(L.T("在切图时与 " + c.Name + " 走散了", "Got separated from " + c.Name + " while changing areas"));
                    return;
                }

                npcObj.IncRef();
                npcObj.SetCanGameOver(false);
                npcObj.SetSkipStrangeness(true);
                npcObj.ClearWaypoints();
                npcObj.AddWaypoint(PlayerData.position, false);
                npcObj.SetStopped(false);
                npcObj.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;

                ActiveContact = c;
                activeNpc = npcObj;
                spawnPos = spawn;
                Phase = VisitPhase.Following;
                phaseElapsed = 0f;
                stuckCheckTimer = 0f;
                stuckCount = 0;
                Vector3 pNow = PlayerData.position;
                lastDistSq = (spawn.x - pNow.x) * (spawn.x - pNow.x) + (spawn.z - pNow.z) * (spawn.z - pNow.z);
                lastWalkSamplePos = pNow;
                dateWalkAccum = 0f;
                dateSpotCooldown = 45f;
                lastDateSpotStage = PlayerData.stage.ToString();
                ActiveDareType = pendingDareType ?? "";
                ActiveDareDesc = pendingDareDesc ?? "";
                DareProgress = pendingDareProgress;
                DareGoal = pendingDareGoal;
                pendingDareType = "";
                pendingDareDesc = "";
                pendingDareProgress = 0f;
                pendingDareGoal = 0f;
                CreateInteractArea(spawn);

                string stageDisplay = StageNames.Display(PlayerData.stage.ToString());
                Notify(L.T(c.Name + " 跟着你一起来到了" + stageDisplay, c.Name + " followed you to " + stageDisplay));
                ChatService.TriggerDateSpotEvent(c, stageDisplay, true, SocialOverlay.RefreshIfOpen);
                Plugin.Log.LogInfo("NpcSocial: cross-stage follow respawned " + c.Name + " at " + stageDisplay);
                SocialOverlay.RefreshIfOpen();
            }
            catch
            {
                pendingFollowContact = null;
                pendingFollowWait = 0f;
                pendingDareType = "";
                pendingDareDesc = "";
                pendingDareProgress = 0f;
                pendingDareGoal = 0f;
            }
        }

        private static void TrySetPhone(bool hold)
        {
            if (phoneHeld == hold || activeNpc == null || !activeNpc.IsAlive()) return;
            try
            {
                activeNpc.SetSmartphone(hold);
                phoneHeld = hold;
            }
            catch
            {
            }
        }

        private static void TickLookoutAlerts()
        {
            try
            {
                bool watched = PlayerData.iswatched;
                bool exposed = ExposureHelper.IsPlayerActuallyExposed();
                VisualExposureSnapshot ve = VisualExposureBridge.GetSnapshot();

                Vector3 playerPos = PlayerData.position;
                GameObject selfGo = (activeNpc != null && activeNpc.npc != null) ? activeNpc.npc.GameObject : null;
                Vector3 selfPos = selfGo != null ? selfGo.transform.position : Vector3.zero;
                float bestOtherD2 = 999999f;
                bool anyOtherWatching = false;
                bool anyOtherVeSeeing = false;

                if (NpcManager.Instance != null && NpcManager.Instance.ExistNpcList != null)
                {
                    Il2CppSystem.Collections.Generic.List<NpcController> list = NpcManager.Instance.ExistNpcList;
                    for (int i = 0; i < list.Count; i++)
                    {
                        NpcController nc = list[i];
                        if (nc == null || !nc.IsAlive || !nc.IsExistObject) continue;
                        GameObject go = nc.GameObject;
                        if (go == null) continue;
                        if (selfGo != null && go == selfGo) continue;
                        Vector3 pos = go.transform.position;
                        if (selfGo != null && (pos - selfPos).sqrMagnitude < 1.0f) continue;
                        if (Math.Abs(pos.y - playerPos.y) > 3.5f) continue;
                        float dx = pos.x - playerPos.x;
                        float dz = pos.z - playerPos.z;
                        float d2 = dx * dx + dz * dz;
                        if (d2 < bestOtherD2) bestOtherD2 = d2;
                        try
                        {
                            if (nc.IsPlayerFound || nc.IsWatchingStranger || nc.IsRiseStrangeness || nc.StrangenessValue >= 0.25f)
                            {
                                anyOtherWatching = true;
                            }
                            if (ve.Active && VisualExposureBridge.IsNpcVisuallySeeingPlayer(nc, 2.5f))
                            {
                                anyOtherWatching = true;
                                anyOtherVeSeeing = true;
                            }
                        }
                        catch
                        {
                        }
                    }
                }

                bool veOtherSeeing = false;
                if (ve.Active && ve.SeeingAny)
                {
                    veOtherSeeing = anyOtherVeSeeing
                        || ve.SeeingNpcCount >= 2
                        || (ve.SeeingNpcCount == 1 && (activeNpc == null || activeNpc.npc == null || !VisualExposureBridge.IsNpcVisuallySeeingPlayer(activeNpc.npc, 2.5f)));
                    if (veOtherSeeing)
                    {
                        anyOtherWatching = true;
                        exposed = true;
                        if (ve.NearestSeeingNpcDistance > 0.1f)
                        {
                            float veD2 = ve.NearestSeeingNpcDistance * ve.NearestSeeingNpcDistance;
                            if (veD2 < bestOtherD2) bestOtherD2 = veD2;
                        }
                    }
                }

                int tier = (watched || anyOtherWatching || bestOtherD2 < 49f) ? 2 : (bestOtherD2 < 196f ? 1 : 0);
                bool tierEscalated = tier > lastLookoutTier;
                bool recoveredToSafe = tier == 0 && lastLookoutTier >= 1;

                if (tier == 2)
                {
                    if (veOtherSeeing)
                    {
                        string veParts = ve.DescribeVisibleParts();
                        LookoutStatusText = L.T(
                            "已被视觉发现（" + (string.IsNullOrEmpty(veParts) ? "露出" : veParts) + "）！",
                            "Spotted (" + (string.IsNullOrEmpty(veParts) ? "exposed" : veParts) + ")!");
                    }
                    else
                    {
                        LookoutStatusText = (watched || anyOtherWatching) ? L.T("有人看过来！", "Someone is looking!") : L.T("有人靠近！", "Someone is close!");
                    }
                    if (tierEscalated || (lookoutAlertCooldown <= 0f && (exposed || watched || anyOtherWatching)))
                    {
                        lookoutAlertCooldown = 14f;
                        Notify(L.T(
                            "【望风警告】" + ActiveContact.Name + "：嘘！有人朝这边过来了，快整理好！",
                            "[Lookout Alert] " + ActiveContact.Name + ": Shh! Someone is coming this way, cover up!"));
                    }
                }
                else if (tier == 1)
                {
                    LookoutStatusText = L.T("附近有路人", "Passersby nearby");
                    if ((tierEscalated && (exposed || bestOtherD2 < 121f)) || (lookoutAlertCooldown <= 0f && exposed))
                    {
                        lookoutAlertCooldown = 20f;
                        Notify(L.T(
                            "【望风提醒】" + ActiveContact.Name + "：附近有路人经过，先稳住别乱动。",
                            "[Lookout Notice] " + ActiveContact.Name + ": Passerby walking nearby — hold steady."));
                    }
                }
                else
                {
                    LookoutStatusText = L.T("四周安全", "All Clear");
                    if (recoveredToSafe && exposed)
                    {
                        lookoutAlertCooldown = 15f;
                        Notify(L.T(
                            "【望风】" + ActiveContact.Name + "：这边视线暂时安全了，我继续帮你盯着路口。",
                            "[Lookout] " + ActiveContact.Name + ": Coast is clear for now, I'll keep watching."));
                    }
                }
                lastLookoutTier = tier;
            }
            catch
            {
            }
        }

        private static void TickDateSpotWalk(Vector3 playerPos)
        {
            if (ActiveContact == null) return;
            float dx = playerPos.x - lastWalkSamplePos.x;
            float dz = playerPos.z - lastWalkSamplePos.z;
            float step = (float)Math.Sqrt(dx * dx + dz * dz);
            if (step > 0.01f && step < 8f)
            {
                dateWalkAccum += step;
            }

            if (dateWalkAccum >= 18f && dateSpotCooldown <= 0f)
            {
                string st = PlayerData.stage.ToString();
                if (st != lastDateSpotStage || dateWalkAccum >= 45f)
                {
                    dateWalkAccum = 0f;
                    dateSpotCooldown = 75f;
                    lastDateSpotStage = st;
                    ChatService.TriggerDateSpotEvent(ActiveContact, StageNames.Display(st), false, SocialOverlay.RefreshIfOpen);
                }
            }
        }

        private static void TickActiveDare(float dt, float d2, Vector3 playerPos)
        {
            if (string.IsNullOrEmpty(ActiveDareType) || ActiveContact == null) return;

            if (ActiveDareType == "expose_hold")
            {
                VisualExposureSnapshot ve = VisualExposureBridge.GetSnapshot();
                bool exposed = ExposureHelper.IsPlayerActuallyExposed() || (ve.Active && ve.SeeingAny);
                if (d2 < 144f && exposed)
                {
                    DareProgress += dt;
                    if (DareProgress >= DareGoal)
                    {
                        CompleteActiveDare();
                    }
                }
            }
            else if (ActiveDareType == "walk_spot")
            {
                float dx = playerPos.x - lastWalkSamplePos.x;
                float dz = playerPos.z - lastWalkSamplePos.z;
                float step = (float)Math.Sqrt(dx * dx + dz * dz);
                if (step > 0.01f && step < 8f)
                {
                    DareProgress += step;
                    if (DareProgress >= DareGoal)
                    {
                        CompleteActiveDare();
                    }
                }
            }
        }

        public static void NotifyPhotoTakenForDare(SocialPhoto photo)
        {
            if (!IsActive || ActiveDareType != "public_photo" || photo == null) return;
            if (photo.IsNsfw || !string.IsNullOrEmpty(photo.CompanionName))
            {
                DareProgress = DareGoal;
                CompleteActiveDare();
            }
            else
            {
                Notify(L.T(
                    "【现场挑战】拍到了普通照片——需要再大胆一点或与 " + (ActiveContact != null ? ActiveContact.Name : "TA") + " 同框哦",
                    "[Dare] Normal photo taken — needs to be bolder or include " + (ActiveContact != null ? ActiveContact.Name : "them") + " in frame"));
            }
        }

        private static void CompleteActiveDare()
        {
            if (string.IsNullOrEmpty(ActiveDareType) || ActiveContact == null) return;
            string doneDesc = ActiveDareDesc;
            ActiveDareType = "";
            ActiveDareDesc = "";
            DareProgress = 0f;
            DareGoal = 0f;
            RebuildInteractOptions();
            string stageDisplay = StageNames.Display(PlayerData.stage.ToString());
            Notify(L.T(
                "【挑战成功】完成了 " + ActiveContact.Name + " 的现场挑战（好感/欲望大幅提升）！",
                "[Dare Complete] Finished " + ActiveContact.Name + "'s dare (Affection & Desire up)!"));
            ChatService.TriggerDareResultReply(ActiveContact, doneDesc, stageDisplay, true, SocialOverlay.RefreshIfOpen);
        }

        private static void CheckCaughtExposed(float d2)
        {
            if (ActiveContact == null || ActiveContact.Channel != "local") return;
            if (d2 > 36f || caughtExposedCooldown > 0f) return;

            try
            {
                VisualExposureSnapshot ve = VisualExposureBridge.GetSnapshot();
                bool veSeeingCompanion = false;
                if (ve.Active && activeNpc != null && activeNpc.npc != null)
                {
                    if (VisualExposureBridge.IsNpcVisuallySeeingPlayer(activeNpc.npc, 2.5f))
                    {
                        veSeeingCompanion = true;
                    }
                    else if (VisualExposureBridge.WasNpcRecentlyChecked(activeNpc.npc, 3.0f) && !ve.SeeingAny)
                    {
                        return;
                    }
                }

                if (!veSeeingCompanion && !ExposureHelper.IsPlayerActuallyExposed()) return;

                string partStr;
                if (veSeeingCompanion && !string.IsNullOrEmpty(ve.DescribeVisibleParts()))
                {
                    partStr = ve.DescribeVisibleParts();
                }
                else
                {
                    ExposedParts eff = ExposureHelper.GetEffectiveExposedParts();
                    partStr = eff != ExposedParts.None ? eff.ToString() : L.T("露出", "exposure");
                }
                caughtExposedCooldown = 90f;
                string stageDisplay = StageNames.Display(PlayerData.stage.ToString());
                ChatService.TriggerCaughtExposedEvent(
                    ActiveContact,
                    stageDisplay,
                    partStr,
                    SocialOverlay.RefreshIfOpen);
            }
            catch
            {
            }
        }

        private static void FacePlayer(Vector3 npcPos, Vector3 playerPos)
        {
            if (activeNpc == null || !activeNpc.IsAlive()) return;
            Vector3 look = new Vector3(playerPos.x - npcPos.x, 0f, playerPos.z - npcPos.z);
            if (look.sqrMagnitude < 0.001f) return;
            Quaternion rot = Quaternion.LookRotation(look);
            try
            {
                activeNpc.npc.Nca.NpcLocomotion.targetRotation = rot;
            }
            catch
            {
            }
        }

        private static void CreateInteractArea(Vector3 npcPos)
        {
            DestroyInteractArea();
            try
            {
                if (AssetReferencer.Instance == null ||
                    AssetReferencer.Instance.MultipleDroppedPrefabs == null ||
                    AssetReferencer.Instance.MultipleDroppedPrefabs.Length == 0)
                {
                    Plugin.Log.LogWarning("NpcSocial: AssetReferencer.MultipleDroppedPrefabs unavailable");
                    return;
                }
                Transform template = AssetReferencer.Instance.MultipleDroppedPrefabs[0].transform.Find("InteractArea");
                if (template == null)
                {
                    Plugin.Log.LogWarning("NpcSocial: InteractArea template not found");
                    return;
                }

                interactGo = UnityEngine.Object.Instantiate(template.gameObject);
                interactGo.SetActive(true);
                interactGo.transform.position = npcPos;
                interactGo.transform.localScale = new Vector3(5.6f, 0.64f, 5.6f);

                interactCtrl = interactGo.GetComponent<InteractAreaController>();
                interactCtrl.position = npcPos;
                interactCtrl.type = InteractType.SitChair;
                interactCtrl.DropItemType = DroppedItemManager.DropItemType.None;
                interactCtrl.Initialize(Il2CppActionFactory.From(OnInteractTriggered), ActiveContact.Name);
                RebuildInteractOptions();
                interactRegistered = false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: CreateInteractArea failed: " + e.Message);
                DestroyInteractArea();
            }
        }

        private static bool CanUseLookout(NpcContact c)
        {
            if (c == null) return false;
            if (c.Channel == "online") return c.Affection >= 25f || c.Visits >= 1;
            return c.KnowsSecret;
        }

        private static bool CanUseDare(NpcContact c)
        {
            if (c == null) return false;
            return c.Channel == "online" || c.KnowsSecret;
        }

        private static bool HasNativeIntimateMesh()
        {
            if (activeNpc == null || !activeNpc.IsAlive()) return false;
            try
            {
                return activeNpc.npc.Nca.AvatarComponent.MeshChipoSex != null;
            }
            catch
            {
                return false;
            }
        }

        private static void RebuildInteractOptions()
        {
            if (interactCtrl == null) return;
            List<InteractMenuItemModel> list = new List<InteractMenuItemModel>();
            list.Add(new InteractMenuItemModel
            {
                NameKey = L.T("当面聊两句", "Chat"),
                OnClick = Il2CppActionFactory.From(OnChooseChatInPerson)
            });
            list.Add(new InteractMenuItemModel
            {
                NameKey = Phase == VisitPhase.Following ? L.T("原地等我", "Wait Here") : L.T("一起走会儿", "Walk Together"),
                OnClick = Il2CppActionFactory.From(OnChooseToggleFollow)
            });
            list.Add(new InteractMenuItemModel
            {
                NameKey = L.T("一起合照", "Co-Photo"),
                OnClick = Il2CppActionFactory.From(OnChooseCoPhoto)
            });
            if (CanUseLookout(ActiveContact))
            {
                list.Add(new InteractMenuItemModel
                {
                    NameKey = Phase == VisitPhase.Lookout ? L.T("取消望风", "Stop Lookout") : L.T("帮我望风", "Keep Lookout"),
                    OnClick = Il2CppActionFactory.From(OnChooseToggleLookout)
                });
            }
            if (CanUseDare(ActiveContact))
            {
                list.Add(new InteractMenuItemModel
                {
                    NameKey = string.IsNullOrEmpty(ActiveDareType) ? L.T("接个现场挑战", "Take a Dare") : L.T("放弃当前挑战", "Drop Dare"),
                    OnClick = Il2CppActionFactory.From(OnChooseToggleDare)
                });
            }
            if (Plugin.EnableIntimateMode != null && Plugin.EnableIntimateMode.Value
                && ActiveContact != null && ActiveContact.IsIntimate())
            {
                list.Add(new InteractMenuItemModel
                {
                    NameKey = HasNativeIntimateMesh() ? L.T("亲密互动", "Intimate Action") : L.T("亲密贴近", "Get Close"),
                    OnClick = Il2CppActionFactory.From(OnChooseIntimate)
                });
            }
            list.Add(new InteractMenuItemModel
            {
                NameKey = L.T("先告别", "Goodbye"),
                OnClick = Il2CppActionFactory.From(OnChooseGoodbye)
            });

            int maxSlots = 7;
            try
            {
                InteractMenuPanelView view = InteractMenuPanelView.Instance;
                if (view != null && view.buttons != null && view.buttons.Length > 0)
                {
                    maxSlots = Math.Max(3, view.buttons.Length);
                }
            }
            catch
            {
            }
            if (list.Count > maxSlots)
            {
                InteractMenuItemModel goodbyeItem = list[list.Count - 1];
                while (list.Count > maxSlots - 1)
                {
                    list.RemoveAt(list.Count - 1);
                }
                list.Add(goodbyeItem);
            }

            interactOptions = new Il2CppReferenceArray<InteractMenuItemModel>(list.Count);
            try { interactCtrl.MenuAction.Clear(); } catch { }
            for (int i = 0; i < list.Count; i++)
            {
                interactOptions[i] = list[i];
                interactCtrl.MenuAction[i] = list[i];
            }
        }

        private static void UpdateInteractArea(Vector3 npcPos, Vector3 playerPos)
        {
            if (interactGo == null || interactCtrl == null) return;
            interactGo.transform.position = npcPos;
            interactCtrl.position = npcPos;

            float dist = Vector3.Distance(npcPos, playerPos);
            bool shouldRegister = dist < 3.6f && !SocialOverlay.IsOpen;
            if (shouldRegister && !interactRegistered)
            {
                try
                {
                    InteractManager.Register(InteractType.SitChair, interactCtrl);
                    interactRegistered = true;
                }
                catch
                {
                }
            }
            else if (!shouldRegister && interactRegistered)
            {
                try
                {
                    InteractManager.Unregister(InteractType.SitChair, interactCtrl);
                }
                catch
                {
                }
                interactRegistered = false;
            }
        }

        private static void DestroyInteractArea()
        {
            if (interactCtrl != null && interactRegistered)
            {
                try
                {
                    InteractManager.Unregister(interactCtrl.type, interactCtrl);
                }
                catch
                {
                }
            }
            interactRegistered = false;
            if (interactGo != null)
            {
                try
                {
                    UnityEngine.Object.DestroyImmediate(interactGo);
                }
                catch
                {
                }
            }
            interactGo = null;
            interactCtrl = null;
            interactOptions = null;
        }

        private static void OnInteractTriggered()
        {
            if ((Phase != VisitPhase.Arrived && Phase != VisitPhase.Following && Phase != VisitPhase.Lookout) || interactCtrl == null || interactOptions == null) return;
            try
            {
                RebuildInteractOptions();
                InteractManager.CurrentInteractModel = new InteractModel
                {
                    Controller = interactCtrl,
                    Type = InteractType.SitChair
                };
                InteractMenuPanelView.Open(interactOptions);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: InteractMenuPanelView.Open failed: " + e.Message);
            }
        }

        private static void OnChooseChatInPerson()
        {
            if ((Phase != VisitPhase.Arrived && Phase != VisitPhase.Following && Phase != VisitPhase.Lookout) || ActiveContact == null) return;
            chattedInPerson = true;
            SocialOverlay.OpenToContact(ActiveContact.Id);
        }

        private static void OnChooseCoPhoto()
        {
            if (ActiveContact == null || activeNpc == null || !activeNpc.IsAlive()) return;
            try
            {
                TrySetPhone(false);
                Vector3 npcPos = activeNpc.npc.GameObject.transform.position;
                FacePlayer(npcPos, PlayerData.position);
                activeNpc.SetStopped(true);
                activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TurnAround;
                if (Phase == VisitPhase.Following || Phase == VisitPhase.Lookout)
                {
                    Phase = VisitPhase.Arrived;
                    RebuildInteractOptions();
                }
            }
            catch
            {
            }
            string pErr;
            if (!PhotoCameraDirector.StartCamera(false, CameraReturnMode.None, "", out pErr))
            {
                Notify(string.IsNullOrEmpty(pErr) ? L.T("无法进入拍照模式", "Cannot enter camera mode") : pErr);
            }
        }

        private static void OnChooseToggleLookout()
        {
            if (ActiveContact == null || activeNpc == null || !activeNpc.IsAlive()) return;
            if (Phase == VisitPhase.Lookout)
            {
                Phase = VisitPhase.Arrived;
                phaseElapsed = 0f;
                RebuildInteractOptions();
                Notify(L.T(ActiveContact.Name + " 收起望风状态，回到你身边", ActiveContact.Name + " stopped lookout and returned beside you"));
                SocialOverlay.RefreshIfOpen();
            }
            else
            {
                Phase = VisitPhase.Lookout;
                phaseElapsed = 0f;
                lookoutAlertCooldown = 0f;
                lastLookoutTier = -1;
                LookoutStatusText = L.T("四周安全", "All Clear");
                TrySetPhone(false);
                activeNpc.SetStopped(true);
                activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TurnAround;
                RebuildInteractOptions();
                Notify(L.T(ActiveContact.Name + "：放心，我帮你盯着四周，有动静立刻提醒你！", ActiveContact.Name + ": Relax, I'll watch the street and warn you right away!"));
                SocialOverlay.RefreshIfOpen();
            }
        }

        private static void OnChooseToggleDare()
        {
            if (ActiveContact == null) return;
            if (!string.IsNullOrEmpty(ActiveDareType))
            {
                string oldDesc = ActiveDareDesc;
                ActiveDareType = "";
                ActiveDareDesc = "";
                DareProgress = 0f;
                DareGoal = 0f;
                RebuildInteractOptions();
                Notify(L.T("已放弃挑战：" + oldDesc, "Dropped dare: " + oldDesc));
                ChatService.TriggerDareResultReply(ActiveContact, oldDesc, StageNames.Display(PlayerData.stage.ToString()), false, SocialOverlay.RefreshIfOpen);
                SocialOverlay.RefreshIfOpen();
                return;
            }

            int pick = Rng.Next(3);
            if (pick == 0)
            {
                ActiveDareType = "expose_hold";
                ActiveDareDesc = L.T("在 TA 注视下保持大胆露出 5 秒", "Stay boldly exposed in front of them for 5s");
                DareProgress = 0f;
                DareGoal = 5f;
            }
            else if (pick == 1)
            {
                ActiveDareType = "public_photo";
                ActiveDareDesc = L.T("按 P 拍一张同框合照或 18+ 现场照", "Press P to take a co-photo or 18+ outdoor snap");
                DareProgress = 0f;
                DareGoal = 1f;
            }
            else
            {
                ActiveDareType = "walk_spot";
                ActiveDareDesc = L.T("在室外一起大胆漫步 25 米", "Walk 25m together outdoors while daring");
                DareProgress = 0f;
                DareGoal = 25f;
                try { lastWalkSamplePos = PlayerData.position; } catch { }
                if (activeNpc != null && activeNpc.IsAlive() && (Phase == VisitPhase.Arrived || Phase == VisitPhase.Lookout))
                {
                    Phase = VisitPhase.Following;
                    phaseElapsed = 0f;
                    dateWalkAccum = 0f;
                    try
                    {
                        TrySetPhone(false);
                        activeNpc.SetStopped(false);
                        activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;
                    }
                    catch
                    {
                    }
                }
            }
            RebuildInteractOptions();
            Notify(L.T("【接到现场挑战】" + ActiveContact.Name + "：" + ActiveDareDesc, "[Dare Accepted] " + ActiveContact.Name + ": " + ActiveDareDesc));
            SocialOverlay.RefreshIfOpen();
        }

        private static void OnChooseIntimate()
        {
            if (ActiveContact == null || activeNpc == null || !activeNpc.IsAlive()) return;
            if (Plugin.EnableIntimateMode == null || !Plugin.EnableIntimateMode.Value || !ActiveContact.IsIntimate())
            {
                Notify(L.T("当前尚未解锁该阶段亲密互动", "Intimate actions are not unlocked yet"));
                return;
            }

            if (HasNativeIntimateMesh())
            {
                try
                {
                    DestroyInteractArea();
                    TrySetPhone(false);
                    activeNpc.SetStopped(false);
                    activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;
                    SexManager.Instance.ActiveTraceSexPlayerNpc = activeNpc.npc;
                    SexManager.Instance.ActiveSex();
                    Phase = VisitPhase.Intimate;
                    phaseElapsed = 0f;
                    intimateElapsed = 0f;
                    intimateSeen = false;
                    SocialOverlay.RefreshIfOpen();
                    return;
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("NpcSocial: native intimate trigger failed: " + e.Message);
                }
            }

            // Tender close-moment branch for female NPCs or if SexManager didn't engage
            string stDisplay = StageNames.Display(PlayerData.stage.ToString());
            lock (SocialStore.Sync)
            {
                ActiveContact.Affection = Math.Min(100f, ActiveContact.Affection + 4f);
                ActiveContact.Desire = Math.Min(100f, ActiveContact.Desire + 5f);
                ActiveContact.Trust = Math.Min(100f, ActiveContact.Trust + 3f);
                ActiveContact.AddMemory(L.T("在" + stDisplay + "和真菜香亲密贴近了一会儿", "Shared a close tender moment with Manaka at " + stDisplay));
            }
            SocialStore.SaveNow();
            Notify(L.T(ActiveContact.Name + " 轻轻靠了过来，贴近你低声说了句悄悄话", ActiveContact.Name + " leaned in close and whispered softly"));
            ChatService.TriggerIntimateAfterglow(ActiveContact, stDisplay, false, SocialOverlay.RefreshIfOpen);
        }

        private static void OnChooseToggleFollow()
        {
            if (ActiveContact == null || activeNpc == null || !activeNpc.IsAlive()) return;
            if (Phase == VisitPhase.Arrived || Phase == VisitPhase.Lookout)
            {
                Phase = VisitPhase.Following;
                phaseElapsed = 0f;
                dateWalkAccum = 0f;
                try { lastWalkSamplePos = PlayerData.position; } catch { }
                TrySetPhone(false);
                activeNpc.SetStopped(false);
                activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TraceSexPlayer;
                RebuildInteractOptions();
                Notify(L.T(ActiveContact.Name + " 开始陪你一起散步", ActiveContact.Name + " started walking with you"));
                SocialOverlay.RefreshIfOpen();
            }
            else if (Phase == VisitPhase.Following)
            {
                Phase = VisitPhase.Arrived;
                phaseElapsed = 0f;
                activeNpc.SetStopped(true);
                activeNpc.npc.stateModel.CurrentState = NpcStateModel.State.TurnAround;
                RebuildInteractOptions();
                Notify(L.T(ActiveContact.Name + " 在原地等你", ActiveContact.Name + " is waiting here"));
                SocialOverlay.RefreshIfOpen();
            }
        }

        private static void OnChooseGoodbye()
        {
            if (Phase != VisitPhase.Arrived && Phase != VisitPhase.Following && Phase != VisitPhase.Lookout) return;
            pendingFollowContact = null;
            FinishWithGoodbye();
        }

        private static void FinishWithGoodbye()
        {
            NpcContact contact = ActiveContact;
            bool talked = chattedInPerson;
            string stageDisplay = StageNames.Display(PlayerData.stage.ToString());

            DestroyInteractArea();

            if (contact != null)
            {
                float gain = talked ? 7f : 4f;
                lock (SocialStore.Sync)
                {
                    contact.Visits++;
                    contact.Familiarity++;
                    contact.Affection = Math.Min(100f, contact.Affection + gain);
                    contact.Trust = Math.Min(100f, contact.Trust + 3f);
                    contact.LastVisitUnix = SocialStore.NowUnix();
                    contact.AddMemory(L.T(
                        "在" + stageDisplay + "见了面" +
                        (talked ? "并当面聊了一会儿" : "并打了个招呼") +
                        "（第" + contact.Visits + "次见面）",
                        "Met up at " + stageDisplay +
                        (talked ? " and chatted face-to-face" : " and said hi") +
                        " (Visit #" + contact.Visits + ")"));
                }
                SocialStore.SaveNow();
                Notify(L.T("与 " + contact.Name + " 道别了（好感 +" + (int)gain + "）", "Said goodbye to " + contact.Name + " (Affection +" + (int)gain + ")"));
                ChatService.TriggerSystemEventReply(contact, "after_goodbye", stageDisplay, talked, SocialOverlay.RefreshIfOpen);
            }

            if (activeNpc != null && activeNpc.IsAlive())
            {
                activeNpc.SetStopped(false);
                activeNpc.ClearWaypoints();
                activeNpc.AddWaypoint(spawnPos, true);
                Phase = VisitPhase.Leaving;
                phaseElapsed = 0f;
            }
            else
            {
                CleanupAll(false);
            }
            SocialOverlay.RefreshIfOpen();
        }

        private static void BeginLeaving(string notice)
        {
            DestroyInteractArea();
            if (!string.IsNullOrEmpty(notice)) Notify(notice);

            if (activeNpc != null && activeNpc.IsAlive())
            {
                activeNpc.SetStopped(false);
                activeNpc.ClearWaypoints();
                activeNpc.AddWaypoint(spawnPos, true);
                Phase = VisitPhase.Leaving;
                phaseElapsed = 0f;
            }
            else
            {
                CleanupAll(false);
            }
            SocialOverlay.RefreshIfOpen();
        }

        private static void CleanupAll(bool destroyNpc)
        {
            DestroyInteractArea();
            if (activeNpc != null)
            {
                try
                {
                    if (activeNpc.refCount > 0)
                    {
                        activeNpc.DecRef();
                    }
                    else if (destroyNpc)
                    {
                        activeNpc.Destroy();
                    }
                }
                catch
                {
                }
            }
            activeNpc = null;
            ActiveContact = null;
            Phase = VisitPhase.None;
            phaseElapsed = 0f;
            lastLookoutTier = -1;
            stuckCheckTimer = 0f;
            stuckCount = 0;
            chattedInPerson = false;
            phoneHeld = false;
            intimateSeen = false;
            intimateElapsed = 0f;
            ActiveDareType = "";
            ActiveDareDesc = "";
            DareProgress = 0f;
            DareGoal = 0f;
        }

        private static Vector3 PickWaypointInBands(float min1, float max1, float min2, float max2, bool preferFront)
        {
            Vector3 wp;
            if (TryPickWaypoint(min1, max1, preferFront, out wp)) return wp;
            if (TryPickWaypoint(min2, max2, preferFront, out wp)) return wp;
            return FallbackFrontPos();
        }

        private static Vector3 PickWaypointBetween(float minDistSq, float maxDistSq)
        {
            return PickWaypointBetween(minDistSq, maxDistSq, true);
        }

        private static Vector3 PickWaypointBetween(float minDistSq, float maxDistSq, bool preferFront)
        {
            Vector3 wp;
            if (TryPickWaypoint(minDistSq, maxDistSq, preferFront, out wp)) return wp;
            return FallbackFrontPos();
        }

        private static Vector3 FallbackFrontPos()
        {
            Vector3 p = PlayerData.position;
            Vector3 fwd, right;
            GetCameraAxesXZ(out fwd, out right);
            return new Vector3(p.x + fwd.x * 5.5f, p.y, p.z + fwd.z * 5.5f);
        }

        private static bool TryPickWaypoint(float minDistSq, float maxDistSq, bool preferFront, out Vector3 result)
        {
            result = Vector3.zero;
            Vector3 p = PlayerData.position;
            Vector3 fwd, right;
            GetCameraAxesXZ(out fwd, out right);
            List<Vector3> frontCandidates = new List<Vector3>();
            List<Vector3> allCandidates = new List<Vector3>();
            try
            {
                List<RoutePoint> points = NPCManager.GetAllRoutepoints();
                if (points != null)
                {
                    for (int i = 0; i < points.Count; i++)
                    {
                        RoutePoint rp = points[i];
                        if (rp == null) continue;
                        Vector3 wp = rp.Position;
                        if (Math.Abs(wp.y - p.y) > 3.5f) continue;
                        float dx = wp.x - p.x;
                        float dz = wp.z - p.z;
                        float d2 = dx * dx + dz * dz;
                        if (d2 > minDistSq && d2 < maxDistSq)
                        {
                            allCandidates.Add(wp);
                            if (preferFront)
                            {
                                float len = (float)Math.Sqrt(d2);
                                if (len > 0.01f && ((dx / len) * fwd.x + (dz / len) * fwd.z) > 0.15f)
                                {
                                    frontCandidates.Add(wp);
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            if (preferFront && frontCandidates.Count > 0)
            {
                result = frontCandidates[Rng.Next(frontCandidates.Count)];
                return true;
            }
            if (allCandidates.Count > 0)
            {
                result = allCandidates[Rng.Next(allCandidates.Count)];
                return true;
            }
            return false;
        }

        private static void Notify(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            try
            {
                MessagePanelView.AddMessage(message, MessagePanelView.MessageType.Log);
            }
            catch
            {
            }
        }
    }
}
