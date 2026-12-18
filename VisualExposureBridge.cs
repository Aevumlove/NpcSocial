using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ExposureUnnoticed2.Object3D.NPC.Script;
using UnityEngine;

namespace NpcSocial
{
    internal struct VisualExposureSnapshot
    {
        public bool Available;
        public bool Active;
        public bool SeeingAny;
        public bool SeeingCrotch;
        public bool SeeingNipples;
        public bool SeeingPanties;
        public bool SeeingBra;
        public int SeeingNpcCount;
        public float NearestSeeingNpcDistance;
        public float CurrentRpBonus;

        public bool IsSeeingPrivateParts()
        {
            return SeeingCrotch || SeeingNipples;
        }

        public string DescribeVisibleParts()
        {
            List<string> parts = new List<string>();
            if (SeeingCrotch) parts.Add(L.T("私处", "Crotch"));
            if (SeeingNipples) parts.Add(L.T("胸部", "Chest"));
            if (SeeingPanties) parts.Add(L.T("内裤", "Panties"));
            if (SeeingBra) parts.Add(L.T("内衣", "Bra"));
            return parts.Count > 0 ? string.Join("/", parts.ToArray()) : "";
        }
    }

    internal static class VisualExposureBridge
    {
        private static bool probed;
        private static Type apiType;
        private static PropertyInfo propIsEnabled;
        private static PropertyInfo propIsSeeingAny;
        private static PropertyInfo propIsSeeingCrotch;
        private static PropertyInfo propIsSeeingNipples;
        private static PropertyInfo propIsSeeingPanties;
        private static PropertyInfo propIsSeeingBra;
        private static PropertyInfo propSeeingNpcCount;
        private static PropertyInfo propNearestSeeingDist;
        private static PropertyInfo propCurrentRpBonus;

        private static Type engineType;
        private static FieldInfo fieldTrackStates;
        private static bool trackFieldsProbed;
        private static FieldInfo fieldLastAnyHitTime;
        private static FieldInfo fieldLastCheckedTime;

        private static void EnsureProbed()
        {
            if (probed) return;
            probed = true;
            try
            {
                Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < asms.Length; i++)
                {
                    Assembly a = asms[i];
                    if (a == null) continue;
                    if (apiType == null)
                    {
                        apiType = a.GetType("SfmFix.VisualExposure.VisualExposureApi", false);
                    }
                    if (engineType == null)
                    {
                        engineType = a.GetType("SfmFix.VisualExposure.VisualExposureEngine", false);
                    }
                    if (apiType != null && engineType != null) break;
                }

                BindingFlags statFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                if (apiType != null)
                {
                    propIsEnabled = apiType.GetProperty("IsEnabled", statFlags);
                    propIsSeeingAny = apiType.GetProperty("IsSeeingAny", statFlags);
                    propIsSeeingCrotch = apiType.GetProperty("IsSeeingCrotch", statFlags);
                    propIsSeeingNipples = apiType.GetProperty("IsSeeingNipples", statFlags);
                    propIsSeeingPanties = apiType.GetProperty("IsSeeingPanties", statFlags);
                    propIsSeeingBra = apiType.GetProperty("IsSeeingBra", statFlags);
                    propSeeingNpcCount = apiType.GetProperty("SeeingNpcCount", statFlags);
                    propNearestSeeingDist = apiType.GetProperty("NearestSeeingNpcDistance", statFlags);
                    propCurrentRpBonus = apiType.GetProperty("CurrentRpBonus", statFlags);
                }

                if (engineType != null)
                {
                    fieldTrackStates = engineType.GetField("TrackStates", statFlags);
                }
            }
            catch
            {
                apiType = null;
                engineType = null;
            }
        }

        private static bool ReadBool(PropertyInfo prop)
        {
            if (prop == null) return false;
            try
            {
                object v = prop.GetValue(null, null);
                return v is bool && (bool)v;
            }
            catch
            {
                return false;
            }
        }

        private static int ReadInt(PropertyInfo prop)
        {
            if (prop == null) return 0;
            try
            {
                object v = prop.GetValue(null, null);
                return v is int ? (int)v : 0;
            }
            catch
            {
                return 0;
            }
        }

        private static float ReadFloat(PropertyInfo prop)
        {
            if (prop == null) return 0f;
            try
            {
                object v = prop.GetValue(null, null);
                return v is float ? (float)v : 0f;
            }
            catch
            {
                return 0f;
            }
        }

        public static bool IsPluginDetected()
        {
            EnsureProbed();
            return apiType != null;
        }

        public static bool IsBridgeEnabledAndActive()
        {
            if (Plugin.UseVisualExposureBridge != null && !Plugin.UseVisualExposureBridge.Value) return false;
            return GetSnapshot().Active;
        }

        public static VisualExposureSnapshot GetSnapshot()
        {
            EnsureProbed();
            VisualExposureSnapshot snap = new VisualExposureSnapshot();
            if (apiType == null) return snap;

            snap.Available = true;
            bool veEnabled = ReadBool(propIsEnabled);
            bool cfgEnabled = Plugin.UseVisualExposureBridge == null || Plugin.UseVisualExposureBridge.Value;
            snap.Active = veEnabled && cfgEnabled;
            if (!snap.Active) return snap;

            snap.SeeingAny = ReadBool(propIsSeeingAny);
            snap.SeeingCrotch = ReadBool(propIsSeeingCrotch);
            snap.SeeingNipples = ReadBool(propIsSeeingNipples);
            snap.SeeingPanties = ReadBool(propIsSeeingPanties);
            snap.SeeingBra = ReadBool(propIsSeeingBra);
            snap.SeeingNpcCount = ReadInt(propSeeingNpcCount);
            snap.NearestSeeingNpcDistance = ReadFloat(propNearestSeeingDist);
            snap.CurrentRpBonus = ReadFloat(propCurrentRpBonus);
            return snap;
        }

        public static bool TryGetNpcTrackTimes(NpcController npc, out float lastAnyHitTime, out float lastCheckedTime)
        {
            lastAnyHitTime = 0f;
            lastCheckedTime = 0f;
            EnsureProbed();
            if (npc == null || fieldTrackStates == null) return false;

            try
            {
                IDictionary dict = fieldTrackStates.GetValue(null) as IDictionary;
                if (dict == null || dict.Count == 0) return false;

                object state = null;
                if (npc.GameObject != null)
                {
                    int id = npc.GameObject.GetInstanceID();
                    if (dict.Contains(id))
                    {
                        state = dict[id];
                    }
                }
                if (state == null) return false;

                if (!trackFieldsProbed)
                {
                    trackFieldsProbed = true;
                    Type stType = state.GetType();
                    BindingFlags instFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                    fieldLastAnyHitTime = stType.GetField("LastAnyHitTime", instFlags);
                    fieldLastCheckedTime = stType.GetField("LastCheckedTime", instFlags);
                }

                if (fieldLastAnyHitTime != null)
                {
                    object v1 = fieldLastAnyHitTime.GetValue(state);
                    if (v1 is float) lastAnyHitTime = (float)v1;
                }
                if (fieldLastCheckedTime != null)
                {
                    object v2 = fieldLastCheckedTime.GetValue(state);
                    if (v2 is float) lastCheckedTime = (float)v2;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsNpcVisuallySeeingPlayer(NpcController npc, float maxAgeSec)
        {
            float hitTime, checkedTime;
            if (!TryGetNpcTrackTimes(npc, out hitTime, out checkedTime)) return false;
            return hitTime > 0f && (Time.time - hitTime) <= maxAgeSec;
        }

        public static bool WasNpcRecentlyChecked(NpcController npc, float maxAgeSec)
        {
            float hitTime, checkedTime;
            if (!TryGetNpcTrackTimes(npc, out hitTime, out checkedTime)) return false;
            return checkedTime > 0f && (Time.time - checkedTime) <= maxAgeSec;
        }
    }
}
