using System;
using System.Collections.Generic;
using ExposureUnnoticed2.Master.Stage;
using ExposureUnnoticed2.Object3D.NPC.Script;
using SFM_custom_mission_v2;

namespace NpcSocial
{
    public static class AmbientDirector
    {
        private static readonly System.Random Rng = new System.Random();

        private static StageType lastStage = StageType.None;
        private static float stageStayTimer;
        private static bool stageRollDone;
        private static float encounterCooldown = 20f;
        private static float dmCooldown = 50f;
        private static float feedCooldown = 35f;

        public static void Tick(float dt)
        {
            if (Plugin.PauseBackgroundEvents != null && Plugin.PauseBackgroundEvents.Value)
            {
                return;
            }

            StageType stage;
            bool gameover;
            try
            {
                stage = PlayerData.stage;
                gameover = PlayerData.gameover;
            }
            catch
            {
                return;
            }

            if (stage == StageType.None || gameover)
            {
                lastStage = StageType.None;
                stageStayTimer = 0f;
                stageRollDone = false;
                return;
            }

            if (encounterCooldown > 0f) encounterCooldown = Math.Max(0f, encounterCooldown - dt);
            if (dmCooldown > 0f) dmCooldown = Math.Max(0f, dmCooldown - dt);
            if (feedCooldown > 0f) feedCooldown = Math.Max(0f, feedCooldown - dt);

            if (stage != lastStage)
            {
                lastStage = stage;
                stageStayTimer = 0f;
                stageRollDone = false;
            }
            else
            {
                stageStayTimer += dt;
            }

            TryTickEncounter(stage);
            TryTickProactiveDm(stage);
            TryTickAmbientFeed();
        }

        private static void TryTickAmbientFeed()
        {
            if (Plugin.AutoAmbientFeed == null || !Plugin.AutoAmbientFeed.Value) return;
            if (feedCooldown > 0f) return;

            try
            {
                if (PlayerData.anysex || PlayerData.sexmode) return;
            }
            catch
            {
                return;
            }

            feedCooldown = 330f;
            ChatService.GenerateAmbientFeedBatch("online", 2, true, SocialOverlay.RefreshIfOpen);
        }

        private static void TryTickEncounter(StageType stage)
        {
            if (Plugin.AutoEncounters == null || !Plugin.AutoEncounters.Value) return;
            if (stage == StageType.Apart || stageRollDone || stageStayTimer < 6f || encounterCooldown > 0f) return;
            if (NpcPresenceManager.IsActive || SocialOverlay.IsOpen) return;

            try
            {
                if (NpcManager.Instance == null ||
                    PlayerData.stagechanged ||
                    PlayerData.iswatched ||
                    PlayerData.isshowingoff ||
                    PlayerData.anysex ||
                    PlayerData.sexmode ||
                    PlayerData.inopentoilet ||
                    PlayerData.BaseDetection > 0.25f)
                {
                    return;
                }
            }
            catch
            {
                return;
            }

            stageRollDone = true;
            string stageRaw = stage.ToString();
            List<NpcContact> matches = new List<NpcContact>();
            List<NpcContact> contacts = SocialStore.SnapshotContacts();
            for (int i = 0; i < contacts.Count; i++)
            {
                NpcContact c = contacts[i];
                if (c.PreferredStages == null) continue;
                for (int j = 0; j < c.PreferredStages.Count; j++)
                {
                    if (string.Equals(c.PreferredStages[j], stageRaw, StringComparison.OrdinalIgnoreCase))
                    {
                        matches.Add(c);
                        break;
                    }
                }
            }

            if (matches.Count == 0) return;

            NpcContact picked = matches[Rng.Next(matches.Count)];
            int chance = picked.Affection >= 30f ? 55 : 40;
            if (Rng.Next(100) >= chance)
            {
                encounterCooldown = 120f;
                return;
            }

            if (NpcPresenceManager.TryAutoEncounter(picked))
            {
                encounterCooldown = 300f;
            }
            else
            {
                encounterCooldown = 90f;
            }
        }

        private static void TryTickProactiveDm(StageType stage)
        {
            if (Plugin.ProactiveDms == null || !Plugin.ProactiveDms.Value) return;
            if (dmCooldown > 0f) return;
            if (NpcPresenceManager.IsActive) return;

            bool daytime;
            try
            {
                if (PlayerData.iswatched || PlayerData.anysex || PlayerData.sexmode)
                {
                    return;
                }
                daytime = PlayerData.isdaytime;
            }
            catch
            {
                return;
            }

            List<NpcContact> contacts = SocialStore.SnapshotContacts();
            List<NpcContact> candidates = new List<NpcContact>();
            for (int i = 0; i < contacts.Count; i++)
            {
                NpcContact c = contacts[i];
                if (!c.Unread && !ChatService.IsBusy(c.Id))
                {
                    candidates.Add(c);
                }
            }

            if (candidates.Count == 0)
            {
                dmCooldown = 120f;
                return;
            }

            if (Rng.Next(100) >= 38)
            {
                dmCooldown = 120f;
                return;
            }

            NpcContact chosen = null;
            if (!daytime)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (candidates[i].Channel == "online")
                    {
                        chosen = candidates[i];
                        break;
                    }
                }
            }
            if (chosen == null)
            {
                chosen = candidates[Rng.Next(candidates.Count)];
            }

            string kind = !daytime ? "night_ping" : (stage != StageType.Apart ? "enter_stage" : "idle_ping");
            string stageDisplay = StageNames.Display(stage.ToString());
            bool withProposal = chosen.Affection >= 20f && string.IsNullOrEmpty(chosen.PendingProposalType) && Rng.Next(100) < 35;
            dmCooldown = 260f;
            ChatService.SendProactiveDm(chosen, kind, stageDisplay, withProposal, SocialOverlay.RefreshIfOpen);
        }
    }
}
