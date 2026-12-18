using System;
using System.Collections.Generic;
using System.Text;

namespace NpcSocial
{
    public class SocialSaveData
    {
        public int Version { get; set; }
        public List<NpcContact> Contacts { get; set; }
        public List<SocialPost> Posts { get; set; }
        public List<SocialNotification> Notifications { get; set; }
        public List<SocialRoom> Rooms { get; set; }
        public List<SocialPhoto> Photos { get; set; }
        public List<AmbientAccount> AmbientAccounts { get; set; }
        public List<string> BlockedUsers { get; set; }
        public List<string> FollowedUsers { get; set; }
        public string SkylineBio { get; set; }
        public string LocalBio { get; set; }
        public string PlayerPersona { get; set; }

        public SocialSaveData()
        {
            Version = 2;
            Contacts = new List<NpcContact>();
            Posts = new List<SocialPost>();
            Notifications = new List<SocialNotification>();
            Rooms = new List<SocialRoom>();
            Photos = new List<SocialPhoto>();
            AmbientAccounts = new List<AmbientAccount>();
            BlockedUsers = new List<string>();
            FollowedUsers = new List<string>();
            SkylineBio = L.T("深夜散步与随拍 · 匿名账号", "Late-night walks & snapshots · Alt account");
            LocalBio = L.T("樱台公寓普通住户 · 日常记录", "Sakuradai Apt resident · Daily notes");
            PlayerPersona = L.T(
                "表面上是樱台公寓里文静安分的女学生真菜香，只有深夜在里网才会流露更大胆、渴望被注视的一面。",
                "Outwardly Manaka is a quiet, well-behaved college student living at Sakuradai Apt—only online late at night does she let out her daring exhibitionist side.");
        }
    }

    public class NpcContact
    {
        public string Id { get; set; }
        public bool IsDynamic { get; set; }
        public string Name { get; set; }
        public string Tag { get; set; }
        public string Channel { get; set; }

        public string AvatarType { get; set; }
        public int Body { get; set; }
        public int Hair { get; set; }
        public int Face { get; set; }
        public float Size { get; set; }

        public string Personality { get; set; }
        public string Style { get; set; }
        public List<string> PreferredStages { get; set; }

        public float Affection { get; set; }
        public float Trust { get; set; }
        public float Desire { get; set; }
        public int Familiarity { get; set; }
        public float Suspicion { get; set; }
        public bool KnowsPrivate { get; set; }
        public bool KnowsSecret { get; set; }
        public bool ShowdownSent { get; set; }

        public int Visits { get; set; }
        public double LastVisitUnix { get; set; }
        public bool Unread { get; set; }
        public string PendingProposalType { get; set; }
        public string PendingProposalText { get; set; }
        public double PendingProposalUnix { get; set; }
        public List<string> Memory { get; set; }
        public List<SocialChatMessage> Chat { get; set; }

        public NpcContact()
        {
            Id = "";
            Name = "";
            Tag = "";
            Channel = "local";
            AvatarType = "NewFemale";
            Size = 1f;
            Personality = "";
            Style = "";
            PendingProposalType = "";
            PendingProposalText = "";
            PreferredStages = new List<string>();
            Memory = new List<string>();
            Chat = new List<SocialChatMessage>();
        }

        public bool IsIntimate()
        {
            return Affection >= 80f && Desire >= 70f && Trust >= 60f;
        }

        public string StageLabel()
        {
            if (Affection >= 80f && Desire >= 70f && Trust >= 60f) return L.T("亲密", "Intimate");
            if (Affection >= 60f && Desire >= 45f && Trust >= 40f) return L.T("暧昧", "Flirty");
            if (Affection >= 30f && Familiarity >= 4) return L.T("熟人", "Acquaintance");
            return L.T("陌生", "Stranger");
        }

        public string NextStageSummary(out float progress01)
        {
            if (Affection >= 80f && Desire >= 70f && Trust >= 60f)
            {
                progress01 = 1f;
                return L.T("亲密 · 已到最高阶段", "Intimate · Max tier reached");
            }
            if (Affection >= 60f && Desire >= 45f && Trust >= 40f)
            {
                progress01 = Math.Max(0f, Math.Min(1f, Affection / 80f));
                List<string> unmet = new List<string>();
                if (Affection < 80f) unmet.Add(L.T("好感 ", "Affection ") + Math.Round(Affection) + "/80");
                if (Trust < 60f) unmet.Add(L.T("信任 ", "Trust ") + Math.Round(Trust) + "/60");
                if (Desire < 70f) unmet.Add(L.T("欲望 ", "Desire ") + Math.Round(Desire) + "/70");
                return L.T("距离「亲密」还需：", "To Intimate: ") + string.Join(" · ", unmet.ToArray());
            }
            if (Affection >= 30f && Familiarity >= 4)
            {
                progress01 = Math.Max(0f, Math.Min(1f, Affection / 60f));
                List<string> unmet = new List<string>();
                if (Affection < 60f) unmet.Add(L.T("好感 ", "Affection ") + Math.Round(Affection) + "/60");
                if (Trust < 40f) unmet.Add(L.T("信任 ", "Trust ") + Math.Round(Trust) + "/40");
                if (Desire < 45f) unmet.Add(L.T("欲望 ", "Desire ") + Math.Round(Desire) + "/45");
                return L.T("距离「暧昧」还需：", "To Flirty: ") + string.Join(" · ", unmet.ToArray());
            }
            progress01 = Math.Max(0f, Math.Min(1f, Affection / 30f));
            List<string> reqs = new List<string>();
            if (Affection < 30f) reqs.Add(L.T("好感 ", "Affection ") + Math.Round(Affection) + "/30");
            if (Familiarity < 4) reqs.Add(L.T("聊过 ", "Chats ") + Familiarity + "/4");
            return L.T("距离「熟人」还需：", "To Acquaintance: ") + string.Join(" · ", reqs.ToArray());
        }

        public void AddMemory(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (Memory == null) Memory = new List<string>();
            string clean = text.Trim();
            if (clean.Length > 200) clean = clean.Substring(0, 200);
            Memory.Add(clean);
            while (Memory.Count > 60)
            {
                Memory.RemoveAt(0);
            }
        }
    }

    public class SocialChatMessage
    {
        public bool FromMe { get; set; }
        public string Text { get; set; }
        public double Unix { get; set; }
        public bool System { get; set; }
        public string RelationNote { get; set; }
        public string ImagePath { get; set; }
        public string ImageDesc { get; set; }
        public string ReplyToText { get; set; }

        public SocialChatMessage()
        {
            Text = "";
            RelationNote = "";
            ImagePath = "";
            ImageDesc = "";
            ReplyToText = "";
        }
    }

    public class SocialPost
    {
        public string Id { get; set; }
        public string Channel { get; set; }
        public string AuthorId { get; set; }
        public string AuthorName { get; set; }
        public string AuthorTag { get; set; }
        public string StageDisplay { get; set; }
        public string StatusTag { get; set; }
        public string Caption { get; set; }
        public double Unix { get; set; }
        public int Likes { get; set; }
        public bool LikedByMe { get; set; }
        public bool Nsfw { get; set; }
        public bool IsWitnessPost { get; set; }
        public bool WitnessMasked { get; set; }
        public string WitnessFaceHiddenReason { get; set; }
        public bool FaceCensored { get; set; }
        public string Visibility { get; set; }
        public bool LocalVisible { get; set; }
        public int Views { get; set; }
        public string ImagePath { get; set; }
        public string ImageDesc { get; set; }
        public List<string> ExtraImages { get; set; }
        public List<string> HiddenFrom { get; set; }
        public List<string> Tags { get; set; }
        public List<SocialPostComment> Comments { get; set; }

        public SocialPost()
        {
            Id = "";
            Channel = "local";
            AuthorId = "";
            AuthorName = "";
            AuthorTag = "";
            StageDisplay = "";
            StatusTag = "";
            Caption = "";
            Visibility = "public";
            Views = 1;
            ImagePath = "";
            ImageDesc = "";
            WitnessFaceHiddenReason = "";
            ExtraImages = new List<string>();
            HiddenFrom = new List<string>();
            Tags = new List<string>();
            Comments = new List<SocialPostComment>();
        }
    }

    public class SocialPostComment
    {
        public string AuthorName { get; set; }
        public string Text { get; set; }
        public string ReplyTo { get; set; }
        public double Unix { get; set; }
        public bool FromMe { get; set; }
        public string ImagePath { get; set; }
        public string ImageDesc { get; set; }

        public SocialPostComment()
        {
            AuthorName = "";
            Text = "";
            ReplyTo = "";
            ImagePath = "";
            ImageDesc = "";
        }
    }

    public class SocialNotification
    {
        public string Id { get; set; }
        public string Channel { get; set; }
        public string ContactId { get; set; }
        public string PostId { get; set; }
        public string Text { get; set; }
        public double Unix { get; set; }
        public bool Read { get; set; }

        public SocialNotification()
        {
            Id = "";
            Channel = "local";
            ContactId = "";
            PostId = "";
            Text = "";
        }
    }

    public class SocialRoom
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Channel { get; set; }
        public string Desc { get; set; }
        public List<string> Members { get; set; }
        public List<SocialRoomMessage> Messages { get; set; }
        public bool Unread { get; set; }

        public SocialRoom()
        {
            Id = "";
            Name = "";
            Channel = "local";
            Desc = "";
            Members = new List<string>();
            Messages = new List<SocialRoomMessage>();
        }
    }

    public class SocialRoomMessage
    {
        public string From { get; set; }
        public string Text { get; set; }
        public double Unix { get; set; }
        public bool FromMe { get; set; }
        public string ImagePath { get; set; }
        public string ImageDesc { get; set; }

        public SocialRoomMessage()
        {
            From = "";
            Text = "";
            ImagePath = "";
            ImageDesc = "";
        }
    }

    public class SocialPhoto
    {
        public string Id { get; set; }
        public string ImagePath { get; set; }
        public string StageDisplay { get; set; }
        public bool Daytime { get; set; }
        public bool IsNsfw { get; set; }
        public float Aspect { get; set; }
        public double Unix { get; set; }
        public string SceneMeta { get; set; }
        public string AiDescription { get; set; }
        public bool AiAnalyzed { get; set; }
        public string AiStatus { get; set; }
        public string CompanionId { get; set; }
        public string CompanionName { get; set; }
        public bool PlayerInFrame { get; set; }
        public bool FaceVisible { get; set; }
        public float FaceU { get; set; }
        public float FaceV { get; set; }
        public float FaceRadius { get; set; }
        public bool IsFaceCensored { get; set; }
        public string OriginalImagePath { get; set; }

        public SocialPhoto()
        {
            Id = "";
            ImagePath = "";
            StageDisplay = "";
            Aspect = 1.777f;
            SceneMeta = "";
            AiDescription = "";
            AiStatus = "";
            CompanionId = "";
            CompanionName = "";
            OriginalImagePath = "";
        }

        public string EffectiveDescription()
        {
            if (!string.IsNullOrWhiteSpace(AiDescription)) return AiDescription;
            if (!string.IsNullOrWhiteSpace(SceneMeta)) return SceneMeta;
            return string.IsNullOrEmpty(StageDisplay)
                ? L.T("游戏现场照片", "In-game snapshot")
                : L.T(StageDisplay + "的现场照片", "Snapshot at " + StageDisplay);
        }
    }

    public class AmbientAccount
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Channel { get; set; }
        public string Gender { get; set; }
        public string Tag { get; set; }
        public string Bio { get; set; }
        public string Personality { get; set; }
        public string Style { get; set; }
        public List<string> PreferredStages { get; set; }
        public string AvatarType { get; set; }
        public int Body { get; set; }
        public int Hair { get; set; }
        public int Face { get; set; }
        public float Size { get; set; }
        public bool Promoted { get; set; }

        public AmbientAccount()
        {
            Id = "";
            Name = "";
            Channel = "online";
            Gender = "female";
            Tag = "";
            Bio = "";
            Personality = "";
            Style = "";
            PreferredStages = new List<string>();
            AvatarType = "NewFemale";
            Size = 1f;
        }
    }

    public class TrendingTopic
    {
        public string Tag;
        public int PostCount;
        public int Heat;
        public bool IsHot;
        public bool IsExplosive;
        public bool HasWitness;

        public TrendingTopic()
        {
            Tag = "";
        }
    }

    public static class TimeFmt
    {
        private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static string Ago(double unix)
        {
            if (unix <= 0) return L.T("刚刚", "Just now");
            double now = SocialStore.NowUnix();
            double d = now - unix;
            if (d < 60.0) return L.T("刚刚", "Just now");
            if (d < 3600.0) return ((int)Math.Round(d / 60.0)) + L.T(" 分钟前", "m ago");
            if (d < 86400.0) return ((int)Math.Round(d / 3600.0)) + L.T(" 小时前", "h ago");
            return ((int)Math.Round(d / 86400.0)) + L.T(" 天前", "d ago");
        }

        public static string Hhmm(double unix)
        {
            if (unix <= 0) return "";
            try
            {
                DateTime local = Epoch.AddSeconds(unix).ToLocalTime();
                DateTime now = DateTime.Now;
                if (local.Date == now.Date) return local.ToString("HH:mm");
                return local.ToString("MM-dd HH:mm");
            }
            catch
            {
                return "";
            }
        }
    }

    public static class StageNames
    {
        public static string Display(string stageName)
        {
            if (string.IsNullOrEmpty(stageName)) return L.T("未知区域", "Unknown Area");
            if (L.IsEn)
            {
                switch (stageName)
                {
                    case "Apart": return "Apartment";
                    case "Residence": return "Sakuradai";
                    case "Convenience": return "Convenience Store";
                    case "Park": return "Park";
                    case "Street": return "Street";
                    case "City": return "Downtown";
                    case "TokyoStreet": return "Tokyo Street";
                    case "Suburbs": return "Suburbs";
                    case "FashionShop": return "Fashion Shop";
                    case "BarberShop": return "Barber Shop";
                    case "Laundry": return "Laundromat";
                    case "ShoppingMall": return "Shopping Mall";
                    case "StationFront": return "Station Plaza";
                    case "Underpass": return "Underpass";
                    case "Mansion": return "Luxury Condo";
                    case "None": return "Main Menu";
                    default: return stageName;
                }
            }
            switch (stageName)
            {
                case "Apart": return "公寓";
                case "Residence": return "住宅区";
                case "Convenience": return "便利店";
                case "Park": return "公园";
                case "Street": return "街道";
                case "City": return "市区";
                case "TokyoStreet": return "东京街";
                case "Suburbs": return "郊区";
                case "FashionShop": return "服装店";
                case "BarberShop": return "理发店";
                case "Laundry": return "洗衣房";
                case "ShoppingMall": return "购物中心";
                case "StationFront": return "站前广场";
                case "Underpass": return "地下通道";
                case "Mansion": return "高级公寓";
                case "None": return "主菜单";
                default: return stageName;
            }
        }
    }
}
