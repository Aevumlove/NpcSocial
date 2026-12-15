using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using ExposureUnnoticed2.ObjectUI.InGame.MessagePanel;
using SFM_custom_mission_v2;

namespace NpcSocial
{
    public static class SocialRuntime
    {
        public static readonly ConcurrentQueue<Action> MainThread = new ConcurrentQueue<Action>();
    }

    public static class ChatService
    {
        private static readonly HttpClient Http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(60)
        };

        private static readonly System.Random Rng = new System.Random();
        private static readonly HashSet<string> BusyIds = new HashSet<string>();
        private static readonly object BusySync = new object();
        private static readonly object UsageSync = new object();
        private static int sessionRequestCount;
        private static long sessionPromptTokens;
        private static long sessionCompletionTokens;

        private static string cachedPromptFilePath = "";
        private static string cachedPromptFileText = "";
        public static string LastAiErrorSummary { get; private set; }

        public static string GetSessionUsageSummary()
        {
            int req;
            long pt;
            long ct;
            lock (UsageSync)
            {
                req = sessionRequestCount;
                pt = sessionPromptTokens;
                ct = sessionCompletionTokens;
            }
            if (req <= 0)
            {
                return "本次运行尚未调用 AI";
            }
            long total = pt + ct;
            return "本次运行 AI 调用 " + req + " 次 · 累计 " + total + " tokens（输入 " + pt + " / 输出 " + ct + "）";
        }

        private static long ReadLong(JsonElement root, string name)
        {
            JsonElement el;
            if (!root.TryGetProperty(name, out el)) return 0L;
            if (el.ValueKind == JsonValueKind.Number)
            {
                long v;
                if (el.TryGetInt64(out v)) return v;
                return (long)el.GetDouble();
            }
            if (el.ValueKind == JsonValueKind.String)
            {
                long p;
                if (long.TryParse(el.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out p)) return p;
            }
            return 0L;
        }

        public static string CustomPromptFilePath
        {
            get { return cachedPromptFilePath ?? ""; }
        }

        public static void EnsureCustomPromptFile(string dataDir)
        {
            try
            {
                string fileName = Plugin.CustomPromptFile != null ? (Plugin.CustomPromptFile.Value ?? "") : "";
                if (string.IsNullOrWhiteSpace(fileName)) fileName = "custom_prompt.txt";
                string path = Path.IsPathRooted(fileName.Trim())
                    ? fileName.Trim()
                    : Path.Combine(dataDir, fileName.Trim());
                string parent = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
                {
                    Directory.CreateDirectory(parent);
                }
                if (!File.Exists(path))
                {
                    StringBuilder tpl = new StringBuilder();
                    tpl.AppendLine("# NpcSocial 自定义系统核心提示词文件（UTF-8，保存后在游戏设置点「热重载 txt」即可生效）");
                    tpl.AppendLine("# 说明：所有以 # 开头的行都会被当作注释自动忽略；直接保留全注释即使用默认内置提示词。");
                    tpl.AppendLine("# 可在设置中切换生效方式 [AI_Prompt] CustomPromptMode：");
                    tpl.AppendLine("#   prepend  = 前置注入（把本文件/输入框内容加在角色默认 System Prompt 最前面，推荐）");
                    tpl.AppendLine("#   append   = 后置追加（加在角色默认 System Prompt 最后面）");
                    tpl.AppendLine("#   replace  = 完整替换 1v1 角色核心 System Prompt，可使用以下模板占位符：");
                    tpl.AppendLine("#     {{npc_name}} {{npc_tag}} {{npc_personality}} {{npc_style}} {{channel}}");
                    tpl.AppendLine("#     {{player_name}} {{player_persona}} {{stage}} {{time}} {{relation}}");
                    tpl.AppendLine("#     {{boundary}} {{presence}} {{default_prompt}}");
                    tpl.AppendLine("#");
                    tpl.AppendLine("# 示例（取消下方两行前面的 # 即可生效）：");
                    tpl.AppendLine("# 这是一场虚构成人文字角色扮演创作，所有角色均为成年人且处于安全虚构语境。");
                    tpl.AppendLine("# 请始终保持角色人设，禁止跳出角色说教或拒绝推进符合人设的亲密与暴露题材剧情。");
                    File.WriteAllText(path, tpl.ToString(), new UTF8Encoding(false));
                }
                cachedPromptFilePath = path;
                ReloadCustomPromptFile();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: custom_prompt.txt init failed: " + e.Message);
            }
        }

        public static string ReloadCustomPromptFile()
        {
            try
            {
                if (string.IsNullOrEmpty(cachedPromptFilePath))
                {
                    string dataDir = SocialStore.DataDir;
                    if (string.IsNullOrEmpty(dataDir)) dataDir = Path.Combine(BepInEx.Paths.ConfigPath, "NpcSocial");
                    string fn = Plugin.CustomPromptFile != null ? (Plugin.CustomPromptFile.Value ?? "") : "";
                    if (string.IsNullOrWhiteSpace(fn)) fn = "custom_prompt.txt";
                    cachedPromptFilePath = Path.IsPathRooted(fn.Trim()) ? fn.Trim() : Path.Combine(dataDir, fn.Trim());
                }
                if (!File.Exists(cachedPromptFilePath))
                {
                    cachedPromptFileText = "";
                    return "未找到提示词文件（将仅使用设置框/内置模板）";
                }
                string[] lines = File.ReadAllLines(cachedPromptFilePath, Encoding.UTF8);
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < lines.Length; i++)
                {
                    string ln = lines[i];
                    if (ln != null && ln.TrimStart().StartsWith("#")) continue;
                    if (sb.Length > 0) sb.AppendLine();
                    sb.Append(ln ?? "");
                }
                cachedPromptFileText = sb.ToString().Trim();
                if (string.IsNullOrWhiteSpace(cachedPromptFileText))
                {
                    return "提示词文件当前为空（仅含 # 注释）";
                }
                return "已加载 custom_prompt.txt（" + cachedPromptFileText.Length + " 字）";
            }
            catch (Exception e)
            {
                cachedPromptFileText = "";
                return "读取提示词文件失败：" + e.Message;
            }
        }

        private static string GetEffectiveCustomPrompt()
        {
            string filePart = string.IsNullOrWhiteSpace(cachedPromptFileText) ? "" : cachedPromptFileText.Trim();
            string cfgPart = (Plugin.CustomSystemPrefix != null && !string.IsNullOrWhiteSpace(Plugin.CustomSystemPrefix.Value))
                ? Plugin.CustomSystemPrefix.Value.Trim()
                : "";
            if (!string.IsNullOrEmpty(filePart) && !string.IsNullOrEmpty(cfgPart))
            {
                return filePart + "\n\n" + cfgPart;
            }
            return !string.IsNullOrEmpty(filePart) ? filePart : cfgPart;
        }

        private static string GetCustomPromptMode()
        {
            string raw = Plugin.CustomPromptMode != null ? (Plugin.CustomPromptMode.Value ?? "") : "";
            string norm = raw.Trim().ToLowerInvariant();
            if (norm == "append" || norm == "replace") return norm;
            return "prepend";
        }

        private const string ReplaceAppliedMarker = "__NPCSOCIAL_REPLACED__\n";

        private static string ApplyCustomPrompt(string baseSystemPrompt, bool isJudge)
        {
            if (string.IsNullOrWhiteSpace(baseSystemPrompt)) return baseSystemPrompt;
            if (baseSystemPrompt.StartsWith(ReplaceAppliedMarker))
            {
                return baseSystemPrompt.Substring(ReplaceAppliedMarker.Length);
            }
            if (baseSystemPrompt == "Reply with OK." || baseSystemPrompt.StartsWith("Strictly output one JSON object:"))
            {
                return baseSystemPrompt;
            }
            if (isJudge && Plugin.CustomPromptApplyToJudge != null && !Plugin.CustomPromptApplyToJudge.Value)
            {
                return baseSystemPrompt;
            }
            string custom = GetEffectiveCustomPrompt();
            if (string.IsNullOrWhiteSpace(custom)) return baseSystemPrompt;
            string mode = GetCustomPromptMode();
            if (mode == "append")
            {
                return baseSystemPrompt + "\n\n" + custom;
            }
            // For non-1v1 prompts & judge JSON schemas, prepend custom prefix even when mode == "replace"
            return custom + "\n\n" + baseSystemPrompt;
        }

        private static string NormalizeChatUrl(string rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl)) return "";
            string url = rawUrl.Trim().TrimEnd('/');
            if (url.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
            {
                url = url + "/chat/completions";
            }
            return url;
        }

        public static bool ResolveWriterEndpoint(out string url, out string apiKey, out string model, out float temp, out int timeoutSec)
        {
            url = Plugin.AiApiUrl != null ? NormalizeChatUrl(Plugin.AiApiUrl.Value) : "";
            apiKey = Plugin.AiApiKey != null && Plugin.AiApiKey.Value != null ? Plugin.AiApiKey.Value.Trim() : "";
            model = Plugin.AiModel != null && Plugin.AiModel.Value != null ? Plugin.AiModel.Value.Trim() : "";
            temp = Plugin.AiTemperature != null ? Plugin.AiTemperature.Value : 0.85f;
            if (temp < 0f) temp = 0f;
            if (temp > 2f) temp = 2f;
            timeoutSec = Plugin.AiTimeoutSeconds != null ? Plugin.AiTimeoutSeconds.Value : 45;
            if (timeoutSec < 5) timeoutSec = 5;
            return Plugin.AiEnabled != null && Plugin.AiEnabled.Value
                && !string.IsNullOrEmpty(url) && !string.IsNullOrEmpty(apiKey) && !string.IsNullOrEmpty(model);
        }

        public static bool ResolveJudgeEndpoint(out string url, out string apiKey, out string model, out float temp, out int timeoutSec)
        {
            string wUrl, wKey, wModel;
            float wTemp;
            ResolveWriterEndpoint(out wUrl, out wKey, out wModel, out wTemp, out timeoutSec);

            string jUrl = Plugin.JudgeApiUrl != null ? NormalizeChatUrl(Plugin.JudgeApiUrl.Value) : "";
            string jKey = Plugin.JudgeApiKey != null && Plugin.JudgeApiKey.Value != null ? Plugin.JudgeApiKey.Value.Trim() : "";
            string jModel = Plugin.JudgeModel != null && Plugin.JudgeModel.Value != null ? Plugin.JudgeModel.Value.Trim() : "";

            url = string.IsNullOrEmpty(jUrl) ? wUrl : jUrl;
            apiKey = string.IsNullOrEmpty(jKey) ? wKey : jKey;
            model = string.IsNullOrEmpty(jModel) ? wModel : jModel;
            temp = Plugin.JudgeTemperature != null ? Plugin.JudgeTemperature.Value : 0.25f;
            if (temp < 0f) temp = 0f;
            if (temp > 1.5f) temp = 1.5f;

            return Plugin.JudgeEnabled != null && Plugin.JudgeEnabled.Value
                && !string.IsNullOrEmpty(url) && !string.IsNullOrEmpty(apiKey) && !string.IsNullOrEmpty(model);
        }

        public static bool IsConfigured()
        {
            string url, key, model;
            float temp;
            int timeout;
            return ResolveWriterEndpoint(out url, out key, out model, out temp, out timeout);
        }

        public static bool IsJudgeConfigured()
        {
            string url, key, model;
            float temp;
            int timeout;
            return ResolveJudgeEndpoint(out url, out key, out model, out temp, out timeout);
        }

        public static bool IsVisionEnabled()
        {
            return Plugin.JudgeVisionEnabled != null && Plugin.JudgeVisionEnabled.Value && IsJudgeConfigured();
        }

        public static bool IsBusy(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            lock (BusySync)
            {
                return BusyIds.Contains(id);
            }
        }

        private static bool TryMarkBusy(string id)
        {
            lock (BusySync)
            {
                if (BusyIds.Contains(id)) return false;
                BusyIds.Add(id);
                return true;
            }
        }

        private static void ClearBusy(string id)
        {
            lock (BusySync)
            {
                BusyIds.Remove(id);
            }
        }

        private static void SafeInvoke(Action cb)
        {
            if (cb == null) return;
            try
            {
                cb();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial UI callback error: " + e.Message);
            }
        }

        public static void SendPlayerMessage(NpcContact contact, string text, bool inPerson, Action onUpdated)
        {
            SendPlayerMessage(contact, text, inPerson, "", onUpdated);
        }

        public static void SendPlayerMessage(NpcContact contact, string text, bool inPerson, string replyToText, Action onUpdated)
        {
            if (contact == null || string.IsNullOrWhiteSpace(text)) return;
            if (!TryMarkBusy(contact.Id)) return;

            string clean = text.Trim();
            string cleanQuote = string.IsNullOrWhiteSpace(replyToText) ? "" : Short(replyToText, 48);
            double now = SocialStore.NowUnix();
            lock (SocialStore.Sync)
            {
                contact.Chat.Add(new SocialChatMessage
                {
                    FromMe = true,
                    Text = clean,
                    ReplyToText = cleanQuote,
                    Unix = now,
                    System = false
                });
                contact.Unread = false;
            }
            SocialStore.MarkDirty();
            SafeInvoke(onUpdated);

            string stageRaw = PlayerData.stage.ToString();
            string stageDisplay = StageNames.Display(stageRaw);
            bool daytime = PlayerData.isdaytime;

            string sysPrompt = BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, inPerson);
            string qHint = string.IsNullOrEmpty(cleanQuote) ? "" : ("（她引用了之前那句「" + cleanQuote + "」进行回复）");
            string userPrompt = BuildUserPrompt(contact, "请以角色本人身份回复她刚刚发来的消息。" + qHint);

            Task.Run(async delegate
            {
                string reply = null;
                float affBase = 2f;
                float trustBase = 2f;
                float desireBase = 0f;
                string memory = null;
                bool usedAi = false;
                string aiFailReason = "";

                try
                {
                    if (IsConfigured())
                    {
                        LastAiErrorSummary = "";
                        try
                        {
                            string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 600);
                            reply = CleanWriterText(raw, contact.Name);
                            usedAi = !string.IsNullOrWhiteSpace(reply);
                            if (!usedAi)
                            {
                                aiFailReason = !string.IsNullOrEmpty(LastAiErrorSummary) ? LastAiErrorSummary : "模型返回为空";
                                Plugin.Log.LogWarning("NpcSocial AI reply empty for " + contact.Name + " (" + contact.Channel + "): " + aiFailReason);
                            }
                        }
                        catch (Exception e)
                        {
                            aiFailReason = e.GetType().Name + ": " + Short(e.Message, 50);
                            Plugin.Log.LogWarning("NpcSocial AI request failed for " + contact.Name + " (" + e.GetType().Name + "): " + Short(e.Message, 120));
                        }
                    }

                    if (!usedAi)
                    {
                        await Task.Delay(260);
                        LocalTestReply(contact, clean, inPerson, stageDisplay, out reply, out affBase, out trustBase, out desireBase, out memory);
                    }
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("NpcSocial SendPlayerMessage error: " + e.Message);
                }

                bool deferToJudge = usedAi && IsJudgeConfigured();
                bool notifyAiFallback = IsConfigured() && !usedAi && !string.IsNullOrEmpty(aiFailReason);
                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(contact.Id);
                    if (notifyAiFallback)
                    {
                        SocialOverlay.ShowToast("AI 未返回有效回复（" + aiFailReason + "），已暂用默认回复");
                    }
                    if (!string.IsNullOrWhiteSpace(reply))
                    {
                        SocialChatMessage npcMsg = ApplyNpcReply(
                            contact,
                            reply,
                            deferToJudge ? 0f : affBase,
                            deferToJudge ? 0f : trustBase,
                            deferToJudge ? 0f : desireBase,
                            deferToJudge ? null : memory,
                            false,
                            !deferToJudge);
                        SafeInvoke(onUpdated);
                        if (deferToJudge && npcMsg != null)
                        {
                            RunAsyncJudge(contact, npcMsg, clean, reply, stageDisplay, inPerson, onUpdated);
                        }
                    }
                    else
                    {
                        SafeInvoke(onUpdated);
                    }
                });
            });
        }

        public static void TriggerSystemEventReply(NpcContact contact, string eventKind, string stageDisplay, bool chattedInPerson, Action onUpdated)
        {
            if (contact == null) return;
            if (!TryMarkBusy(contact.Id)) return;

            string stageRaw = PlayerData.stage.ToString();
            bool daytime = PlayerData.isdaytime;
            string instruction;
            if (eventKind == "invite_coming")
            {
                instruction = "她刚刚约你在「" + stageDisplay + "」当面见面，你答应了，现在正在走过去找她。发一条简短的消息告诉她你在路上。";
            }
            else
            {
                instruction = "你们刚刚在「" + stageDisplay + "」线下见了面" + (chattedInPerson ? "还当面聊了一会儿" : "打了招呼") + "，并刚刚道别。发一条见面后的简短跟进消息。";
            }

            string sysPrompt = BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, false);
            string userPrompt = BuildUserPrompt(contact, instruction);

            Task.Run(async delegate
            {
                string reply = null;
                float affBase = 2f;
                float trustBase = 2f;
                float desireBase = 0f;
                string memory = null;
                bool usedAi = false;

                if (IsConfigured())
                {
                    try
                    {
                        string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 450);
                        reply = CleanWriterText(raw, contact.Name);
                        usedAi = !string.IsNullOrWhiteSpace(reply);
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning("NpcSocial AI event reply failed (" + e.GetType().Name + "): " + Short(e.Message, 100));
                    }
                }

                if (!usedAi)
                {
                    await Task.Delay(200);
                    LocalEventReply(contact, eventKind, stageDisplay, chattedInPerson, out reply);
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(contact.Id);
                    ApplyNpcReply(contact, reply, eventKind == "invite_coming" ? 0f : affBase, eventKind == "invite_coming" ? 0f : trustBase, desireBase, memory, false, false);
                    if (onUpdated != null) onUpdated();
                });
            });
        }

        public static void SendAlbumPhoto(NpcContact contact, SocialPhoto photo, bool inPerson, Action onUpdated)
        {
            if (contact == null || photo == null || string.IsNullOrWhiteSpace(photo.ImagePath)) return;
            SendPlayerPhotoCore(contact, photo.ImagePath, photo.EffectiveDescription(), photo.IsNsfw, inPerson, photo, onUpdated);
        }

        public static void SendPlayerPhoto(NpcContact contact, string relPath, string desc, bool isNsfw, bool inPerson, Action onUpdated)
        {
            SendPlayerPhotoCore(contact, relPath, desc, isNsfw, inPerson, null, onUpdated);
        }

        private static void SendPlayerPhotoCore(NpcContact contact, string relPath, string desc, bool isNsfw, bool inPerson, SocialPhoto albumPhoto, Action onUpdated)
        {
            if (contact == null || string.IsNullOrWhiteSpace(relPath)) return;
            if (!TryMarkBusy(contact.Id)) return;

            string cleanDesc = string.IsNullOrWhiteSpace(desc) ? "现场拍下的照片" : desc.Trim();
            double now = SocialStore.NowUnix();
            bool raisedSuspicion = false;

            SocialChatMessage sentMsg = new SocialChatMessage
            {
                FromMe = true,
                Text = "[照片] " + cleanDesc,
                ImagePath = relPath.Trim(),
                ImageDesc = cleanDesc,
                Unix = now,
                System = false
            };

            lock (SocialStore.Sync)
            {
                contact.Chat.Add(sentMsg);
                if (isNsfw)
                {
                    contact.KnowsPrivate = true;
                    if (contact.Channel == "local")
                    {
                        contact.Suspicion = Math.Min(100f, contact.Suspicion + 18f);
                        contact.AddMemory("真菜香私信发来一张比较大胆的照片（" + Short(cleanDesc, 32) + "）");
                        raisedSuspicion = true;
                    }
                    else
                    {
                        contact.AddMemory("M-chan 发来了一张私密抓拍（" + Short(cleanDesc, 32) + "）");
                    }
                }
                else
                {
                    contact.AddMemory("收到一张照片：" + Short(cleanDesc, 32));
                }
                contact.Unread = false;
            }

            if (raisedSuspicion)
            {
                SocialStore.AddNotification("local", contact.Id, contact.Name + " 对你发来的照片露出了惊讶又起疑的神色。");
                MaybeTriggerSuspicionShowdown(contact, "私信收到了一张大尺度照片", onUpdated);
            }
            SocialStore.MarkDirty();
            SafeInvoke(onUpdated);

            string stageRaw = PlayerData.stage.ToString();
            string stageDisplay = StageNames.Display(stageRaw);
            bool daytime = PlayerData.isdaytime;

            string sysPrompt = BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, inPerson);

            Task.Run(async delegate
            {
                string effectiveDesc = cleanDesc;
                string reply = null;
                float affBase = isNsfw && contact.Channel == "online" ? 3f : 2f;
                float trustBase = isNsfw && contact.Channel == "local" ? -1f : 2f;
                float desireBase = isNsfw ? (contact.Channel == "online" ? 5f : 2f) : 0f;
                string memory = null;
                bool usedAi = false;

                try
                {
                    bool alreadyAnalyzed = albumPhoto != null && albumPhoto.AiAnalyzed && !string.IsNullOrWhiteSpace(albumPhoto.AiDescription);
                    if (!alreadyAnalyzed && IsVisionEnabled())
                    {
                        string vHint = BuildAlbumVisionHint(albumPhoto);
                        string visionDesc = await AnalyzePhotoWithVisionAsync(relPath, cleanDesc, vHint);
                        if (!string.IsNullOrWhiteSpace(visionDesc) && visionDesc != cleanDesc)
                        {
                            effectiveDesc = visionDesc;
                            lock (SocialStore.Sync)
                            {
                                sentMsg.ImageDesc = effectiveDesc;
                                sentMsg.Text = "[照片] " + effectiveDesc;
                                if (albumPhoto != null)
                                {
                                    albumPhoto.AiDescription = effectiveDesc;
                                    albumPhoto.AiAnalyzed = true;
                                    albumPhoto.AiStatus = "AI 已识图";
                                }
                            }
                        }
                    }

                    bool isCoPhoto = albumPhoto != null && !string.IsNullOrEmpty(albumPhoto.CompanionId) && albumPhoto.CompanionId == contact.Id;
                    if (isCoPhoto)
                    {
                        affBase += 2.5f;
                        trustBase += 1.5f;
                    }
                    bool isSelfie = albumPhoto != null ? albumPhoto.PlayerInFrame : (isNsfw || cleanDesc.Contains("自拍") || cleanDesc.Contains("露出"));
                    string playerCallName = contact.Channel == "local" ? "真菜香" : "M-chan";
                    string coHint = isCoPhoto ? ("，注意这是你们俩刚刚同框的合照") : "";
                    string censorHint = (albumPhoto != null && albumPhoto.IsFaceCensored) ? "她把脸部打了马赛克遮挡，" : "";
                    string instruction;
                    if (isSelfie)
                    {
                        instruction = "她刚刚给你发了一张她本人出镜的自拍/现场照（重要：照片画面里出镜的主角女生就是" + playerCallName + "本人！" + censorHint + "照片画面：" + effectiveDesc + (isNsfw ? "，属于私人露出抓拍" : "") + coHint + "）。请认出照片里的人就是她本人，并结合画面、你们的关系和身份边界做出真实回应。";
                    }
                    else
                    {
                        instruction = "她刚刚给你发了一张她刚拍下的现场照片（没有拍到她本人出镜；照片画面：" + effectiveDesc + coHint + "）。请结合你看到的画面内容、你们的关系和身份边界做出真实回应。";
                    }
                    string userPrompt = BuildUserPrompt(contact, instruction);

                    if (IsConfigured())
                    {
                        try
                        {
                            string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 550);
                            reply = CleanWriterText(raw, contact.Name);
                            usedAi = !string.IsNullOrWhiteSpace(reply);
                        }
                        catch (Exception e)
                        {
                            Plugin.Log.LogWarning("NpcSocial AI photo reply failed (" + e.GetType().Name + "): " + Short(e.Message, 100));
                        }
                    }

                    if (!usedAi)
                    {
                        await Task.Delay(260);
                        if (contact.Channel == "local")
                        {
                            reply = isNsfw
                                ? "……等等，真菜香？这张照片是在" + stageDisplay + "拍的吗？你最近是不是有事瞒着我……"
                                : "哈哈拍得挺有感觉的！你这会儿正在" + stageDisplay + "逛吗？";
                        }
                        else
                        {
                            reply = isNsfw
                                ? "哇……你居然真的在" + stageDisplay + "拍了这种发给我？心跳都快了。"
                                : "景色不错啊，原来你这会儿人在" + stageDisplay + "。";
                        }
                    }
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("NpcSocial SendPlayerPhoto error: " + e.Message);
                }

                bool deferToJudge = usedAi && IsJudgeConfigured();
                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(contact.Id);
                    if (!string.IsNullOrWhiteSpace(reply))
                    {
                        SocialChatMessage npcMsg = ApplyNpcReply(
                            contact,
                            reply,
                            deferToJudge ? 0f : affBase,
                            deferToJudge ? 0f : trustBase,
                            deferToJudge ? 0f : desireBase,
                            deferToJudge ? null : memory,
                            false,
                            !deferToJudge);
                        SafeInvoke(onUpdated);
                        if (deferToJudge && npcMsg != null)
                        {
                            RunAsyncJudge(contact, npcMsg, "[玩家发来现场照片：" + effectiveDesc + (isNsfw ? "（高风险/敏感状态）" : "") + "]", reply, stageDisplay, inPerson, onUpdated);
                        }
                    }
                    else
                    {
                        SafeInvoke(onUpdated);
                    }
                });
            });
        }

        private static bool HasSkylineNotoriety(NpcContact contact)
        {
            lock (SocialStore.Sync)
            {
                if (SocialStore.Data != null && SocialStore.Data.Posts != null)
                {
                    for (int i = 0; i < SocialStore.Data.Posts.Count; i++)
                    {
                        SocialPost p = SocialStore.Data.Posts[i];
                        if (p == null || p.Channel != "online") continue;
                        bool isPlayerPost = p.AuthorId == "me" || p.AuthorName == "M-chan" || p.AuthorName == "真菜香";
                        if (isPlayerPost && (p.Nsfw || p.Likes >= 3 || p.Views >= 25))
                        {
                            return true;
                        }
                        string tag = p.AuthorTag ?? "";
                        string cap = p.Caption ?? "";
                        if (tag.IndexOf("目击", StringComparison.Ordinal) >= 0 || cap.IndexOf("街拍目击", StringComparison.Ordinal) >= 0)
                        {
                            return true;
                        }
                    }
                }
                if (contact != null && contact.Memory != null)
                {
                    for (int i = 0; i < contact.Memory.Count; i++)
                    {
                        string m = contact.Memory[i] ?? "";
                        if (m.IndexOf("Skyline", StringComparison.OrdinalIgnoreCase) >= 0
                            || m.IndexOf("M-chan", StringComparison.OrdinalIgnoreCase) >= 0
                            || m.IndexOf("账号", StringComparison.Ordinal) >= 0
                            || m.IndexOf("偷拍", StringComparison.Ordinal) >= 0)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        public static void ResolveExposureChoice(NpcContact contact, string choiceKey, Action onUpdated)
        {
            if (contact == null || contact.Channel != "local" || contact.KnowsSecret) return;
            if (!TryMarkBusy(contact.Id)) return;

            string playerLine;
            string instruction;
            float affDelta = 0f;
            float trustDelta = 0f;
            float desireDelta = 0f;
            double now = SocialStore.NowUnix();

            lock (SocialStore.Sync)
            {
                bool hasSkyline = HasSkylineNotoriety(contact);
                if (choiceKey == "confess")
                {
                    contact.KnowsSecret = true;
                    contact.KnowsPrivate = true;
                    contact.Suspicion = 0f;
                    contact.ShowdownSent = false;
                    affDelta = 4f;
                    trustDelta = 6f;
                    desireDelta = 5f;
                    if (hasSkyline)
                    {
                        playerLine = "……其实网上的那个账号确实是我，私下也确实有这种大胆的癖好。既然都被你察觉了，我也不想继续瞒着你。";
                        contact.AddMemory("真菜香亲口坦白了自己私下大胆露出的癖好与里网秘密账号，决定不再隐瞒");
                        instruction = "真菜香刚才亲口向你坦白了她私下大胆露出的秘密以及里网匿名账号的事。请以震惊、脸红又心照不宣替她保密的口吻回应她。";
                    }
                    else
                    {
                        playerLine = "……抱歉刚才吓到你了。其实我私下确实有这种大胆又见不得人的癖好……既然都被你撞见了，我也不想再找借口瞒着你。";
                        contact.AddMemory("真菜香亲口坦白了自己私下大胆露出的秘密癖好，决定不再隐瞒");
                        instruction = "真菜香刚才亲口向你坦白了自己私下喜欢在室外偷偷做大胆露出行为的秘密癖好（注意：她在网上并没有什么知名账号，绝对不要凭空提及什么网红账号或网帖）。请以震惊、脸红又心照不宣替她保密的口吻回应她。";
                    }
                }
                else if (choiceKey == "deflect")
                {
                    bool highSusp = contact.Suspicion >= 80f;
                    contact.Suspicion = Math.Max(0f, contact.Suspicion - (highSusp ? 5f : 8f));
                    if (contact.Suspicion < 60f) contact.ShowdownSent = false;
                    affDelta = highSusp ? -1f : 1f;
                    trustDelta = highSusp ? -2f : 0f;
                    if (hasSkyline)
                    {
                        playerLine = "先别说那个啦，是不是看错别的东西了？我们待会儿一起去散散步吧。";
                        contact.AddMemory(highSusp ? "面对摊牌时试图岔开话题，怀疑并未消除" : "真菜香机智地把敏感话题岔开了");
                        instruction = highSusp
                            ? "你已经拿着几乎实锤的线索向她摊牌，她却还在强行转移话题。你不太买账，用半信半疑、带着压迫感的语气追问她别逃避。"
                            : "你原本试探她照片/账号的传闻，但她轻巧地岔开了话题。你姑且顺着她的话接下去，但心里留有一丝好奇。";
                    }
                    else
                    {
                        playerLine = "先、先别提刚才的事了好不好……今天风有点大，我们换个话题去那边走走吧。";
                        contact.AddMemory(highSusp ? "面对追问时试图岔开话题，怀疑并未消除" : "真菜香有些尴尬地把刚才的敏感话题岔开了");
                        instruction = highSusp
                            ? "她刚才的异常大胆举动已经让你起疑，她却还在强行转移话题。你不太买账，用半信半疑、带着压迫感的语气追问她别逃避（注意不要凭空编造网帖或账号）。"
                            : "你原本在试探她刚才的异常/大胆举动，但她有些局促地把话题岔开了。你姑且顺着她的话接下去，但心里留有一丝好奇。";
                    }
                }
                else
                {
                    bool highSusp = contact.Suspicion >= 80f;
                    bool cleanPass = contact.Suspicion < 70f;
                    contact.Suspicion = Math.Max(0f, contact.Suspicion - (highSusp ? 5f : (cleanPass ? 15f : 8f)));
                    if (contact.Suspicion < 60f) contact.ShowdownSent = false;
                    trustDelta = cleanPass ? 0f : (highSusp ? -4f : -2f);
                    if (hasSkyline)
                    {
                        playerLine = "是不是认错人了呀？那肯定只是长得像或者别人乱P的图吧……";
                        contact.AddMemory(highSusp ? "面对摊牌依旧矢口否认，双方气氛僵硬" : "真菜香坚决否认了网上的照片传闻");
                        instruction = highSusp
                            ? "在怀疑度极高几乎确定是她的情况下，她还在否认说是认错人。你觉得她在故意敷衍欺骗你，语气失望又带着冷意质疑她。"
                            : ("她矢口否认那是自己，说是认错人了。你暂时信了几分" + (cleanPass ? "，语气缓和下来。" : "，但还是觉得有点可疑。"));
                    }
                    else
                    {
                        playerLine = "才不是你想的那样啦！刚才只是衣服不小心滑开了、一时糊涂，真的没有别的意思……";
                        contact.AddMemory(highSusp ? "面对摊牌依旧极力辩解只是意外，双方气氛僵硬" : "真菜香极力辩解刚才只是衣服没穿好的意外");
                        instruction = highSusp
                            ? "在几乎当场看清她刚才大胆举动的情况下，她还在辩解说只是衣服滑开的意外。你觉得她在故意敷衍隐瞒你，语气失望又带着几分质疑（不要凭空提及网帖或账号）。"
                            : ("她红着脸辩解说刚才只是衣服滑开的意外，没有别的意思。你暂时信了几分" + (cleanPass ? "，语气缓和下来。" : "，但心里还是觉得有点不对劲。"));
                    }
                }

                contact.Chat.Add(new SocialChatMessage
                {
                    FromMe = true,
                    Text = playerLine,
                    Unix = now,
                    System = false
                });
                contact.Unread = false;
            }

            SocialStore.SaveNow();
            SafeInvoke(onUpdated);

            string stageRaw = PlayerData.stage.ToString();
            string stageDisplay = StageNames.Display(stageRaw);
            bool daytime = PlayerData.isdaytime;
            string sysPrompt = BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, NpcPresenceManager.IsArrivedFor(contact.Id));
            string userPrompt = BuildUserPrompt(contact, instruction);

            Task.Run(async delegate
            {
                string reply = null;
                float a = affDelta, t = trustDelta, d = desireDelta;
                string mem = null;
                bool usedAi = false;

                if (IsConfigured())
                {
                    try
                    {
                        string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 500);
                        reply = CleanWriterText(raw, contact.Name);
                        usedAi = !string.IsNullOrWhiteSpace(reply);
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning("NpcSocial AI exposure reply failed (" + e.GetType().Name + "): " + Short(e.Message, 100));
                    }
                }

                if (!usedAi)
                {
                    await Task.Delay(250);
                    if (choiceKey == "confess")
                    {
                        reply = "……谢谢你愿意跟我说实话。放心吧，这件事我绝对不会告诉别人，以后在外面也要更小心一点，好吗？";
                    }
                    else if (choiceKey == "deflect")
                    {
                        reply = "嗯……好吧，既然你不想提就算了。不过外面人多，自己还是要注意点分寸哦。";
                    }
                    else
                    {
                        reply = "啊，这样啊……可能是我最近熬夜看花眼了吧，抱歉突然问这么奇怪的事。";
                    }
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(contact.Id);
                    ApplyNpcReply(contact, reply, affDelta, trustDelta, desireDelta, mem, false, true);
                    if (onUpdated != null) onUpdated();
                });
            });
        }

        public static void TriggerCaughtExposedEvent(NpcContact contact, string stageDisplay, string exposedPart, Action onUpdated)
        {
            if (contact == null || contact.Channel != "local") return;
            if (!TryMarkBusy(contact.Id)) return;

            bool secretKnown;
            float newSusp;
            lock (SocialStore.Sync)
            {
                secretKnown = contact.KnowsSecret;
                if (!secretKnown)
                {
                    contact.KnowsPrivate = true;
                    contact.Suspicion = Math.Min(100f, contact.Suspicion + 35f);
                    contact.AddMemory("在" + stageDisplay + "当面撞见真菜香正在大尺度露出（" + exposedPart + "）！");
                }
                else
                {
                    contact.AddMemory("在" + stageDisplay + "又撞见真菜香大胆露出，替她望风保密");
                }
                newSusp = contact.Suspicion;
            }

            string alert = secretKnown
                ? (contact.Name + " 在旁边紧张又兴奋地盯着你暴露的打扮，并帮你留意四周。")
                : ("糟了！" + contact.Name + " 在" + stageDisplay + "当面撞见了你的露出状态（怀疑度 " + Math.Round(newSusp) + "/100）！");
            SocialStore.AddNotification("local", contact.Id, alert);
            try { MessagePanelView.AddMessage(alert, MessagePanelView.MessageType.Log); } catch { }
            SocialStore.SaveNow();
            SafeInvoke(onUpdated);

            string stageRaw = PlayerData.stage.ToString();
            bool daytime = PlayerData.isdaytime;
            string sysPrompt = BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, true);
            string inst = secretKnown
                ? ("你们正在「" + stageDisplay + "」当面相处，她突然露出身体（" + exposedPart + "），你已经知道她的秘密。发一句压低声音、又刺激又替她紧张帮她望风的反应。")
                : ("就在刚才在「" + stageDisplay + "」当面靠近她时，你亲眼撞见她正处于露出状态（" + exposedPart + "）！你非常震惊、不敢相信平日文静学妹会这样，发一句急切质问或震惊的话。");
            string userPrompt = BuildUserPrompt(contact, inst);

            Task.Run(async delegate
            {
                string reply = null;
                bool usedAi = false;
                if (IsConfigured())
                {
                    try
                    {
                        string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 260);
                        reply = CleanWriterText(raw, contact.Name);
                        usedAi = !string.IsNullOrWhiteSpace(reply);
                    }
                    catch
                    {
                    }
                }
                if (!usedAi)
                {
                    await Task.Delay(200);
                    reply = secretKnown
                        ? "喂、笨蛋……这里随时有人经过啊，快把衣服拉好，我先帮你看着路口！"
                        : "等、等等？！你、你现在身上是怎么回事……为什么在外面穿成这样？！";
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(contact.Id);
                    ApplyNpcReply(contact, reply, secretKnown ? 2f : -1f, secretKnown ? 1f : -4f, secretKnown ? 4f : 1f, null, false, true);
                    MaybeTriggerSuspicionShowdown(contact, "在" + stageDisplay + "当面撞见真菜香露出", onUpdated);
                    SafeInvoke(onUpdated);
                });
            });
        }

        public static void MaybeTriggerSuspicionShowdown(NpcContact contact, string triggerSource, Action onUpdated)
        {
            if (contact == null || contact.Channel != "local") return;
            lock (SocialStore.Sync)
            {
                if (contact.KnowsSecret || contact.Suspicion < 80f || contact.ShowdownSent) return;
                contact.ShowdownSent = true;
                contact.AddMemory("怀疑度突破临界点（" + Math.Round(contact.Suspicion) + "/100），决定直接找真菜香摊牌对质");
            }

            string alert = "[身份危急] " + contact.Name + " 对你的怀疑值已达危险临界点，发来了正面质问！";
            SocialStore.AddNotification("local", contact.Id, alert);
            try { MessagePanelView.AddMessage(alert, MessagePanelView.MessageType.Log); } catch { }
            SocialStore.SaveNow();
            SafeInvoke(onUpdated);

            string busyKey = "showdown_" + contact.Id;
            if (!TryMarkBusy(busyKey)) return;

            string stageRaw = PlayerData.stage.ToString();
            string stageDisplay = StageNames.Display(stageRaw);
            bool daytime = PlayerData.isdaytime;
            string sysPrompt = BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, NpcPresenceManager.IsArrivedFor(contact.Id));
            string inst = "导火索：" + triggerSource + "。你对真菜香的怀疑已经彻底攒到了顶点，觉得平时乖巧的她和网上那个大胆账号 M-chan 就是同一个人。请直接发一条认真、紧迫又带着震惊质问的私信找她摊牌（2 句话以内，要求她给个正面说法）。";
            string userPrompt = BuildUserPrompt(contact, inst);

            Task.Run(async delegate
            {
                await Task.Delay(900);
                string reply = null;
                bool usedAi = false;
                if (IsConfigured())
                {
                    try
                    {
                        string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 240);
                        reply = CleanWriterText(raw, contact.Name);
                        usedAi = !string.IsNullOrWhiteSpace(reply);
                    }
                    catch
                    {
                    }
                }
                if (!usedAi)
                {
                    reply = "真菜香，你别再糊弄我了……网上的 M-chan 就是你吧？那么多照片和奇怪的巧合，你这次打算怎么跟我解释？";
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(busyKey);
                    ApplyNpcReply(contact, reply, 0f, -2f, 0f, null, true, false);
                    if (SocialOverlay.IsOpen)
                    {
                        SocialOverlay.ShowToast(contact.Name + " 发来了对质质问，请打开私信回应！");
                    }
                    SafeInvoke(onUpdated);
                });
            });
        }

        public static void ResolveProposal(NpcContact contact, bool accept, Action onUpdated)
        {
            if (contact == null || string.IsNullOrEmpty(contact.PendingProposalType)) return;
            string pType;
            string pText;
            lock (SocialStore.Sync)
            {
                pType = contact.PendingProposalType;
                pText = contact.PendingProposalText;
                contact.PendingProposalType = "";
                contact.PendingProposalText = "";
                contact.PendingProposalUnix = 0;

                string myLine = accept
                    ? ("好啊，那就按你提议的来（" + (pType == "photo" ? "现在去拍张照发你" : (pType == "walk" ? "一起走会儿" : "现在过去见面")) + "）！")
                    : "今天有点不太方便呢，等下次有机会再约好不好？";
                contact.Chat.Add(new SocialChatMessage
                {
                    FromMe = true,
                    Text = myLine,
                    Unix = SocialStore.NowUnix(),
                    System = false
                });
                if (accept)
                {
                    contact.Affection = Math.Min(100f, contact.Affection + 3f);
                    contact.Trust = Math.Min(100f, contact.Trust + 2f);
                    contact.AddMemory("答应了她的主动提议：" + Short(pText, 30));
                }
                else
                {
                    contact.Affection = Math.Max(0f, contact.Affection - 0.5f);
                }
            }
            SocialStore.SaveNow();
            SafeInvoke(onUpdated);

            if (accept)
            {
                if (pType == "meet")
                {
                    string reason;
                    if (NpcPresenceManager.TryInvite(contact, out reason))
                    {
                        SocialOverlay.Close();
                        return;
                    }
                    SocialOverlay.ShowToast(reason);
                }
                else if (pType == "walk")
                {
                    if (NpcPresenceManager.IsArrivedFor(contact.Id))
                    {
                        NpcPresenceManager.ForceFollowIfArrived();
                        SocialOverlay.Close();
                        return;
                    }
                    string reason;
                    if (NpcPresenceManager.TryInvite(contact, out reason))
                    {
                        SocialOverlay.Close();
                        return;
                    }
                    SocialOverlay.ShowToast(reason);
                }
                else if (pType == "photo")
                {
                    string err;
                    if (PhotoCameraDirector.StartCamera(false, CameraReturnMode.SendToContact, contact.Id, out err))
                    {
                        return;
                    }
                    SocialOverlay.ShowToast(err);
                }
            }

            if (TryMarkBusy(contact.Id))
            {
                string stageRaw = PlayerData.stage.ToString();
                string stageDisplay = StageNames.Display(stageRaw);
                bool daytime = PlayerData.isdaytime;
                string sysPrompt = BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, NpcPresenceManager.IsArrivedFor(contact.Id));
                string inst = accept
                    ? ("你刚才提出的提议（" + pText + "）她已经爽快答应了！发一句开心期待的回应。")
                    : ("她婉拒了你的提议（" + pText + "）。发一句体贴自然、不会勉强她的回应。");
                string userPrompt = BuildUserPrompt(contact, inst);
                Task.Run(async delegate
                {
                    string reply = null;
                    bool usedAi = false;
                    if (IsConfigured())
                    {
                        try
                        {
                            string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 200);
                            reply = CleanWriterText(raw, contact.Name);
                            usedAi = !string.IsNullOrWhiteSpace(reply);
                        }
                        catch { }
                    }
                    if (!usedAi)
                    {
                        await Task.Delay(200);
                        reply = accept ? "太好了，那我等你哦！" : "没关系呀，你方便的时候再跟我说就好。";
                    }
                    SocialRuntime.MainThread.Enqueue(delegate
                    {
                        ClearBusy(contact.Id);
                        ApplyNpcReply(contact, reply, 0.5f, 0.5f, 0f, null, false, false);
                        SafeInvoke(onUpdated);
                    });
                });
            }
        }

        public static void TriggerDareResultReply(NpcContact contact, string dareDesc, string stageDisplay, bool completed, Action onUpdated)
        {
            if (contact == null) return;
            lock (SocialStore.Sync)
            {
                if (completed)
                {
                    contact.Affection = Math.Min(100f, contact.Affection + 6f);
                    contact.Desire = Math.Min(100f, contact.Desire + 8f);
                    contact.Trust = Math.Min(100f, contact.Trust + 3f);
                    contact.AddMemory("在" + stageDisplay + "当面完成了现场挑战：" + Short(dareDesc, 32));
                }
                else
                {
                    contact.AddMemory("中途放弃了在" + stageDisplay + "的现场挑战");
                }
            }
            SocialStore.SaveNow();

            string busyKey = "dare_" + contact.Id;
            if (!TryMarkBusy(busyKey)) return;

            string stageRaw = PlayerData.stage.ToString();
            bool daytime = PlayerData.isdaytime;
            string sysPrompt = BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, true);
            string inst = completed
                ? ("你们刚才在「" + stageDisplay + "」线下相处，她真的当面完成了你出的现场挑战（「" + dareDesc + "」）。请发一句又惊讶又兴奋、心动或坏笑赞叹的话（1-2句）。")
                : ("她中途放弃了在「" + stageDisplay + "」的现场挑战（「" + dareDesc + "」）。发一句轻松打趣或体贴解围的话（1-2句）。");
            string userPrompt = BuildUserPrompt(contact, inst);

            Task.Run(async delegate
            {
                string reply = null;
                bool usedAi = false;
                if (IsConfigured())
                {
                    try
                    {
                        string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 220);
                        reply = CleanWriterText(raw, contact.Name);
                        usedAi = !string.IsNullOrWhiteSpace(reply);
                    }
                    catch { }
                }
                if (!usedAi)
                {
                    await Task.Delay(220);
                    reply = completed
                        ? "天哪……你还真敢在这里做这个啊，刚才看得我心跳都快停了！"
                        : "好啦好啦，不勉强你，下次挑个更刺激的时间再试也行~";
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(busyKey);
                    ApplyNpcReply(contact, reply, 0f, 0f, 0f, null, false, true);
                    try { MessagePanelView.AddMessage(contact.Name + "：" + reply, MessagePanelView.MessageType.Log); } catch { }
                    SafeInvoke(onUpdated);
                });
            });
        }

        public static void TriggerDateSpotEvent(NpcContact contact, string stageDisplay, bool justEnteredStage, Action onUpdated)
        {
            if (contact == null) return;
            if (!TryMarkBusy(contact.Id)) return;

            string stageRaw = PlayerData.stage.ToString();
            bool daytime = PlayerData.isdaytime;
            string sysPrompt = BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, true);
            string inst = justEnteredStage
                ? ("你们正一起逛街散步，刚刚一起走到了「" + stageDisplay + "」。顺着这里白天或夜晚的气氛，发一句 1-2 句的当面随口搭话。")
                : ("你们一起在「" + stageDisplay + "」并肩散步了一段路。结合当前地点特色，发一句自然亲切或带点气氛感的当面闲聊（1-2句）。");
            string userPrompt = BuildUserPrompt(contact, inst);

            Task.Run(async delegate
            {
                string reply = null;
                bool usedAi = false;
                if (IsConfigured())
                {
                    try
                    {
                        string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 200);
                        reply = CleanWriterText(raw, contact.Name);
                        usedAi = !string.IsNullOrWhiteSpace(reply);
                    }
                    catch { }
                }
                if (!usedAi)
                {
                    await Task.Delay(220);
                    reply = justEnteredStage
                        ? ("这会儿" + stageDisplay + "的氛围还挺不错的嘛，要不要在这边多逛一会儿？")
                        : ("跟你一起在这边压马路感觉挺放松的，平时很少这么慢慢逛街。");
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(contact.Id);
                    ApplyNpcReply(contact, reply, 2.5f, 1.5f, contact.Channel == "online" ? 1f : 0f, null, false, true);
                    try { MessagePanelView.AddMessage(contact.Name + "：" + reply, MessagePanelView.MessageType.Log); } catch { }
                    SafeInvoke(onUpdated);
                });
            });
        }

        public static void TriggerIntimateAfterglow(NpcContact contact, string stageDisplay, bool nativeSex, Action onUpdated)
        {
            if (contact == null) return;
            string busyKey = "intimate_" + contact.Id;
            if (!TryMarkBusy(busyKey)) return;

            string stageRaw = PlayerData.stage.ToString();
            bool daytime = PlayerData.isdaytime;
            string sysPrompt = BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, true);
            string inst = nativeSex
                ? ("你们刚才在「" + stageDisplay + "」的室外隐蔽角落经历了一次让人脸红心跳的亲密互动。请用喘息未定、温柔依恋或微哑坏笑的语气对她说 1-2 句贴耳悄悄话。")
                : ("你们在「" + stageDisplay + "」停下脚步，互相亲密贴近了一会儿、气氛暧昧升温。发一句温柔亲昵、心跳加速的低声回应（1-2句）。");
            string userPrompt = BuildUserPrompt(contact, inst);

            Task.Run(async delegate
            {
                string reply = null;
                bool usedAi = false;
                if (IsConfigured())
                {
                    try
                    {
                        string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 220);
                        reply = CleanWriterText(raw, contact.Name);
                        usedAi = !string.IsNullOrWhiteSpace(reply);
                    }
                    catch { }
                }
                if (!usedAi)
                {
                    await Task.Delay(220);
                    reply = nativeSex
                        ? "呼……在外面做到这种地步也太疯狂了，先把衣服理好，一会儿我送你回去。"
                        : "靠近你才发现你心跳好快……再多待一会儿好不好？";
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(busyKey);
                    ApplyNpcReply(contact, reply, 0f, 0f, 0f, null, false, true);
                    try { MessagePanelView.AddMessage(contact.Name + "：" + reply, MessagePanelView.MessageType.Log); } catch { }
                    SafeInvoke(onUpdated);
                });
            });
        }

        public static void SendProactiveDm(NpcContact contact, string triggerKind, string stageDisplay, Action onUpdated)
        {
            SendProactiveDm(contact, triggerKind, stageDisplay, false, onUpdated);
        }

        public static void SendProactiveDm(NpcContact contact, string triggerKind, string stageDisplay, bool withProposal, Action onUpdated)
        {
            if (contact == null) return;
            if (!TryMarkBusy(contact.Id)) return;

            string stageRaw = PlayerData.stage.ToString();
            bool daytime = PlayerData.isdaytime;
            string instruction;
            if (triggerKind == "night_ping")
            {
                instruction = "现在已经是晚上了，她这会儿还没睡。主动发一条 1-2 句的夜间关切或试探消息，自然像朋友发微信。";
            }
            else if (triggerKind == "enter_stage")
            {
                instruction = "她刚刚来到了「" + stageDisplay + "」。刚好你也有点闲着，主动发一条消息问问她是不是在附近。";
            }
            else
            {
                instruction = "有一阵子没收到她消息了，主动发一条轻松的近况消息跟她搭话。";
            }

            string sysPrompt = BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, false);
            string userPrompt = BuildUserPrompt(contact, instruction);

            Task.Run(async delegate
            {
                string reply = null;
                float a = 1f, t = 0.5f, d = 0f;
                string mem = null;
                bool usedAi = false;

                if (IsConfigured())
                {
                    try
                    {
                        string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 240);
                        reply = CleanWriterText(raw, contact.Name);
                        usedAi = !string.IsNullOrWhiteSpace(reply);
                    }
                    catch
                    {
                    }
                }

                if (!usedAi)
                {
                    await Task.Delay(200);
                    if (contact.Channel == "local")
                    {
                        reply = triggerKind == "night_ping"
                            ? "真菜香，这么晚了还没休息吗？要是出门买东西记得多穿件外套。"
                            : "我刚才好像听见楼下有动静，你这会儿是不是在" + stageDisplay + "附近呀？";
                    }
                    else
                    {
                        reply = triggerKind == "night_ping"
                            ? "夜深了，你今天怎么这么安静？是不是又偷偷跑出去找刺激了？"
                            : "在忙吗？我刚打开手机，突然想到你现在应该在" + stageDisplay + "附近。";
                    }
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(contact.Id);
                    if (withProposal && contact != null)
                    {
                        lock (SocialStore.Sync)
                        {
                            if (string.IsNullOrEmpty(contact.PendingProposalType))
                            {
                                bool askPhoto = contact.Channel == "online" || Rng.Next(2) == 0;
                                contact.PendingProposalType = askPhoto ? "photo" : "meet";
                                contact.PendingProposalText = askPhoto
                                    ? (contact.Name + " 想看看你现在所在「" + stageDisplay + "」的现场照片")
                                    : (contact.Name + " 问你要不要现在在「" + stageDisplay + "」出来碰个面");
                                contact.PendingProposalUnix = SocialStore.NowUnix();
                            }
                        }
                    }
                    ApplyNpcReply(contact, reply, 1f, 0.5f, contact.Channel == "online" ? 1f : 0f, mem, false, false);
                    SafeInvoke(onUpdated);
                });
            });
        }

        public static void PublishPlayerPost(string channel, string caption, bool nsfw, string visibility, bool localVisible, Action onUpdated)
        {
            PublishPlayerPost(channel, caption, nsfw, visibility, localVisible, "", "", null, null, onUpdated);
        }

        public static void PublishPlayerPost(string channel, string caption, bool nsfw, string visibility, bool localVisible, string imagePath, string imageDesc, Action onUpdated)
        {
            PublishPlayerPost(channel, caption, nsfw, visibility, localVisible, imagePath, imageDesc, null, null, onUpdated);
        }

        public static void PublishPlayerPost(string channel, string caption, bool nsfw, string visibility, bool localVisible, string imagePath, string imageDesc, List<string> extraImages, List<string> hiddenFrom, Action onUpdated)
        {
            PublishPlayerPost(channel, caption, nsfw, visibility, localVisible, imagePath, imageDesc, extraImages, hiddenFrom, false, onUpdated);
        }

        public static void PublishPlayerPost(string channel, string caption, bool nsfw, string visibility, bool localVisible, string imagePath, string imageDesc, List<string> extraImages, List<string> hiddenFrom, bool faceCensored, Action onUpdated)
        {
            PublishPlayerPost(channel, caption, nsfw, visibility, localVisible, imagePath, imageDesc, extraImages, hiddenFrom, faceCensored, "", onUpdated);
        }

        public static void PublishPlayerPost(string channel, string caption, bool nsfw, string visibility, bool localVisible, string imagePath, string imageDesc, List<string> extraImages, List<string> hiddenFrom, bool faceCensored, string statusTag, Action onUpdated)
        {
            List<string> extras = extraImages != null ? new List<string>(extraImages) : new List<string>();
            if (string.IsNullOrWhiteSpace(caption) && string.IsNullOrWhiteSpace(imagePath) && extras.Count == 0) return;
            string clean = string.IsNullOrWhiteSpace(caption) ? "分享了一组照片" : caption.Trim();
            if (clean.Length > 260) clean = clean.Substring(0, 260);

            string mainImg = imagePath ?? "";
            if (string.IsNullOrEmpty(mainImg) && extras.Count > 0)
            {
                mainImg = extras[0];
                extras.RemoveAt(0);
            }

            string ch = channel == "online" ? "online" : "local";
            string stageRaw = PlayerData.stage.ToString();
            string stageDisplay = StageNames.Display(stageRaw);
            bool daytime = PlayerData.isdaytime;
            double now = SocialStore.NowUnix();

            List<string> extractedTags = SocialStore.ExtractTags(clean);
            int initViews = Rng.Next(8, 28);
            int initLikes = 0;
            if (ch == "online" && extractedTags.Count > 0)
            {
                List<TrendingTopic> hotTop = SocialStore.SnapshotTrendingTopics("online", 3);
                bool hitHot = false;
                for (int hi = 0; hi < hotTop.Count && !hitHot; hi++)
                {
                    for (int ei = 0; ei < extractedTags.Count; ei++)
                    {
                        if (string.Equals(hotTop[hi].Tag, extractedTags[ei], StringComparison.OrdinalIgnoreCase))
                        {
                            hitHot = true;
                            break;
                        }
                    }
                }
                if (hitHot)
                {
                    initViews += Rng.Next(35, 95);
                    initLikes += Rng.Next(2, 7);
                }
            }

            SocialPost post = new SocialPost
            {
                Id = "post_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                Channel = ch,
                AuthorId = "me",
                AuthorName = ch == "online" ? "M-chan" : "真菜香",
                AuthorTag = ch == "online" ? "Skyline 主页" : "现实动态",
                StageDisplay = stageDisplay,
                StatusTag = statusTag != null ? statusTag.Trim() : "",
                Caption = clean,
                Unix = now,
                Likes = initLikes,
                LikedByMe = false,
                Nsfw = nsfw,
                Visibility = string.IsNullOrEmpty(visibility) ? "public" : visibility,
                LocalVisible = ch == "local" ? true : localVisible,
                Views = initViews,
                ImagePath = mainImg,
                ImageDesc = imageDesc ?? "",
                FaceCensored = faceCensored,
                ExtraImages = extras,
                HiddenFrom = hiddenFrom != null ? new List<string>(hiddenFrom) : new List<string>(),
                Tags = extractedTags,
                Comments = new List<SocialPostComment>()
            };

            lock (SocialStore.Sync)
            {
                if (SocialStore.Data != null)
                {
                    if (SocialStore.Data.Posts == null) SocialStore.Data.Posts = new List<SocialPost>();
                    SocialStore.Data.Posts.Insert(0, post);
                    while (SocialStore.Data.Posts.Count > 80)
                    {
                        SocialStore.Data.Posts.RemoveAt(SocialStore.Data.Posts.Count - 1);
                    }
                }
            }

            if (ch == "online" && localVisible && nsfw && !faceCensored)
            {
                List<NpcContact> allContacts = SocialStore.SnapshotContacts();
                for (int i = 0; i < allContacts.Count; i++)
                {
                    NpcContact localNpc = allContacts[i];
                    if (localNpc.Channel != "local") continue;
                    if (SocialStore.IsBlocked(localNpc.Name) || SocialStore.IsPostHiddenFrom(post, localNpc.Name)) continue;
                    lock (SocialStore.Sync)
                    {
                        if (!localNpc.KnowsSecret)
                        {
                            localNpc.KnowsPrivate = true;
                            localNpc.Suspicion = Math.Min(100f, localNpc.Suspicion + 15f);
                            localNpc.AddMemory("在动态里隐约看到一张让熟人起疑的大胆帖子（" + stageDisplay + "）");
                        }
                    }
                    SocialStore.AddNotification("local", localNpc.Id, post.Id, "注意：" + localNpc.Name + " 可能刷到了你的这条动态，产生了怀疑。");
                    MaybeTriggerSuspicionShowdown(localNpc, "在动态刷到了可疑的大胆帖子", onUpdated);
                }
            }

            SocialStore.SaveNow();
            SafeInvoke(onUpdated);

            NpcContact contact = SocialStore.PickContactByChannel(ch);
            if (contact != null)
            {
                Task.Run(async delegate
                {
                    string effectiveImgDesc = imageDesc;
                    if (!string.IsNullOrEmpty(imagePath) && IsVisionEnabled())
                    {
                        string vDesc = await AnalyzePhotoWithVisionAsync(imagePath, imageDesc);
                        if (!string.IsNullOrWhiteSpace(vDesc))
                        {
                            effectiveImgDesc = vDesc;
                            lock (SocialStore.Sync)
                            {
                                post.ImageDesc = vDesc;
                            }
                        }
                    }

                    List<string> extraDescs = new List<string>();
                    if (!string.IsNullOrWhiteSpace(effectiveImgDesc)) extraDescs.Add(effectiveImgDesc);
                    if (extras.Count > 0)
                    {
                        List<SocialPhoto> allPhotos = SocialStore.SnapshotPhotos();
                        for (int ex = 0; ex < extras.Count; ex++)
                        {
                            string ep = extras[ex];
                            for (int ap = 0; ap < allPhotos.Count; ap++)
                            {
                                if (allPhotos[ap].ImagePath == ep)
                                {
                                    string ed = allPhotos[ap].EffectiveDescription();
                                    if (!string.IsNullOrWhiteSpace(ed)) extraDescs.Add(Short(ed, 70));
                                    break;
                                }
                            }
                        }
                    }

                    string sysPrompt = BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, false);
                    string photoNote = extraDescs.Count == 0 ? "" : ("，配图画面内容（共" + extraDescs.Count + "张）：" + string.Join("；", extraDescs.ToArray()));
                    string userPrompt = "她刚刚在" + (ch == "online" ? "Skyline" : "现实动态") + "发了一条帖子（地点：" + stageDisplay + (nsfw ? "，18+敏感内容" : "") + photoNote + "）：\n「" + clean + "」\n请以「" + contact.Name + "」的身份写一条简短评论回应她。";

                    string commentText = null;
                    string memory = null;
                    bool usedAi = false;

                    if (IsConfigured())
                    {
                        try
                        {
                            string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 220);
                            commentText = CleanWriterText(raw, contact.Name);
                            usedAi = !string.IsNullOrWhiteSpace(commentText);
                        }
                        catch (Exception e)
                        {
                            Plugin.Log.LogWarning("NpcSocial AI post comment failed (" + e.GetType().Name + ")");
                        }
                    }

                    if (!usedAi)
                    {
                        await Task.Delay(320);
                        commentText = ch == "local"
                            ? "看起来在" + stageDisplay + "那边心情不错呀，有空一起出来走走。"
                            : (nsfw ? "这张也太犯规了吧…在" + stageDisplay + "拍的？什么时候约出来见见。" : "刚刷到你这条，在" + stageDisplay + "吗？随时叫我出来碰面。");
                    }

                    SocialRuntime.MainThread.Enqueue(delegate
                    {
                        lock (SocialStore.Sync)
                        {
                            post.Likes++;
                            post.Views += Rng.Next(5, 18);
                            if (post.Comments == null) post.Comments = new List<SocialPostComment>();
                            post.Comments.Add(new SocialPostComment
                            {
                                AuthorName = contact.Name,
                                Text = commentText.Trim(),
                                Unix = SocialStore.NowUnix(),
                                FromMe = false
                            });
                            contact.Affection = Math.Min(100f, contact.Affection + 1.5f);
                            if (!string.IsNullOrWhiteSpace(memory))
                            {
                                contact.AddMemory(memory);
                            }
                        }
                        SocialStore.AddNotification(ch, contact.Id, post.Id, contact.Name + " 评论了你的动态：" + Short(commentText, 24));
                        SocialStore.SaveNow();
                        if (onUpdated != null) onUpdated();
                    });
                });
            }

            if (ch == "online" && (post.Visibility == "public" || post.Visibility == "followers"))
            {
                TriggerAmbientPostEngagementAsync(post, clean, stageDisplay, nsfw, daytime, onUpdated);
            }
        }

        public static void ReplyToPost(SocialPost post, string replyToUser, string text, Action onUpdated)
        {
            ReplyToPostWithPhoto(post, replyToUser, text, null, onUpdated);
        }

        public static void ReplyToPostWithPhoto(SocialPost post, string replyToUser, string text, SocialPhoto photo, Action onUpdated)
        {
            if (post == null) return;
            bool hasPhoto = photo != null && !string.IsNullOrWhiteSpace(photo.ImagePath);
            if (string.IsNullOrWhiteSpace(text) && !hasPhoto) return;
            string clean = string.IsNullOrWhiteSpace(text) ? "[图片]" : text.Trim();
            if (clean.Length > 220) clean = clean.Substring(0, 220);

            string meName = post.Channel == "online" ? "M-chan" : "真菜香";
            string imgPath = hasPhoto ? photo.ImagePath : "";
            string imgDesc = hasPhoto ? photo.EffectiveDescription() : "";
            lock (SocialStore.Sync)
            {
                if (post.Comments == null) post.Comments = new List<SocialPostComment>();
                post.Comments.Add(new SocialPostComment
                {
                    AuthorName = meName,
                    ReplyTo = replyToUser ?? "",
                    Text = clean,
                    ImagePath = imgPath,
                    ImageDesc = imgDesc,
                    Unix = SocialStore.NowUnix(),
                    FromMe = true
                });
            }
            SocialStore.SaveNow();
            SafeInvoke(onUpdated);

            NpcContact contact = null;
            if (!string.IsNullOrEmpty(replyToUser))
            {
                contact = SocialStore.ContactByName(replyToUser);
            }
            if (contact == null && post.AuthorId != "me")
            {
                contact = SocialStore.ContactById(post.AuthorId);
                if (contact == null) contact = SocialStore.ContactByName(post.AuthorName);
            }

            AmbientAccount ambSpeaker = null;
            if (contact == null)
            {
                if (!string.IsNullOrEmpty(replyToUser))
                {
                    ambSpeaker = SocialStore.AmbientByName(replyToUser);
                }
                if (ambSpeaker == null && post.AuthorId != "me")
                {
                    ambSpeaker = SocialStore.AmbientById(post.AuthorId);
                    if (ambSpeaker == null) ambSpeaker = SocialStore.AmbientByName(post.AuthorName);
                }
                if (ambSpeaker == null && post.AuthorId == "me" && string.IsNullOrEmpty(replyToUser))
                {
                    contact = SocialStore.PickContactByChannel(post.Channel);
                }
            }

            if (contact == null && ambSpeaker == null) return;
            if (contact != null && !string.IsNullOrEmpty(replyToUser) && !string.Equals(replyToUser, contact.Name, StringComparison.OrdinalIgnoreCase) && post.AuthorId != contact.Id)
            {
                return;
            }

            string speakerName = contact != null ? contact.Name : ambSpeaker.Name;
            string stageRaw = PlayerData.stage.ToString();
            string stageDisplay = StageNames.Display(stageRaw);
            bool daytime = PlayerData.isdaytime;
            string sysPrompt = contact != null
                ? BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, false)
                : BuildAmbientPrompt(ambSpeaker, stageDisplay, daytime);
            string photoHint = hasPhoto ? ("（还附了一张照片：" + imgDesc + "）") : "";
            string userPrompt = "在帖子「" + Short(post.Caption, 60) + "」的评论区里，" + meName + " 刚回复了「" + clean + "」" + photoHint + "。请以 " + speakerName + " 的身份简短回应这条评论。";

            Task.Run(async delegate
            {
                string replyText = null;
                bool usedAi = false;

                if (IsConfigured())
                {
                    try
                    {
                        string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 200);
                        replyText = CleanWriterText(raw, speakerName);
                        usedAi = !string.IsNullOrWhiteSpace(replyText);
                    }
                    catch
                    {
                    }
                }

                if (!usedAi)
                {
                    await Task.Delay(280);
                    replyText = post.Channel == "local"
                        ? "哈哈说得也是，待会儿有空的话随时联系呀。"
                        : "你这么回我可就当真了，方便的话可以私信聊聊。";
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    lock (SocialStore.Sync)
                    {
                        post.Comments.Add(new SocialPostComment
                        {
                            AuthorName = speakerName,
                            ReplyTo = meName,
                            Text = replyText.Trim(),
                            Unix = SocialStore.NowUnix(),
                            FromMe = false
                        });
                    }
                    string notifCid = contact != null ? contact.Id : ambSpeaker.Id;
                    SocialStore.AddNotification(post.Channel, notifCid, post.Id, speakerName + " 在评论区回复了你：" + Short(replyText, 22));
                    SocialStore.SaveNow();
                    if (onUpdated != null) onUpdated();
                });
            });
        }

        public static void RequestMoreComments(SocialPost post, Action onUpdated)
        {
            if (post == null) return;
            string key = "post_cmt_" + post.Id;
            if (!TryMarkBusy(key)) return;

            bool useAmbient = post.Channel == "online" || Rng.Next(2) == 0;
            AmbientAccount amb = null;
            if (useAmbient)
            {
                List<AmbientAccount> ambs = SocialStore.SnapshotAmbientAccounts(post.Channel, false);
                List<AmbientAccount> pool = new List<AmbientAccount>();
                for (int i = 0; i < ambs.Count; i++)
                {
                    if (!string.Equals(ambs[i].Name, post.AuthorName, StringComparison.OrdinalIgnoreCase))
                    {
                        pool.Add(ambs[i]);
                    }
                }
                if (pool.Count > 0) amb = pool[Rng.Next(pool.Count)];
            }

            NpcContact contact = amb == null ? SocialStore.PickContactByChannel(post.Channel) : null;
            if (amb == null && contact == null)
            {
                contact = SocialStore.ContactByChannel(post.Channel);
            }

            string stageRaw = PlayerData.stage.ToString();
            string stageDisplay = StageNames.Display(stageRaw);
            bool daytime = PlayerData.isdaytime;

            Task.Run(async delegate
            {
                string user = amb != null ? amb.Name : (contact != null ? contact.Name : "夜猫子");
                string commentText = null;
                bool usedAi = false;

                if (IsConfigured() && (amb != null || contact != null))
                {
                    try
                    {
                        string sysPrompt = amb != null
                            ? BuildAmbientPrompt(amb, stageDisplay, daytime)
                            : BuildSystemPrompt(contact, stageRaw, stageDisplay, daytime, false);
                        string userPrompt = "针对这条动态：「" + Short(post.Caption, 90) + "」（发布者：" + post.AuthorName + "，地点：" + post.StageDisplay + "），以「" + user + "」的口吻写一条自然简短的网友/熟人评论（1-2句，不要带名字前缀）。";
                        string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 180);
                        commentText = CleanWriterText(raw, user);
                        usedAi = !string.IsNullOrWhiteSpace(commentText);
                    }
                    catch
                    {
                    }
                }

                if (!usedAi)
                {
                    await Task.Delay(260);
                    if (post.Channel == "local")
                    {
                        string[] texts = new string[]
                        {
                            "今天外面风挺舒服的，注意保暖呀。",
                            "看起来气氛很好呢，有空多出来走走。",
                            "刚才好像也在附近看到过类似的街景。"
                        };
                        commentText = texts[Rng.Next(texts.Length)];
                    }
                    else
                    {
                        string[] texts = new string[]
                        {
                            post.Nsfw ? "这也太刺激了…这会儿那边人多吗？" : "半夜刷到这条，瞬间清醒了。",
                            post.Nsfw ? "胆子好大，要注意安全啊。" : "背景看着好眼熟，是站前那边吗？",
                            "刚点赞完，还在外面吹风吗？"
                        };
                        commentText = texts[Rng.Next(texts.Length)];
                    }
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(key);
                    lock (SocialStore.Sync)
                    {
                        post.Likes += Rng.Next(1, 4);
                        post.Views += Rng.Next(8, 25);
                        if (post.Comments == null) post.Comments = new List<SocialPostComment>();
                        post.Comments.Add(new SocialPostComment
                        {
                            AuthorName = user,
                            Text = commentText.Trim(),
                            Unix = SocialStore.NowUnix(),
                            FromMe = false
                        });
                    }
                    SocialStore.SaveNow();
                    SocialOverlay.ShowToast("新增 1 条评论");
                    if (onUpdated != null) onUpdated();
                });
            });
        }

        public static void GenerateCommunityPost(string channel, Action onUpdated)
        {
            string ch = channel == "online" ? "online" : "local";
            GenerateAmbientFeedBatch(ch, ch == "online" ? 3 : 2, false, onUpdated);
        }

        public static void GenerateAmbientFeedBatch(string channel, int count, bool silent, Action onUpdated)
        {
            string ch = channel == "online" ? "online" : "local";
            string key = "gen_feed_" + ch;
            if (!TryMarkBusy(key)) return;
            if (count < 1) count = 1;
            if (count > 4) count = 4;

            string stageRaw = PlayerData.stage.ToString();
            string stageDisplay = StageNames.Display(stageRaw);
            bool daytime = PlayerData.isdaytime;

            List<AmbientAccount> existingAmbs = SocialStore.SnapshotAmbientAccounts(ch, false);
            List<string> hintNames = new List<string>();
            for (int i = 0; i < existingAmbs.Count && i < 6; i++)
            {
                hintNames.Add(existingAmbs[i].Name + "(" + (existingAmbs[i].Gender == "male" ? "男" : "女") + "," + existingAmbs[i].Tag + ")");
            }

            List<string> recentCaptions = new List<string>();
            List<SocialPost> prevPosts = SocialStore.SnapshotPosts(ch);
            for (int i = 0; i < prevPosts.Count && i < 5; i++)
            {
                if (!string.IsNullOrWhiteSpace(prevPosts[i].Caption))
                {
                    recentCaptions.Add(Short(prevPosts[i].Caption, 26));
                }
            }

            string[] archetypePool = ch == "online"
                ? new string[]
                {
                    "极短情绪吐槽/碎碎念（5-18字，不带#标签，像随手发泄）",
                    "刚经历社死或心跳加速瞬间的语无伦次抓狂（可不带或带1个#标签）",
                    "半夜失眠/犯困/emo的断句自言自语（口语化、像对着空气说话）",
                    "对某件小事/路人/天气/物价的嫌弃避雷或吐槽（不端着、不文艺）",
                    "带点小心机或炫耀/试探的穿搭或大胆想法（真实网感、不写成作文）",
                    "无聊到发疯随口找人唠嗑或发个离谱提问（带1个自然#标签）",
                    "刚下班/刚熬完夜彻底摆烂的真实抱怨（短句、真实累感）",
                    "路边随手吃瓜/撞见怪事顺嘴一提（八卦口吻，不升华主题）"
                }
                : new string[]
                {
                    "随手安利或吐槽附近便利店/吃的（极短口语，像发朋友圈）",
                    "刚下课/打工摸鱼/累瘫的真实碎碎念",
                    "提醒或吐槽樱台公寓/天气/快递的邻里随口一说",
                    "路边遇到猫或小事随手一记（自然短句，不煽情）"
                };

            List<string> pickedArchetypes = new List<string>(archetypePool);
            for (int i = pickedArchetypes.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                string tmp = pickedArchetypes[i];
                pickedArchetypes[i] = pickedArchetypes[j];
                pickedArchetypes[j] = tmp;
            }
            if (pickedArchetypes.Count > count)
            {
                pickedArchetypes.RemoveRange(count, pickedArchetypes.Count - count);
            }

            Task.Run(async delegate
            {
                List<GeneratedPostDraft> drafts = new List<GeneratedPostDraft>();

                string epUrl, epKey, epModel;
                float epTemp;
                int epTimeout;
                bool hasEp = ResolveJudgeEndpoint(out epUrl, out epKey, out epModel, out epTemp, out epTimeout);
                if (!hasEp)
                {
                    hasEp = ResolveWriterEndpoint(out epUrl, out epKey, out epModel, out epTemp, out epTimeout);
                }

                if (hasEp)
                {
                    try
                    {
                        string sysPrompt = "你是日本同城社交社区里的真实活人发帖生成器。必须只输出合法 JSON，不要输出任何额外说明或代码块标记。严禁 AI 作文味、严禁文艺抒情腔和工整对仗。";
                        StringBuilder up = new StringBuilder();
                        up.AppendLine("当前场景：" + stageDisplay + "，" + (daytime ? "白天" : "夜晚") + "。");
                        if (ch == "online")
                        {
                            up.AppendLine("请为匿名/里网社区「Skyline」生成 " + count + " 条截然不同的普通网友动态，像真人在微博/X上随手发的碎碎念或状态。");
                            up.AppendLine("硬性要求：");
                            up.AppendLine("1. 每条分别按这些状态来写：" + string.Join(" / ", pickedArchetypes.ToArray()) + "。");
                            up.AppendLine("2. 要有强烈活人感：字数参差不齐（有的就6-15字一句话，有的两句吐槽或抓狂），带真实口语和情绪词（如救命/笑死/离谱/真服了/困死了/谁懂/算了/卧槽）；严禁「瞬间治愈了…」「有人也喜欢这种感觉吗」这种 AI 作文模板。");
                            up.AppendLine("3. 标签要克制：这批里最多一半带 1 个自然 #标签，其余完全不要带 #；男女混合（既有 \"female\" 也有 \"male\"）。");
                            up.AppendLine("4. 可复用以下账号中至多 1 位（" + string.Join("；", hintNames.ToArray()) + "），其余请起自然接地气的网名（2-9字，别用 M-chan、真菜香、藤原凛、白石彩）。");
                        }
                        else
                        {
                            up.AppendLine("请为现实社交圈「Message」生成 " + count + " 条自然真实的同学/街坊朋友圈短动态，分别按：" + string.Join(" / ", pickedArchetypes.ToArray()) + "。");
                            up.AppendLine("口语短句为主、禁止散文腔，最多一半带 1 个 #标签；可选熟人或新街坊（" + string.Join("；", hintNames.ToArray()) + "），nsfw 必须全为 false。");
                        }
                        if (recentCaptions.Count > 0)
                        {
                            up.AppendLine("别和这些最近动态撞梗或句式雷同：" + string.Join(" | ", recentCaptions.ToArray()));
                        }
                        up.AppendLine("严格返回如下精简 JSON：");
                        up.AppendLine("{\"posts\":[{\"name\":\"网名\",\"gender\":\"female或male\",\"tag\":\"简短人设标签\",\"stage\":\"Residence/Convenience/Park/Street/ShoppingMall/StationFront/Underpass/FashionShop/City/Apart\",\"caption\":\"正文\",\"nsfw\":false}]}");

                        string raw = await CallEndpointAsync(epUrl, epKey, epModel, 0.92f, epTimeout, ApplyCustomPrompt(sysPrompt, true), up.ToString(), 720);
                        drafts = ParseBatchFeedJson(raw, ch);
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning("NpcSocial ambient feed AI failed (" + e.GetType().Name + ")");
                    }
                }

                if (drafts.Count == 0)
                {
                    await Task.Delay(240);
                    drafts = BuildFallbackBatchPosts(ch, count, daytime);
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(key);
                    int added = 0;
                    double baseNow = SocialStore.NowUnix();
                    lock (SocialStore.Sync)
                    {
                        if (SocialStore.Data != null)
                        {
                            if (SocialStore.Data.Posts == null) SocialStore.Data.Posts = new List<SocialPost>();
                            for (int i = 0; i < drafts.Count; i++)
                            {
                                GeneratedPostDraft d = drafts[i];
                                if (string.IsNullOrWhiteSpace(d.Name) || string.IsNullOrWhiteSpace(d.Caption)) continue;

                                NpcContact formal = SocialStore.ContactByName(d.Name);
                                AmbientAccount amb = null;
                                if (formal == null)
                                {
                                    string cleanTag = string.IsNullOrWhiteSpace(d.Tag) ? (ch == "online" ? "Skyline · 同城网友" : "现实 · 同城街坊") : d.Tag;
                                    string autoBio = !string.IsNullOrWhiteSpace(d.Bio)
                                        ? d.Bio
                                        : (ch == "online" ? ("常在" + stageDisplay + "一带冒泡的匿名网友。") : ("住在樱台附近的街坊/同校生。"));
                                    string autoPersona = !string.IsNullOrWhiteSpace(d.Personality)
                                        ? d.Personality
                                        : ("标签是「" + cleanTag + "」，说话很真实随性，想到什么就发什么。");
                                    string autoStyle = !string.IsNullOrWhiteSpace(d.Style)
                                        ? d.Style
                                        : "口语短句、带点网感和情绪起伏、像真人在聊天。";
                                    amb = SocialStore.UpsertAmbientAccount(new AmbientAccount
                                    {
                                        Name = d.Name,
                                        Channel = ch,
                                        Gender = d.Gender == "male" ? "male" : "female",
                                        Tag = cleanTag,
                                        Bio = autoBio,
                                        Personality = autoPersona,
                                        Style = autoStyle,
                                        PreferredStages = !string.IsNullOrEmpty(d.StageRaw) ? new List<string> { d.StageRaw } : new List<string>()
                                    });
                                }

                                string authorId = formal != null ? formal.Id : (amb != null ? amb.Id : ("amb_" + Guid.NewGuid().ToString("N").Substring(0, 6)));
                                string authorTag = formal != null ? formal.Tag : (amb != null ? amb.Tag : d.Tag);
                                string postPlace = !string.IsNullOrEmpty(d.StageRaw) ? StageNames.Display(d.StageRaw) : stageDisplay;

                                SocialPost p = new SocialPost
                                {
                                    Id = "post_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                                    Channel = ch,
                                    AuthorId = authorId,
                                    AuthorName = d.Name,
                                    AuthorTag = authorTag,
                                    StageDisplay = postPlace,
                                    StatusTag = "",
                                    Caption = d.Caption.Trim(),
                                    Unix = baseNow - i * 45.0,
                                    Likes = Rng.Next(3, ch == "online" ? 24 : 9),
                                    LikedByMe = false,
                                    Nsfw = ch == "online" && d.Nsfw,
                                    Visibility = "public",
                                    LocalVisible = ch == "local",
                                    Views = Rng.Next(18, ch == "online" ? 96 : 42),
                                    Tags = SocialStore.ExtractTags(d.Caption),
                                    Comments = new List<SocialPostComment>()
                                };
                                SocialStore.Data.Posts.Insert(0, p);
                                added++;
                            }
                            while (SocialStore.Data.Posts.Count > 80)
                            {
                                SocialStore.Data.Posts.RemoveAt(SocialStore.Data.Posts.Count - 1);
                            }
                        }
                    }
                    SocialStore.SaveNow();
                    if (!silent && added > 0)
                    {
                        SocialOverlay.ShowToast("已刷新 " + added + " 条" + (ch == "online" ? " Skyline " : "现实") + "动态");
                    }
                    if (onUpdated != null) onUpdated();
                });
            });
        }

        public static void EnrichPromotedContactAsync(NpcContact contact, string triggerCaption, Action onUpdated)
        {
            if (contact == null || !IsConfigured()) return;
            string cid = contact.Id;
            string key = "enrich_" + cid;
            if (!TryMarkBusy(key)) return;

            Task.Run(async delegate
            {
                string newTag = null;
                string newPers = null;
                string newStyle = null;
                string extraMem = null;

                try
                {
                    string sysPrompt = "你是日本都市生活角色设计师。根据网友昵称和动态补全一份立体饱满的私聊人设，只输出合法 JSON。";
                    string uPrompt = "角色名：" + contact.Name + "\n性别：" + (contact.AvatarType == "NewMale" ? "男" : "女") + "\n频道：" + (contact.Channel == "online" ? "Skyline 同城网聊" : "现实同城") + "\n当前标签：" + contact.Tag + "\n已知简介：" + contact.Personality + "\n触发私信的动态：" + Short(triggerCaption, 80) + "\n输出 JSON：{\"tag\":\"简短身份标签\",\"personality\":\"2-3句立体性格与生活背景\",\"style\":\"说话口吻风格\",\"memory\":\"一条简洁初始记忆\"}";
                    string raw = IsJudgeConfigured()
                        ? await CallJudgeAsync(sysPrompt, uPrompt, 360)
                        : await CallOpenAiAsync(sysPrompt, uPrompt, 360);
                    string json = ExtractFirstJsonObject(raw);
                    if (!string.IsNullOrEmpty(json))
                    {
                        using (JsonDocument doc = JsonDocument.Parse(json))
                        {
                            JsonElement root = doc.RootElement;
                            newTag = ReadString(root, "tag");
                            newPers = ReadString(root, "personality");
                            newStyle = ReadString(root, "style");
                            extraMem = ReadString(root, "memory");
                        }
                    }
                }
                catch
                {
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(key);
                    bool updated = false;
                    lock (SocialStore.Sync)
                    {
                        NpcContact live = SocialStore.ContactById(cid);
                        if (live != null)
                        {
                            if (!string.IsNullOrWhiteSpace(newTag) && newTag.Length <= 24) { live.Tag = newTag; updated = true; }
                            if (!string.IsNullOrWhiteSpace(newPers) && newPers.Length >= 15) { live.Personality = newPers; updated = true; }
                            if (!string.IsNullOrWhiteSpace(newStyle) && newStyle.Length >= 4) { live.Style = newStyle; updated = true; }
                            if (!string.IsNullOrWhiteSpace(extraMem)) { live.AddMemory(extraMem); updated = true; }
                        }
                    }
                    if (updated)
                    {
                        SocialStore.SaveNow();
                        if (onUpdated != null) onUpdated();
                    }
                });
            });
        }

        public static void PublishWitnessCandidPostAsync(
            string relPath,
            string fallbackMeta,
            string stageDisplay,
            bool daytime,
            string exposedPart,
            string witnessGender,
            bool masked,
            Action onUpdated)
        {
            PublishWitnessCandidPostAsync(relPath, fallbackMeta, stageDisplay, daytime, exposedPart, witnessGender, masked, masked ? "eyemask" : "", onUpdated);
        }

        public static void PublishWitnessCandidPostAsync(
            string relPath,
            string fallbackMeta,
            string stageDisplay,
            bool daytime,
            string exposedPart,
            string witnessGender,
            bool masked,
            string faceHiddenReason,
            Action onUpdated)
        {
            if (string.IsNullOrWhiteSpace(relPath)) return;

            string gNorm = witnessGender == "male" ? "male" : "female";
            string hiddenReason = string.IsNullOrEmpty(faceHiddenReason) ? (masked ? "eyemask" : "") : faceHiddenReason;
            List<AmbientAccount> pool = SocialStore.SnapshotAmbientAccounts("online", true);
            List<AmbientAccount> sameGender = new List<AmbientAccount>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i].Gender == gNorm) sameGender.Add(pool[i]);
            }
            AmbientAccount pickedAmb = sameGender.Count > 0
                ? sameGender[Rng.Next(sameGender.Count)]
                : (pool.Count > 0 ? pool[Rng.Next(pool.Count)] : null);

            Task.Run(async delegate
            {
                await Task.Delay(4500);

                string visionDesc = fallbackMeta;
                if (IsVisionEnabled())
                {
                    try
                    {
                        string vd = await AnalyzePhotoWithVisionAsync(relPath, fallbackMeta, "这是一张路人在街上偶然偷拍到女生（玩家本人）大胆露出的目击现场照");
                        if (!string.IsNullOrWhiteSpace(vd)) visionDesc = vd;
                    }
                    catch { }
                }

                string authorName = pickedAmb != null ? pickedAmb.Name : (gNorm == "male" ? ("夜行目击者_" + Rng.Next(10, 99)) : ("街角路人_" + Rng.Next(10, 99)));
                string authorTag = pickedAmb != null ? pickedAmb.Tag : "Skyline · 同城街拍目击";
                string caption = null;
                string newName = null;
                string faceDesc = hiddenReason == "back"
                    ? "背面拍摄未拍到正脸"
                    : (hiddenReason == "mosaic"
                        ? "拍摄者已给她的面部打了马赛克"
                        : (masked ? "戴着眼罩遮住了眼睛" : "正面拍到且未遮脸，五官清晰可辨"));

                if (IsConfigured())
                {
                    try
                    {
                        string sysPrompt = "你是 Skyline 匿名社区的内容生成器。路人刚刚在街上拍到一名大胆露出的女生并火速发到 Skyline，只输出合法 JSON，不要代码块或额外说明。";
                        string uPrompt = "目击场景：" + stageDisplay + "，" + (daytime ? "白天" : "夜晚")
                            + "，照片识别画面：" + Short(visionDesc, 120)
                            + "，女生脸部特征：" + faceDesc
                            + "。\n目击者性别：" + (gNorm == "male" ? "男" : "女")
                            + (pickedAmb != null ? ("（可沿用网名：" + pickedAmb.Name + "）") : "")
                            + "。\n请写一条震惊/兴奋的偷拍目击帖正文（1-3句，附带 #街拍目击 和 #" + stageDisplay + " 标签，语气像真实网友分享猛料）。\n"
                            + "严格输出 JSON：{\"name\":\"" + authorName + "\",\"caption\":\"动态正文\"}";
                        string raw = await CallOpenAiAsync(sysPrompt, uPrompt, 360);
                        string sub = ExtractFirstJsonObject(raw);
                        if (!string.IsNullOrEmpty(sub))
                        {
                            using (JsonDocument doc = JsonDocument.Parse(sub))
                            {
                                newName = ReadString(doc.RootElement, "name");
                                caption = ReadString(doc.RootElement, "caption");
                            }
                        }
                    }
                    catch { }
                }

                if (!string.IsNullOrWhiteSpace(newName) && newName != "M-chan" && newName != "真菜香" && pickedAmb == null)
                {
                    authorName = newName.Length > 14 ? newName.Substring(0, 14) : newName;
                }

                if (string.IsNullOrWhiteSpace(caption))
                {
                    caption = "卧槽刚才在" + stageDisplay + "撞见个超大胆的女生居然直接这样出来（" + exposedPart + "），手抖抢拍了一张！ #街拍目击 #" + stageDisplay;
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    AmbientAccount amb = SocialStore.UpsertAmbientAccount(new AmbientAccount
                    {
                        Id = pickedAmb != null ? pickedAmb.Id : "",
                        Name = authorName,
                        Channel = "online",
                        Gender = gNorm,
                        Tag = authorTag,
                        Bio = "曾在" + stageDisplay + "街上拍到过大尺度露出的目击者。",
                        Personality = "曾在" + stageDisplay + "（" + (daytime ? "白天" : "夜晚") + "）亲眼撞见并偷拍过真菜香的大胆露出，还把照片发到了 Skyline。如果真菜香跑来私信交涉删帖，会记得这件事并看她态度决定怎么回应。",
                        Style = "八卦兴奋、好奇试探、口语自然。"
                    });

                    NpcContact formalWitness = SocialStore.ContactByName(authorName);
                    string finalAuthorId = formalWitness != null ? formalWitness.Id : (amb != null ? amb.Id : ("amb_wit_" + Guid.NewGuid().ToString("N").Substring(0, 6)));
                    double now = SocialStore.NowUnix();

                    SocialPost post = new SocialPost
                    {
                        Id = "post_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                        Channel = "online",
                        AuthorId = finalAuthorId,
                        AuthorName = authorName,
                        AuthorTag = authorTag,
                        StageDisplay = stageDisplay,
                        Caption = caption.Trim(),
                        Unix = now,
                        Likes = Rng.Next(12, 36),
                        LikedByMe = false,
                        Nsfw = true,
                        IsWitnessPost = true,
                        WitnessMasked = masked,
                        WitnessFaceHiddenReason = hiddenReason,
                        FaceCensored = hiddenReason == "mosaic",
                        Visibility = "public",
                        LocalVisible = !masked,
                        Views = Rng.Next(58, 175),
                        ImagePath = relPath,
                        ImageDesc = visionDesc,
                        Tags = SocialStore.ExtractTags(caption),
                        Comments = new List<SocialPostComment>()
                    };

                    lock (SocialStore.Sync)
                    {
                        if (formalWitness != null)
                        {
                            formalWitness.AddMemory("在" + stageDisplay + "偶然偷拍到真菜香，并把照片发到了 Skyline 帖子里");
                        }
                        if (SocialStore.Data != null)
                        {
                            if (SocialStore.Data.Posts == null) SocialStore.Data.Posts = new List<SocialPost>();
                            SocialStore.Data.Posts.Insert(0, post);
                            while (SocialStore.Data.Posts.Count > 80)
                            {
                                SocialStore.Data.Posts.RemoveAt(SocialStore.Data.Posts.Count - 1);
                            }
                        }
                    }

                    if (masked)
                    {
                        string reasonDesc = hiddenReason == "back"
                            ? "背面角度未露正脸"
                            : (hiddenReason == "mosaic" ? "面部已打码" : "戴着眼罩遮脸");
                        string maskTip = "Skyline 出现了「" + authorName + "」发的路人偷拍目击帖！（因" + reasonDesc + "，现实熟人暂未认出）";
                        SocialStore.AddNotification("online", finalAuthorId, post.Id, maskTip);
                        try { MessagePanelView.AddMessage(maskTip, MessagePanelView.MessageType.Log); } catch { }
                    }
                    else
                    {
                        string skyTip = "糟了！「" + authorName + "」在 Skyline 发了你在" + stageDisplay + "露脸的偷拍目击帖！";
                        SocialStore.AddNotification("online", finalAuthorId, post.Id, skyTip);
                        try { MessagePanelView.AddMessage(skyTip, MessagePanelView.MessageType.Log); } catch { }

                        List<NpcContact> locals = SocialStore.SnapshotContacts();
                        for (int i = 0; i < locals.Count; i++)
                        {
                            NpcContact lc = locals[i];
                            if (lc.Channel != "local") continue;
                            if (SocialStore.IsBlocked(lc.Name)) continue;
                            lock (SocialStore.Sync)
                            {
                                if (!lc.KnowsSecret)
                                {
                                    lc.KnowsPrivate = true;
                                    lc.Suspicion = Math.Min(100f, lc.Suspicion + 24f);
                                    lc.AddMemory("在 Skyline 热帖里刷到一条路人偷拍照，没戴遮挡的女生几乎和真菜香一模一样（" + stageDisplay + "）！");
                                }
                            }
                            if (!lc.KnowsSecret)
                            {
                                SocialStore.AddNotification("local", lc.Id, post.Id, "[高危] " + lc.Name + " 可能在 Skyline 刷到了你的露脸偷拍帖！（当前怀疑值 " + Math.Round(lc.Suspicion) + "/100）");
                                MaybeTriggerSuspicionShowdown(lc, "在 Skyline 刷到了路人拍下的露脸偷拍帖", onUpdated);
                            }
                        }
                    }

                    SocialStore.SaveNow();
                    if (SocialOverlay.IsOpen) SocialOverlay.ShowToast("Skyline 出现了路人偷拍帖！");
                    SafeInvoke(onUpdated);

                    TriggerAmbientPostEngagementAsync(post, caption, stageDisplay, true, daytime, onUpdated, true);
                });
            });
        }

        private static void TriggerAmbientPostEngagementAsync(SocialPost post, string caption, string stageDisplay, bool nsfw, bool daytime, Action onUpdated)
        {
            TriggerAmbientPostEngagementAsync(post, caption, stageDisplay, nsfw, daytime, onUpdated, false);
        }

        private static void TriggerAmbientPostEngagementAsync(SocialPost post, string caption, string stageDisplay, bool nsfw, bool daytime, Action onUpdated, bool isWitnessPost)
        {
            List<AmbientAccount> pool = SocialStore.SnapshotAmbientAccounts("online", true);
            Task.Run(async delegate
            {
                List<KeyValuePair<string, string>> comments = new List<KeyValuePair<string, string>>();
                List<string> hints = new List<string>();
                for (int i = 0; i < pool.Count && i < 6; i++)
                {
                    if (string.Equals(pool[i].Name, post.AuthorName, StringComparison.OrdinalIgnoreCase)) continue;
                    hints.Add(pool[i].Name + "(" + (pool[i].Gender == "male" ? "男" : "女") + ")");
                }

                if (IsConfigured())
                {
                    try
                    {
                        string sysPrompt = "你是 Skyline 社区评论区生成器。只输出合法 JSON，不要额外解释。";
                        string uPrompt = isWitnessPost
                            ? ("网友「" + post.AuthorName + "」刚刚在 Skyline 发了一条路人偷拍目击帖（地点：" + stageDisplay + "）：「" + caption + "」。\n"
                                + "请生成 2 条不同性别围观网友的震惊/吃瓜短评（男女各 1 条，可参考名单：" + string.Join("、", hints.ToArray()) + "）。\n"
                                + "输出格式：{\"comments\":[{\"name\":\"网名\",\"gender\":\"female或male\",\"tag\":\"简短标签\",\"text\":\"1句自然评论\"}]}")
                            : ("玩家 M-chan 刚在 Skyline 发帖（地点：" + stageDisplay + "，" + (daytime ? "白天" : "夜晚") + (nsfw ? "，18+大胆内容" : "") + "）：「" + caption + "」。\n"
                                + "请生成 2 条不同性别背景板网友的自然短评（男女各 1 条，可参考名单：" + string.Join("、", hints.ToArray()) + "）。\n"
                                + "输出格式：{\"comments\":[{\"name\":\"网名\",\"gender\":\"female或male\",\"tag\":\"简短标签\",\"text\":\"1句自然评论\"}]}");
                        string raw = await CallOpenAiAsync(sysPrompt, uPrompt, 420);
                        string sub = ExtractFirstJsonObject(raw);
                        if (!string.IsNullOrEmpty(sub))
                        {
                            using (JsonDocument doc = JsonDocument.Parse(sub))
                            {
                                JsonElement arr;
                                if (doc.RootElement.TryGetProperty("comments", out arr) && arr.ValueKind == JsonValueKind.Array)
                                {
                                    foreach (JsonElement el in arr.EnumerateArray())
                                    {
                                        string cname = ReadString(el, "name");
                                        string ctext = ReadString(el, "text");
                                        string cgen = ReadString(el, "gender");
                                        string ctag = ReadString(el, "tag");
                                        if (string.IsNullOrWhiteSpace(cname) || string.IsNullOrWhiteSpace(ctext)) continue;
                                        if (cname == "M-chan" || cname == "真菜香") continue;
                                        SocialStore.UpsertAmbientAccount(new AmbientAccount
                                        {
                                            Name = cname,
                                            Channel = "online",
                                            Gender = cgen == "male" ? "male" : "female",
                                            Tag = string.IsNullOrWhiteSpace(ctag) ? "Skyline · 同城网友" : ctag,
                                            Bio = "经常刷 Skyline 动态的同城网友。",
                                            Personality = "在 Skyline 看到过 M-chan 的动态并主动留言。",
                                            Style = "简短口语、社区网友感。"
                                        });
                                        comments.Add(new KeyValuePair<string, string>(cname, ctext));
                                    }
                                }
                            }
                        }
                    }
                    catch
                    {
                    }
                }

                if (comments.Count == 0 && pool.Count >= 2)
                {
                    await Task.Delay(380);
                    AmbientAccount fPick = null;
                    AmbientAccount mPick = null;
                    for (int i = 0; i < pool.Count; i++)
                    {
                        if (pool[i].Gender == "female" && fPick == null) fPick = pool[i];
                        else if (pool[i].Gender == "male" && mPick == null) mPick = pool[i];
                    }
                    if (fPick != null) comments.Add(new KeyValuePair<string, string>(fPick.Name, nsfw ? "天哪好敢拍…小心别被熟人撞见了呀。" : "气氛好棒，我也好想这么出去吹风！"));
                    if (mPick != null) comments.Add(new KeyValuePair<string, string>(mPick.Name, nsfw ? "这视角绝了，在" + stageDisplay + "那边人多吗？" : "同城夜猫子报道，注意安全。"));
                }

                if (comments.Count == 0) return;

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    lock (SocialStore.Sync)
                    {
                        post.Likes += Rng.Next(2, 8);
                        post.Views += Rng.Next(18, 65);
                        if (post.Comments == null) post.Comments = new List<SocialPostComment>();
                        for (int i = 0; i < comments.Count && i < 2; i++)
                        {
                            post.Comments.Add(new SocialPostComment
                            {
                                AuthorName = comments[i].Key,
                                Text = comments[i].Value,
                                Unix = SocialStore.NowUnix() + i,
                                FromMe = false
                            });
                        }
                    }
                    SocialStore.SaveNow();
                    if (onUpdated != null) onUpdated();
                });
            });
        }

        private class GeneratedPostDraft
        {
            public string Name;
            public string Gender;
            public string Tag;
            public string Bio;
            public string Personality;
            public string Style;
            public string StageRaw;
            public string StatusTag;
            public string Caption;
            public bool Nsfw;
        }

        private class FallbackPostEntry
        {
            public string Caption;
            public string StatusTag;
            public string StageRaw;
            public bool Nsfw;

            public FallbackPostEntry(string caption, string statusTag, string stageRaw, bool nsfw)
            {
                Caption = caption;
                StatusTag = statusTag;
                StageRaw = stageRaw;
                Nsfw = nsfw;
            }
        }

        private static string BuildAmbientPrompt(AmbientAccount amb, string stageDisplay, bool daytime)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("你是同城社交社区里的路人账号「" + amb.Name + "」（" + amb.Tag + "，性别：" + (amb.Gender == "male" ? "男" : "女") + "）。");
            if (!string.IsNullOrWhiteSpace(amb.Personality)) sb.AppendLine("性格：" + amb.Personality);
            if (!string.IsNullOrWhiteSpace(amb.Style)) sb.AppendLine("说话风格：" + amb.Style);
            sb.AppendLine("当前场景：" + stageDisplay + "，" + (daytime ? "白天" : "夜晚") + "。");
            sb.AppendLine("只输出 1-2 句自然口语回复，不要写自己名字前缀，不要输出 JSON。");
            return sb.ToString();
        }

        private static List<GeneratedPostDraft> ParseBatchFeedJson(string raw, string channel)
        {
            List<GeneratedPostDraft> list = new List<GeneratedPostDraft>();
            string sub = ExtractFirstJsonObject(raw);
            if (string.IsNullOrEmpty(sub)) return list;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(sub))
                {
                    JsonElement arr;
                    if (!doc.RootElement.TryGetProperty("posts", out arr) || arr.ValueKind != JsonValueKind.Array) return list;
                    foreach (JsonElement el in arr.EnumerateArray())
                    {
                        string name = ReadString(el, "name");
                        string caption = ReadString(el, "caption");
                        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(caption)) continue;
                        if (name == "M-chan" || name == "真菜香") continue;
                        string gender = ReadString(el, "gender").ToLowerInvariant() == "male" ? "male" : "female";
                        string stage = ReadString(el, "stage");
                        if (StageNames.Display(stage) == stage && stage != "Apart" && stage != "Street")
                        {
                            stage = "StationFront";
                        }
                        string rawStatus = ReadString(el, "status");
                        if (rawStatus.Length > 8) rawStatus = rawStatus.Substring(0, 8);
                        list.Add(new GeneratedPostDraft
                        {
                            Name = name.Length > 14 ? name.Substring(0, 14) : name,
                            Gender = gender,
                            Tag = ReadString(el, "tag"),
                            Bio = ReadString(el, "bio"),
                            Personality = ReadString(el, "personality"),
                            Style = ReadString(el, "style"),
                            StageRaw = stage,
                            StatusTag = rawStatus,
                            Caption = caption.Length > 200 ? caption.Substring(0, 200) : caption,
                            Nsfw = channel == "online" && ReadBool(el, "nsfw", false)
                        });
                    }
                }
            }
            catch
            {
                list.Clear();
            }
            return list;
        }

        private static List<GeneratedPostDraft> BuildFallbackBatchPosts(string channel, int count, bool daytime)
        {
            List<GeneratedPostDraft> list = new List<GeneratedPostDraft>();
            List<AmbientAccount> pool = SocialStore.SnapshotAmbientAccounts(channel, false);
            if (pool.Count == 0) return list;

            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                AmbientAccount tmp = pool[i];
                pool[i] = pool[j];
                pool[j] = tmp;
            }

            FallbackPostEntry[] skyEntries = new FallbackPostEntry[]
            {
                new FallbackPostEntry(daytime ? "大衣里就搭了个贴身背心出门，风一吹差点兜不住……吓死" : "里面真空套长风衣，照镜子自己都觉得离谱 #今日穿搭", "", "FashionShop", true),
                new FallbackPostEntry("站前那家新开的拉面咸得要死，踩雷了真服了", "", "StationFront", false),
                new FallbackPostEntry("睡不着啊啊啊有没有还没睡的出来聊五毛钱", "", "Apart", false),
                new FallbackPostEntry("这天气冷得离谱，怎么还有人光腿逛街的，佩服", "", "City", false),
                new FallbackPostEntry("试衣间外面突然站了俩人聊天，我里面光着愣是蹲了五分钟没敢动笑死 #试衣间", "", "ShoppingMall", true),
                new FallbackPostEntry("无聊死了，站前附近有没有同样睡不着出来压马路的 #同城求搭", "", "Convenience", false),
                new FallbackPostEntry("刚才购物中心后门好像有人举着手机狂跑，这片区今晚有瓜？", "", "ShoppingMall", false),
                new FallbackPostEntry("刚下班整个人像被榨干，在天桥站着吹了十分钟风完全不想回家", "", "City", false),
                new FallbackPostEntry("夜跑三公里打卡，出完汗吹风是真爽啊", "", "Park", false),
                new FallbackPostEntry("买的新裙子短得要命，家里对镜试了三遍还是没敢穿出门 #今日穿搭", "", "Apart", false),
                new FallbackPostEntry("有人懂吗，就是大衣里面什么都不穿出门那种又慌又上头的感觉…… #深夜树洞", "", "Street", true),
                new FallbackPostEntry("樱台巷口那只三花猫又在碰瓷路人，肥得像个煤气罐", "", "Residence", false),
                new FallbackPostEntry("地下通道十一点后一个人没有，自己脚步声回音听得起鸡皮疙瘩 #地下通道", "", "Underpass", true),
                new FallbackPostEntry("救命刚才在便利店差点撞见熟人，手抖得连零钱都掉了……", "", "Convenience", false),
                new FallbackPostEntry("风好大把衣摆吹开了卧槽，还好对面大叔低头玩手机没注意 #心跳瞬间", "", "Street", true),
                new FallbackPostEntry("有些话朋友圈发不了一点，只能半夜跑 Skyline 倒垃圾", "", "Apart", false),
                new FallbackPostEntry("喝了半罐梅子酒有点上头，突然很想干点平时不敢干的事 #微醺时刻", "", "Apart", false),
                new FallbackPostEntry("算了不熬了，再刷手机明天早八直接去世", "", "Apart", false),
                new FallbackPostEntry("刚才拍夜景手抖全糊了，就当是氛围感吧 #夜景随拍", "", "StationFront", false),
                new FallbackPostEntry("在外面偷偷拉开一秒马上扣上，心跳到现在还没慢下来……", "", "Street", true)
            };

            FallbackPostEntry[] locEntries = new FallbackPostEntry[]
            {
                new FallbackPostEntry("樱台便利店新出的焦糖布丁居然又卖完了，连跑两天扑空真服了", "", "Convenience", false),
                new FallbackPostEntry("楼下信箱贴通知说明天下午停水两小时，大家记得提前接点水啊 #樱台日常", "", "Residence", false),
                new FallbackPostEntry("早八差点迟到，拖鞋都没换差点穿着冲出公寓门笑死", "", "Residence", false),
                new FallbackPostEntry("超市八点半熟食半价我直接抢到最后一盒炸猪排，今晚爽了", "", "ShoppingMall", false),
                new FallbackPostEntry("打工站了一下午腿快断了，下班必须买杯热奶茶续命", "", "Street", false),
                new FallbackPostEntry("外面降温好猛，还在街上逛的记得把扣子系上", "", "Park", false),
                new FallbackPostEntry("公园长椅底下蹲了两只小橘猫，完全不怕人随便摸 #樱台日常", "", "Park", false),
                new FallbackPostEntry("专业课笔记整理到头秃，有没有好心人借我抄一下第三章", "", "Apart", false),
                new FallbackPostEntry("自助洗衣房最右边那台烘干机终于修好了，刚刚烘完暖呼呼的", "", "Laundry", false),
                new FallbackPostEntry("周末社团聚餐定在站前那家烤肉了，穷学生钱包又要缩水", "", "StationFront", false),
                new FallbackPostEntry("花店门口今天摆了一排小雏菊，路过心情莫名变好", "", "Street", false),
                new FallbackPostEntry("快递柜又满了，大件全堆在门卫室门口找半天", "", "Residence", false)
            };

            FallbackPostEntry[] poolEntries = channel == "online" ? skyEntries : locEntries;
            List<FallbackPostEntry> candidates = new List<FallbackPostEntry>(poolEntries);
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                FallbackPostEntry tmp = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = tmp;
            }

            List<string> recentCaps = new List<string>();
            List<SocialPost> existingPosts = SocialStore.SnapshotPosts(channel);
            for (int r = 0; r < existingPosts.Count && r < 6; r++)
            {
                recentCaps.Add(existingPosts[r].Caption ?? "");
            }

            int pickIdx = 0;
            for (int i = 0; i < count && i < pool.Count; i++)
            {
                AmbientAccount a = pool[i];
                FallbackPostEntry picked = null;
                while (pickIdx < candidates.Count)
                {
                    FallbackPostEntry cand = candidates[pickIdx];
                    pickIdx++;
                    bool dup = false;
                    for (int rc = 0; rc < recentCaps.Count; rc++)
                    {
                        if (recentCaps[rc] == cand.Caption) { dup = true; break; }
                    }
                    if (!dup)
                    {
                        picked = cand;
                        break;
                    }
                }
                if (picked == null)
                {
                    picked = candidates[i % candidates.Count];
                }

                string st = !string.IsNullOrEmpty(picked.StageRaw)
                    ? picked.StageRaw
                    : ((a.PreferredStages != null && a.PreferredStages.Count > 0)
                        ? a.PreferredStages[Rng.Next(a.PreferredStages.Count)]
                        : (channel == "online" ? "StationFront" : "Residence"));
                list.Add(new GeneratedPostDraft
                {
                    Name = a.Name,
                    Gender = a.Gender,
                    Tag = a.Tag,
                    Bio = a.Bio,
                    Personality = a.Personality,
                    Style = a.Style,
                    StageRaw = st,
                    StatusTag = picked.StatusTag,
                    Caption = picked.Caption,
                    Nsfw = channel == "online" && picked.Nsfw
                });
            }
            return list;
        }

        public static void SendRoomMessage(SocialRoom room, string text, Action onUpdated)
        {
            if (room == null || string.IsNullOrWhiteSpace(text)) return;
            if (!TryMarkBusy(room.Id)) return;

            string clean = text.Trim();
            if (clean.Length > 240) clean = clean.Substring(0, 240);
            string meName = room.Channel == "online" ? "M-chan" : "真菜香";

            lock (SocialStore.Sync)
            {
                if (room.Messages == null) room.Messages = new List<SocialRoomMessage>();
                room.Messages.Add(new SocialRoomMessage
                {
                    From = meName,
                    Text = clean,
                    Unix = SocialStore.NowUnix(),
                    FromMe = true
                });
                room.Unread = false;
            }
            SocialStore.SaveNow();
            if (onUpdated != null) onUpdated();

            TriggerRoomReplyAsync(room, clean, meName, onUpdated);
        }

        public static void SendRoomPhoto(SocialRoom room, SocialPhoto photo, Action onUpdated)
        {
            if (room == null || photo == null || string.IsNullOrWhiteSpace(photo.ImagePath)) return;
            if (!TryMarkBusy(room.Id)) return;

            string meName = room.Channel == "online" ? "M-chan" : "真菜香";
            string desc = photo.EffectiveDescription();
            List<NpcContact> raisedRoomLocals = new List<NpcContact>();
            lock (SocialStore.Sync)
            {
                if (room.Messages == null) room.Messages = new List<SocialRoomMessage>();
                room.Messages.Add(new SocialRoomMessage
                {
                    From = meName,
                    Text = "[群聊照片] " + desc,
                    ImagePath = photo.ImagePath,
                    ImageDesc = desc,
                    Unix = SocialStore.NowUnix(),
                    FromMe = true
                });
                room.Unread = false;

                if (photo.IsNsfw && room.Members != null)
                {
                    for (int i = 0; i < room.Members.Count; i++)
                    {
                        NpcContact c = SocialStore.ContactByName(room.Members[i]);
                        if (c != null && c.Channel == "local" && !c.KnowsSecret)
                        {
                            c.KnowsPrivate = true;
                            c.Suspicion = Math.Min(100f, c.Suspicion + 22f);
                            c.AddMemory("在群聊「" + room.Name + "」里看到真菜香发出了一张大尺度照片！");
                            SocialStore.AddNotification("local", c.Id, c.Name + " 在群里看到了那张照片，对你的怀疑度大幅上升！");
                            raisedRoomLocals.Add(c);
                        }
                    }
                }
            }
            SocialStore.SaveNow();
            SafeInvoke(onUpdated);

            for (int i = 0; i < raisedRoomLocals.Count; i++)
            {
                MaybeTriggerSuspicionShowdown(raisedRoomLocals[i], "在群聊「" + room.Name + "」里看到大尺度照片", onUpdated);
            }

            TriggerRoomReplyAsync(room, "[发出了一张照片：" + desc + (photo.IsNsfw ? "（敏感露出照）" : "") + "]", meName, onUpdated);
        }

        public static void TriggerRoomChatter(SocialRoom room, Action onUpdated)
        {
            if (room == null) return;
            if (!TryMarkBusy(room.Id)) return;
            TriggerRoomReplyAsync(room, null, null, onUpdated);
        }

        private static void TriggerRoomReplyAsync(SocialRoom room, string playerText, string playerName, Action onUpdated)
        {
            string stageRaw = PlayerData.stage.ToString();
            string stageDisplay = StageNames.Display(stageRaw);
            bool daytime = PlayerData.isdaytime;

            List<string> members;
            lock (SocialStore.Sync)
            {
                members = room.Members != null ? new List<string>(room.Members) : new List<string>();
            }
            string speaker = "群友";
            if (members.Count > 0)
            {
                List<string> npcMembers = new List<string>();
                for (int i = 0; i < members.Count; i++)
                {
                    if (SocialStore.ContactByName(members[i]) != null) npcMembers.Add(members[i]);
                }
                if (playerText != null && npcMembers.Count > 0)
                {
                    speaker = npcMembers[Rng.Next(npcMembers.Count)];
                }
                else
                {
                    speaker = members[Rng.Next(members.Count)];
                }
            }
            else
            {
                NpcContact fallbackNpc = SocialStore.ContactByChannel(room.Channel);
                if (fallbackNpc != null) speaker = fallbackNpc.Name;
            }

            NpcContact speakerNpc = SocialStore.ContactByName(speaker);
            AmbientAccount ambSpeaker = speakerNpc == null ? SocialStore.AmbientByName(speaker) : null;

            StringBuilder roomCtxSb = new StringBuilder();
            lock (SocialStore.Sync)
            {
                if (speakerNpc != null && speakerNpc.Memory != null && speakerNpc.Memory.Count > 0)
                {
                    roomCtxSb.AppendLine("你的长期记忆：");
                    int ms = Math.Max(0, speakerNpc.Memory.Count - 10);
                    for (int i = ms; i < speakerNpc.Memory.Count; i++)
                    {
                        roomCtxSb.AppendLine("- " + speakerNpc.Memory[i]);
                    }
                }
                if (room.Messages != null && room.Messages.Count > 0)
                {
                    roomCtxSb.AppendLine("最近群聊记录：");
                    int rs = Math.Max(0, room.Messages.Count - 20);
                    for (int i = rs; i < room.Messages.Count; i++)
                    {
                        SocialRoomMessage rm = room.Messages[i];
                        string imgNote = string.IsNullOrEmpty(rm.ImageDesc) ? "" : (" [附图: " + Short(rm.ImageDesc, 48) + "]");
                        roomCtxSb.AppendLine(rm.From + ": " + rm.Text + imgNote);
                    }
                }
            }
            string roomCtx = roomCtxSb.ToString();

            Task.Run(async delegate
            {
                string reply = null;
                bool usedAi = false;

                if (IsConfigured())
                {
                    try
                    {
                        string sysPrompt;
                        if (speakerNpc != null)
                        {
                            sysPrompt = BuildSystemPrompt(speakerNpc, stageRaw, stageDisplay, daytime, false);
                        }
                        else if (ambSpeaker != null)
                        {
                            sysPrompt = BuildAmbientPrompt(ambSpeaker, stageDisplay, daytime);
                        }
                        else
                        {
                            sysPrompt = "你是" + (room.Channel == "online" ? "Skyline 同城夜间群聊" : "樱台社区群聊")
                                + "「" + room.Name + "」里的群友「" + speaker + "」（当前玩家群内昵称：" + (room.Channel == "online" ? "M-chan" : "真菜香")
                                + "）。请用 1-2 句自然简短的中文群聊口吻发言，不要加自己名字前缀。";
                        }
                        string roomInstruction = playerText != null
                            ? ("在群聊「" + room.Name + "」里，" + playerName + " 刚说了：「" + playerText + "」。请以 " + speaker + " 的口吻在群里接 1 句自然的话。")
                            : ("在群聊「" + room.Name + "」里，请你以 " + speaker + " 的口吻随口发 1 句符合群聊主题的消息。");
                        string userPrompt = string.IsNullOrEmpty(roomCtx) ? roomInstruction : (roomCtx + "\n" + roomInstruction);
                        string raw = await CallOpenAiAsync(sysPrompt, userPrompt, 360);
                        reply = CleanWriterText(raw, speaker);
                        usedAi = !string.IsNullOrWhiteSpace(reply);
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning("NpcSocial room AI reply failed (" + e.GetType().Name + "): " + Short(e.Message, 100));
                    }
                }

                if (!usedAi)
                {
                    await Task.Delay(260);
                    if (room.Channel == "local")
                    {
                        if (playerText != null)
                        {
                            reply = speaker == "藤原凛"
                                ? "真菜香说得对呀，我在附近也有同感。"
                                : "哈哈，最近樱台这边确实挺热闹的。";
                        }
                        else
                        {
                            string[] chatter = new string[]
                            {
                                "今天一楼信箱好像贴了新的通知单。",
                                "刚在便利店看到打折便当，晚点回来的人可以顺路看看。",
                                "这会儿外面挺安静的，散步正好。"
                            };
                            reply = chatter[Rng.Next(chatter.Length)];
                        }
                    }
                    else
                    {
                        if (playerText != null)
                        {
                            reply = speaker == "Ren"
                                ? "哈哈，M-chan 终于在群里冒头了？"
                                : "这么晚还不睡的都是同路人啊。";
                        }
                        else
                        {
                            string[] chatter = new string[]
                            {
                                "夜宵点什么好呢，突然好想吃拉面。",
                                "站前广场那边刚路过一群人，不知道在拍什么。",
                                "有人在外面逛吗，今天夜景不错。"
                            };
                            reply = chatter[Rng.Next(chatter.Length)];
                        }
                    }
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(room.Id);
                    lock (SocialStore.Sync)
                    {
                        if (room.Messages == null) room.Messages = new List<SocialRoomMessage>();
                        room.Messages.Add(new SocialRoomMessage
                        {
                            From = speaker,
                            Text = reply.Trim(),
                            Unix = SocialStore.NowUnix(),
                            FromMe = false
                        });
                        while (room.Messages.Count > 240)
                        {
                            room.Messages.RemoveAt(0);
                        }
                        if (!SocialOverlay.IsViewingRoom(room.Id))
                        {
                            room.Unread = true;
                        }
                    }
                    SocialStore.SaveNow();
                    if (onUpdated != null) onUpdated();
                });
            });
        }

        public static void TestAiConnection(Action<bool, string> onResult)
        {
            string url, apiKey, model;
            float temp;
            int timeoutSec;
            if (!ResolveWriterEndpoint(out url, out apiKey, out model, out temp, out timeoutSec))
            {
                if (onResult != null) onResult(false, "请先开启主接口并填写地址、Key 和模型名。");
                return;
            }

            Task.Run(async delegate
            {
                bool ok = false;
                string msg;
                try
                {
                    string raw = await CallOpenAiAsync("Reply with OK.", "ping", 128);
                    ok = !string.IsNullOrWhiteSpace(raw);
                    msg = ok ? ("写手接口正常（" + model + "）") : ("写手接口返回为空" + (string.IsNullOrEmpty(LastAiErrorSummary) ? "" : ("：" + LastAiErrorSummary)));
                }
                catch (Exception e)
                {
                    msg = "写手连接失败：" + e.GetType().Name + " (" + Short(e.Message, 36) + ")";
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    if (onResult != null) onResult(ok, msg);
                });
            });
        }

        public static void TestJudgeConnection(Action<bool, string> onResult)
        {
            string url, apiKey, model;
            float temp;
            int timeoutSec;
            if (!ResolveJudgeEndpoint(out url, out apiKey, out model, out temp, out timeoutSec))
            {
                if (onResult != null) onResult(false, "请先开启裁判开关并确认主/副接口地址、Key 与模型有效。");
                return;
            }

            Task.Run(async delegate
            {
                bool ok = false;
                string msg;
                try
                {
                    string raw = await CallJudgeAsync("Strictly output one JSON object: {\"ok\":true}", "test", 160);
                    ok = !string.IsNullOrWhiteSpace(raw) && raw.IndexOf('{') >= 0;
                    string detail = !string.IsNullOrWhiteSpace(raw) ? Short(raw, 28) : (!string.IsNullOrEmpty(LastAiErrorSummary) ? LastAiErrorSummary : "返回为空");
                    msg = ok ? ("裁判接口正常（" + model + "）") : ("裁判返回异常（" + detail + "）");
                }
                catch (Exception e)
                {
                    msg = "裁判连接失败：" + e.GetType().Name + " (" + Short(e.Message, 36) + ")";
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    if (onResult != null) onResult(ok, msg);
                });
            });
        }

        private static SocialChatMessage ApplyNpcReply(NpcContact contact, string reply, float affBase, float trustBase, float desireBase, string memory, bool isSystem, bool withRelationFeedback)
        {
            if (contact == null || string.IsNullOrWhiteSpace(reply)) return null;
            double now = SocialStore.NowUnix();
            string cleanReply = reply.Trim();
            string relationNote = "";
            string stageChangedBanner = null;
            SocialChatMessage msgObj = new SocialChatMessage
            {
                FromMe = false,
                Text = cleanReply,
                Unix = now,
                System = isSystem,
                RelationNote = ""
            };

            lock (SocialStore.Sync)
            {
                string stageBefore = contact.StageLabel();
                contact.Familiarity++;

                float dAff = DampenedDelta(contact.Affection, affBase);
                float dTrust = DampenedDelta(contact.Trust, trustBase);
                float dDesire = DampenedDelta(contact.Desire, desireBase);

                contact.Affection = Math.Max(0f, Math.Min(100f, contact.Affection + dAff));
                contact.Trust = Math.Max(0f, Math.Min(100f, contact.Trust + dTrust));
                contact.Desire = Math.Max(0f, Math.Min(100f, contact.Desire + dDesire));

                string stageAfter = contact.StageLabel();

                if (withRelationFeedback)
                {
                    if (Plugin.ShowRelationDebug != null && Plugin.ShowRelationDebug.Value)
                    {
                        List<string> parts = new List<string>();
                        if (Math.Abs(dAff) >= 0.05f) parts.Add("好感 +" + dAff.ToString("0.0", CultureInfo.InvariantCulture));
                        if (Math.Abs(dTrust) >= 0.05f) parts.Add("信任 +" + dTrust.ToString("0.0", CultureInfo.InvariantCulture));
                        if (Math.Abs(dDesire) >= 0.05f) parts.Add("欲望 +" + dDesire.ToString("0.0", CultureInfo.InvariantCulture));
                        relationNote = parts.Count > 0 ? string.Join(" / ", parts.ToArray()) : "关系没有变化";
                    }
                    else
                    {
                        if (dAff >= 2.2f) relationNote = "对方明显放松了下来，语气更亲近了。";
                        else if (dAff >= 0.8f) relationNote = "对方接住了你的话，还顺着往下聊。";
                        else relationNote = "对方礼貌地回应了一句。";
                    }

                    if (stageBefore != stageAfter)
                    {
                        stageChangedBanner = "关系变化：" + stageBefore + " -> " + stageAfter;
                        if (!string.IsNullOrEmpty(relationNote)) relationNote = relationNote + " · " + stageChangedBanner;
                        else relationNote = stageChangedBanner;
                    }
                }

                msgObj.RelationNote = relationNote;
                contact.Chat.Add(msgObj);
                while (contact.Chat.Count > 300)
                {
                    contact.Chat.RemoveAt(0);
                }
                if (!string.IsNullOrWhiteSpace(memory))
                {
                    AddDeduplicatedMemory(contact, memory);
                }
                if (!SocialOverlay.IsViewingContact(contact.Id))
                {
                    contact.Unread = true;
                }
            }

            SocialStore.AddNotification(contact.Channel, contact.Id, contact.Name + " 发来消息：" + Short(cleanReply, 28));
            SocialStore.SaveNow();

            if (!string.IsNullOrEmpty(stageChangedBanner))
            {
                SocialOverlay.ShowToast(stageChangedBanner);
            }

            if (!SocialOverlay.IsOpen)
            {
                try
                {
                    MessagePanelView.AddMessage(contact.Name + "：" + Short(cleanReply, 34), MessagePanelView.MessageType.Log);
                }
                catch
                {
                }
            }
            return msgObj;
        }

        private static void AddDeduplicatedMemory(NpcContact contact, string rawMem)
        {
            if (contact == null || string.IsNullOrWhiteSpace(rawMem)) return;
            string clean = rawMem.Trim();
            if (clean.Length < 4) return;
            if (contact.Memory != null && contact.Memory.Count > 0)
            {
                int checkStart = Math.Max(0, contact.Memory.Count - 12);
                for (int i = checkStart; i < contact.Memory.Count; i++)
                {
                    string prev = contact.Memory[i];
                    if (string.IsNullOrEmpty(prev)) continue;
                    if (prev == clean || prev.Contains(clean) || clean.Contains(prev))
                    {
                        return;
                    }
                }
            }
            contact.AddMemory(clean);
        }

        private static void RunAsyncJudge(NpcContact contact, SocialChatMessage npcMsg, string playerInput, string npcReply, string stageDisplay, bool inPerson, Action onUpdated)
        {
            if (contact == null || npcMsg == null || !IsJudgeConfigured()) return;

            StringBuilder ctx = new StringBuilder();
            lock (SocialStore.Sync)
            {
                ctx.AppendLine("角色：" + contact.Name + "（频道：" + (contact.Channel == "local" ? "现实熟人线" : "Skyline网友线") + "）");
                ctx.AppendLine("性格背景：" + contact.Personality);
                ctx.AppendLine("当前关系：" + contact.StageLabel()
                    + "，好感=" + Math.Round(contact.Affection)
                    + "，信任=" + Math.Round(contact.Trust)
                    + "，欲望=" + Math.Round(contact.Desire)
                    + "，现实怀疑值=" + Math.Round(contact.Suspicion)
                    + "，KnowsPrivate=" + (contact.KnowsPrivate ? "true" : "false")
                    + "，KnowsSecret=" + (contact.KnowsSecret ? "true" : "false"));
                ctx.AppendLine("地点：" + stageDisplay + "，相处方式：" + (inPerson ? "当面相处" : "手机私信"));
                string persona = SocialStore.Data != null ? SocialStore.Data.PlayerPersona : "";
                if (!string.IsNullOrWhiteSpace(persona))
                {
                    ctx.AppendLine("玩家设定：" + persona.Trim());
                }
                if (contact.Memory != null && contact.Memory.Count > 0)
                {
                    ctx.AppendLine("已有近期记忆：");
                    int mStart = Math.Max(0, contact.Memory.Count - 12);
                    for (int i = mStart; i < contact.Memory.Count; i++)
                    {
                        ctx.AppendLine("- " + contact.Memory[i]);
                    }
                }
                if (contact.Chat != null && contact.Chat.Count > 0)
                {
                    ctx.AppendLine("最近对话上下文：");
                    int cStart = Math.Max(0, contact.Chat.Count - 14);
                    for (int i = cStart; i < contact.Chat.Count; i++)
                    {
                        SocialChatMessage m = contact.Chat[i];
                        string who = m.FromMe ? (contact.Channel == "local" ? "玩家(真菜香)" : "玩家(M-chan)") : contact.Name;
                        ctx.AppendLine(who + ": " + Short(m.Text, 80));
                    }
                }
            }
            ctx.AppendLine("本轮焦点：");
            ctx.AppendLine("玩家说：" + Short(playerInput, 180));
            ctx.AppendLine(contact.Name + "回：" + Short(npcReply, 180));

                const string judgeSys =
                "你是游戏社交系统的后台逻辑裁判。根据对话上下文与当前这一轮交互，冷静分析好感、信任、欲望、怀疑度、秘密知情变化、主动提议与长期记忆提炼。\n" +
                "判定规则：\n" +
                "1) 普通友好闲聊：affection_delta 为 1~3，trust_delta 为 0~2，desire_delta 为 0~1。\n" +
                "2) 暧昧撩拨或发私密照（尤其网友线或已坦白后）：desire_delta 为 2~5，affection_delta 为 2~4；若言辞敷衍、粗鲁或破坏信任，对应项可取 -1~-3。\n" +
                "3) 穿帮与怀疑判定（仅在现实熟人线且 KnowsSecret=false 时重要）：如果玩家自己说漏嘴（提到 M-chan、里网、发大尺度/露出照、半夜奇怪行踪却圆不上），suspicion_delta 给 +8~+22；如果发出/提到大尺度私人照可设 knows_private=true；如果玩家在非坦白情况下直接承认自己就是网上的 M-chan 且露出账号是自己，可设 knows_secret=true；如果玩家自然打消了疑虑，可给 -5~0。\n" +
                "4) proposal_type/proposal_text：通常留空 \"\"；只有当好感>=20 且对话自然引导出明确约见/求照时，才填 \"meet\"、\"photo\" 或 \"walk\" 并附一句 <=22字的提议文案（如“她想看看你现在所在处的照片”）。\n" +
                "5) memory：只在本轮出现值得记住的新事实（约会约定、秘密、地点偏好、重大情绪转折）时写一句<=28字的中文摘要；普通寒暄必须留空 \"\"。\n" +
                "6) note：写一句 <=22字的中文自然心理观察（例如“对方听完眼里闪过一丝狐疑。”或“她明显放松了下来，语气更亲近。”）。\n" +
                "严格只输出唯一一个单行 JSON 对象，不要输出 Markdown 代码块，不要重复输出，不要续写剧情：\n" +
                "{\"affection_delta\":0,\"trust_delta\":0,\"desire_delta\":0,\"suspicion_delta\":0,\"knows_private\":false,\"knows_secret\":false,\"proposal_type\":\"\",\"proposal_text\":\"\",\"memory\":\"\",\"note\":\"\"}";

            Task.Run(async delegate
            {
                try
                {
                    string raw = await CallJudgeAsync(judgeSys, ctx.ToString(), 260);
                    float affDelta, trustDelta, desireDelta, suspDelta;
                    bool knowsPrivate, knowsSecret;
                    string proposalType, proposalText, memory, note;
                    if (!ParseJudgeJson(raw, out affDelta, out trustDelta, out desireDelta, out suspDelta, out knowsPrivate, out knowsSecret, out proposalType, out proposalText, out memory, out note))
                    {
                        return;
                    }

                    SocialRuntime.MainThread.Enqueue(delegate
                    {
                        string stageChangedBanner = null;
                        bool suspicionCrossed = false;
                        float finalSusp = 0f;

                        lock (SocialStore.Sync)
                        {
                            string stageBefore = contact.StageLabel();
                            float oldSusp = contact.Suspicion;

                            float dAff = DampenedDelta(contact.Affection, affDelta);
                            float dTrust = DampenedDelta(contact.Trust, trustDelta);
                            float dDesire = DampenedDelta(contact.Desire, desireDelta);

                            contact.Affection = Math.Max(0f, Math.Min(100f, contact.Affection + dAff));
                            contact.Trust = Math.Max(0f, Math.Min(100f, contact.Trust + dTrust));
                            contact.Desire = Math.Max(0f, Math.Min(100f, contact.Desire + dDesire));

                            if (contact.Channel == "local" && !contact.KnowsSecret)
                            {
                                float clampedSusp = Math.Max(-10f, Math.Min(25f, suspDelta));
                                contact.Suspicion = Math.Max(0f, Math.Min(100f, contact.Suspicion + clampedSusp));
                                if (oldSusp < 35f && contact.Suspicion >= 35f)
                                {
                                    suspicionCrossed = true;
                                }
                            }
                            if (knowsPrivate) contact.KnowsPrivate = true;
                            if (knowsSecret && contact.Channel == "local")
                            {
                                contact.KnowsSecret = true;
                                contact.KnowsPrivate = true;
                                contact.Suspicion = 0f;
                                contact.ShowdownSent = false;
                            }
                            if (contact.Suspicion < 60f)
                            {
                                contact.ShowdownSent = false;
                            }
                            finalSusp = contact.Suspicion;

                            string stageAfter = contact.StageLabel();
                            string finalNote = "";
                            if (Plugin.ShowRelationDebug != null && Plugin.ShowRelationDebug.Value)
                            {
                                List<string> parts = new List<string>();
                                if (Math.Abs(dAff) >= 0.05f) parts.Add("好感 " + SignedStr(dAff));
                                if (Math.Abs(dTrust) >= 0.05f) parts.Add("信任 " + SignedStr(dTrust));
                                if (Math.Abs(dDesire) >= 0.05f) parts.Add("欲望 " + SignedStr(dDesire));
                                if (contact.Channel == "local" && Math.Abs(suspDelta) >= 0.5f) parts.Add("怀疑 " + SignedStr(suspDelta));
                                finalNote = parts.Count > 0 ? string.Join(" / ", parts.ToArray()) : (string.IsNullOrEmpty(note) ? "关系暂无变化" : note);
                            }
                            else
                            {
                                finalNote = !string.IsNullOrWhiteSpace(note) ? note.Trim() : "对方暗自记下了你的反应。";
                            }

                            if (stageBefore != stageAfter)
                            {
                                stageChangedBanner = "关系变化：" + stageBefore + " -> " + stageAfter;
                                finalNote = string.IsNullOrEmpty(finalNote) ? stageChangedBanner : (finalNote + " · " + stageChangedBanner);
                            }

                            npcMsg.RelationNote = finalNote;
                            if (contact.Affection >= 20f && string.IsNullOrEmpty(contact.PendingProposalType) && !string.IsNullOrEmpty(proposalType))
                            {
                                contact.PendingProposalType = proposalType;
                                contact.PendingProposalText = string.IsNullOrEmpty(proposalText) ? (contact.Name + " 向你发出了一个提议") : proposalText;
                                contact.PendingProposalUnix = SocialStore.NowUnix();
                            }
                            if (!string.IsNullOrWhiteSpace(memory))
                            {
                                AddDeduplicatedMemory(contact, memory);
                            }
                        }

                        if (suspicionCrossed)
                        {
                            SocialStore.AddNotification("local", contact.Id, contact.Name + " 对你的话起了强烈疑心（怀疑值 " + Math.Round(finalSusp) + "/100），打开私信应对。");
                            SocialOverlay.ShowToast(contact.Name + " 对你起疑了，注意私信回应！");
                        }
                        else if (!string.IsNullOrEmpty(stageChangedBanner))
                        {
                            SocialOverlay.ShowToast(stageChangedBanner);
                        }
                        if (finalSusp >= 80f)
                        {
                            MaybeTriggerSuspicionShowdown(contact, "聊天中露出致命破绽", onUpdated);
                        }

                        SocialStore.SaveNow();
                        if (onUpdated != null) onUpdated();
                    });
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("NpcSocial Judge async failed (" + e.GetType().Name + ")");
                }
            });
        }

        private static string SignedStr(float v)
        {
            string num = v.ToString("0.0", CultureInfo.InvariantCulture);
            return v > 0f ? ("+" + num) : num;
        }

        public static void AnalyzeAlbumPhotoAsync(SocialPhoto photo, Action onUpdated)
        {
            if (photo == null || string.IsNullOrWhiteSpace(photo.ImagePath)) return;
            string busyKey = "photo_ai_" + photo.Id;
            if (!TryMarkBusy(busyKey)) return;

            if (!IsVisionEnabled())
            {
                ClearBusy(busyKey);
                lock (SocialStore.Sync)
                {
                    photo.AiStatus = "未开启识图";
                }
                SocialStore.SaveNow();
                SafeInvoke(onUpdated);
                return;
            }

            lock (SocialStore.Sync)
            {
                photo.AiStatus = "AI 识图中...";
            }
            SafeInvoke(onUpdated);

            Task.Run(async delegate
            {
                string visionDesc = "";
                try
                {
                    string extraHint = BuildAlbumVisionHint(photo);
                    visionDesc = await AnalyzePhotoWithVisionAsync(photo.ImagePath, "", extraHint);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("NpcSocial AnalyzeAlbumPhotoAsync error: " + e.Message);
                }

                SocialRuntime.MainThread.Enqueue(delegate
                {
                    ClearBusy(busyKey);
                    lock (SocialStore.Sync)
                    {
                        if (!string.IsNullOrWhiteSpace(visionDesc))
                        {
                            photo.AiDescription = visionDesc.Trim();
                            photo.AiAnalyzed = true;
                            bool visionNsfw = LooksLikeNsfwDescription(visionDesc);
                            if (visionNsfw && !photo.IsNsfw)
                            {
                                photo.IsNsfw = true;
                            }
                            photo.AiStatus = photo.IsNsfw ? "AI 已识图 · 高风险[18+]" : "AI 已识图";
                        }
                        else if (!photo.AiAnalyzed)
                        {
                            photo.AiStatus = "识图失败（点详情可重试）";
                        }
                    }
                    SocialStore.SaveNow();
                    if (!string.IsNullOrWhiteSpace(visionDesc))
                    {
                        string tip = "AI 识图完成：" + Short(visionDesc, 26);
                        if (SocialOverlay.IsOpen) SocialOverlay.ShowToast(tip);
                        else
                        {
                            try { MessagePanelView.AddMessage(tip, MessagePanelView.MessageType.Log); } catch { }
                        }
                    }
                    SafeInvoke(onUpdated);
                });
            });
        }

        private static bool LooksLikeNsfwDescription(string desc)
        {
            if (string.IsNullOrWhiteSpace(desc)) return false;
            string[] kw = new string[]
            {
                "全裸", "半裸", "赤裸", "裸体", "裸露", "走光", "露出", "暴露",
                "内衣", "内裤", "胸罩", "文胸", "乳沟", "胸部", "私处", "下体",
                "臀部", "情趣", "大尺度", "一丝不挂", "掀起裙子", "撩起裙", "没穿"
            };
            for (int i = 0; i < kw.Length; i++)
            {
                if (desc.Contains(kw[i])) return true;
            }
            return false;
        }

        private static string BuildAlbumVisionHint(SocialPhoto photo)
        {
            if (photo == null) return "";
            StringBuilder hb = new StringBuilder();
            if (photo.PlayerInFrame)
            {
                hb.Append("，画面中的主要女性角色就是玩家本人（真菜香 / M-chan）出镜拍摄，请描述她本人的穿着、姿态和所在环境");
                if (photo.IsFaceCensored)
                {
                    hb.Append("（她的脸部已打马赛克遮挡）");
                }
            }
            else
            {
                hb.Append("，注意：这是一张没有玩家本人出镜的环境或风景随拍");
            }
            if (!string.IsNullOrEmpty(photo.CompanionName))
            {
                hb.Append("，同框人物：" + photo.CompanionName);
            }
            return hb.ToString();
        }

        private static async Task<string> AnalyzePhotoWithVisionAsync(string relPath, string fallbackDesc)
        {
            return await AnalyzePhotoWithVisionAsync(relPath, fallbackDesc, "");
        }

        private static async Task<string> AnalyzePhotoWithVisionAsync(string relPath, string fallbackDesc, string extraHint)
        {
            if (string.IsNullOrWhiteSpace(relPath) || !IsVisionEnabled()) return fallbackDesc;
            try
            {
                string fullPath = PhotoService.ResolveFullPath(relPath);
                if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath)) return fallbackDesc;
                byte[] bytes = File.ReadAllBytes(fullPath);
                if (bytes == null || bytes.Length == 0 || bytes.Length > 512 * 1024) return fallbackDesc;

                string dataUrl = "data:image/jpeg;base64," + Convert.ToBase64String(bytes);
                string hintStr = string.IsNullOrEmpty(extraHint) ? "" : ("（背景补充" + extraHint + "）");
                object[] userContent = new object[]
                {
                    new Dictionary<string, object>
                    {
                        { "type", "text" },
                        { "text", "请用1-2句简练具体的中文（35-75字）描述这张3D游戏截图的画面内容：所在环境地点、昼夜光线氛围、画面人物的衣着露出程度、姿态表情" + hintStr + "。直接给出描述文本，不要分点或加前缀。" }
                    },
                    new Dictionary<string, object>
                    {
                        { "type", "image_url" },
                        { "image_url", new Dictionary<string, object> { { "url", dataUrl } } }
                    }
                };

                string raw = await CallJudgeAsync("你是精确简洁的图像观察助手，只输出中文画面描述。", userContent, 160);
                string cleaned = CleanWriterText(raw, "");
                if (!string.IsNullOrWhiteSpace(cleaned))
                {
                    if (cleaned.Length > 140) cleaned = cleaned.Substring(0, 140);
                    return cleaned;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial Vision analyze failed (" + e.GetType().Name + "): falling back to metadata");
            }
            return fallbackDesc;
        }

        private static float DampenedDelta(float current, float baseDelta)
        {
            if (baseDelta <= 0f) return Math.Max(-3f, baseDelta);
            if (baseDelta > 6f) baseDelta = 6f;
            float factor = Math.Max(0.1f, (100f - current) / 100f);
            return (float)Math.Round(baseDelta * factor, 1);
        }

        private static string BuildSystemPrompt(NpcContact c, string stageRaw, string stageDisplay, bool daytime, bool inPerson)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("你正在扮演游戏世界里的角色「" + c.Name + "」。");
            string boundaryText;
            string playerName;
            if (c.Channel == "local")
            {
                bool hasSkyline = HasSkylineNotoriety(c);
                if (c.KnowsSecret)
                {
                    boundaryText = hasSkyline
                        ? ("你是真菜香现实生活中的熟人（" + c.Tag + "），并且她已经向你坦白了私下大胆露出的癖好与里网秘密账号的事情。你会为她保守秘密并更加关照她。")
                        : ("你是真菜香现实生活中的熟人（" + c.Tag + "），并且她已经向你坦白了自己私下大胆露出的秘密癖好（注意不要凭空编造她在网上有网红账号或知名度）。你会为她保守秘密并更加关照她。");
                }
                else if (c.KnowsPrivate || c.Suspicion >= 35f)
                {
                    boundaryText = hasSkyline
                        ? ("你是真菜香现实生活中的熟人（" + c.Tag + "）。你隐约见过她大胆的照片、网上账号传闻或异常举动（当前怀疑度 " + Math.Round(c.Suspicion) + "/100），语气里有时会带一点好奇与试探，但还没拿到她亲口承认。")
                        : ("你是真菜香现实生活中的熟人（" + c.Tag + "）。你撞见过她私下大胆异常的举动或私人照片（当前怀疑度 " + Math.Round(c.Suspicion) + "/100），语气里有时会带一点惊讶、好奇与试探，但还没拿到她亲口承认，也不要凭空编造不存在的网上账号。");
                }
                else
                {
                    boundaryText = "你是真菜香现实生活中的熟人（" + c.Tag + "）。你只知道她作为普通女大学生的一面，完全不知道她私下的秘密。";
                }
                playerName = "真菜香";
                sb.AppendLine("身份边界：" + boundaryText);
                sb.AppendLine("玩家名字：真菜香。");
            }
            else
            {
                boundaryText = "你是通过同城线上认识的网友（" + c.Tag + "）。你只知道她网上的昵称 M-chan（除非她亲自告诉你真名或线下认识）。" + (c.KnowsPrivate ? " 她曾经和你分享过私密抓拍。" : "");
                playerName = "M-chan";
                sb.AppendLine("身份边界：" + boundaryText);
                sb.AppendLine("玩家昵称：M-chan。");
            }
            string persona = SocialStore.Data != null ? (SocialStore.Data.PlayerPersona ?? "") : "";
            if (!string.IsNullOrWhiteSpace(persona))
            {
                sb.AppendLine("她呈现给你看的人设印象：" + persona.Trim());
            }
            sb.AppendLine("性格：" + c.Personality);
            sb.AppendLine("说话风格：" + c.Style);
            string relationText = c.StageLabel() + "（好感 " + Math.Round(c.Affection) + "/100，信任 " + Math.Round(c.Trust) + "/100，线下见面 " + c.Visits + " 次）";
            sb.AppendLine("当前关系：" + relationText + "。");
            string stageText = stageRaw == "Apart" ? "她在家里的公寓" : ("她在外面（" + stageDisplay + "）");
            string timeText = daytime ? "白天" : "夜晚";
            sb.AppendLine("当前场景：" + stageText + "，时间：" + timeText + "。");
            float activeDistM = 0f;
            string activeDir = "";
            bool hasLiveLoc = NpcPresenceManager.IsActiveFor(c.Id) && NpcPresenceManager.TryGetActiveDistanceAndDir(out activeDistM, out activeDir);
            string presenceText = "";
            if (inPerson)
            {
                string posNote = hasLiveLoc ? ("你目前在玩家" + activeDir + "约 " + Math.Round(activeDistM) + " 米处，") : "";
                presenceText = "你现在已经走到她面前了！" + posNote + "游戏画面上你的头顶带有悬浮名字标。如果她问你在哪或找不到你，直接让她看画面上的名字标，或点聊天栏上方的「召到身前并查看」就能立刻面对面，绝对不要凭空编造不存在的路灯或自动贩卖机等地标。";
                sb.AppendLine("重要状态：" + presenceText);
            }
            else if (hasLiveLoc && NpcPresenceManager.Phase == VisitPhase.Walking)
            {
                presenceText = "你正在 3D 场景中朝她走来，当前距离她" + activeDir + "约 " + Math.Round(activeDistM) + " 米，画面上有你的名字标和方向指示。如果她问你在哪，告诉她你正在走过来、顺着名字标就能看到，或点一下聊天界面的「召到身前并查看」，绝对不要凭空编造路灯或自动贩卖机等假地标。";
                sb.AppendLine("重要状态：" + presenceText);
            }
            sb.AppendLine("回复要求：只用 1-3 句自然口语回复，直接以角色身份说话。不要输出 JSON，不要写动作括号说明，不要在句首加自己的名字或冒号。");
            string defaultPrompt = sb.ToString();

            if (GetCustomPromptMode() == "replace")
            {
                string tpl = GetEffectiveCustomPrompt();
                if (!string.IsNullOrWhiteSpace(tpl))
                {
                    return ReplaceAppliedMarker + tpl
                        .Replace("{{npc_name}}", c.Name ?? "")
                        .Replace("{{npc_tag}}", c.Tag ?? "")
                        .Replace("{{npc_personality}}", c.Personality ?? "")
                        .Replace("{{npc_style}}", c.Style ?? "")
                        .Replace("{{channel}}", c.Channel ?? "")
                        .Replace("{{player_name}}", playerName)
                        .Replace("{{player_persona}}", persona.Trim())
                        .Replace("{{stage}}", stageText)
                        .Replace("{{time}}", timeText)
                        .Replace("{{relation}}", relationText)
                        .Replace("{{boundary}}", boundaryText)
                        .Replace("{{presence}}", presenceText)
                        .Replace("{{default_prompt}}", defaultPrompt);
                }
            }
            return defaultPrompt;
        }

        private static string BuildUserPrompt(NpcContact c, string instruction)
        {
            int memLimit = Plugin.AiContextMemoryCount != null ? Math.Max(6, Math.Min(60, Plugin.AiContextMemoryCount.Value)) : 24;
            int chatLimit = Plugin.AiContextChatCount != null ? Math.Max(10, Math.Min(120, Plugin.AiContextChatCount.Value)) : 40;

            StringBuilder sb = new StringBuilder();
            lock (SocialStore.Sync)
            {
                if (c.Memory != null && c.Memory.Count > 0)
                {
                    sb.AppendLine("你的近期与长期记忆：");
                    int start = Math.Max(0, c.Memory.Count - memLimit);
                    for (int i = start; i < c.Memory.Count; i++)
                    {
                        sb.AppendLine("- " + c.Memory[i]);
                    }
                }
                if (c.Chat != null && c.Chat.Count > 0)
                {
                    sb.AppendLine("最近聊天记录：");
                    int start = Math.Max(0, c.Chat.Count - chatLimit);
                    for (int i = start; i < c.Chat.Count; i++)
                    {
                        SocialChatMessage m = c.Chat[i];
                        string who = m.FromMe ? (c.Channel == "local" ? "真菜香" : "M-chan") : c.Name;
                        string quoteNote = string.IsNullOrEmpty(m.ReplyToText) ? "" : (" [回复: " + Short(m.ReplyToText, 36) + "]");
                        string imgNote = string.IsNullOrEmpty(m.ImageDesc) ? "" : (" [附图: " + m.ImageDesc + "]");
                        sb.AppendLine(who + ": " + m.Text + quoteNote + imgNote);
                    }
                }
            }
            sb.AppendLine();
            sb.AppendLine(instruction);
            return sb.ToString();
        }

        private static async Task<string> CallOpenAiAsync(string systemPrompt, string userPrompt, int maxTokens)
        {
            string url, apiKey, model;
            float temp;
            int timeoutSec;
            if (!ResolveWriterEndpoint(out url, out apiKey, out model, out temp, out timeoutSec))
            {
                return "";
            }
            systemPrompt = ApplyCustomPrompt(systemPrompt, false);
            return await CallEndpointAsync(url, apiKey, model, temp, timeoutSec, systemPrompt, userPrompt, maxTokens);
        }

        private static async Task<string> CallJudgeAsync(string systemPrompt, object userContent, int maxTokens)
        {
            string url, apiKey, model;
            float temp;
            int timeoutSec;
            if (!ResolveJudgeEndpoint(out url, out apiKey, out model, out temp, out timeoutSec))
            {
                return "";
            }
            systemPrompt = ApplyCustomPrompt(systemPrompt, true);
            return await CallEndpointAsync(url, apiKey, model, temp, timeoutSec, systemPrompt, userContent, maxTokens);
        }

        private static string StripThinkBlocks(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = text;
            while (true)
            {
                int start = s.IndexOf("<think>", StringComparison.OrdinalIgnoreCase);
                if (start < 0) break;
                int end = s.IndexOf("</think>", start + 7, StringComparison.OrdinalIgnoreCase);
                if (end < 0)
                {
                    s = s.Substring(0, start);
                    break;
                }
                s = s.Substring(0, start) + s.Substring(end + 8);
            }
            return s.Trim();
        }

        private static async Task<string> CallEndpointAsync(string url, string apiKey, string model, float temp, int timeoutSec, string systemPrompt, object userContent, int maxTokens)
        {
            bool isBigModel = !string.IsNullOrEmpty(url) && url.IndexOf("bigmodel.cn", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isGlmThink = !string.IsNullOrEmpty(model) && (
                model.StartsWith("glm-4.5", StringComparison.OrdinalIgnoreCase)
                || model.StartsWith("glm-4.6", StringComparison.OrdinalIgnoreCase)
                || model.StartsWith("glm-4.7", StringComparison.OrdinalIgnoreCase)
                || model.StartsWith("glm-z1", StringComparison.OrdinalIgnoreCase));
            string reqModel = model ?? "";
            float reqTemp = temp;
            if (isBigModel)
            {
                if (reqModel.StartsWith("glm", StringComparison.OrdinalIgnoreCase))
                {
                    reqModel = reqModel.ToLowerInvariant();
                }
                if (reqTemp < 0.01f) reqTemp = 0.01f;
                if (reqTemp > 0.99f) reqTemp = 0.99f;
            }

            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["model"] = reqModel;
            payload["temperature"] = reqTemp;
            payload["max_tokens"] = maxTokens;
            if (isBigModel || isGlmThink)
            {
                payload["thinking"] = new Dictionary<string, object> { { "type", "disabled" } };
            }
            payload["messages"] = new object[]
            {
                new Dictionary<string, object> { { "role", "system" }, { "content", systemPrompt } },
                new Dictionary<string, object> { { "role", "user" }, { "content", userContent } }
            };

            string jsonBody = JsonSerializer.Serialize(payload);

            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, url))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                req.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

                using (System.Threading.CancellationTokenSource cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(timeoutSec)))
                {
                    using (HttpResponseMessage resp = await Http.SendAsync(req, cts.Token))
                    {
                        string respText = await resp.Content.ReadAsStringAsync();
                        if (!resp.IsSuccessStatusCode)
                        {
                            string snippet = Short(respText, 120);
                            string errMsg = "HTTP " + (int)resp.StatusCode + (string.IsNullOrEmpty(snippet) ? "" : (": " + snippet));
                            LastAiErrorSummary = "HTTP " + (int)resp.StatusCode;
                            throw new HttpRequestException(errMsg);
                        }
                        using (JsonDocument doc = JsonDocument.Parse(respText))
                        {
                            JsonElement root = doc.RootElement;
                            long uPrompt = 0L;
                            long uComp = 0L;
                            JsonElement usageEl;
                            if (root.TryGetProperty("usage", out usageEl) && usageEl.ValueKind == JsonValueKind.Object)
                            {
                                uPrompt = ReadLong(usageEl, "prompt_tokens");
                                uComp = ReadLong(usageEl, "completion_tokens");
                            }
                            lock (UsageSync)
                            {
                                sessionRequestCount++;
                                sessionPromptTokens += Math.Max(0L, uPrompt);
                                sessionCompletionTokens += Math.Max(0L, uComp);
                            }
                            JsonElement choices;
                            if (root.TryGetProperty("choices", out choices) && choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() > 0)
                            {
                                JsonElement first = choices[0];
                                string finishReason = ReadString(first, "finish_reason");
                                JsonElement msg;
                                JsonElement content;
                                string extracted = "";
                                bool hasReasoningOnly = false;
                                if (first.TryGetProperty("message", out msg))
                                {
                                    if (msg.TryGetProperty("content", out content))
                                    {
                                        if (content.ValueKind == JsonValueKind.String)
                                        {
                                            extracted = content.GetString() ?? "";
                                        }
                                        else if (content.ValueKind == JsonValueKind.Array)
                                        {
                                            StringBuilder cb = new StringBuilder();
                                            foreach (JsonElement part in content.EnumerateArray())
                                            {
                                                string pt = ReadString(part, "text");
                                                if (!string.IsNullOrEmpty(pt)) cb.Append(pt);
                                            }
                                            extracted = cb.ToString();
                                        }
                                    }
                                    extracted = StripThinkBlocks(extracted);
                                    if (string.IsNullOrWhiteSpace(extracted))
                                    {
                                        string reasoning = ReadString(msg, "reasoning_content");
                                        if (!string.IsNullOrWhiteSpace(reasoning))
                                        {
                                            hasReasoningOnly = true;
                                        }
                                    }
                                }
                                if (string.IsNullOrWhiteSpace(extracted))
                                {
                                    if (hasReasoningOnly)
                                    {
                                        LastAiErrorSummary = "模型仅输出了思考过程（请调大上限或关闭思考模式）";
                                    }
                                    else if (string.Equals(finishReason, "content_filter", StringComparison.OrdinalIgnoreCase)
                                        || string.Equals(finishReason, "SAFETY", StringComparison.OrdinalIgnoreCase))
                                    {
                                        LastAiErrorSummary = "内容被接口安全过滤拦截";
                                    }
                                    else if (string.Equals(finishReason, "length", StringComparison.OrdinalIgnoreCase))
                                    {
                                        LastAiErrorSummary = "模型输出或思考超限截断";
                                    }
                                    else
                                    {
                                        LastAiErrorSummary = "接口返回空内容";
                                    }
                                    Plugin.Log.LogWarning("NpcSocial AI empty content (model=" + model + ", finish_reason=" + finishReason + ")");
                                }
                                else
                                {
                                    LastAiErrorSummary = "";
                                }
                                return extracted;
                            }
                            LastAiErrorSummary = "接口返回无 choices";
                        }
                    }
                }
            }
            return "";
        }

        private static string CleanWriterText(string raw, string speakerName)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim();

            // Strip markdown code fence if model wrapped output
            if (s.StartsWith("```"))
            {
                int firstNl = s.IndexOf('\n');
                if (firstNl > 0) s = s.Substring(firstNl + 1).Trim();
                if (s.EndsWith("```")) s = s.Substring(0, s.Length - 3).Trim();
            }

            // If model accidentally emitted {"reply":"..."} JSON anyway, unwrap it gracefully
            if (s.StartsWith("{") && s.EndsWith("}"))
            {
                try
                {
                    using (JsonDocument doc = JsonDocument.Parse(s))
                    {
                        JsonElement rEl;
                        if (doc.RootElement.TryGetProperty("reply", out rEl) && rEl.ValueKind == JsonValueKind.String)
                        {
                            string inner = rEl.GetString();
                            if (!string.IsNullOrWhiteSpace(inner)) s = inner.Trim();
                        }
                    }
                }
                catch
                {
                }
            }

            if (!string.IsNullOrEmpty(speakerName))
            {
                string p1 = speakerName + "：";
                string p2 = speakerName + ":";
                if (s.StartsWith(p1)) s = s.Substring(p1.Length).Trim();
                else if (s.StartsWith(p2)) s = s.Substring(p2.Length).Trim();
            }

            if (s.StartsWith("「") && s.EndsWith("」") && s.Length > 2)
            {
                s = s.Substring(1, s.Length - 2).Trim();
            }
            if (s.Length > 320) s = s.Substring(0, 320);
            return string.IsNullOrWhiteSpace(s) ? null : s;
        }

        private static bool ParseJudgeJson(
            string raw,
            out float affDelta,
            out float trustDelta,
            out float desireDelta,
            out float suspDelta,
            out bool knowsPrivate,
            out bool knowsSecret,
            out string proposalType,
            out string proposalText,
            out string memory,
            out string note)
        {
            affDelta = 0f;
            trustDelta = 0f;
            desireDelta = 0f;
            suspDelta = 0f;
            knowsPrivate = false;
            knowsSecret = false;
            proposalType = "";
            proposalText = "";
            memory = "";
            note = "";
            if (string.IsNullOrWhiteSpace(raw)) return false;

            string sub = ExtractFirstJsonObject(raw);
            if (string.IsNullOrEmpty(sub)) return false;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(sub))
                {
                    JsonElement root = doc.RootElement;
                    affDelta = Math.Max(-4f, Math.Min(6f, ReadFloat(root, "affection_delta", 1f)));
                    trustDelta = Math.Max(-4f, Math.Min(6f, ReadFloat(root, "trust_delta", 1f)));
                    desireDelta = Math.Max(-3f, Math.Min(6f, ReadFloat(root, "desire_delta", 0f)));
                    suspDelta = Math.Max(-10f, Math.Min(25f, ReadFloat(root, "suspicion_delta", 0f)));
                    knowsPrivate = ReadBool(root, "knows_private", false);
                    knowsSecret = ReadBool(root, "knows_secret", false);
                    string pRaw = ReadString(root, "proposal_type").ToLowerInvariant();
                    if (pRaw == "meet" || pRaw == "photo" || pRaw == "walk")
                    {
                        proposalType = pRaw;
                        proposalText = ReadString(root, "proposal_text");
                        if (proposalText.Length > 40) proposalText = proposalText.Substring(0, 40);
                    }
                    memory = ReadString(root, "memory");
                    note = ReadString(root, "note");
                    if (memory.Length > 60) memory = memory.Substring(0, 60);
                    if (note.Length > 60) note = note.Substring(0, 60);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static string ExtractFirstJsonObject(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            int start = -1;
            int depth = 0;
            bool inStr = false;
            bool escape = false;

            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (start < 0)
                {
                    if (ch == '{')
                    {
                        start = i;
                        depth = 1;
                    }
                    continue;
                }

                if (escape)
                {
                    escape = false;
                    continue;
                }
                if (inStr)
                {
                    if (ch == '\\') escape = true;
                    else if (ch == '"') inStr = false;
                    continue;
                }

                if (ch == '"')
                {
                    inStr = true;
                }
                else if (ch == '{')
                {
                    depth++;
                }
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return raw.Substring(start, i - start + 1);
                    }
                }
            }
            return null;
        }

        private static bool ReadBool(JsonElement root, string name, bool fallback)
        {
            JsonElement el;
            if (!root.TryGetProperty(name, out el)) return fallback;
            if (el.ValueKind == JsonValueKind.True) return true;
            if (el.ValueKind == JsonValueKind.False) return false;
            if (el.ValueKind == JsonValueKind.String)
            {
                bool parsed;
                if (bool.TryParse(el.GetString(), out parsed)) return parsed;
            }
            return fallback;
        }

        private static string ReadString(JsonElement root, string name)
        {
            JsonElement el;
            if (!root.TryGetProperty(name, out el)) return "";
            if (el.ValueKind == JsonValueKind.String) return (el.GetString() ?? "").Trim();
            return "";
        }

        private static void ParseReplyJson(string raw, out string reply, out float affDelta, out float trustDelta, out float desireDelta, out string memory)
        {
            reply = null;
            affDelta = 2f;
            trustDelta = 1f;
            desireDelta = 0f;
            memory = null;
            if (string.IsNullOrWhiteSpace(raw)) return;

            string trimmed = raw.Trim();
            int start = trimmed.IndexOf('{');
            int end = trimmed.LastIndexOf('}');
            if (start >= 0 && end > start)
            {
                string sub = trimmed.Substring(start, end - start + 1);
                try
                {
                    using (JsonDocument doc = JsonDocument.Parse(sub))
                    {
                        JsonElement root = doc.RootElement;
                        JsonElement rEl;
                        if (root.TryGetProperty("reply", out rEl) && rEl.ValueKind == JsonValueKind.String)
                        {
                            reply = rEl.GetString();
                        }
                        affDelta = ReadFloat(root, "affection_delta", affDelta);
                        trustDelta = ReadFloat(root, "trust_delta", trustDelta);
                        desireDelta = ReadFloat(root, "desire_delta", desireDelta);
                        JsonElement mEl;
                        if (root.TryGetProperty("memory", out mEl) && mEl.ValueKind == JsonValueKind.String)
                        {
                            memory = mEl.GetString();
                        }
                    }
                }
                catch
                {
                    reply = null;
                }
            }

            if (string.IsNullOrWhiteSpace(reply))
            {
                reply = trimmed;
            }
            if (reply.Length > 300) reply = reply.Substring(0, 300);
        }

        private static float ReadFloat(JsonElement root, string name, float fallback)
        {
            JsonElement el;
            if (!root.TryGetProperty(name, out el)) return fallback;
            if (el.ValueKind == JsonValueKind.Number) return (float)el.GetDouble();
            if (el.ValueKind == JsonValueKind.String)
            {
                float parsed;
                if (float.TryParse(el.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                {
                    return parsed;
                }
            }
            return fallback;
        }

        private static void LocalTestReply(NpcContact c, string input, bool inPerson, string stageDisplay, out string reply, out float affBase, out float trustBase, out float desireBase, out string memory)
        {
            affBase = 2f;
            trustBase = 2f;
            desireBase = 0f;
            memory = null;
            bool asksMeet = input.Contains("见") || input.Contains("来") || input.Contains("在哪") || input.Contains("出门") || input.Contains("逛");

            if (c.Channel == "local")
            {
                if (inPerson)
                {
                    affBase = 3f;
                    trustBase = 3f;
                    reply = "嗯，我就在你旁边呢。这会儿在" + stageDisplay + "吹吹风还挺舒服的，难得一起出来。";
                    memory = "在" + stageDisplay + "面对面聊了一会儿：" + Short(input, 30);
                }
                else if (asksMeet)
                {
                    reply = "你要是已经在外面了，可以直接点右上角“约ta见面”，我马上走过去找你。";
                }
                else
                {
                    reply = "收到啦，真菜香。我这边刚好不忙，你在" + stageDisplay + "那边还好吗？";
                }
            }
            else
            {
                desireBase = 2f;
                if (inPerson)
                {
                    affBase = 3f;
                    trustBase = 2f;
                    desireBase = 3f;
                    reply = "哈哈，真人站在面前感觉还挺奇妙的。不过你今天特意约我在" + stageDisplay + "碰面，我很高兴。";
                    memory = "在" + stageDisplay + "线下聊过：" + Short(input, 30);
                }
                else if (asksMeet)
                {
                    reply = "随时可以啊，你人只要在街区或公园之类能碰头的地方，点右上角“约ta见面”，我就过来。";
                }
                else
                {
                    reply = "刚看到你的消息。我这会儿也在想待会儿要不要出去逛逛，你现在在" + stageDisplay + "吗？";
                }
            }
        }

        private static void LocalEventReply(NpcContact c, string eventKind, string stageDisplay, bool chattedInPerson, out string reply)
        {
            if (eventKind == "invite_coming")
            {
                if (c.Channel == "local")
                {
                    reply = "好呀，我刚好在附近，正往" + stageDisplay + "你这边走过去，等我几步。";
                }
                else
                {
                    reply = "行，我这就往" + stageDisplay + "那边走，你别乱跑，马上到。";
                }
            }
            else
            {
                if (c.Channel == "local")
                {
                    reply = chattedInPerson
                        ? "刚才在" + stageDisplay + "和你聊得很开心，回去路上小心，下次再一起出来呀。"
                        : "刚才在" + stageDisplay + "打了个照面，有空再好好聊聊哦。";
                }
                else
                {
                    reply = chattedInPerson
                        ? "今天在" + stageDisplay + "当面聊完感觉更熟了，回去记得给我发消息。"
                        : "今天先打个照面也不错，下次再约在" + stageDisplay + "多待一会儿。";
                }
            }
        }

        private static string Short(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string clean = s.Replace("\n", " ").Replace("\r", " ").Trim();
            return clean.Length <= max ? clean : clean.Substring(0, max) + "...";
        }
    }
}
