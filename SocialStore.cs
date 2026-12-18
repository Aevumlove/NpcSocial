using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace NpcSocial
{
    public static class SocialStore
    {
        public const int MaxDynamicContacts = 10;
        public static readonly object Sync = new object();
        public static SocialSaveData Data;
        private static readonly System.Random StoreRng = new System.Random();

        public static string DataDir { get; private set; }
        private static string savePath;
        private static bool dirty;
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly JsonSerializerOptions ReadOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };
        private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        public static string SaveFilePath
        {
            get { return savePath ?? ""; }
        }

        public static double NowUnix()
        {
            TimeSpan span = DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return span.TotalSeconds;
        }

        public static void Load(string dir)
        {
            lock (Sync)
            {
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                DataDir = dir;
                savePath = Path.Combine(dir, "save.json");
                Data = null;

                if (File.Exists(savePath))
                {
                    try
                    {
                        string json = File.ReadAllText(savePath, Encoding.UTF8);
                        if (!string.IsNullOrWhiteSpace(json))
                        {
                            Data = JsonSerializer.Deserialize<SocialSaveData>(json, ReadOptions);
                        }
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning("NpcSocial: failed to load save.json, backing up: " + e.Message);
                        try
                        {
                            string backup = savePath + ".corrupt." + DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                            File.Copy(savePath, backup, true);
                        }
                        catch
                        {
                        }
                        Data = null;
                    }
                }

                bool needWrite = false;
                if (Data == null || Data.Contacts == null || Data.Contacts.Count == 0)
                {
                    Data = CreateDefaultSave();
                    needWrite = true;
                }
                else
                {
                    needWrite = NormalizeData(Data);
                }

                dirty = false;
                if (needWrite)
                {
                    SaveInternal();
                }
            }
        }

        public static void ResetToDefault()
        {
            lock (Sync)
            {
                Data = CreateDefaultSave();
                SaveInternal();
            }
        }

        private static SocialSaveData CreateDefaultSave()
        {
            double now = NowUnix();
            SocialSaveData data = new SocialSaveData();
            data.Version = 2;
            data.SkylineBio = L.T("深夜散步与随拍 · 匿名账号", "Late-night walks & candid snaps · Anonymous");
            data.LocalBio = L.T("樱台公寓普通住户 · 日常记录", "Sakuradai Apt. resident · Everyday notes");
            data.PlayerPersona = L.T(
                "表面上是樱台公寓里文静安分的女学生真菜香，只有深夜在里网才会流露更大胆、渴望被注视的一面。",
                "Quiet, well-behaved college student Manaka in Sakuradai Apt. by day — secretly craving attention and daring thrills late at night on Skyline.");

            NpcContact rin = new NpcContact();
            rin.Id = "npc_local_rin";
            rin.Name = L.T("藤原凛", "Rin Fujiwara");
            rin.Tag = L.T("现实 · 樱台公寓邻居", "Real Life · Sakuradai Neighbor");
            rin.Channel = "local";
            rin.AvatarType = "NewFemale";
            rin.Body = 2;
            rin.Hair = 3;
            rin.Face = 1;
            rin.Size = 0.98f;
            rin.Personality = L.T(
                "住在樱台公寓隔壁层的大学学姐，温和细心，平时把真菜香当成认真的普通学妹，偶尔在楼下或便利店偶遇，不知道她网上的秘密。",
                "An upperclassman living one floor away in Sakuradai Apartments. Gentle and attentive, sees Manaka as a sweet, diligent junior and knows nothing about her secret nightlife.");
            rin.Style = L.T("日常自然、温柔简短、像朋友发消息。", "Warm, casual, brief, like texting a close friend.");
            rin.PreferredStages = new List<string> { "Residence", "Convenience", "Park" };
            rin.Affection = 15f;
            rin.Trust = 12f;
            rin.Desire = 0f;
            rin.Familiarity = 2;
            rin.Suspicion = 0f;
            rin.KnowsSecret = false;
            rin.Visits = 0;
            rin.LastVisitUnix = 0;
            rin.Unread = true;
            rin.Memory = new List<string>
            {
                L.T("住在樱台公寓隔壁层的学姐，平时会一起聊聊附近便利店和日常。", "Upperclassman neighbor at Sakuradai Apt.; chats about nearby shops and daily life.")
            };
            rin.Chat = new List<SocialChatMessage>
            {
                new SocialChatMessage
                {
                    FromMe = false,
                    Text = L.T("真菜香，我刚回樱台这边。你今天要是在外面的话，随时叫我出来走走呀。", "Hey Manaka, just got back to Sakuradai. Text me if you're out today and want to walk around together!"),
                    Unix = now - 120.0,
                    System = false
                }
            };

            NpcContact ren = new NpcContact();
            ren.Id = "npc_online_ren";
            ren.Name = "Ren";
            ren.Tag = L.T("网友 · 同城夜聊", "Online · Night Owl");
            ren.Channel = "online";
            ren.AvatarType = "NewMale";
            ren.Body = 1;
            ren.Hair = 2;
            ren.Face = 0;
            ren.Size = 1.03f;
            ren.Personality = L.T(
                "同城夜聊认识的网友，说话轻松带点调侃，好奇心强但尊重边界，很想约真菜香在线下见一面。",
                "A local night-owl friend you met on Skyline. Playful and teasing, curious yet respectful of boundaries, eager to meet up offline.");
            ren.Style = L.T("随性简短、偶尔打趣、口语化。", "Casual, witty, concise, conversational.");
            ren.PreferredStages = new List<string> { "StationFront", "Street", "ShoppingMall", "Park" };
            ren.Affection = 10f;
            ren.Trust = 6f;
            ren.Desire = 5f;
            ren.Familiarity = 1;
            ren.Suspicion = 0f;
            ren.KnowsSecret = false;
            ren.Visits = 0;
            ren.LastVisitUnix = 0;
            ren.Unread = true;
            ren.Memory = new List<string>
            {
                L.T("同城夜聊认识的网友，只知道你的网名，还没正式线下见过面。", "Met through late-night local chat on Skyline; only knows M-chan online so far.")
            };
            ren.Chat = new List<SocialChatMessage>
            {
                new SocialChatMessage
                {
                    FromMe = false,
                    Text = L.T("晚上好啊。我这几天常在站前广场和商店街那边晃，你什么时候方便出来碰个面？", "Evening! I've been hanging around Station Plaza and Shopping Street lately — when are you free to meet up?"),
                    Unix = now - 60.0,
                    System = false
                }
            };

            data.Contacts.Add(rin);
            data.Contacts.Add(CreateDefaultAya(now));
            data.Contacts.Add(ren);

            SeedDefaultAmbientAccounts(data);
            SeedDefaultPosts(data, now);
            SeedInitialSkylineBackgroundPosts(data, now);
            SeedDefaultNotifications(data, now);
            SeedDefaultRooms(data, now);
            return data;
        }

        private struct AppearancePreset
        {
            public string AvatarType;
            public int Body;
            public int Hair;
            public int Face;
            public float Size;

            public AppearancePreset(string avatarType, int body, int hair, int face, float size)
            {
                AvatarType = avatarType;
                Body = body;
                Hair = hair;
                Face = face;
                Size = size;
            }
        }

        private static readonly AppearancePreset[] FemalePresets = new AppearancePreset[]
        {
            new AppearancePreset("NewFemale", 0, 1, 0, 0.97f),
            new AppearancePreset("NewFemale", 1, 2, 1, 0.99f),
            new AppearancePreset("NewFemale", 2, 4, 0, 1.00f),
            new AppearancePreset("NewFemale", 0, 3, 2, 0.95f),
            new AppearancePreset("NewFemale", 1, 0, 1, 1.01f),
            new AppearancePreset("NewFemale", 2, 1, 2, 0.97f)
        };

        private static readonly AppearancePreset[] MalePresets = new AppearancePreset[]
        {
            new AppearancePreset("NewMale", 0, 1, 1, 1.02f),
            new AppearancePreset("NewMale", 2, 0, 0, 1.04f),
            new AppearancePreset("NewMale", 1, 3, 1, 1.00f),
            new AppearancePreset("NewMale", 0, 2, 2, 1.03f),
            new AppearancePreset("NewMale", 2, 1, 1, 1.01f),
            new AppearancePreset("NewMale", 1, 0, 2, 1.05f)
        };

        public static void AssignSafeAppearance(string gender, out string avatarType, out int body, out int hair, out int face, out float size)
        {
            bool isMale = string.Equals(gender, "male", StringComparison.OrdinalIgnoreCase);
            AppearancePreset[] pool = isMale ? MalePresets : FemalePresets;
            List<AppearancePreset> unused = new List<AppearancePreset>();
            lock (Sync)
            {
                for (int i = 0; i < pool.Length; i++)
                {
                    AppearancePreset p = pool[i];
                    bool used = false;
                    if (Data != null && Data.Contacts != null)
                    {
                        for (int j = 0; j < Data.Contacts.Count; j++)
                        {
                            NpcContact c = Data.Contacts[j];
                            if (string.Equals(c.AvatarType, p.AvatarType, StringComparison.OrdinalIgnoreCase)
                                && c.Body == p.Body && c.Hair == p.Hair && c.Face == p.Face)
                            {
                                used = true;
                                break;
                            }
                        }
                    }
                    if (!used) unused.Add(p);
                }
            }
            AppearancePreset picked = unused.Count > 0
                ? unused[StoreRng.Next(unused.Count)]
                : pool[StoreRng.Next(pool.Length)];
            avatarType = picked.AvatarType;
            body = picked.Body;
            hair = picked.Hair;
            face = picked.Face;
            size = picked.Size;
        }

        private static AmbientAccount MakeAmbient(
            string id,
            string name,
            string channel,
            string gender,
            string tag,
            string bio,
            string personality,
            string style,
            string[] stages,
            int presetIdx)
        {
            AppearancePreset[] pool = gender == "male" ? MalePresets : FemalePresets;
            AppearancePreset pr = pool[Math.Abs(presetIdx) % pool.Length];
            return new AmbientAccount
            {
                Id = id,
                Name = name,
                Channel = channel,
                Gender = gender,
                Tag = tag,
                Bio = bio,
                Personality = personality,
                Style = style,
                PreferredStages = stages != null ? new List<string>(stages) : new List<string>(),
                AvatarType = pr.AvatarType,
                Body = pr.Body,
                Hair = pr.Hair,
                Face = pr.Face,
                Size = pr.Size,
                Promoted = false
            };
        }

        private static void SeedDefaultAmbientAccounts(SocialSaveData data)
        {
            if (data.AmbientAccounts == null) data.AmbientAccounts = new List<AmbientAccount>();
            if (data.AmbientAccounts.Count > 0) return;

            // 8 mixed-gender Skyline background accounts (4 female, 4 male)
            data.AmbientAccounts.Add(MakeAmbient(
                "amb_sky_mika", L.T("小夜猫Mika", "NightCat_Mika"), "online", "female", L.T("Skyline · 深夜散步", "Skyline · Night Walks"),
                L.T("睡不着就出门压马路，喜欢没人的街角风。", "Sneaks out for empty street breezes whenever insomnia hits."),
                L.T("有点怕生但私下其实很爱聊心事，喜欢夜晚空旷街道上的微风和心跳感，对敢出门夜游的人很有好感。", "Shy at first but chatty in DMs. Loves empty late-night streets and admires anyone bold enough to wander out."),
                L.T("软糯带点神秘感，爱用颜文字和感叹号。", "Soft, a bit mysterious, fond of ellipses and exclamation marks."),
                new string[] { "Street", "Park", "StationFront" }, 0));

            data.AmbientAccounts.Add(MakeAmbient(
                "amb_sky_peach", L.T("桃子汽水", "PeachFizz"), "online", "female", L.T("Skyline · 穿搭随拍", "Skyline · Fit Checks"),
                L.T("记录白天和夜晚反差感的穿搭小号。", "Alt account for day-vs-night outfit contrasts."),
                L.T("表面活泼爱美，其实暗地里很欣赏大胆有主见的同好，说话热情又有点小撩。", "Upbeat and fashion-obsessed on the surface, secretly loves bold risk-takers; warm and a little flirty."),
                L.T("轻快俏皮、像闺蜜互相种草和调侃。", "Bubbly, playful, like besties hyping each other up."),
                new string[] { "ShoppingMall", "FashionShop", "StationFront" }, 1));

            data.AmbientAccounts.Add(MakeAmbient(
                "amb_sky_kana", "Kana_03", "online", "female", L.T("Skyline · 失眠画手", "Skyline · Insomniac Artist"),
                L.T("凌晨画完稿出来买热饮的夜行动物。", "Nocturnal illustrator grabbing hot canned coffee at 2 AM."),
                L.T("敏锐细腻、观察力极强，经常注意到别人忽略的细节，说话冷静却容易被真实的情绪打动。", "Observant and perceptive, notices little details others miss; calm but moved by genuine emotion."),
                L.T("简练文艺、带一点熬夜后的慵懒。", "Dry, concise, slightly sleepy late-night vibe."),
                new string[] { "Convenience", "Park", "Underpass" }, 2));

            data.AmbientAccounts.Add(MakeAmbient(
                "amb_sky_rine", L.T("雾岛凛音", "Rinne_K"), "online", "female", L.T("Skyline · 大胆同好", "Skyline · Thrill Seeker"),
                L.T("越是安静无人的夜晚，越想做点越界的事。", "The quieter the night gets, the harder it is to behave."),
                L.T("性格直白甚至带点坏心眼，对夜景刺激和秘密话题毫不避讳，如果聊得投缘会主动试探约出来。", "Blunt and a bit mischievous, fearless about secret thrills and quick to tease a meetup if you click."),
                L.T("低声挑逗、游刃有余、短句偏多。", "Confident, teasing, short punchy lines."),
                new string[] { "Underpass", "City", "ShoppingMall" }, 3));

            data.AmbientAccounts.Add(MakeAmbient(
                "amb_sky_taka", L.T("夜班小高", "Taka_LateShift"), "online", "male", L.T("Skyline · 站前夜游", "Skyline · Station Night"),
                L.T("刚下夜班，常在站前和便利店门口晃悠。", "Just off night shift, hanging around Station Plaza & convenience stores."),
                L.T("性格随和讲义气，白天老实上班，晚上爱刷同城动态找人打发时间，容易熟络也很照顾人。", "Easygoing and reliable; scrolls local feeds after shifts looking to chat and look out for folks."),
                L.T("口语自然、略带疲惫但很真诚。", "Natural, slightly tired, genuine."),
                new string[] { "StationFront", "Convenience", "Street" }, 0));

            data.AmbientAccounts.Add(MakeAmbient(
                "amb_sky_sora", L.T("Sora_拍夜景", "Sora_NightLens"), "online", "male", L.T("Skyline · 街头摄影", "Skyline · Street Photo"),
                L.T("用老镜头拍夜色、霓虹和路过的人影。", "Shooting neon shadows and late-night silhouettes on vintage glass."),
                L.T("审美在线的街头摄影师，好奇心重但懂得保持分寸，对夜景氛围和构图有执念，很喜欢看现场随拍。", "Street photographer with a good eye; curious yet respectful, loves moody lighting and candid snaps."),
                L.T("温和幽默、偶尔吐槽路况和光线。", "Chill, dry humor, notices lighting and mood."),
                new string[] { "City", "StationFront", "Park" }, 1));

            data.AmbientAccounts.Add(MakeAmbient(
                "amb_sky_zhe", L.T("阿哲_Z", "Zed_Midnight"), "online", "male", L.T("Skyline · 深夜酒馆", "Skyline · Midnight Bar"),
                L.T("微醺后散步醒酒，顺便看看 Skyline 今天有什么新鲜事。", "Walking off two drinks and checking what's happening on Skyline tonight."),
                L.T("成熟洒脱的同城青年，嘴上有点坏但意外细心，喜欢听人讲心里藏着的小秘密。", "Laid-back city guy, sharp-tongued yet surprisingly attentive; loves hearing people's hidden confessions."),
                L.T("懒散随性、反问句多、像半夜在吧台边聊天。", "Lazy charm, rhetorical questions, late-night bar talk."),
                new string[] { "TokyoStreet", "City", "ShoppingMall" }, 2));

            data.AmbientAccounts.Add(MakeAmbient(
                "amb_sky_kuro", "Kuro", "online", "male", L.T("Skyline · 同城夜聊", "Skyline · Night Chat"),
                L.T("只跟聊得来的人分享今晚在哪里。", "Only shares where I'm wandering tonight with people who match the vibe."),
                L.T("寡言但行动派的夜行同城网友，平时很少发长文，可一旦在私信里对上电波就会变得异常直接。", "Few words, man of action. Rarely posts long threads, but surprisingly direct once DMs click."),
                L.T("简短克制、直入主题。", "Brief, understated, straight to the point."),
                new string[] { "Park", "Underpass", "Residence" }, 3));

            // 3 light Local background accounts (2 female, 1 male)
            data.AmbientAccounts.Add(MakeAmbient(
                "amb_loc_sato", L.T("302室佐藤", "Sato_Apt302"), "local", "female", L.T("现实 · 樱台公寓住户", "Real Life · Apt. 302 Neighbor"),
                L.T("住在樱台公寓 302 室的上班族姐姐，经常和大家互通快递与门禁消息。", "Office worker in Apt. 302; always sharing building notices and delivery tips."),
                L.T("热心肠又注重隐私的公寓邻居，平时忙于工作，偶尔在楼下信箱旁碰到会顺口寒暄几句。", "Friendly but respects privacy; always happy to say hi by the apartment mailboxes."),
                L.T("邻家礼貌、温暖接地气。", "Polite, neighborly, warm and practical."),
                new string[] { "Residence", "Convenience", "Laundry" }, 4));

            data.AmbientAccounts.Add(MakeAmbient(
                "amb_loc_koharu", L.T("花店小春", "Koharu_Florist"), "local", "female", L.T("现实 · 商店街花店", "Real Life · Corner Florist"),
                L.T("在商店街转角花店打理日常的女生，喜欢晴天和路过的猫咪。", "Runs the corner flower shop on Shopping Street; loves sunny days and stray cats."),
                L.T("温柔爱笑、生活气息很浓的同城店主，熟悉街区里每家店几点关门，和熟客很能聊到一起。", "Cheerful shopkeeper who knows everyone in the neighborhood and every closing hour."),
                L.T("轻柔活泼、爱聊天气和小事。", "Gentle, upbeat, loves chatting about weather and little things."),
                new string[] { "Street", "ShoppingMall", "Park" }, 5));

            data.AmbientAccounts.Add(MakeAmbient(
                "amb_loc_takahashi", L.T("高桥学长", "Takahashi_Senpai"), "local", "male", L.T("现实 · 同校社团学长", "Real Life · Campus Senior"),
                L.T("同校毕业班学长，最近忙着跑兼职和准备资料，常在站前咖啡馆出现。", "Senior juggling part-time shifts and thesis prep; often spotted at the cafe near Station Plaza."),
                L.T("爽朗可靠的同校学长，关心学妹学弟的生活，如果偶然在外面撞见会主动帮忙带路或聊天。", "Reliable and friendly upperclassman who looks out for younger students around town."),
                L.T("礼貌稳重、偶尔开一句无伤大雅的玩笑。", "Polite, steady, occasionally cracks a gentle joke."),
                new string[] { "StationFront", "ShoppingMall", "Park" }, 4));
        }

        private static void SeedInitialSkylineBackgroundPosts(SocialSaveData data, double now)
        {
            if (data.Posts == null) data.Posts = new List<SocialPost>();
            List<SocialPost> starters = new List<SocialPost>
            {
                new SocialPost
                {
                    Id = "post_seed_bg_sky_1",
                    Channel = "online",
                    AuthorId = "amb_sky_mika",
                    AuthorName = L.T("小夜猫Mika", "NightCat_Mika"),
                    AuthorTag = L.T("Skyline · 深夜散步", "Skyline · Night Walks"),
                    StageDisplay = L.T("街道", "Street"),
                    StatusTag = "",
                    Caption = L.T("趁着街上没人偷偷出来走了一段，风吹得腿好凉但心跳超快……有人也半夜溜达吗", "Snuck out while the street was dead empty — cold breeze on my legs and heart racing like crazy... anyone else roaming around at this hour?"),
                    Unix = now - 620.0,
                    Likes = 14,
                    LikedByMe = false,
                    Nsfw = false,
                    Visibility = "public",
                    LocalVisible = false,
                    Views = 68,
                    Tags = new List<string>(),
                    Comments = new List<SocialPostComment>
                    {
                        new SocialPostComment { AuthorName = L.T("夜班小高", "Taka_LateShift"), Text = L.T("这个点外面风贼大，小心别撞上巡逻。", "Wind's freezing right now, watch out for patrol cars."), Unix = now - 540.0, FromMe = false }
                    }
                },
                new SocialPost
                {
                    Id = "post_seed_bg_sky_2",
                    Channel = "online",
                    AuthorId = "amb_sky_sora",
                    AuthorName = L.T("Sora_拍夜景", "Sora_NightLens"),
                    AuthorTag = L.T("Skyline · 街头摄影", "Skyline · Street Photo"),
                    StageDisplay = L.T("站前广场", "Station Plaza"),
                    StatusTag = "",
                    Caption = L.T("蹲站前拍夜景拍到相机没电，最后两张全糊了笑死 #夜景随拍", "Crouched at Station Plaza until my camera died and the last two shots came out totally blurry lmao #NightSnaps"),
                    Unix = now - 1280.0,
                    Likes = 19,
                    LikedByMe = false,
                    Nsfw = false,
                    Visibility = "public",
                    LocalVisible = false,
                    Views = 94,
                    Tags = new List<string> { L.T("夜景随拍", "NightSnaps") },
                    Comments = new List<SocialPostComment>()
                },
                new SocialPost
                {
                    Id = "post_seed_bg_sky_3",
                    Channel = "online",
                    AuthorId = "amb_sky_rine",
                    AuthorName = L.T("雾岛凛音", "Rinne_K"),
                    AuthorTag = L.T("Skyline · 大胆同好", "Skyline · Thrill Seeker"),
                    StageDisplay = L.T("地下通道", "Underpass"),
                    StatusTag = "",
                    Caption = L.T("地下通道十一点后一个人影都没，拉开外套走了几十米结果对面拐角突然响起脚步声差点吓死 #心跳瞬间", "Underpass is dead empty after 11 PM, walked 30m with my coat unzipped and nearly jumped out of my skin when footsteps echoed around the corner #HeartRacing"),
                    Unix = now - 2100.0,
                    Likes = 27,
                    LikedByMe = false,
                    Nsfw = true,
                    Visibility = "public",
                    LocalVisible = false,
                    Views = 132,
                    Tags = new List<string> { L.T("心跳瞬间", "HeartRacing") },
                    Comments = new List<SocialPostComment>
                    {
                        new SocialPostComment { AuthorName = "Kuro", Text = L.T("真敢啊，那边拐角回声贼明显。", "Bold move, that corner echoes loud as hell."), Unix = now - 1850.0, FromMe = false }
                    }
                },
                new SocialPost
                {
                    Id = "post_seed_bg_sky_4",
                    Channel = "online",
                    AuthorId = "amb_sky_zhe",
                    AuthorName = L.T("阿哲_Z", "Zed_Midnight"),
                    AuthorTag = L.T("Skyline · 深夜酒馆", "Skyline · Midnight Bar"),
                    StageDisplay = L.T("购物中心", "Shopping Mall"),
                    StatusTag = "",
                    Caption = L.T("刚从后巷吹风回来，这时间全城人都睡死了还是在暗中刷 Skyline？", "Back from getting some air in the back alley. Is the whole city asleep or quietly lurking on Skyline?"),
                    Unix = now - 3100.0,
                    Likes = 11,
                    LikedByMe = false,
                    Nsfw = false,
                    Visibility = "public",
                    LocalVisible = false,
                    Views = 57,
                    Tags = new List<string>(),
                    Comments = new List<SocialPostComment>()
                },
                new SocialPost
                {
                    Id = "post_seed_bg_loc_1",
                    Channel = "local",
                    AuthorId = "amb_loc_sato",
                    AuthorName = L.T("302室佐藤", "Sato_Apt302"),
                    AuthorTag = L.T("现实 · 樱台公寓住户", "Real Life · Apt. 302 Neighbor"),
                    StageDisplay = L.T("住宅区", "Sakuradai"),
                    StatusTag = "",
                    Caption = L.T("楼下垃圾站换了新分类牌，今天差点扔错塑料瓶被大爷瞪了一眼 #樱台日常", "They changed the recycling signs downstairs and I almost tossed a bottle in the wrong bin right in front of the super lmao #Sakuradai"),
                    Unix = now - 1900.0,
                    Likes = 5,
                    LikedByMe = false,
                    Nsfw = false,
                    Visibility = "public",
                    LocalVisible = true,
                    Views = 24,
                    Tags = new List<string> { L.T("樱台日常", "Sakuradai") },
                    Comments = new List<SocialPostComment>()
                }
            };

            HashSet<string> existingIds = new HashSet<string>();
            for (int i = 0; i < data.Posts.Count; i++)
            {
                if (!string.IsNullOrEmpty(data.Posts[i].Id)) existingIds.Add(data.Posts[i].Id);
            }
            for (int i = 0; i < starters.Count; i++)
            {
                if (!existingIds.Contains(starters[i].Id))
                {
                    data.Posts.Add(starters[i]);
                }
            }
        }

        private static NpcContact CreateDefaultAya(double now)
        {
            NpcContact aya = new NpcContact();
            aya.Id = "npc_local_aya";
            aya.Name = L.T("白石彩", "Aya Shiraishi");
            aya.Tag = L.T("现实 · 便利店兼职同学", "Real Life · Store Clerk Classmate");
            aya.Channel = "local";
            aya.AvatarType = "NewFemale";
            aya.Body = 1;
            aya.Hair = 5;
            aya.Face = 2;
            aya.Size = 0.96f;
            aya.Personality = L.T(
                "同校女大学生，在附近便利店和商店街兼职，观察力敏锐、嘴快心直，常和真菜香聊学校和打工见闻，完全不知道真菜香夜里的秘密。",
                "A college classmate working part-time at the convenience store and shopping street. Sharp-eyed and outspoken, loves gossiping about campus and shifts — completely clueless about Manaka's late-night secret.");
            aya.Style = L.T("活泼直爽、语速快、带点吐槽和同龄闺蜜感。", "Lively, candid, fast-talking bestie energy.");
            aya.PreferredStages = new List<string> { "Convenience", "ShoppingMall", "FashionShop", "Street" };
            aya.Affection = 12f;
            aya.Trust = 12f;
            aya.Desire = 0f;
            aya.Familiarity = 1;
            aya.Suspicion = 0f;
            aya.KnowsSecret = false;
            aya.Visits = 0;
            aya.LastVisitUnix = 0;
            aya.Unread = true;
            aya.Memory = new List<string>
            {
                L.T("在便利店兼职的同校同学白石彩，眼神很好使，最喜欢聊最近街区的新鲜事。", "Classmate Aya works part-time at the convenience store; sharp eyes and loves neighborhood gossip.")
            };
            aya.Chat = new List<SocialChatMessage>
            {
                new SocialChatMessage
                {
                    FromMe = false,
                    Text = L.T("真菜香！我今天便利店排班刚好闲着，你待会儿要是出门逛街的话叫我一声呀~", "Manaka! My convenience store shift is super slow today — hit me up if you head out shopping later~"),
                    Unix = now - 90.0,
                    System = false
                }
            };
            return aya;
        }

        private static void SeedDefaultPosts(SocialSaveData data, double now)
        {
            data.Posts = new List<SocialPost>();
            data.Posts.Add(new SocialPost
            {
                Id = "post_seed_local_1",
                Channel = "local",
                AuthorId = "npc_local_rin",
                AuthorName = L.T("藤原凛", "Rin Fujiwara"),
                AuthorTag = L.T("现实 · 樱台公寓邻居", "Real Life · Sakuradai Neighbor"),
                StageDisplay = L.T("便利店", "Convenience Store"),
                StatusTag = "",
                Caption = L.T("路过樱台便利店想买热饮结果只剩常温矿泉水，晚风吹得人直发抖…… #樱台日常", "Stopped by the Sakuradai store for a hot drink and all they had left was room-temp water. Freezing out here... #Sakuradai"),
                Unix = now - 420.0,
                Likes = 3,
                LikedByMe = false,
                Nsfw = false,
                Visibility = "public",
                LocalVisible = true,
                Views = 18,
                Comments = new List<SocialPostComment>
                {
                    new SocialPostComment
                    {
                        AuthorName = L.T("藤原凛", "Rin Fujiwara"),
                        Text = L.T("便利店新出的草莓拿铁味道还不错～", "The new strawberry latte at the store is actually pretty good~"),
                        Unix = now - 380.0,
                        FromMe = false
                    }
                }
            });
            data.Posts.Add(new SocialPost
            {
                Id = "post_seed_online_1",
                Channel = "online",
                AuthorId = "npc_online_ren",
                AuthorName = "Ren",
                AuthorTag = L.T("网友 · 同城夜聊", "Online · Night Owl"),
                StageDisplay = L.T("站前广场", "Station Plaza"),
                StatusTag = "",
                Caption = L.T("十一点多了站前广场居然一个人没有，风吹得挺舒服，同城还有没睡的吗", "Past 11 PM and Station Plaza is completely deserted. Breeze feels nice — anyone else still awake tonight?"),
                Unix = now - 240.0,
                Likes = 5,
                LikedByMe = false,
                Nsfw = false,
                Visibility = "public",
                LocalVisible = false,
                Views = 42,
                Tags = new List<string>(),
                Comments = new List<SocialPostComment>()
            });
        }

        private static void SeedDefaultNotifications(SocialSaveData data, double now)
        {
            data.Notifications = new List<SocialNotification>();
            data.Notifications.Add(new SocialNotification
            {
                Id = "notif_seed_online_1",
                Channel = "online",
                ContactId = "npc_online_ren",
                Text = L.T("Ren 发来私信：晚上好啊，什么时候方便出来碰个面？", "DM from Ren: Evening! When are you free to meet up?"),
                Unix = now - 60.0,
                Read = false
            });
            data.Notifications.Add(new SocialNotification
            {
                Id = "notif_seed_local_1",
                Channel = "local",
                ContactId = "npc_local_rin",
                Text = L.T("藤原凛 发来消息：在外面的时候随时叫我出来走走呀。", "Rin Fujiwara: Text me anytime you want to walk around outside."),
                Unix = now - 120.0,
                Read = false
            });
        }

        private static void SeedDefaultRooms(SocialSaveData data, double now)
        {
            data.Rooms = new List<SocialRoom>();
            data.Rooms.Add(new SocialRoom
            {
                Id = "room_local_apt",
                Name = L.T("樱台公寓·住户群", "Sakuradai Apt. Residents"),
                Channel = "local",
                Desc = L.T("楼栋日常 · 快递/门禁/附近便利店", "Building chat · deliveries, curfew & nearby shops"),
                Members = new List<string> { L.T("藤原凛", "Rin Fujiwara"), L.T("302室佐藤", "Sato_Apt302"), L.T("管理员大叔", "Caretaker") },
                Unread = false,
                Messages = new List<SocialRoomMessage>
                {
                    new SocialRoomMessage
                    {
                        From = L.T("管理员大叔", "Caretaker"),
                        Text = L.T("提醒各位住户，晚上十点后一楼大门记得随手关好。", "Reminder to all residents: please latch the 1F entrance door after 10 PM."),
                        Unix = now - 1800.0,
                        FromMe = false
                    },
                    new SocialRoomMessage
                    {
                        From = L.T("藤原凛", "Rin Fujiwara"),
                        Text = L.T("收到！刚从便利店回来，外面今天风还挺凉的。", "Got it! Just got back from the store, it's chilly out tonight."),
                        Unix = now - 900.0,
                        FromMe = false
                    }
                }
            });

            data.Rooms.Add(new SocialRoom
            {
                Id = "room_online_night",
                Name = L.T("深夜党·夜聊群", "Late-Night Owls Group"),
                Channel = "online",
                Desc = L.T("睡不着就进来聊两句（匿名群聊）", "Can't sleep? Drop in and chat (anonymous)"),
                Members = new List<string> { "Ren", L.T("夜班小高", "Taka_LateShift"), L.T("失眠猫", "InsomniaCat") },
                Unread = false,
                Messages = new List<SocialRoomMessage>
                {
                    new SocialRoomMessage
                    {
                        From = L.T("失眠猫", "InsomniaCat"),
                        Text = L.T("又到半夜了，今天站前那边怎么这么安静。", "Midnight again. Station Plaza looks oddly quiet tonight."),
                        Unix = now - 1500.0,
                        FromMe = false
                    },
                    new SocialRoomMessage
                    {
                        From = "Ren",
                        Text = L.T("刚路过广场，确实没几个人，不过夜景不错。", "Just walked past the plaza — barely a soul out, great night view though."),
                        Unix = now - 700.0,
                        FromMe = false
                    }
                }
            });
        }

        private static bool NormalizeData(SocialSaveData data)
        {
            bool changed = false;
            if (data.Version < 2) { data.Version = 2; changed = true; }
            if (string.IsNullOrWhiteSpace(data.SkylineBio)) { data.SkylineBio = L.T("深夜散步与随拍 · 匿名账号", "Late-night walks & candid snaps · Anonymous"); changed = true; }
            if (string.IsNullOrWhiteSpace(data.LocalBio)) { data.LocalBio = L.T("樱台公寓普通住户 · 日常记录", "Sakuradai Apt. resident · Everyday notes"); changed = true; }
            if (string.IsNullOrWhiteSpace(data.PlayerPersona)) { data.PlayerPersona = L.T("表面上是樱台公寓里文静安分的女学生真菜香，只有深夜在里网才会流露更大胆、渴望被注视的一面。", "Quiet, well-behaved college student Manaka in Sakuradai Apt. by day — secretly craving attention and daring thrills late at night on Skyline."); changed = true; }
            if (data.BlockedUsers == null) { data.BlockedUsers = new List<string>(); changed = true; }
            if (data.FollowedUsers == null) { data.FollowedUsers = new List<string>(); changed = true; }
            if (data.Contacts == null) { data.Contacts = new List<NpcContact>(); changed = true; }
            bool hasAya = false;
            for (int i = 0; i < data.Contacts.Count; i++)
            {
                NpcContact c = data.Contacts[i];
                if (c.Id == "npc_local_aya") hasAya = true;
                if (c.PreferredStages == null) c.PreferredStages = new List<string>();
                if (c.Memory == null) c.Memory = new List<string>();
                if (c.Chat == null) c.Chat = new List<SocialChatMessage>();
                if (c.PendingProposalType == null) c.PendingProposalType = "";
                if (c.PendingProposalText == null) c.PendingProposalText = "";
                for (int j = 0; j < c.Chat.Count; j++)
                {
                    if (c.Chat[j].ImagePath == null) c.Chat[j].ImagePath = "";
                    if (c.Chat[j].ImageDesc == null) c.Chat[j].ImageDesc = "";
                    if (c.Chat[j].ReplyToText == null) c.Chat[j].ReplyToText = "";
                }
                if (c.Size <= 0.1f) c.Size = 1f;
                if (c.Affection < 0f) c.Affection = 0f;
                if (c.Affection > 100f) c.Affection = 100f;
                if (c.Trust < 0f) c.Trust = 0f;
                if (c.Trust > 100f) c.Trust = 100f;
                if (c.Desire < 0f) c.Desire = 0f;
                if (c.Desire > 100f) c.Desire = 100f;
                if (c.Suspicion < 0f) c.Suspicion = 0f;
                if (c.Suspicion > 100f) c.Suspicion = 100f;
            }
            if (!hasAya)
            {
                data.Contacts.Add(CreateDefaultAya(NowUnix()));
                changed = true;
            }
            if (data.AmbientAccounts == null || data.AmbientAccounts.Count == 0)
            {
                SeedDefaultAmbientAccounts(data);
                changed = true;
            }
            else
            {
                for (int i = 0; i < data.AmbientAccounts.Count; i++)
                {
                    AmbientAccount a = data.AmbientAccounts[i];
                    if (a.Id == null) a.Id = "";
                    if (a.Name == null) a.Name = "";
                    if (string.IsNullOrEmpty(a.Channel)) a.Channel = "online";
                    if (string.IsNullOrEmpty(a.Gender)) a.Gender = "female";
                    if (a.Tag == null) a.Tag = "";
                    if (a.Bio == null) a.Bio = "";
                    if (a.Personality == null) a.Personality = "";
                    if (a.Style == null) a.Style = "";
                    if (string.IsNullOrEmpty(a.AvatarType)) a.AvatarType = a.Gender == "male" ? "NewMale" : "NewFemale";
                    if (a.Size <= 0.1f) a.Size = 1f;
                    if (a.PreferredStages == null) a.PreferredStages = new List<string>();
                    bool isPromoted = false;
                    for (int k = 0; k < data.Contacts.Count; k++)
                    {
                        if (string.Equals(data.Contacts[k].Name, a.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            isPromoted = true;
                            break;
                        }
                    }
                    if (a.Promoted != isPromoted) { a.Promoted = isPromoted; changed = true; }
                }
            }
            if (data.Posts == null || data.Posts.Count == 0)
            {
                SeedDefaultPosts(data, NowUnix());
                SeedInitialSkylineBackgroundPosts(data, NowUnix());
                changed = true;
            }
            else
            {
                int onlineCount = 0;
                for (int i = 0; i < data.Posts.Count; i++)
                {
                    SocialPost p = data.Posts[i];
                    if (p.Channel == "online") onlineCount++;
                    if (p.Comments == null) p.Comments = new List<SocialPostComment>();
                    for (int j = 0; j < p.Comments.Count; j++)
                    {
                        if (p.Comments[j].ImagePath == null) p.Comments[j].ImagePath = "";
                        if (p.Comments[j].ImageDesc == null) p.Comments[j].ImageDesc = "";
                    }
                    if (string.IsNullOrEmpty(p.Visibility)) p.Visibility = "public";
                    if (p.Views <= 0) p.Views = Math.Max(1, p.Likes * 5 + 3);
                    if (p.ImagePath == null) p.ImagePath = "";
                    if (p.ImageDesc == null) p.ImageDesc = "";
                    if (p.StatusTag == null) p.StatusTag = "";
                    if (p.WitnessFaceHiddenReason == null) p.WitnessFaceHiddenReason = "";
                    if (p.ExtraImages == null) p.ExtraImages = new List<string>();
                    if (p.HiddenFrom == null) p.HiddenFrom = new List<string>();
                    if (p.Tags == null || p.Tags.Count == 0) p.Tags = ExtractTags(p.Caption);
                }
                if (onlineCount < 3)
                {
                    SeedInitialSkylineBackgroundPosts(data, NowUnix());
                    changed = true;
                }
            }
            if (data.Notifications == null)
            {
                SeedDefaultNotifications(data, NowUnix());
                changed = true;
            }
            if (data.Rooms == null || data.Rooms.Count == 0)
            {
                SeedDefaultRooms(data, NowUnix());
                changed = true;
            }
            else
            {
                for (int i = 0; i < data.Rooms.Count; i++)
                {
                    if (data.Rooms[i].Members == null) data.Rooms[i].Members = new List<string>();
                    if (data.Rooms[i].Messages == null) data.Rooms[i].Messages = new List<SocialRoomMessage>();
                    for (int j = 0; j < data.Rooms[i].Messages.Count; j++)
                    {
                        if (data.Rooms[i].Messages[j].ImagePath == null) data.Rooms[i].Messages[j].ImagePath = "";
                        if (data.Rooms[i].Messages[j].ImageDesc == null) data.Rooms[i].Messages[j].ImageDesc = "";
                    }
                }
            }
            if (data.Photos == null)
            {
                data.Photos = new List<SocialPhoto>();
                changed = true;
            }
            if (data.Photos.Count == 0)
            {
                HashSet<string> seenPaths = new HashSet<string>();
                for (int i = 0; i < data.Contacts.Count; i++)
                {
                    List<SocialChatMessage> ch = data.Contacts[i].Chat;
                    if (ch == null) continue;
                    for (int j = ch.Count - 1; j >= 0; j--)
                    {
                        SocialChatMessage m = ch[j];
                        if (string.IsNullOrWhiteSpace(m.ImagePath)) continue;
                        string rel = m.ImagePath.Trim();
                        if (seenPaths.Contains(rel)) continue;
                        string full = PhotoService.ResolveFullPath(rel);
                        if (string.IsNullOrEmpty(full) || !File.Exists(full)) continue;
                        seenPaths.Add(rel);
                        string meta = string.IsNullOrWhiteSpace(m.ImageDesc) ? (m.Text ?? "").Replace("[照片]", "").Replace("[Photo]", "").Trim() : m.ImageDesc.Trim();
                        data.Photos.Add(new SocialPhoto
                        {
                            Id = "photo_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                            ImagePath = rel,
                            StageDisplay = L.T("历史存档", "Archive"),
                            Daytime = true,
                            IsNsfw = meta.Contains("露出") || meta.Contains("大尺度") || meta.IndexOf("expos", StringComparison.OrdinalIgnoreCase) >= 0 || meta.IndexOf("nsfw", StringComparison.OrdinalIgnoreCase) >= 0,
                            Aspect = 1.777f,
                            Unix = m.Unix,
                            SceneMeta = meta,
                            AiDescription = "",
                            AiAnalyzed = false,
                            AiStatus = L.T("未识图（点详情可重新识图）", "Not analyzed (open details to scan)")
                        });
                        changed = true;
                    }
                }
                for (int i = 0; i < data.Posts.Count; i++)
                {
                    SocialPost p = data.Posts[i];
                    if (string.IsNullOrWhiteSpace(p.ImagePath)) continue;
                    string rel = p.ImagePath.Trim();
                    if (seenPaths.Contains(rel)) continue;
                    string full = PhotoService.ResolveFullPath(rel);
                    if (string.IsNullOrEmpty(full) || !File.Exists(full)) continue;
                    seenPaths.Add(rel);
                    data.Photos.Add(new SocialPhoto
                    {
                        Id = "photo_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                        ImagePath = rel,
                        StageDisplay = string.IsNullOrEmpty(p.StageDisplay) ? L.T("历史动态", "Past Post") : p.StageDisplay,
                        Daytime = true,
                        IsNsfw = p.Nsfw,
                        Aspect = 1.777f,
                        Unix = p.Unix,
                        SceneMeta = string.IsNullOrWhiteSpace(p.ImageDesc) ? p.Caption : p.ImageDesc,
                        AiDescription = "",
                        AiAnalyzed = false,
                        AiStatus = L.T("未识图（点详情可重新识图）", "Not analyzed (open details to scan)")
                    });
                    changed = true;
                }
            }
            else
            {
                for (int i = 0; i < data.Photos.Count; i++)
                {
                    SocialPhoto ph = data.Photos[i];
                    if (ph.Id == null) ph.Id = "photo_" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    if (ph.ImagePath == null) ph.ImagePath = "";
                    if (ph.StageDisplay == null) ph.StageDisplay = "";
                    if (ph.SceneMeta == null) ph.SceneMeta = "";
                    if (ph.AiDescription == null) ph.AiDescription = "";
                    if (ph.AiStatus == null) ph.AiStatus = "";
                    if (ph.CompanionId == null) ph.CompanionId = "";
                    if (ph.CompanionName == null) ph.CompanionName = "";
                    if (ph.OriginalImagePath == null) ph.OriginalImagePath = "";
                    if (ph.Aspect <= 0.1f) ph.Aspect = 1.777f;
                }
            }
            return changed;
        }

        public static NpcContact ContactById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            lock (Sync)
            {
                if (Data == null || Data.Contacts == null) return null;
                for (int i = 0; i < Data.Contacts.Count; i++)
                {
                    if (Data.Contacts[i].Id == id) return Data.Contacts[i];
                }
            }
            return null;
        }

        public static NpcContact ContactByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            lock (Sync)
            {
                if (Data == null || Data.Contacts == null) return null;
                for (int i = 0; i < Data.Contacts.Count; i++)
                {
                    if (string.Equals(Data.Contacts[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        return Data.Contacts[i];
                    }
                }
            }
            return null;
        }

        public static NpcContact ContactByChannel(string channel)
        {
            lock (Sync)
            {
                if (Data == null || Data.Contacts == null) return null;
                for (int i = 0; i < Data.Contacts.Count; i++)
                {
                    if (Data.Contacts[i].Channel == channel) return Data.Contacts[i];
                }
            }
            return null;
        }

        public static List<NpcContact> SnapshotContacts()
        {
            lock (Sync)
            {
                if (Data == null || Data.Contacts == null) return new List<NpcContact>();
                return new List<NpcContact>(Data.Contacts);
            }
        }

        public static NpcContact PickContactByChannel(string channel)
        {
            List<NpcContact> list = new List<NpcContact>();
            lock (Sync)
            {
                if (Data != null && Data.Contacts != null)
                {
                    for (int i = 0; i < Data.Contacts.Count; i++)
                    {
                        if (Data.Contacts[i].Channel == channel) list.Add(Data.Contacts[i]);
                    }
                }
            }
            if (list.Count == 0) return ContactByChannel(channel);
            return list[StoreRng.Next(list.Count)];
        }

        public static int CountDynamicContacts()
        {
            int count = 0;
            lock (Sync)
            {
                if (Data != null && Data.Contacts != null)
                {
                    for (int i = 0; i < Data.Contacts.Count; i++)
                    {
                        if (Data.Contacts[i].IsDynamic) count++;
                    }
                }
            }
            return count;
        }

        public static AmbientAccount AmbientById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            lock (Sync)
            {
                if (Data == null || Data.AmbientAccounts == null) return null;
                for (int i = 0; i < Data.AmbientAccounts.Count; i++)
                {
                    if (Data.AmbientAccounts[i].Id == id) return Data.AmbientAccounts[i];
                }
            }
            return null;
        }

        public static AmbientAccount AmbientByName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string n = name.Trim();
            lock (Sync)
            {
                if (Data == null || Data.AmbientAccounts == null) return null;
                for (int i = 0; i < Data.AmbientAccounts.Count; i++)
                {
                    if (string.Equals(Data.AmbientAccounts[i].Name, n, StringComparison.OrdinalIgnoreCase))
                    {
                        return Data.AmbientAccounts[i];
                    }
                }
            }
            return null;
        }

        public static List<AmbientAccount> SnapshotAmbientAccounts(string channel, bool unpromotedOnly)
        {
            List<AmbientAccount> list = new List<AmbientAccount>();
            lock (Sync)
            {
                if (Data == null || Data.AmbientAccounts == null) return list;
                for (int i = 0; i < Data.AmbientAccounts.Count; i++)
                {
                    AmbientAccount a = Data.AmbientAccounts[i];
                    if (!string.IsNullOrEmpty(channel) && a.Channel != channel) continue;
                    if (unpromotedOnly && a.Promoted) continue;
                    list.Add(a);
                }
            }
            return list;
        }

        public static AmbientAccount UpsertAmbientAccount(AmbientAccount acc)
        {
            if (acc == null || string.IsNullOrWhiteSpace(acc.Name)) return null;
            acc.Name = acc.Name.Trim();
            if (string.IsNullOrEmpty(acc.Channel)) acc.Channel = "online";
            if (string.IsNullOrEmpty(acc.Gender)) acc.Gender = "female";
            lock (Sync)
            {
                if (Data == null) return acc;
                if (Data.AmbientAccounts == null) Data.AmbientAccounts = new List<AmbientAccount>();
                for (int i = 0; i < Data.AmbientAccounts.Count; i++)
                {
                    AmbientAccount cur = Data.AmbientAccounts[i];
                    if ((!string.IsNullOrEmpty(acc.Id) && cur.Id == acc.Id) ||
                        string.Equals(cur.Name, acc.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrWhiteSpace(acc.Tag)) cur.Tag = acc.Tag;
                        if (!string.IsNullOrWhiteSpace(acc.Bio)) cur.Bio = acc.Bio;
                        if (!string.IsNullOrWhiteSpace(acc.Personality) && acc.Personality.Length > cur.Personality.Length) cur.Personality = acc.Personality;
                        if (!string.IsNullOrWhiteSpace(acc.Style)) cur.Style = acc.Style;
                        if (acc.PreferredStages != null && acc.PreferredStages.Count > 0) cur.PreferredStages = new List<string>(acc.PreferredStages);
                        return cur;
                    }
                }

                if (string.IsNullOrEmpty(acc.Id))
                {
                    acc.Id = "amb_" + acc.Channel + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
                }
                if (string.IsNullOrEmpty(acc.AvatarType) || acc.Size <= 0.1f)
                {
                    string av;
                    int b, h, f;
                    float sz;
                    AssignSafeAppearance(acc.Gender, out av, out b, out h, out f, out sz);
                    acc.AvatarType = av;
                    acc.Body = b;
                    acc.Hair = h;
                    acc.Face = f;
                    acc.Size = sz;
                }
                Data.AmbientAccounts.Add(acc);

                int safety = 0;
                while (Data.AmbientAccounts.Count > 36 && safety < 16)
                {
                    safety++;
                    int evictIdx = -1;
                    for (int i = 0; i < Data.AmbientAccounts.Count; i++)
                    {
                        AmbientAccount cand = Data.AmbientAccounts[i];
                        if (cand.Promoted) continue;
                        bool inPosts = false;
                        if (Data.Posts != null)
                        {
                            for (int p = 0; p < Data.Posts.Count; p++)
                            {
                                if (string.Equals(Data.Posts[p].AuthorName, cand.Name, StringComparison.OrdinalIgnoreCase))
                                {
                                    inPosts = true;
                                    break;
                                }
                            }
                        }
                        if (!inPosts) { evictIdx = i; break; }
                    }
                    if (evictIdx >= 0) Data.AmbientAccounts.RemoveAt(evictIdx);
                    else break;
                }
                return acc;
            }
        }

        public static bool PromoteAmbientToContact(
            string authorId,
            string authorName,
            string channel,
            string triggerPostCaption,
            out NpcContact contact,
            out bool newlyPromoted,
            out string error)
        {
            contact = null;
            newlyPromoted = false;
            error = "";

            string cleanName = string.IsNullOrWhiteSpace(authorName) ? "" : authorName.Trim();
            if (L.IsPlayerName(cleanName) || authorId == "me")
            {
                error = L.T("不能私信自己", "You can't DM yourself");
                return false;
            }

            contact = ContactById(authorId);
            if (contact == null && !string.IsNullOrEmpty(cleanName))
            {
                contact = ContactByName(cleanName);
            }
            if (contact != null)
            {
                return true;
            }

            if (CountDynamicContacts() >= MaxDynamicContacts)
            {
                error = L.T(
                    "已转正 " + MaxDynamicContacts + " 位新联系人，请先在不需要的联系人主页点「移出联系人」后再添加。",
                    "Max " + MaxDynamicContacts + " promoted contacts reached. Remove one from their profile first.");
                return false;
            }

            AmbientAccount amb = AmbientById(authorId);
            if (amb == null && !string.IsNullOrEmpty(cleanName))
            {
                amb = AmbientByName(cleanName);
            }

            string ch = string.IsNullOrEmpty(channel) ? (amb != null ? amb.Channel : "online") : (channel == "local" ? "local" : "online");
            if (amb == null)
            {
                if (string.IsNullOrEmpty(cleanName))
                {
                    error = L.T("未找到该用户", "User not found");
                    return false;
                }
                string inferredGender = (cleanName.Contains("哥") || cleanName.Contains("弟") || cleanName.Contains("叔") || cleanName.Contains("男") || cleanName.Contains("学长")
                    || cleanName.IndexOf("mr", StringComparison.OrdinalIgnoreCase) >= 0 || cleanName.IndexOf("bro", StringComparison.OrdinalIgnoreCase) >= 0 || cleanName.IndexOf("guy", StringComparison.OrdinalIgnoreCase) >= 0)
                    ? "male"
                    : (StoreRng.Next(2) == 0 ? "female" : "male");
                string av;
                int b, h, f;
                float sz;
                AssignSafeAppearance(inferredGender, out av, out b, out h, out f, out sz);
                amb = new AmbientAccount
                {
                    Id = !string.IsNullOrEmpty(authorId) ? authorId : ("amb_" + ch + "_" + Guid.NewGuid().ToString("N").Substring(0, 6)),
                    Name = cleanName,
                    Channel = ch,
                    Gender = inferredGender,
                    Tag = ch == "online" ? L.T("Skyline · 同城网友", "Skyline · Local Netizen") : L.T("现实 · 同城熟人", "Real Life · Local"),
                    Bio = L.T("平时会在社区里冒个泡聊聊近况。", "Drops into the local feed from time to time."),
                    Personality = ch == "online"
                        ? L.T("活跃在 Skyline 的" + (inferredGender == "male" ? "男性" : "女性") + "网友「" + cleanName + "」，对夜间街区和日常话题很有共鸣。", "A " + inferredGender + " Skyline user \"" + cleanName + "\" who resonates with late-night city life.")
                        : L.T("生活在樱台街区附近的" + (inferredGender == "male" ? "男性" : "女性") + "「" + cleanName + "」，平时语气自然随和。", "A " + inferredGender + " local \"" + cleanName + "\" around Sakuradai with an easygoing tone."),
                    Style = L.T("自然简短、贴近真人发消息的口吻。", "Natural, concise, like real texting."),
                    PreferredStages = ch == "online"
                        ? new List<string> { "StationFront", "Street", "ShoppingMall", "Park" }
                        : new List<string> { "Residence", "Convenience", "Park", "Street" },
                    AvatarType = av,
                    Body = b,
                    Hair = h,
                    Face = f,
                    Size = sz
                };
                amb = UpsertAmbientAccount(amb);
            }

            NpcContact created = new NpcContact
            {
                Id = "npc_dyn_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                IsDynamic = true,
                Name = amb.Name,
                Tag = string.IsNullOrWhiteSpace(amb.Tag) ? (amb.Channel == "online" ? L.T("Skyline · 新结识", "Skyline · New Friend") : L.T("现实 · 新结识", "Real Life · New Contact")) : amb.Tag,
                Channel = amb.Channel,
                AvatarType = string.IsNullOrEmpty(amb.AvatarType) ? (amb.Gender == "male" ? "NewMale" : "NewFemale") : amb.AvatarType,
                Body = amb.Body,
                Hair = amb.Hair,
                Face = amb.Face,
                Size = amb.Size > 0.1f ? amb.Size : 1f,
                Personality = string.IsNullOrWhiteSpace(amb.Personality) ? (amb.Bio + L.T("（同城活跃网友）", " (Active local)")) : amb.Personality,
                Style = string.IsNullOrWhiteSpace(amb.Style) ? L.T("自然口语、简短回复。", "Natural, concise replies.") : amb.Style,
                PreferredStages = (amb.PreferredStages != null && amb.PreferredStages.Count > 0)
                    ? new List<string>(amb.PreferredStages)
                    : (amb.Channel == "online" ? new List<string> { "StationFront", "Street", "ShoppingMall", "Park" } : new List<string> { "Residence", "Convenience", "Park", "Street" }),
                Affection = 8f,
                Trust = 5f,
                Desire = amb.Channel == "online" ? 6f : 0f,
                Familiarity = 1,
                Suspicion = 0f,
                Unread = false
            };

            if (!string.IsNullOrWhiteSpace(amb.Bio))
            {
                created.AddMemory(L.T("简介：", "Bio: ") + amb.Bio);
            }
            if (!string.IsNullOrWhiteSpace(triggerPostCaption))
            {
                string shortCap = triggerPostCaption.Trim();
                if (shortCap.Length > 45) shortCap = shortCap.Substring(0, 45) + "...";
                created.AddMemory(L.T(
                    "玩家在" + (amb.Channel == "online" ? "Skyline" : "现实动态") + "看到「" + shortCap + "」后主动私信搭话。",
                    "Player saw \"" + shortCap + "\" on " + (amb.Channel == "online" ? "Skyline" : "Message") + " and started a DM."));
            }
            created.Chat.Add(new SocialChatMessage
            {
                FromMe = false,
                System = true,
                Unix = NowUnix(),
                Text = L.T(
                    "已将「" + created.Name + "」从社区路人转正为独立联系人（固定 3D 形象与记忆已建立，可以直接聊天或邀约见面）。",
                    "Promoted \"" + created.Name + "\" to a persistent contact with fixed 3D appearance & memory — ready to chat or invite!")
            });

            lock (Sync)
            {
                if (Data != null)
                {
                    amb.Promoted = true;
                    if (Data.Contacts == null) Data.Contacts = new List<NpcContact>();
                    Data.Contacts.Add(created);
                    if (Data.Posts != null)
                    {
                        for (int i = 0; i < Data.Posts.Count; i++)
                        {
                            if (string.Equals(Data.Posts[i].AuthorName, created.Name, StringComparison.OrdinalIgnoreCase))
                            {
                                Data.Posts[i].AuthorId = created.Id;
                            }
                        }
                    }
                }
            }
            SaveNow();
            contact = created;
            newlyPromoted = true;
            return true;
        }

        public static bool DemoteDynamicContact(string contactId, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(contactId))
            {
                error = L.T("联系人不存在", "Contact does not exist");
                return false;
            }
            if (NpcPresenceManager.IsActiveFor(contactId))
            {
                error = L.T("对方当前正在 3D 场景中，请先结束会面再移出。", "This NPC is currently active in 3D — end the meetup first.");
                return false;
            }

            bool removed = false;
            lock (Sync)
            {
                if (Data == null || Data.Contacts == null)
                {
                    error = L.T("存档未加载", "Save data not loaded");
                    return false;
                }
                for (int i = Data.Contacts.Count - 1; i >= 0; i--)
                {
                    NpcContact c = Data.Contacts[i];
                    if (c.Id == contactId)
                    {
                        if (!c.IsDynamic)
                        {
                            error = L.T("核心固定联系人不可移出", "Core preset contacts cannot be removed");
                            return false;
                        }
                        string cname = c.Name;
                        Data.Contacts.RemoveAt(i);
                        removed = true;
                        if (Data.AmbientAccounts != null)
                        {
                            for (int j = 0; j < Data.AmbientAccounts.Count; j++)
                            {
                                if (string.Equals(Data.AmbientAccounts[j].Name, cname, StringComparison.OrdinalIgnoreCase))
                                {
                                    Data.AmbientAccounts[j].Promoted = false;
                                }
                            }
                        }
                        break;
                    }
                }
            }
            if (!removed)
            {
                error = L.T("未找到该动态联系人", "Promoted contact not found");
                return false;
            }
            SaveNow();
            return true;
        }

        public static int ClearDynamicContacts()
        {
            int removed = 0;
            lock (Sync)
            {
                if (Data == null || Data.Contacts == null) return 0;
                for (int i = Data.Contacts.Count - 1; i >= 0; i--)
                {
                    NpcContact c = Data.Contacts[i];
                    if (!c.IsDynamic || NpcPresenceManager.IsActiveFor(c.Id)) continue;
                    string cname = c.Name;
                    Data.Contacts.RemoveAt(i);
                    removed++;
                    if (Data.AmbientAccounts != null)
                    {
                        for (int j = 0; j < Data.AmbientAccounts.Count; j++)
                        {
                            if (string.Equals(Data.AmbientAccounts[j].Name, cname, StringComparison.OrdinalIgnoreCase))
                            {
                                Data.AmbientAccounts[j].Promoted = false;
                            }
                        }
                    }
                }
            }
            if (removed > 0) SaveNow();
            return removed;
        }

        public static List<SocialPost> SnapshotPosts(string channel)
        {
            List<SocialPost> list = new List<SocialPost>();
            lock (Sync)
            {
                if (Data == null || Data.Posts == null) return list;
                for (int i = 0; i < Data.Posts.Count; i++)
                {
                    SocialPost p = Data.Posts[i];
                    if (string.IsNullOrEmpty(channel) || p.Channel == channel)
                    {
                        list.Add(p);
                    }
                }
            }
            return list;
        }

        public static SocialPost PostById(string postId)
        {
            if (string.IsNullOrEmpty(postId)) return null;
            lock (Sync)
            {
                if (Data == null || Data.Posts == null) return null;
                for (int i = 0; i < Data.Posts.Count; i++)
                {
                    if (Data.Posts[i].Id == postId) return Data.Posts[i];
                }
            }
            return null;
        }

        public static bool DeletePost(string postId)
        {
            if (string.IsNullOrEmpty(postId)) return false;
            bool removed = false;
            lock (Sync)
            {
                if (Data != null && Data.Posts != null)
                {
                    for (int i = Data.Posts.Count - 1; i >= 0; i--)
                    {
                        if (Data.Posts[i].Id == postId)
                        {
                            Data.Posts.RemoveAt(i);
                            removed = true;
                        }
                    }
                }
            }
            if (removed) SaveNow();
            return removed;
        }

        public static List<SocialRoom> SnapshotRooms(string channel)
        {
            List<SocialRoom> list = new List<SocialRoom>();
            lock (Sync)
            {
                if (Data == null || Data.Rooms == null) return list;
                for (int i = 0; i < Data.Rooms.Count; i++)
                {
                    SocialRoom r = Data.Rooms[i];
                    if (string.IsNullOrEmpty(channel) || r.Channel == channel)
                    {
                        list.Add(r);
                    }
                }
            }
            return list;
        }

        public static SocialRoom RoomById(string roomId)
        {
            if (string.IsNullOrEmpty(roomId)) return null;
            lock (Sync)
            {
                if (Data == null || Data.Rooms == null) return null;
                for (int i = 0; i < Data.Rooms.Count; i++)
                {
                    if (Data.Rooms[i].Id == roomId) return Data.Rooms[i];
                }
            }
            return null;
        }

        public static List<SocialNotification> SnapshotNotifications(string channel)
        {
            List<SocialNotification> list = new List<SocialNotification>();
            lock (Sync)
            {
                if (Data == null || Data.Notifications == null) return list;
                for (int i = 0; i < Data.Notifications.Count; i++)
                {
                    SocialNotification n = Data.Notifications[i];
                    if (string.IsNullOrEmpty(channel) || n.Channel == channel)
                    {
                        list.Add(n);
                    }
                }
            }
            return list;
        }

        public static int CountUnread(string channel)
        {
            int total = 0;
            lock (Sync)
            {
                if (Data != null && Data.Contacts != null)
                {
                    for (int i = 0; i < Data.Contacts.Count; i++)
                    {
                        NpcContact c = Data.Contacts[i];
                        if ((string.IsNullOrEmpty(channel) || c.Channel == channel) && c.Unread)
                        {
                            total++;
                        }
                    }
                }
                if (Data != null && Data.Rooms != null)
                {
                    for (int i = 0; i < Data.Rooms.Count; i++)
                    {
                        SocialRoom r = Data.Rooms[i];
                        if ((string.IsNullOrEmpty(channel) || r.Channel == channel) && r.Unread)
                        {
                            total++;
                        }
                    }
                }
                if (Data != null && Data.Notifications != null)
                {
                    for (int i = 0; i < Data.Notifications.Count; i++)
                    {
                        SocialNotification n = Data.Notifications[i];
                        if ((string.IsNullOrEmpty(channel) || n.Channel == channel) && !n.Read)
                        {
                            total++;
                        }
                    }
                }
            }
            return total;
        }

        public static void AddNotification(string channel, string contactId, string text)
        {
            AddNotification(channel, contactId, "", text);
        }

        public static void AddNotification(string channel, string contactId, string postId, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            lock (Sync)
            {
                if (Data == null) return;
                if (Data.Notifications == null) Data.Notifications = new List<SocialNotification>();
                Data.Notifications.Insert(0, new SocialNotification
                {
                    Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                    Channel = string.IsNullOrEmpty(channel) ? "local" : channel,
                    ContactId = contactId ?? "",
                    PostId = postId ?? "",
                    Text = text.Trim(),
                    Unix = NowUnix(),
                    Read = false
                });
                while (Data.Notifications.Count > 40)
                {
                    Data.Notifications.RemoveAt(Data.Notifications.Count - 1);
                }
            }
            MarkDirty();
        }

        public static void MarkNotificationsRead(string channel)
        {
            lock (Sync)
            {
                if (Data == null || Data.Notifications == null) return;
                for (int i = 0; i < Data.Notifications.Count; i++)
                {
                    if (string.IsNullOrEmpty(channel) || Data.Notifications[i].Channel == channel)
                    {
                        Data.Notifications[i].Read = true;
                    }
                }
            }
            SaveNow();
        }

        public static List<SocialPhoto> SnapshotPhotos()
        {
            lock (Sync)
            {
                if (Data == null || Data.Photos == null) return new List<SocialPhoto>();
                return new List<SocialPhoto>(Data.Photos);
            }
        }

        public static SocialPhoto PhotoById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            lock (Sync)
            {
                if (Data == null || Data.Photos == null) return null;
                for (int i = 0; i < Data.Photos.Count; i++)
                {
                    if (Data.Photos[i].Id == id) return Data.Photos[i];
                }
            }
            return null;
        }

        public static void AddPhoto(SocialPhoto photo)
        {
            if (photo == null) return;
            lock (Sync)
            {
                if (Data == null) return;
                if (Data.Photos == null) Data.Photos = new List<SocialPhoto>();
                Data.Photos.Insert(0, photo);
                while (Data.Photos.Count > 60)
                {
                    Data.Photos.RemoveAt(Data.Photos.Count - 1);
                }
            }
            SaveNow();
        }

        public static void DeletePhoto(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            lock (Sync)
            {
                if (Data == null || Data.Photos == null) return;
                for (int i = Data.Photos.Count - 1; i >= 0; i--)
                {
                    if (Data.Photos[i].Id == id)
                    {
                        Data.Photos.RemoveAt(i);
                    }
                }
            }
            SaveNow();
        }

        public static List<string> ExtractTags(string text)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return result;
            int idx = 0;
            while (idx < text.Length && result.Count < 5)
            {
                int hash = text.IndexOf('#', idx);
                if (hash < 0 || hash + 1 >= text.Length) break;
                int end = hash + 1;
                while (end < text.Length)
                {
                    char ch = text[end];
                    if (char.IsWhiteSpace(ch) || ch == '#' || ch == ',' || ch == '，' || ch == '。' || ch == '!' || ch == '！' || ch == '?' || ch == '？' || ch == '[' || ch == ']' || ch == '(' || ch == ')')
                    {
                        break;
                    }
                    end++;
                    if (end - (hash + 1) >= 16) break;
                }
                if (end > hash + 1)
                {
                    string tag = text.Substring(hash + 1, end - hash - 1).Trim();
                    if (tag.Length > 0 && !result.Contains(tag))
                    {
                        result.Add(tag);
                    }
                }
                idx = end;
            }
            return result;
        }

        public static List<TrendingTopic> SnapshotTrendingTopics(string channel, int maxCount)
        {
            Dictionary<string, TrendingTopic> map = new Dictionary<string, TrendingTopic>(StringComparer.OrdinalIgnoreCase);
            double now = NowUnix();
            lock (Sync)
            {
                if (Data != null && Data.Posts != null)
                {
                    for (int i = 0; i < Data.Posts.Count; i++)
                    {
                        SocialPost p = Data.Posts[i];
                        if (!string.IsNullOrEmpty(channel) && p.Channel != channel) continue;
                        if (p.Tags == null) continue;
                        int commentScore = p.Comments != null ? p.Comments.Count * 12 : 0;
                        int recencyScore = (now - p.Unix) < 7200.0 ? 20 : 0;
                        int postHeat = 18
                            + p.Likes * 3
                            + Math.Min(120, p.Views / 2)
                            + commentScore
                            + (p.Nsfw ? 22 : 0)
                            + (p.IsWitnessPost ? 70 : 0)
                            + recencyScore;

                        for (int j = 0; j < p.Tags.Count; j++)
                        {
                            string t = p.Tags[j];
                            if (string.IsNullOrEmpty(t)) continue;
                            TrendingTopic topic;
                            if (!map.TryGetValue(t, out topic))
                            {
                                topic = new TrendingTopic { Tag = t };
                                map[t] = topic;
                            }
                            topic.PostCount++;
                            topic.Heat += postHeat;
                            if (p.IsWitnessPost) topic.HasWitness = true;
                        }
                    }
                }
            }

            List<TrendingTopic> list = new List<TrendingTopic>(map.Values);
            list.Sort(delegate(TrendingTopic a, TrendingTopic b)
            {
                int cmp = b.Heat.CompareTo(a.Heat);
                if (cmp != 0) return cmp;
                return b.PostCount.CompareTo(a.PostCount);
            });

            List<TrendingTopic> top = new List<TrendingTopic>();
            for (int i = 0; i < list.Count && i < maxCount; i++)
            {
                TrendingTopic tt = list[i];
                tt.IsExplosive = tt.Heat >= 180 || tt.HasWitness;
                tt.IsHot = tt.Heat >= 85;
                top.Add(tt);
            }
            return top;
        }

        public static List<string> SnapshotTrendingTags(string channel)
        {
            List<TrendingTopic> topics = SnapshotTrendingTopics(channel, 6);
            List<string> top = new List<string>();
            for (int i = 0; i < topics.Count; i++)
            {
                top.Add(topics[i].Tag);
            }
            return top;
        }

        public static bool IsFollowing(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            lock (Sync)
            {
                return Data != null && Data.FollowedUsers != null && Data.FollowedUsers.Contains(name.Trim());
            }
        }

        public static bool ToggleFollow(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string n = name.Trim();
            bool nowFollowing = false;
            lock (Sync)
            {
                if (Data != null)
                {
                    if (Data.FollowedUsers == null) Data.FollowedUsers = new List<string>();
                    if (Data.FollowedUsers.Contains(n))
                    {
                        Data.FollowedUsers.Remove(n);
                        nowFollowing = false;
                    }
                    else
                    {
                        Data.FollowedUsers.Add(n);
                        nowFollowing = true;
                    }
                }
            }
            SaveNow();
            return nowFollowing;
        }

        public static bool IsBlocked(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            lock (Sync)
            {
                return Data != null && Data.BlockedUsers != null && Data.BlockedUsers.Contains(name.Trim());
            }
        }

        public static bool ToggleBlock(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string n = name.Trim();
            bool nowBlocked = false;
            lock (Sync)
            {
                if (Data != null)
                {
                    if (Data.BlockedUsers == null) Data.BlockedUsers = new List<string>();
                    if (Data.BlockedUsers.Contains(n))
                    {
                        Data.BlockedUsers.Remove(n);
                        nowBlocked = false;
                    }
                    else
                    {
                        Data.BlockedUsers.Add(n);
                        nowBlocked = true;
                    }
                }
            }
            SaveNow();
            return nowBlocked;
        }

        public static bool IsPostHiddenFrom(SocialPost p, string userName)
        {
            if (p == null || string.IsNullOrWhiteSpace(userName) || p.HiddenFrom == null) return false;
            return p.HiddenFrom.Contains(userName.Trim());
        }

        public static void TogglePostHiddenFor(string postId, string userName)
        {
            if (string.IsNullOrEmpty(postId) || string.IsNullOrWhiteSpace(userName)) return;
            string u = userName.Trim();
            lock (Sync)
            {
                SocialPost p = PostById(postId);
                if (p != null)
                {
                    if (p.HiddenFrom == null) p.HiddenFrom = new List<string>();
                    if (p.HiddenFrom.Contains(u)) p.HiddenFrom.Remove(u);
                    else p.HiddenFrom.Add(u);
                }
            }
            SaveNow();
        }

        public static SocialRoom CreateRoom(string name, string channel, string desc)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string ch = channel == "online" ? "online" : "local";
            SocialRoom r = new SocialRoom
            {
                Id = "room_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                Name = name.Trim(),
                Channel = ch,
                Desc = string.IsNullOrWhiteSpace(desc) ? (ch == "online" ? L.T("自定义线上群聊", "Custom Online Group") : L.T("自定义现实群聊", "Custom Local Group")) : desc.Trim(),
                Members = new List<string>(),
                Messages = new List<SocialRoomMessage>(),
                Unread = false
            };
            lock (Sync)
            {
                if (Data != null)
                {
                    if (Data.Rooms == null) Data.Rooms = new List<SocialRoom>();
                    Data.Rooms.Insert(0, r);
                }
            }
            SaveNow();
            return r;
        }

        public static bool InviteToRoom(string roomId, string memberName)
        {
            if (string.IsNullOrEmpty(roomId) || string.IsNullOrWhiteSpace(memberName)) return false;
            string clean = memberName.Trim();
            bool added = false;
            lock (Sync)
            {
                SocialRoom r = RoomById(roomId);
                if (r != null)
                {
                    if (r.Members == null) r.Members = new List<string>();
                    if (!r.Members.Contains(clean))
                    {
                        r.Members.Add(clean);
                        if (r.Messages == null) r.Messages = new List<SocialRoomMessage>();
                        r.Messages.Add(new SocialRoomMessage
                        {
                            From = L.T("系统", "System"),
                            Text = L.T(clean + " 加入了群聊", clean + " joined the group"),
                            Unix = NowUnix(),
                            FromMe = false
                        });
                        added = true;
                    }
                }
            }
            if (added) SaveNow();
            return added;
        }

        public static bool DeleteRoom(string roomId)
        {
            if (string.IsNullOrEmpty(roomId)) return false;
            bool removed = false;
            lock (Sync)
            {
                if (Data != null && Data.Rooms != null)
                {
                    for (int i = Data.Rooms.Count - 1; i >= 0; i--)
                    {
                        if (Data.Rooms[i].Id == roomId)
                        {
                            Data.Rooms.RemoveAt(i);
                            removed = true;
                        }
                    }
                }
            }
            if (removed) SaveNow();
            return removed;
        }

        public static void ClearContactChat(string contactId)
        {
            if (string.IsNullOrEmpty(contactId)) return;
            lock (Sync)
            {
                NpcContact c = ContactById(contactId);
                if (c != null)
                {
                    if (c.Chat == null) c.Chat = new List<SocialChatMessage>();
                    else c.Chat.Clear();
                    c.Unread = false;
                    c.PendingProposalType = "";
                    c.PendingProposalText = "";
                }
            }
            SaveNow();
        }

        public static void ClearAllPosts()
        {
            lock (Sync)
            {
                if (Data != null && Data.Posts != null) Data.Posts.Clear();
            }
            SaveNow();
        }

        public static void ClearAllRooms()
        {
            lock (Sync)
            {
                if (Data != null)
                {
                    SeedDefaultRooms(Data, NowUnix());
                }
            }
            SaveNow();
        }

        public static void MarkDirty()
        {
            lock (Sync)
            {
                dirty = true;
            }
        }

        public static void SaveIfDirty()
        {
            lock (Sync)
            {
                if (!dirty) return;
                SaveInternal();
            }
        }

        public static void SaveNow()
        {
            lock (Sync)
            {
                SaveInternal();
            }
        }

        private static void SaveInternal()
        {
            if (string.IsNullOrEmpty(savePath) || Data == null) return;
            try
            {
                string dir = Path.GetDirectoryName(savePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                string json = JsonSerializer.Serialize(Data, WriteOptions);
                string tmp = savePath + ".tmp";
                File.WriteAllText(tmp, json, Utf8NoBom);
                File.Copy(tmp, savePath, true);
                File.Delete(tmp);
                dirty = false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: save failed: " + e.Message);
            }
        }
    }
}
