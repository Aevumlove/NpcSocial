using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NpcSocial
{
    public partial class SocialOverlayView
    {
        // ==========================================
        // 3. 通知
        // ==========================================
        private void BuildNotificationsView()
        {
            GameObject head = UiKit.Panel(mainBody.transform, "NotifHead", new Color(0f, 0f, 0f, 0f));
            head.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(head, new Vector2(0f, 0.91f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            TextMeshProUGUI title = UiKit.Text(head.transform, "通知", 20f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(title.gameObject, new Vector2(0.01f, 0f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);

            Button readAll = UiKit.Button(head.transform, "全部已读", 14f, UiKit.Primary, Color.white, delegate
            {
                SocialStore.MarkNotificationsRead(null);
                RefreshAll();
                ShowToast("已全部标记已读");
            });
            UiKit.Anchor(readAll.gameObject, new Vector2(0.80f, 0.14f), new Vector2(0.99f, 0.86f), Vector2.zero, Vector2.zero);

            RectTransform listContent;
            ScrollRect scroll = UiKit.Scroll(mainBody.transform, out listContent);
            UiKit.Anchor(scroll.gameObject, new Vector2(0f, 0f), new Vector2(1f, 0.90f), Vector2.zero, Vector2.zero);

            List<SocialNotification> notes = SocialStore.SnapshotNotifications(null);
            if (notes.Count == 0)
            {
                AddInfoRow(listContent, "还没有通知。", 60f);
                return;
            }

            for (int i = 0; i < notes.Count; i++)
            {
                SocialNotification n = notes[i];
                string chLabel = n.Channel == "online" ? "<color=#ff5fa2>[Skyline]</color> " : "<color=#a06bff>[Message]</color> ";
                string dot = n.Read ? "" : "<color=#ff5fa2>● </color>";
                string body = dot + chLabel + UiKit.Escape(n.Text) + "\n<color=#9a93ad><size=12>" + TimeFmt.Ago(n.Unix) + "</size></color>";

                SocialNotification captured = n;
                GameObject row = UiKit.CardRow(listContent, 72f, n.Read ? UiKit.Card : UiKit.Card2, n.Read ? UiKit.Line : UiKit.Purple, delegate
                {
                    lock (SocialStore.Sync)
                    {
                        captured.Read = true;
                    }
                    SocialStore.SaveNow();
                    if (!string.IsNullOrEmpty(captured.ContactId))
                    {
                        OpenChatByContactId(captured.ContactId);
                    }
                    else if (!string.IsNullOrEmpty(captured.PostId))
                    {
                        activeChannel = captured.Channel == "online" ? "online" : "local";
                        detailPostId = captured.PostId;
                        RefreshAll();
                    }
                    else
                    {
                        RefreshAll();
                    }
                });
                TextMeshProUGUI txt = UiKit.Text(row.transform, body, 15f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
                UiKit.Stretch(txt.gameObject, 14f, 4f, 14f, 4f);
            }
        }

        // ==========================================
        // 4. 我
        // ==========================================
        private void BuildProfileView()
        {
            RectTransform content;
            ScrollRect scroll = UiKit.Scroll(mainBody.transform, out content);
            UiKit.Stretch(scroll.gameObject, 0f, 0f, 0f, 0f);

            bool isOnline = activeChannel == "online";
            GameObject cover = UiKit.Row(content, 82f, isOnline ? new Color(0.32f, 0.14f, 0.34f, 1f) : new Color(0.18f, 0.22f, 0.36f, 1f), null);
            TextMeshProUGUI coverTxt = UiKit.Text(cover.transform, isOnline ? "Skyline  ·  M-chan" : "Message  ·  樱台公寓", 18f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.BottomLeft);
            UiKit.Stretch(coverTxt.gameObject, 16f, 10f, 16f, 10f);

            GameObject profileCard = UiKit.CardRow(content, 108f, UiKit.Card, UiKit.Line, null);
            GameObject av = UiKit.Avatar(profileCard.transform, isOnline ? "M" : "真", UiKit.Primary, 26f);
            UiKit.Anchor(av, new Vector2(0.03f, 0.5f), new Vector2(0.03f, 0.5f), new Vector2(0f, -28f), new Vector2(56f, 28f));

            TextMeshProUGUI pName = UiKit.Text(profileCard.transform, isOnline ? "M-chan" : "真菜香", 21f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(pName.gameObject, new Vector2(0.03f, 0.54f), new Vector2(0.74f, 0.90f), new Vector2(66f, 0f), Vector2.zero);

            Button editBtn = UiKit.BorderButton(profileCard.transform, editingProfile ? "收起编辑" : "编辑资料", 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                if (!editingProfile)
                {
                    lock (SocialStore.Sync)
                    {
                        editBio = isOnline
                            ? (SocialStore.Data != null ? SocialStore.Data.SkylineBio : "")
                            : (SocialStore.Data != null ? SocialStore.Data.LocalBio : "");
                        editPersona = SocialStore.Data != null ? SocialStore.Data.PlayerPersona : "";
                    }
                    editingProfile = true;
                }
                else
                {
                    editingProfile = false;
                }
                RefreshAll();
            });
            UiKit.Anchor(editBtn.gameObject, new Vector2(0.76f, 0.56f), new Vector2(0.97f, 0.88f), Vector2.zero, Vector2.zero);

            string savedBio = "";
            lock (SocialStore.Sync)
            {
                if (SocialStore.Data != null)
                {
                    savedBio = isOnline ? SocialStore.Data.SkylineBio : SocialStore.Data.LocalBio;
                }
            }
            string pDesc = !string.IsNullOrWhiteSpace(savedBio)
                ? savedBio
                : (isOnline ? "深夜散步与随拍 · 匿名账号" : "樱台公寓普通住户 · 日常记录");
            TextMeshProUGUI pBio = UiKit.Text(profileCard.transform, UiKit.Escape(pDesc), 14f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(pBio.gameObject, new Vector2(0.03f, 0.12f), new Vector2(0.96f, 0.54f), new Vector2(66f, 0f), Vector2.zero);

            if (editingProfile)
            {
                GameObject ed = UiKit.CardRow(content, 206f, UiKit.Card2, UiKit.Purple, null);
                TextMeshProUGUI l1 = UiKit.Text(ed.transform, (isOnline ? "Skyline 简介" : "Message 现实简介"), 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(l1.gameObject, new Vector2(0.03f, 0.82f), new Vector2(0.97f, 0.96f), Vector2.zero, Vector2.zero);

                profileBioInput = UiKit.Input(ed.transform, "写一句账号个人简介...");
                profileBioInput.text = editBio ?? "";
                UiKit.Anchor(profileBioInput.gameObject, new Vector2(0.03f, 0.60f), new Vector2(0.97f, 0.81f), Vector2.zero, Vector2.zero);

                TextMeshProUGUI l2 = UiKit.Text(ed.transform, "AI 对你的人设印象（所有 NPC 聊天都会参考）", 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(l2.gameObject, new Vector2(0.03f, 0.44f), new Vector2(0.97f, 0.58f), Vector2.zero, Vector2.zero);

                profilePersonaInput = UiKit.Input(ed.transform, "描述你想扮演的双面设定...");
                profilePersonaInput.text = editPersona ?? "";
                UiKit.Anchor(profilePersonaInput.gameObject, new Vector2(0.03f, 0.22f), new Vector2(0.97f, 0.43f), Vector2.zero, Vector2.zero);

                Button saveProfBtn = UiKit.Button(ed.transform, "保存资料", 14f, UiKit.Primary, Color.white, delegate
                {
                    string nb = profileBioInput != null ? (profileBioInput.text ?? "").Trim() : (editBio ?? "").Trim();
                    string np = profilePersonaInput != null ? (profilePersonaInput.text ?? "").Trim() : (editPersona ?? "").Trim();
                    lock (SocialStore.Sync)
                    {
                        if (SocialStore.Data != null)
                        {
                            if (isOnline) SocialStore.Data.SkylineBio = nb;
                            else SocialStore.Data.LocalBio = nb;
                            SocialStore.Data.PlayerPersona = np;
                        }
                    }
                    SocialStore.SaveNow();
                    editingProfile = false;
                    ShowToast("个人资料与人设已保存");
                    RefreshAll();
                });
                UiKit.Anchor(saveProfBtn.gameObject, new Vector2(0.03f, 0.04f), new Vector2(0.48f, 0.19f), Vector2.zero, Vector2.zero);

                Button cancelProfBtn = UiKit.BorderButton(ed.transform, "取消", 14f, UiKit.Card, UiKit.Line, UiKit.Ink, delegate
                {
                    editingProfile = false;
                    RefreshAll();
                });
                UiKit.Anchor(cancelProfBtn.gameObject, new Vector2(0.52f, 0.04f), new Vector2(0.97f, 0.19f), Vector2.zero, Vector2.zero);
            }

            List<NpcContact> contacts = SocialStore.SnapshotContacts();
            int totalVisits = 0;
            for (int i = 0; i < contacts.Count; i++) totalVisits += contacts[i].Visits;

            List<SocialPost> myPosts = new List<SocialPost>();
            List<SocialPost> channelPosts = SocialStore.SnapshotPosts(activeChannel);
            for (int i = 0; i < channelPosts.Count; i++)
            {
                if (channelPosts[i].AuthorId == "me") myPosts.Add(channelPosts[i]);
            }

            GameObject statsRow = UiKit.Row(content, 72f, new Color(0f, 0f, 0f, 0f), null);
            BuildStatBox(statsRow.transform, 0.00f, 0.32f, contacts.Count.ToString(), "独立 NPC");
            BuildStatBox(statsRow.transform, 0.34f, 0.66f, totalVisits.ToString(), "线下见面");
            BuildStatBox(statsRow.transform, 0.68f, 1.00f, myPosts.Count.ToString(), "我的动态");

            AddSectionTitle(content, "NPC 关系一览");
            bool debugRel = Plugin.ShowRelationDebug != null && Plugin.ShowRelationDebug.Value;
            for (int i = 0; i < contacts.Count; i++)
            {
                NpcContact c = contacts[i];
                string cid = c.Id;
                GameObject row = UiKit.CardRow(content, debugRel ? 84f : 68f, UiKit.Card, UiKit.Line, delegate
                {
                    OpenChatByContactId(cid);
                });
                TextMeshProUGUI nTxt = UiKit.Text(row.transform, UiKit.Escape(c.Name) + "  <color=#9a93ad><size=13>" + UiKit.Escape(c.Tag) + "</size></color>", 17f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(nTxt.gameObject, new Vector2(0.03f, debugRel ? 0.54f : 0.48f), new Vector2(0.85f, 0.92f), Vector2.zero, Vector2.zero);

                if (debugRel)
                {
                    float pct;
                    string summary = c.NextStageSummary(out pct);
                    GameObject bar = UiKit.ProgressBar(row.transform, pct);
                    UiKit.Anchor(bar, new Vector2(0.03f, 0.22f), new Vector2(0.42f, 0.32f), Vector2.zero, Vector2.zero);

                    TextMeshProUGUI sTxt = UiKit.Text(row.transform, c.StageLabel() + " · " + UiKit.Escape(summary), 12f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
                    UiKit.Anchor(sTxt.gameObject, new Vector2(0.45f, 0.12f), new Vector2(0.97f, 0.44f), Vector2.zero, Vector2.zero);
                }
                else
                {
                    TextMeshProUGUI sTxt = UiKit.Text(row.transform, "线下见面 " + c.Visits + " 次 · 点击打开聊天", 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
                    UiKit.Anchor(sTxt.gameObject, new Vector2(0.03f, 0.12f), new Vector2(0.95f, 0.46f), Vector2.zero, Vector2.zero);
                }
            }

            AddSectionTitle(content, "我的帖子");
            if (myPosts.Count == 0)
            {
                AddInfoRow(content, "还没有发过动态。", 48f);
            }
            else
            {
                for (int i = 0; i < myPosts.Count; i++)
                {
                    BuildPostCard(content, myPosts[i], true);
                }
            }
        }

        private void BuildStatBox(Transform parent, float x0, float x1, string value, string label)
        {
            GameObject box = UiKit.CardPanel(parent, "Stat", UiKit.Card, UiKit.Line, 1.5f);
            box.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(box, new Vector2(x0, 0f), new Vector2(x1, 1f), Vector2.zero, Vector2.zero);
            TextMeshProUGUI vTxt = UiKit.Text(box.transform, value, 21f, UiKit.Ink, TextAlignmentOptions.Center);
            UiKit.Anchor(vTxt.gameObject, new Vector2(0f, 0.42f), new Vector2(1f, 0.92f), Vector2.zero, Vector2.zero);
            TextMeshProUGUI lTxt = UiKit.Text(box.transform, label, 13f, UiKit.Muted, TextAlignmentOptions.Center);
            UiKit.Anchor(lTxt.gameObject, new Vector2(0f, 0.08f), new Vector2(1f, 0.44f), Vector2.zero, Vector2.zero);
        }

        // ==========================================
        // 5. 设置（清晰逐行布局 + 剪贴板粘贴 + 草稿保留）
        // ==========================================
        private void BuildSettingsView()
        {
            if (!cfgInitialized)
            {
                cfgInitialized = true;
                editAiEnabled = Plugin.AiEnabled != null && Plugin.AiEnabled.Value;
                editShowRelDebug = Plugin.ShowRelationDebug != null && Plugin.ShowRelationDebug.Value;
                editShowNpcHud = Plugin.ShowNpcHud == null || Plugin.ShowNpcHud.Value;
                editEnableShutterFlash = Plugin.EnableShutterFlash == null || Plugin.EnableShutterFlash.Value;
                editAutoEncounters = Plugin.AutoEncounters != null && Plugin.AutoEncounters.Value;
                editProactiveDms = Plugin.ProactiveDms != null && Plugin.ProactiveDms.Value;
                editAutoAmbientFeed = Plugin.AutoAmbientFeed != null && Plugin.AutoAmbientFeed.Value;
                editEnableIntimateMode = Plugin.EnableIntimateMode != null && Plugin.EnableIntimateMode.Value;
                editEnableWitnessPosts = Plugin.EnableWitnessPosts != null && Plugin.EnableWitnessPosts.Value;
                editWitnessAutoMosaic = Plugin.WitnessAutoMosaicFace != null && Plugin.WitnessAutoMosaicFace.Value;
                editUseVisualExposure = Plugin.UseVisualExposureBridge == null || Plugin.UseVisualExposureBridge.Value;
                editPauseBackground = Plugin.PauseBackgroundEvents != null && Plugin.PauseBackgroundEvents.Value;
                editApiUrl = Plugin.AiApiUrl != null ? (Plugin.AiApiUrl.Value ?? "") : "";
                editApiKey = Plugin.AiApiKey != null ? (Plugin.AiApiKey.Value ?? "") : "";
                editModel = Plugin.AiModel != null ? (Plugin.AiModel.Value ?? "") : "";
                int rawChatCtx = Plugin.AiContextChatCount != null ? Plugin.AiContextChatCount.Value : 40;
                if (rawChatCtx < 10) rawChatCtx = 10;
                if (rawChatCtx > 120) rawChatCtx = 120;
                editContextChatCount = rawChatCtx;
                int rawMemCtx = Plugin.AiContextMemoryCount != null ? Plugin.AiContextMemoryCount.Value : 24;
                if (rawMemCtx < 6) rawMemCtx = 6;
                if (rawMemCtx > 60) rawMemCtx = 60;
                editContextMemoryCount = rawMemCtx;
                editJudgeEnabled = Plugin.JudgeEnabled != null && Plugin.JudgeEnabled.Value;
                editJudgeVision = Plugin.JudgeVisionEnabled != null && Plugin.JudgeVisionEnabled.Value;
                editJudgeUrl = Plugin.JudgeApiUrl != null ? (Plugin.JudgeApiUrl.Value ?? "") : "";
                editJudgeKey = Plugin.JudgeApiKey != null ? (Plugin.JudgeApiKey.Value ?? "") : "";
                editJudgeModel = Plugin.JudgeModel != null ? (Plugin.JudgeModel.Value ?? "") : "";
                editCustomPrompt = Plugin.CustomSystemPrefix != null ? (Plugin.CustomSystemPrefix.Value ?? "") : "";
                editCustomPromptMode = Plugin.CustomPromptMode != null ? (Plugin.CustomPromptMode.Value ?? "prepend") : "prepend";
                editCustomPromptJudge = Plugin.CustomPromptApplyToJudge == null || Plugin.CustomPromptApplyToJudge.Value;
                editToggleKey = Plugin.ToggleKey != null ? (Plugin.ToggleKey.Value ?? "J") : "J";
                editCameraKey = Plugin.CameraKey != null ? (Plugin.CameraKey.Value ?? "P") : "P";
                editBlockGameShortcuts = Plugin.BlockGameShortcuts == null || Plugin.BlockGameShortcuts.Value;
            }

            RectTransform content;
            ScrollRect scroll = UiKit.Scroll(mainBody.transform, out content);
            UiKit.Stretch(scroll.gameObject, 0f, 0f, 0f, 0f);

            AddSectionTitle(content, "主接口：写手模型 [AI]（专注纯文本对话与发帖）");
            AddSettingsLabel(content, ChatService.GetSessionUsageSummary() + " · 费用参考：实测一周高频测试仅约 ￥0.28（也可换免费模型 ￥0 玩）");

            // Row 1: AI toggle
            GameObject rowAiToggle = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button aiToggle = UiKit.ToggleButton(rowAiToggle.transform, "启用 OpenAI 兼容接口（关闭则走本地测试回复）", editAiEnabled, delegate
            {
                editAiEnabled = !editAiEnabled;
                RefreshAll();
            });
            UiKit.Stretch(aiToggle.gameObject, 0f, 0f, 0f, 0f);

            // Row 2-3: API URL + Paste
            AddSettingsLabel(content, "接口地址（OpenAI 兼容，如 https://api.openai.com/v1 或 .../chat/completions）");
            GameObject rowUrl = UiKit.Row(content, 46f, new Color(0f, 0f, 0f, 0f), null);
            cfgUrlInput = UiKit.Input(rowUrl.transform, "https://.../v1/chat/completions");
            cfgUrlInput.text = editApiUrl ?? "";
            UiKit.Anchor(cfgUrlInput.gameObject, new Vector2(0f, 0f), new Vector2(0.84f, 1f), Vector2.zero, Vector2.zero);

            Button pasteUrlBtn = UiKit.BorderButton(rowUrl.transform, "粘贴", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                string clip = ReadClipboard();
                if (string.IsNullOrEmpty(clip))
                {
                    ShowToast("剪贴板为空");
                    return;
                }
                SyncSettingsDraftFromInputs();
                editApiUrl = clip;
                RefreshAll();
                ShowToast("已粘贴接口地址");
            });
            UiKit.Anchor(pasteUrlBtn.gameObject, new Vector2(0.855f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            // Row 4-5: API Key + Show/Hide + Paste
            AddSettingsLabel(content, "API Key（仅保存在本地 NpcSocial.cfg，不写日志/存档）");
            GameObject rowKey = UiKit.Row(content, 46f, new Color(0f, 0f, 0f, 0f), null);
            cfgKeyInput = UiKit.Input(rowKey.transform, "sk-...（留空则使用本地测试回复）", !showApiKeyPlain);
            cfgKeyInput.text = editApiKey ?? "";
            UiKit.Anchor(cfgKeyInput.gameObject, new Vector2(0f, 0f), new Vector2(0.70f, 1f), Vector2.zero, Vector2.zero);

            Button eyeBtn = UiKit.BorderButton(rowKey.transform, showApiKeyPlain ? "隐藏" : "显示", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                showApiKeyPlain = !showApiKeyPlain;
                RefreshAll();
            });
            UiKit.Anchor(eyeBtn.gameObject, new Vector2(0.715f, 0f), new Vector2(0.84f, 1f), Vector2.zero, Vector2.zero);

            Button pasteKeyBtn = UiKit.BorderButton(rowKey.transform, "粘贴", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                string clip = ReadClipboard();
                if (string.IsNullOrEmpty(clip))
                {
                    ShowToast("剪贴板为空");
                    return;
                }
                SyncSettingsDraftFromInputs();
                editApiKey = clip;
                RefreshAll();
                ShowToast("已粘贴 API Key");
            });
            UiKit.Anchor(pasteKeyBtn.gameObject, new Vector2(0.855f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            // Row 6-7: Model + Paste
            AddSettingsLabel(content, "模型名称");
            GameObject rowModel = UiKit.Row(content, 46f, new Color(0f, 0f, 0f, 0f), null);
            cfgModelInput = UiKit.Input(rowModel.transform, "例如 gpt-4o-mini / gemini-3-flash / qwen2.5");
            cfgModelInput.text = editModel ?? "";
            UiKit.Anchor(cfgModelInput.gameObject, new Vector2(0f, 0f), new Vector2(0.84f, 1f), Vector2.zero, Vector2.zero);

            Button pasteModelBtn = UiKit.BorderButton(rowModel.transform, "粘贴", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                string clip = ReadClipboard();
                if (string.IsNullOrEmpty(clip))
                {
                    ShowToast("剪贴板为空");
                    return;
                }
                SyncSettingsDraftFromInputs();
                editModel = clip;
                RefreshAll();
                ShowToast("已粘贴模型名");
            });
            UiKit.Anchor(pasteModelBtn.gameObject, new Vector2(0.855f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            string ctxPresetLabel;
            if (editContextMemoryCount == 24 && editContextChatCount == 40) ctxPresetLabel = "标准（24 条记忆 / 40 条聊天）";
            else if (editContextMemoryCount == 40 && editContextChatCount == 60) ctxPresetLabel = "增强（40 条记忆 / 60 条聊天）";
            else if (editContextMemoryCount == 60 && editContextChatCount == 100) ctxPresetLabel = "超长（60 条记忆 / 100 条聊天）";
            else ctxPresetLabel = "自定义（" + editContextMemoryCount + " 条记忆 / " + editContextChatCount + " 条聊天）";

            GameObject rowCtxPreset = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button ctxPresetBtn = UiKit.BorderButton(rowCtxPreset.transform, "上下文与记忆容量：" + ctxPresetLabel + "（点击切换）", 13.5f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                SyncSettingsDraftFromInputs();
                if (editContextMemoryCount == 24 && editContextChatCount == 40)
                {
                    editContextMemoryCount = 40;
                    editContextChatCount = 60;
                }
                else if (editContextMemoryCount == 40 && editContextChatCount == 60)
                {
                    editContextMemoryCount = 60;
                    editContextChatCount = 100;
                }
                else
                {
                    editContextMemoryCount = 24;
                    editContextChatCount = 40;
                }
                RefreshAll();
            });
            UiKit.Stretch(ctxPresetBtn.gameObject, 0f, 0f, 0f, 0f);

            // Custom System Prompt section (placed high so players find it immediately)
            AddSectionTitle(content, "系统核心提示词 / 自定义指令 [AI_Prompt]（防审查拒答/调教人设）");
            AddSettingsLabel(content, "短提示词直接粘贴到下方；长文本请编辑 config\\NpcSocial\\custom_prompt.txt");
            GameObject rowPrompt = UiKit.Row(content, 46f, new Color(0f, 0f, 0f, 0f), null);
            cfgCustomPromptInput = UiKit.Input(rowPrompt.transform, "留空使用内置提示词；可粘贴自定义系统前缀 / 创作规则...");
            cfgCustomPromptInput.text = editCustomPrompt ?? "";
            UiKit.Anchor(cfgCustomPromptInput.gameObject, new Vector2(0f, 0f), new Vector2(0.70f, 1f), Vector2.zero, Vector2.zero);

            Button pastePromptBtn = UiKit.BorderButton(rowPrompt.transform, "粘贴", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                string clip = ReadClipboard();
                if (string.IsNullOrEmpty(clip))
                {
                    ShowToast("剪贴板为空");
                    return;
                }
                SyncSettingsDraftFromInputs();
                editCustomPrompt = clip;
                RefreshAll();
                ShowToast("已粘贴自定义提示词（" + clip.Length + " 字）");
            });
            UiKit.Anchor(pastePromptBtn.gameObject, new Vector2(0.715f, 0f), new Vector2(0.84f, 1f), Vector2.zero, Vector2.zero);

            Button clearPromptBtn = UiKit.BorderButton(rowPrompt.transform, "清空", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                editCustomPrompt = "";
                if (cfgCustomPromptInput != null) cfgCustomPromptInput.text = "";
                RefreshAll();
                ShowToast("已清空自定义提示词（点保存生效）");
            });
            UiKit.Anchor(clearPromptBtn.gameObject, new Vector2(0.855f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            GameObject rowPromptMode = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            string normPMode = (editCustomPromptMode ?? "prepend").Trim().ToLowerInvariant();
            string modeDesc = normPMode == "append"
                ? "生效方式：后置追加 (append)"
                : (normPMode == "replace" ? "生效方式：替换角色模板 (replace)" : "生效方式：前置注入 (prepend)");
            Button promptModeBtn = UiKit.BorderButton(rowPromptMode.transform, modeDesc, 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                SyncSettingsDraftFromInputs();
                string m = (editCustomPromptMode ?? "prepend").Trim().ToLowerInvariant();
                if (m == "prepend") editCustomPromptMode = "append";
                else if (m == "append") editCustomPromptMode = "replace";
                else editCustomPromptMode = "prepend";
                RefreshAll();
            });
            UiKit.Anchor(promptModeBtn.gameObject, new Vector2(0f, 0.04f), new Vector2(0.64f, 0.96f), Vector2.zero, Vector2.zero);

            Button reloadPromptBtn = UiKit.BorderButton(rowPromptMode.transform, "热重载 custom_prompt.txt", 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                string res = ChatService.ReloadCustomPromptFile();
                ShowToast(res);
            });
            UiKit.Anchor(reloadPromptBtn.gameObject, new Vector2(0.66f, 0.04f), new Vector2(1f, 0.96f), Vector2.zero, Vector2.zero);

            GameObject rowPromptJudge = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button promptJudgeToggle = UiKit.ToggleButton(rowPromptJudge.transform, "同时注入副接口（裁判/识图/后台生成防拒答）", editCustomPromptJudge, delegate
            {
                editCustomPromptJudge = !editCustomPromptJudge;
                RefreshAll();
            });
            UiKit.Stretch(promptJudgeToggle.gameObject, 0f, 0f, 0f, 0f);

            // Judge / Memory / Vision section
            AddSectionTitle(content, "副接口：裁判 / 记忆 / 识图模型 [AI_Judge]（留空自动复用主接口）");

            GameObject rowJudgeToggle = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button judgeToggle = UiKit.ToggleButton(rowJudgeToggle.transform, "启用独立后台判定与记忆分析（不拖慢聊天气泡）", editJudgeEnabled, delegate
            {
                editJudgeEnabled = !editJudgeEnabled;
                RefreshAll();
            });
            UiKit.Stretch(judgeToggle.gameObject, 0f, 0f, 0f, 0f);

            GameObject rowVisionToggle = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button visionToggle = UiKit.ToggleButton(rowVisionToggle.transform, "拍照时启用多模态识图（让 NPC 看懂 3D 截图）", editJudgeVision, delegate
            {
                editJudgeVision = !editJudgeVision;
                RefreshAll();
            });
            UiKit.Stretch(visionToggle.gameObject, 0f, 0f, 0f, 0f);

            AddSettingsLabel(content, "裁判接口地址（留空则复用主接口地址）");
            GameObject rowJUrl = UiKit.Row(content, 46f, new Color(0f, 0f, 0f, 0f), null);
            cfgJudgeUrlInput = UiKit.Input(rowJUrl.transform, "留空自动复用 [AI] ApiUrl");
            cfgJudgeUrlInput.text = editJudgeUrl ?? "";
            UiKit.Anchor(cfgJudgeUrlInput.gameObject, new Vector2(0f, 0f), new Vector2(0.84f, 1f), Vector2.zero, Vector2.zero);

            Button pasteJUrlBtn = UiKit.BorderButton(rowJUrl.transform, "粘贴", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                string clip = ReadClipboard();
                if (string.IsNullOrEmpty(clip))
                {
                    ShowToast("剪贴板为空");
                    return;
                }
                SyncSettingsDraftFromInputs();
                editJudgeUrl = clip;
                RefreshAll();
                ShowToast("已粘贴裁判接口地址");
            });
            UiKit.Anchor(pasteJUrlBtn.gameObject, new Vector2(0.855f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            AddSettingsLabel(content, "裁判 API Key（留空则复用主接口 Key）");
            GameObject rowJKey = UiKit.Row(content, 46f, new Color(0f, 0f, 0f, 0f), null);
            cfgJudgeKeyInput = UiKit.Input(rowJKey.transform, "留空自动复用 [AI] ApiKey", !showJudgeKeyPlain);
            cfgJudgeKeyInput.text = editJudgeKey ?? "";
            UiKit.Anchor(cfgJudgeKeyInput.gameObject, new Vector2(0f, 0f), new Vector2(0.70f, 1f), Vector2.zero, Vector2.zero);

            Button jEyeBtn = UiKit.BorderButton(rowJKey.transform, showJudgeKeyPlain ? "隐藏" : "显示", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                showJudgeKeyPlain = !showJudgeKeyPlain;
                RefreshAll();
            });
            UiKit.Anchor(jEyeBtn.gameObject, new Vector2(0.715f, 0f), new Vector2(0.84f, 1f), Vector2.zero, Vector2.zero);

            Button pasteJKeyBtn = UiKit.BorderButton(rowJKey.transform, "粘贴", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                string clip = ReadClipboard();
                if (string.IsNullOrEmpty(clip))
                {
                    ShowToast("剪贴板为空");
                    return;
                }
                SyncSettingsDraftFromInputs();
                editJudgeKey = clip;
                RefreshAll();
                ShowToast("已粘贴裁判 Key");
            });
            UiKit.Anchor(pasteJKeyBtn.gameObject, new Vector2(0.855f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            AddSettingsLabel(content, "裁判 / 识图模型名称（推荐 gemini-3.1-flash-lite；留空复用主模型）");
            GameObject rowJModel = UiKit.Row(content, 46f, new Color(0f, 0f, 0f, 0f), null);
            cfgJudgeModelInput = UiKit.Input(rowJModel.transform, "例如 gemini-3.1-flash-lite / gemini-3.5-flash-lite");
            cfgJudgeModelInput.text = editJudgeModel ?? "";
            UiKit.Anchor(cfgJudgeModelInput.gameObject, new Vector2(0f, 0f), new Vector2(0.84f, 1f), Vector2.zero, Vector2.zero);

            Button pasteJModelBtn = UiKit.BorderButton(rowJModel.transform, "粘贴", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                string clip = ReadClipboard();
                if (string.IsNullOrEmpty(clip))
                {
                    ShowToast("剪贴板为空");
                    return;
                }
                SyncSettingsDraftFromInputs();
                editJudgeModel = clip;
                RefreshAll();
                ShowToast("已粘贴裁判模型名");
            });
            UiKit.Anchor(pasteJModelBtn.gameObject, new Vector2(0.855f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            // Row 8: Debug relation, HUD & ambient toggles
            GameObject rowRelDbg = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button relDbgToggle = UiKit.ToggleButton(rowRelDbg.transform, "显示关系数值与调试进度条", editShowRelDebug, delegate
            {
                editShowRelDebug = !editShowRelDebug;
                RefreshAll();
            });
            UiKit.Stretch(relDbgToggle.gameObject, 0f, 0f, 0f, 0f);

            GameObject rowNpcHud = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button npcHudToggle = UiKit.ToggleButton(rowNpcHud.transform, "3D 场景中显示简洁 NPC 指引标与角标（近身自动隐藏）", editShowNpcHud, delegate
            {
                editShowNpcHud = !editShowNpcHud;
                RefreshAll();
            });
            UiKit.Stretch(npcHudToggle.gameObject, 0f, 0f, 0f, 0f);

            GameObject rowFlash = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button flashToggle = UiKit.ToggleButton(rowFlash.transform, "拍照确认时显示快门白色闪光特效", editEnableShutterFlash, delegate
            {
                editEnableShutterFlash = !editEnableShutterFlash;
                RefreshAll();
            });
            UiKit.Stretch(flashToggle.gameObject, 0f, 0f, 0f, 0f);

            AddSectionTitle(content, "游戏内互动与偶遇开关");

            GameObject rowPauseBg = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button pauseBgToggle = UiKit.ToggleButton(rowPauseBg.transform, "免打扰 / 暂停后台活动（暂停主动私信、偶遇、自动刷帖与路人偷拍，零后台 AI 消耗）", editPauseBackground, delegate
            {
                editPauseBackground = !editPauseBackground;
                RefreshAll();
            });
            UiKit.Stretch(pauseBgToggle.gameObject, 0f, 0f, 0f, 0f);

            GameObject rowEnc = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button encToggle = UiKit.ToggleButton(rowEnc.transform, "进入常去地点时概率偶遇 NPC（安全状态自动判断）", editAutoEncounters, delegate
            {
                editAutoEncounters = !editAutoEncounters;
                RefreshAll();
            });
            UiKit.Stretch(encToggle.gameObject, 0f, 0f, 0f, 0f);

            GameObject rowProDm = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button proDmToggle = UiKit.ToggleButton(rowProDm.transform, "允许 NPC 在换地点或夜晚主动发私信联系", editProactiveDms, delegate
            {
                editProactiveDms = !editProactiveDms;
                RefreshAll();
            });
            UiKit.Stretch(proDmToggle.gameObject, 0f, 0f, 0f, 0f);

            GameObject rowAmbFeed = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button ambFeedToggle = UiKit.ToggleButton(rowAmbFeed.transform, "自动由 AI 定时刷新 Skyline 背景板社区动态", editAutoAmbientFeed, delegate
            {
                editAutoAmbientFeed = !editAutoAmbientFeed;
                RefreshAll();
            });
            UiKit.Stretch(ambFeedToggle.gameObject, 0f, 0f, 0f, 0f);

            GameObject rowIntimate = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button intimateToggle = UiKit.ToggleButton(rowIntimate.transform, "启用「亲密」阶段 3D 高阶互动（需好感≥80/信任≥60/欲望≥70）", editEnableIntimateMode, delegate
            {
                editEnableIntimateMode = !editEnableIntimateMode;
                RefreshAll();
            });
            UiKit.Stretch(intimateToggle.gameObject, 0f, 0f, 0f, 0f);

            GameObject rowWitness = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button witnessToggle = UiKit.ToggleButton(rowWitness.transform, "暴露被发现时，允许路人静默偷拍并发布到 Skyline", editEnableWitnessPosts, delegate
            {
                editEnableWitnessPosts = !editEnableWitnessPosts;
                RefreshAll();
            });
            UiKit.Stretch(witnessToggle.gameObject, 0f, 0f, 0f, 0f);

            GameObject rowWitnessMosaic = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button witnessMosaicToggle = UiKit.ToggleButton(rowWitnessMosaic.transform, "路人偷拍发帖时自动给主角面部打马赛克（视为未露脸）", editWitnessAutoMosaic, delegate
            {
                editWitnessAutoMosaic = !editWitnessAutoMosaic;
                RefreshAll();
            });
            UiKit.Stretch(witnessMosaicToggle.gameObject, 0f, 0f, 0f, 0f);

            bool veDetected = VisualExposureBridge.IsPluginDetected();
            string veLabel = veDetected
                ? "联动工坊视觉判定（已检测到 SfmFix.VisualExposure）"
                : "联动工坊视觉判定（未检测到插件，自动走内置判定）";
            GameObject rowVeBridge = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button veBridgeToggle = UiKit.ToggleButton(rowVeBridge.transform, veLabel, editUseVisualExposure, delegate
            {
                editUseVisualExposure = !editUseVisualExposure;
                RefreshAll();
            });
            UiKit.Stretch(veBridgeToggle.gameObject, 0f, 0f, 0f, 0f);

            // Row 9: Save & Test buttons
            GameObject rowActions = UiKit.Row(content, 48f, new Color(0f, 0f, 0f, 0f), null);
            Button saveBtn = UiKit.Button(rowActions.transform, "保存全部设置", 15f, UiKit.Primary, Color.white, SaveSettingsFromUi);
            UiKit.Anchor(saveBtn.gameObject, new Vector2(0f, 0f), new Vector2(0.36f, 1f), Vector2.zero, Vector2.zero);

            Button testBtn = UiKit.BorderButton(rowActions.transform, "检测写手", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                SaveSettingsFromUi();
                ShowToast("正在测试写手接口...");
                ChatService.TestAiConnection(delegate(bool ok, string msg)
                {
                    ShowToast(msg);
                });
            });
            UiKit.Anchor(testBtn.gameObject, new Vector2(0.38f, 0f), new Vector2(0.68f, 1f), Vector2.zero, Vector2.zero);

            Button testJudgeBtn = UiKit.BorderButton(rowActions.transform, "检测裁判", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                SaveSettingsFromUi();
                ShowToast("正在测试裁判接口...");
                ChatService.TestJudgeConnection(delegate(bool ok, string msg)
                {
                    ShowToast(msg);
                });
            });
            UiKit.Anchor(testJudgeBtn.gameObject, new Vector2(0.70f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            // Data, Hotkeys & Granular Save Management
            AddSectionTitle(content, "快捷键设置（保存后生效，如 J / P / K / F8）");
            GameObject rowKeys = UiKit.Row(content, 46f, new Color(0f, 0f, 0f, 0f), null);
            TextMeshProUGUI kLbl1 = UiKit.Text(rowKeys.transform, "手机开关:", 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(kLbl1.gameObject, new Vector2(0f, 0f), new Vector2(0.18f, 1f), Vector2.zero, Vector2.zero);
            cfgToggleKeyInput = UiKit.Input(rowKeys.transform, "J");
            cfgToggleKeyInput.text = editToggleKey ?? "J";
            UiKit.Anchor(cfgToggleKeyInput.gameObject, new Vector2(0.19f, 0.05f), new Vector2(0.46f, 0.95f), Vector2.zero, Vector2.zero);

            TextMeshProUGUI kLbl2 = UiKit.Text(rowKeys.transform, "自由拍照:", 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(kLbl2.gameObject, new Vector2(0.52f, 0f), new Vector2(0.70f, 1f), Vector2.zero, Vector2.zero);
            cfgCamKeyInput = UiKit.Input(rowKeys.transform, "P");
            cfgCamKeyInput.text = editCameraKey ?? "P";
            UiKit.Anchor(cfgCamKeyInput.gameObject, new Vector2(0.71f, 0.05f), new Vector2(1f, 0.95f), Vector2.zero, Vector2.zero);

            GameObject rowBlockKeys = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            Button blockKeysToggle = UiKit.ToggleButton(rowBlockKeys.transform, "打开手机时屏蔽游戏菜单与已适配插件热键（不影响打字）", editBlockGameShortcuts, delegate
            {
                editBlockGameShortcuts = !editBlockGameShortcuts;
                RefreshAll();
            });
            UiKit.Stretch(blockKeysToggle.gameObject, 0f, 0f, 0f, 0f);

            AddSectionTitle(content, "分项清理数据（只清对应项目，不重置整体存档）");
            List<NpcContact> npcsForClear = SocialStore.SnapshotContacts();
            for (int start = 0; start < npcsForClear.Count; start += 3)
            {
                GameObject rowClearChat = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
                int rowCount = Math.Min(3, npcsForClear.Count - start);
                float cw = 1f / rowCount;
                for (int i = 0; i < rowCount; i++)
                {
                    NpcContact nc = npcsForClear[start + i];
                    string ck = "chat_" + nc.Id;
                    bool armed = confirmClearKey == ck;
                    string cid = nc.Id;
                    string cname = nc.Name;
                    Button cBtn = UiKit.BorderButton(rowClearChat.transform, armed ? ("确认清" + cname + "?") : ("清" + cname + "聊天"), 13f, armed ? UiKit.Danger : UiKit.Card2, armed ? UiKit.Danger : UiKit.Line, UiKit.Ink, delegate
                    {
                        if (confirmClearKey != ck)
                        {
                            confirmClearKey = ck;
                            RefreshAll();
                            return;
                        }
                        confirmClearKey = "";
                        SocialStore.ClearContactChat(cid);
                        ShowToast("已清空 " + cname + " 的聊天记录");
                        RefreshAll();
                    });
                    UiKit.Anchor(cBtn.gameObject, new Vector2(i * cw + 0.005f, 0.04f), new Vector2((i + 1) * cw - 0.005f, 0.96f), Vector2.zero, Vector2.zero);
                }
            }

            GameObject rowClearFeed = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            bool armPosts = confirmClearKey == "posts";
            Button clrPostsBtn = UiKit.BorderButton(rowClearFeed.transform, armPosts ? "确认清空全部动态?" : "仅清空全部动态", 13f, armPosts ? UiKit.Danger : UiKit.Card2, armPosts ? UiKit.Danger : UiKit.Line, UiKit.Ink, delegate
            {
                if (confirmClearKey != "posts") { confirmClearKey = "posts"; RefreshAll(); return; }
                confirmClearKey = "";
                SocialStore.ClearAllPosts();
                ShowToast("已清空动态列表");
                RefreshAll();
            });
            UiKit.Anchor(clrPostsBtn.gameObject, new Vector2(0f, 0.04f), new Vector2(0.485f, 0.96f), Vector2.zero, Vector2.zero);

            bool armRooms = confirmClearKey == "rooms";
            Button clrRoomsBtn = UiKit.BorderButton(rowClearFeed.transform, armRooms ? "确认重设默认群聊?" : "重设默认群聊", 13f, armRooms ? UiKit.Danger : UiKit.Card2, armRooms ? UiKit.Danger : UiKit.Line, UiKit.Ink, delegate
            {
                if (confirmClearKey != "rooms") { confirmClearKey = "rooms"; RefreshAll(); return; }
                confirmClearKey = "";
                SocialStore.ClearAllRooms();
                activeRoomId = null;
                ShowToast("已重设为默认群聊");
                RefreshAll();
            });
            UiKit.Anchor(clrRoomsBtn.gameObject, new Vector2(0.515f, 0.04f), new Vector2(1f, 0.96f), Vector2.zero, Vector2.zero);

            GameObject rowClearDyn = UiKit.Row(content, 44f, new Color(0f, 0f, 0f, 0f), null);
            int dynCount = SocialStore.CountDynamicContacts();
            bool armDyn = confirmClearKey == "dynamic";
            Button clrDynBtn = UiKit.BorderButton(rowClearDyn.transform, armDyn ? "确认清空全部已转正联系人?" : ("清空已转正的新联系人（当前 " + dynCount + " 人）"), 13f, armDyn ? UiKit.Danger : UiKit.Card2, armDyn ? UiKit.Danger : UiKit.Line, UiKit.Ink, delegate
            {
                if (confirmClearKey != "dynamic") { confirmClearKey = "dynamic"; RefreshAll(); return; }
                confirmClearKey = "";
                int removedDyn = SocialStore.ClearDynamicContacts();
                if (chatContactId != null && SocialStore.ContactById(chatContactId) == null) chatContactId = null;
                ShowToast("已移除 " + removedDyn + " 位动态转正联系人（保留 3 位核心 NPC）");
                RefreshAll();
            });
            UiKit.Stretch(clrDynBtn.gameObject, 0f, 2f, 0f, 2f);

            AddSectionTitle(content, "存档路径与完整重置");
            string hotkey = Plugin.ToggleKey != null ? Plugin.ToggleKey.Value.ToUpper() : "J";
            string camKey = Plugin.CameraKey != null ? Plugin.CameraKey.Value.ToUpper() : "P";
            GameObject dataCard = UiKit.CardRow(content, 82f, UiKit.Card, UiKit.Line, null);
            TextMeshProUGUI pathTxt = UiKit.Text(dataCard.transform, "手机开关：" + UiKit.Escape(hotkey) + " · 自由拍照：" + UiKit.Escape(camKey) + "（轻按流动 / 长按时停）\n存档路径：" + UiKit.Escape(SocialStore.SaveFilePath), 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            UiKit.Stretch(pathTxt.gameObject, 14f, 6f, 14f, 6f);

            GameObject resetRow = UiKit.Row(content, 48f, new Color(0f, 0f, 0f, 0f), null);
            Button resetBtn = UiKit.Button(
                resetRow.transform,
                confirmReset ? "确认重置？再点一次" : "重置全部测试存档",
                15f,
                confirmReset ? UiKit.Danger : UiKit.Card2,
                Color.white,
                delegate
                {
                    if (!confirmReset)
                    {
                        confirmReset = true;
                        RefreshAll();
                        return;
                    }
                    confirmReset = false;
                    NpcPresenceManager.CancelOrEndEarly();
                    SocialStore.ResetToDefault();
                    chatContactId = null;
                    activeRoomId = null;
                    detailPostId = null;
                    noticeText = "";
                    RefreshAll();
                    ShowToast("已重置为默认 3 名 NPC 存档");
                });
            UiKit.Anchor(resetBtn.gameObject, new Vector2(0f, 0f), new Vector2(0.45f, 1f), Vector2.zero, Vector2.zero);
        }

        private void AddSettingsLabel(Transform parent, string text)
        {
            GameObject row = UiKit.Row(parent, 22f, new Color(0f, 0f, 0f, 0f), null);
            TextMeshProUGUI lbl = UiKit.Text(row.transform, UiKit.Escape(text), 13f, UiKit.Muted, TextAlignmentOptions.BottomLeft);
            UiKit.Stretch(lbl.gameObject, 2f, 0f, 2f, 0f);
        }

        private static string ReadClipboard()
        {
            try
            {
                string s = GUIUtility.systemCopyBuffer;
                return string.IsNullOrWhiteSpace(s) ? "" : s.Trim();
            }
            catch
            {
                return "";
            }
        }

        private void SaveSettingsFromUi()
        {
            SyncSettingsDraftFromInputs();

            if (Plugin.AiEnabled != null) Plugin.AiEnabled.Value = editAiEnabled;
            if (Plugin.ShowRelationDebug != null) Plugin.ShowRelationDebug.Value = editShowRelDebug;
            if (Plugin.ShowNpcHud != null) Plugin.ShowNpcHud.Value = editShowNpcHud;
            if (Plugin.EnableShutterFlash != null) Plugin.EnableShutterFlash.Value = editEnableShutterFlash;
            if (Plugin.AutoEncounters != null) Plugin.AutoEncounters.Value = editAutoEncounters;
            if (Plugin.ProactiveDms != null) Plugin.ProactiveDms.Value = editProactiveDms;
            if (Plugin.AutoAmbientFeed != null) Plugin.AutoAmbientFeed.Value = editAutoAmbientFeed;
            if (Plugin.EnableIntimateMode != null) Plugin.EnableIntimateMode.Value = editEnableIntimateMode;
            if (Plugin.EnableWitnessPosts != null) Plugin.EnableWitnessPosts.Value = editEnableWitnessPosts;
            if (Plugin.WitnessAutoMosaicFace != null) Plugin.WitnessAutoMosaicFace.Value = editWitnessAutoMosaic;
            if (Plugin.UseVisualExposureBridge != null) Plugin.UseVisualExposureBridge.Value = editUseVisualExposure;
            if (Plugin.PauseBackgroundEvents != null) Plugin.PauseBackgroundEvents.Value = editPauseBackground;
            if (Plugin.AiApiUrl != null) Plugin.AiApiUrl.Value = (editApiUrl ?? "").Trim();
            if (Plugin.AiApiKey != null) Plugin.AiApiKey.Value = (editApiKey ?? "").Trim();
            if (Plugin.AiModel != null) Plugin.AiModel.Value = (editModel ?? "").Trim();
            if (Plugin.AiContextChatCount != null) Plugin.AiContextChatCount.Value = editContextChatCount;
            if (Plugin.AiContextMemoryCount != null) Plugin.AiContextMemoryCount.Value = editContextMemoryCount;
            if (Plugin.JudgeEnabled != null) Plugin.JudgeEnabled.Value = editJudgeEnabled;
            if (Plugin.JudgeVisionEnabled != null) Plugin.JudgeVisionEnabled.Value = editJudgeVision;
            if (Plugin.JudgeApiUrl != null) Plugin.JudgeApiUrl.Value = (editJudgeUrl ?? "").Trim();
            if (Plugin.JudgeApiKey != null) Plugin.JudgeApiKey.Value = (editJudgeKey ?? "").Trim();
            if (Plugin.JudgeModel != null) Plugin.JudgeModel.Value = (editJudgeModel ?? "").Trim();
            if (Plugin.CustomSystemPrefix != null) Plugin.CustomSystemPrefix.Value = (editCustomPrompt ?? "").Trim();
            if (Plugin.CustomPromptMode != null)
            {
                string pm = (editCustomPromptMode ?? "prepend").Trim().ToLowerInvariant();
                if (pm != "append" && pm != "replace") pm = "prepend";
                Plugin.CustomPromptMode.Value = pm;
            }
            if (Plugin.CustomPromptApplyToJudge != null) Plugin.CustomPromptApplyToJudge.Value = editCustomPromptJudge;
            if (Plugin.BlockGameShortcuts != null) Plugin.BlockGameShortcuts.Value = editBlockGameShortcuts;

            Key parsedKey;
            string tk = (editToggleKey ?? "").Trim();
            if (Plugin.ToggleKey != null && !string.IsNullOrEmpty(tk) && Enum.TryParse<Key>(tk, true, out parsedKey))
            {
                Plugin.ToggleKey.Value = tk.ToUpper();
            }
            string ck = (editCameraKey ?? "").Trim();
            if (Plugin.CameraKey != null && !string.IsNullOrEmpty(ck) && Enum.TryParse<Key>(ck, true, out parsedKey))
            {
                Plugin.CameraKey.Value = ck.ToUpper();
            }

            try
            {
                if (Plugin.PluginConfig != null) Plugin.PluginConfig.Save();
                ChatService.ReloadCustomPromptFile();
                ShowToast("设置已保存到 NpcSocial.cfg");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: config save failed: " + e.Message);
                ShowToast("保存失败");
            }
            RefreshAll();
        }
    }
}
