using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NpcSocial
{
    public partial class SocialOverlayView
    {
        private void BuildMessagesView()
        {
            if (!string.IsNullOrEmpty(activeRoomId))
            {
                BuildRoomView();
            }
            else if (!string.IsNullOrEmpty(chatContactId))
            {
                BuildChatView();
            }
            else
            {
                BuildMessageListView();
            }
        }

        private void BuildMessageListView()
        {
            // Header + Search
            GameObject top = UiKit.Panel(mainBody.transform, "MsgTop", new Color(0f, 0f, 0f, 0f));
            top.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(top, new Vector2(0f, 0.865f), new Vector2(1f, 0.995f), Vector2.zero, Vector2.zero);

            TextMeshProUGUI title = UiKit.Text(top.transform, L.T("对话", "Chats"), 20f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(title.gameObject, new Vector2(0.01f, 0.54f), new Vector2(0.60f, 0.98f), Vector2.zero, Vector2.zero);

            Button createRoomBtn = UiKit.BorderButton(top.transform, creatingRoom ? L.T("收起建群", "Cancel") : L.T("+ 建群", "+ Group"), 13f, UiKit.Card2, creatingRoom ? UiKit.Pink : UiKit.Line, UiKit.Ink, delegate
            {
                creatingRoom = !creatingRoom;
                RefreshAll();
            });
            UiKit.Anchor(createRoomBtn.gameObject, new Vector2(0.67f, 0.56f), new Vector2(0.825f, 0.96f), Vector2.zero, Vector2.zero);

            Button reloadBtn = UiKit.BorderButton(top.transform, L.T("刷新", "Refresh"), 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                if (msgSearchInput != null) msgSearch = msgSearchInput.text ?? "";
                RefreshAll();
                ShowToast(L.T("已刷新", "Refreshed"));
            });
            UiKit.Anchor(reloadBtn.gameObject, new Vector2(0.84f, 0.56f), new Vector2(0.99f, 0.96f), Vector2.zero, Vector2.zero);

            msgSearchInput = UiKit.Input(top.transform, L.T("搜索群聊或联系人...", "Search groups or contacts..."));
            msgSearchInput.text = msgSearch ?? "";
            UiKit.Anchor(msgSearchInput.gameObject, new Vector2(0f, 0.04f), new Vector2(0.82f, 0.48f), Vector2.zero, Vector2.zero);

            Button searchBtn = UiKit.BorderButton(top.transform, L.T("筛选", "Filter"), 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                msgSearch = msgSearchInput != null ? (msgSearchInput.text ?? "").Trim() : "";
                RefreshAll();
            });
            UiKit.Anchor(searchBtn.gameObject, new Vector2(0.84f, 0.04f), new Vector2(0.99f, 0.48f), Vector2.zero, Vector2.zero);

            float listTop = 0.855f;
            if (creatingRoom)
            {
                listTop = 0.770f;
                GameObject createBar = UiKit.CardPanel(mainBody.transform, "CreateRoomBar", UiKit.Card2, UiKit.Purple, 1.5f);
                UiKit.Anchor(createBar, new Vector2(0f, 0.782f), new Vector2(1f, 0.855f), Vector2.zero, Vector2.zero);

                newRoomNameInput = UiKit.Input(createBar.transform, L.T("输入新群聊名称（如：周末散步小分队）...", "New group name (e.g., Weekend Walkers)..."));
                newRoomNameInput.text = draftNewRoomName ?? "";
                UiKit.Anchor(newRoomNameInput.gameObject, new Vector2(0.02f, 0.14f), new Vector2(0.76f, 0.86f), Vector2.zero, Vector2.zero);

                Button doCreateBtn = UiKit.Button(createBar.transform, L.T("创建并进入", "Create"), 14f, UiKit.Primary, Color.white, delegate
                {
                    string rName = newRoomNameInput != null ? (newRoomNameInput.text ?? "").Trim() : "";
                    if (rName.Length == 0)
                    {
                        ShowToast(L.T("请先输入群聊名称", "Please enter a group name"));
                        return;
                    }
                    SocialRoom created = SocialStore.CreateRoom(rName, activeChannel, "");
                    creatingRoom = false;
                    draftNewRoomName = "";
                    if (created != null)
                    {
                        OpenRoomById(created.Id);
                        ShowToast(L.T("已创建群聊「" + rName + "」", "Created group \"" + rName + "\""));
                    }
                });
                UiKit.Anchor(doCreateBtn.gameObject, new Vector2(0.78f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
            }

            RectTransform listContent;
            ScrollRect scroll = UiKit.Scroll(mainBody.transform, out listContent);
            UiKit.Anchor(scroll.gameObject, new Vector2(0f, 0f), new Vector2(1f, listTop), Vector2.zero, Vector2.zero);

            string q = (msgSearch ?? "").Trim().ToLowerInvariant();

            // Group Chats (.rooms)
            AddSectionTitle(listContent, L.T("群聊", "Group Chats"));
            List<SocialRoom> rooms = SocialStore.SnapshotRooms(activeChannel);
            int roomHits = 0;
            for (int i = 0; i < rooms.Count; i++)
            {
                SocialRoom r = rooms[i];
                if (!string.IsNullOrEmpty(q) &&
                    !(r.Name ?? "").ToLowerInvariant().Contains(q) &&
                    !(r.Desc ?? "").ToLowerInvariant().Contains(q))
                {
                    continue;
                }
                roomHits++;
                BuildRoomCard(listContent, r);
            }
            if (roomHits == 0)
            {
                AddInfoRow(listContent, L.T("没有匹配的群聊。", "No matching group chats."), 44f);
            }

            // Contacts
            List<NpcContact> all = SocialStore.SnapshotContacts();
            List<NpcContact> primary = new List<NpcContact>();
            List<NpcContact> secondary = new List<NpcContact>();
            for (int i = 0; i < all.Count; i++)
            {
                NpcContact c = all[i];
                if (!string.IsNullOrEmpty(q) &&
                    !(c.Name ?? "").ToLowerInvariant().Contains(q) &&
                    !(c.Tag ?? "").ToLowerInvariant().Contains(q))
                {
                    continue;
                }
                if (c.Channel == activeChannel) primary.Add(c);
                else secondary.Add(c);
            }

            AddSectionTitle(listContent, activeChannel == "online" ? L.T("Skyline 私信联系人", "Skyline Contacts") : L.T("现实熟人", "Real-Life Contacts"));
            if (primary.Count == 0)
            {
                AddInfoRow(listContent, L.T("没有匹配的联系人。", "No matching contacts."), 44f);
            }
            else
            {
                for (int i = 0; i < primary.Count; i++) BuildDmCard(listContent, primary[i]);
            }

            if (secondary.Count > 0)
            {
                AddSectionTitle(listContent, activeChannel == "online" ? L.T("现实熟人（点击切至 Message）", "Real-Life Contacts (switches to Message)") : L.T("Skyline 网友（点击切至 Skyline）", "Skyline Friends (switches to Skyline)"));
                for (int i = 0; i < secondary.Count; i++) BuildDmCard(listContent, secondary[i]);
            }
        }

        private void BuildRoomCard(Transform parent, SocialRoom r)
        {
            string lastMsg = L.T("还没有消息", "No messages yet");
            string lastTime = "";
            lock (SocialStore.Sync)
            {
                if (r.Messages != null && r.Messages.Count > 0)
                {
                    SocialRoomMessage m = r.Messages[r.Messages.Count - 1];
                    lastMsg = m.From + ": " + m.Text;
                    lastTime = TimeFmt.Hhmm(m.Unix);
                }
            }
            if (lastMsg.Length > 34) lastMsg = lastMsg.Substring(0, 34) + "...";

            string rid = r.Id;
            GameObject card = UiKit.CardRow(parent, 86f, UiKit.Card, r.Unread ? UiKit.Pink : UiKit.Line, delegate
            {
                OpenRoomById(rid);
            });

            string badgeTxt = r.Name.Length >= 2 ? r.Name.Substring(0, 2) : r.Name;
            GameObject av = UiKit.Avatar(card.transform, badgeTxt, UiKit.Card2, 16f);
            UiKit.Anchor(av, new Vector2(0.025f, 0.5f), new Vector2(0.025f, 0.5f), new Vector2(0f, -22f), new Vector2(44f, 22f));

            TextMeshProUGUI nameTxt = UiKit.Text(card.transform, UiKit.Escape(r.Name) + (r.Unread ? "  <color=#ff5fa2>●</color>" : ""), 18f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(nameTxt.gameObject, new Vector2(0.025f, 0.56f), new Vector2(0.80f, 0.94f), new Vector2(54f, 0f), Vector2.zero);

            TextMeshProUGUI descTxt = UiKit.Text(card.transform, UiKit.Escape(r.Desc) + "\n" + UiKit.Escape(lastMsg), 13f, UiKit.Muted, TextAlignmentOptions.TopLeft);
            UiKit.Anchor(descTxt.gameObject, new Vector2(0.025f, 0.08f), new Vector2(0.84f, 0.58f), new Vector2(54f, 0f), Vector2.zero);

            TextMeshProUGUI timeTxt = UiKit.Text(card.transform, lastTime, 12f, UiKit.Muted, TextAlignmentOptions.MidlineRight);
            UiKit.Anchor(timeTxt.gameObject, new Vector2(0.84f, 0.56f), new Vector2(0.975f, 0.92f), Vector2.zero, Vector2.zero);
        }

        private void BuildDmCard(Transform parent, NpcContact c)
        {
            string status = NpcPresenceManager.StatusTextFor(c.Id);
            string lastText = L.T("暂无消息，点此开始聊天", "No messages yet — tap to start chatting");
            string lastTime = "";
            lock (SocialStore.Sync)
            {
                if (c.Chat != null && c.Chat.Count > 0)
                {
                    SocialChatMessage last = c.Chat[c.Chat.Count - 1];
                    lastText = (last.FromMe ? L.T("我: ", "Me: ") : "") + last.Text;
                    lastTime = TimeFmt.Hhmm(last.Unix);
                }
            }
            if (lastText.Length > 32) lastText = lastText.Substring(0, 32) + "...";

            bool debugRel = Plugin.ShowRelationDebug != null && Plugin.ShowRelationDebug.Value;
            float rowH = debugRel ? 104f : 86f;

            string cid = c.Id;
            GameObject card = UiKit.CardRow(parent, rowH, UiKit.Card, c.Unread ? UiKit.Pink : UiKit.Line, delegate
            {
                OpenChatByContactId(cid);
            });

            string letter = string.IsNullOrEmpty(c.Name) ? "?" : c.Name.Substring(0, 1);
            Color avCol = c.Channel == "local" ? UiKit.AvatarLocal : UiKit.AvatarOnline;
            GameObject av = UiKit.Avatar(card.transform, letter, avCol, 20f);
            UiKit.Anchor(av, new Vector2(0.025f, 0.5f), new Vector2(0.025f, 0.5f), new Vector2(0f, -22f), new Vector2(44f, 22f));

            string statusBadge = string.IsNullOrEmpty(status) ? "" : ("  <color=#54d18b>[" + status + "]</color>");
            string unreadBadge = c.Unread ? "  <color=#ff5fa2>●</color>" : "";
            TextMeshProUGUI nameTxt = UiKit.Text(card.transform, UiKit.Escape(c.Name) + statusBadge + unreadBadge, 18f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(nameTxt.gameObject, new Vector2(0.025f, debugRel ? 0.62f : 0.54f), new Vector2(0.82f, 0.94f), new Vector2(54f, 0f), Vector2.zero);

            TextMeshProUGUI subTxt = UiKit.Text(card.transform, UiKit.Escape(c.Tag) + " · " + UiKit.Escape(lastText), 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(subTxt.gameObject, new Vector2(0.025f, debugRel ? 0.36f : 0.14f), new Vector2(0.86f, debugRel ? 0.62f : 0.52f), new Vector2(54f, 0f), Vector2.zero);

            TextMeshProUGUI timeTxt = UiKit.Text(card.transform, lastTime, 12f, UiKit.Muted, TextAlignmentOptions.MidlineRight);
            UiKit.Anchor(timeTxt.gameObject, new Vector2(0.83f, debugRel ? 0.62f : 0.54f), new Vector2(0.975f, 0.94f), Vector2.zero, Vector2.zero);

            if (debugRel)
            {
                GameObject bar = UiKit.ProgressBar(card.transform, c.Affection / 100f);
                UiKit.Anchor(bar, new Vector2(0.105f, 0.16f), new Vector2(0.42f, 0.24f), Vector2.zero, Vector2.zero);

                TextMeshProUGUI relTxt = UiKit.Text(card.transform, c.StageLabel() + L.T(" · 好感 ", " · Affection ") + Math.Round(c.Affection) + L.T(" · 见面 ", " · Met ") + c.Visits + L.T(" 次", "x"), 12f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(relTxt.gameObject, new Vector2(0.44f, 0.08f), new Vector2(0.88f, 0.32f), Vector2.zero, Vector2.zero);
            }

            TextMeshProUGUI arrow = UiKit.Text(card.transform, "›", 24f, UiKit.Muted, TextAlignmentOptions.MidlineRight);
            UiKit.Anchor(arrow.gameObject, new Vector2(0.91f, 0.18f), new Vector2(0.975f, 0.60f), Vector2.zero, Vector2.zero);
        }

        private void BuildChatView()
        {
            NpcContact c = SocialStore.ContactById(chatContactId);
            if (c == null)
            {
                chatContactId = null;
                BuildMessageListView();
                return;
            }

            bool inPerson = NpcPresenceManager.IsArrivedFor(c.Id);
            bool activeHere = NpcPresenceManager.IsActiveFor(c.Id);
            bool busy = ChatService.IsBusy(c.Id);
            bool debugRel = Plugin.ShowRelationDebug != null && Plugin.ShowRelationDebug.Value;

            float headBottom = debugRel ? 0.835f : 0.875f;
            GameObject head = UiKit.Panel(mainBody.transform, "ChatHead", UiKit.Card);
            UiKit.Anchor(head, new Vector2(0f, headBottom), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            GameObject headLine = UiKit.Panel(head.transform, "HeadLine", UiKit.Line);
            headLine.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(headLine, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1.5f));

            Button backBtn = UiKit.Button(head.transform, "‹", 28f, new Color(0f, 0f, 0f, 0f), UiKit.Ink, delegate
            {
                chatContactId = null;
                showPersonaCard = false;
                noticeText = "";
                RefreshAll();
            });
            UiKit.Anchor(backBtn.gameObject, new Vector2(0.005f, 0.14f), new Vector2(0.065f, 0.86f), Vector2.zero, Vector2.zero);

            string letter = string.IsNullOrEmpty(c.Name) ? "?" : c.Name.Substring(0, 1);
            Color avCol = c.Channel == "local" ? UiKit.AvatarLocal : UiKit.AvatarOnline;
            GameObject av = UiKit.Avatar(head.transform, letter, avCol, 18f);
            UiKit.Anchor(av, new Vector2(0.075f, 0.55f), new Vector2(0.075f, 0.55f), new Vector2(0f, -20f), new Vector2(40f, 20f));

            bool followingHere = NpcPresenceManager.IsActiveFor(c.Id) && NpcPresenceManager.Phase == VisitPhase.Following;
            bool lookoutHere = NpcPresenceManager.IsActiveFor(c.Id) && NpcPresenceManager.Phase == VisitPhase.Lookout;
            bool intimateHere = NpcPresenceManager.IsActiveFor(c.Id) && NpcPresenceManager.Phase == VisitPhase.Intimate;
            string badge = followingHere
                ? L.T(" <color=#54d18b>[正在一起逛街]</color>", " <color=#54d18b>[Walking Together]</color>")
                : (lookoutHere
                    ? L.T(" <color=#a06bff>[望风中]</color>", " <color=#a06bff>[Lookout]</color>")
                    : (intimateHere
                        ? L.T(" <color=#ff5fa2>[亲密互动中]</color>", " <color=#ff5fa2>[Intimate]</color>")
                        : (inPerson ? L.T(" <color=#54d18b>[就在面前]</color>", " <color=#54d18b>[Right Here]</color>") : (activeHere ? L.T(" <color=#a06bff>[赶来中]</color>", " <color=#a06bff>[On the Way]</color>") : ""))));
            string headClickName = c.Name;
            Button nameBtn = UiKit.Button(head.transform, UiKit.Escape(c.Name) + badge, 19f, new Color(0f, 0f, 0f, 0f), UiKit.Ink, delegate
            {
                OpenUserProfile(headClickName);
            });
            TextMeshProUGUI nameBtnTxt = nameBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (nameBtnTxt != null)
            {
                nameBtnTxt.alignment = TextAlignmentOptions.MidlineLeft;
                UiKit.Stretch(nameBtnTxt.gameObject, 2f, 2f, 2f, 2f);
            }
            UiKit.Anchor(nameBtn.gameObject, new Vector2(0.075f, debugRel ? 0.62f : 0.52f), new Vector2(0.61f, 0.94f), new Vector2(48f, 0f), Vector2.zero);

            string subStr = UiKit.Escape(c.Tag) + L.T(" · 见面 ", " · Met ") + c.Visits + L.T(" 次", "x") + (debugRel ? (" · " + c.StageLabel()) : "") + (busy ? L.T(" · 输入中...", " · Typing...") : "");
            TextMeshProUGUI metaTxt = UiKit.Text(head.transform, subStr, 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(metaTxt.gameObject, new Vector2(0.075f, debugRel ? 0.36f : 0.10f), new Vector2(0.62f, debugRel ? 0.62f : 0.50f), new Vector2(48f, 0f), Vector2.zero);

            if (debugRel)
            {
                float pct;
                string summary = c.NextStageSummary(out pct);
                GameObject bar = UiKit.ProgressBar(head.transform, pct);
                UiKit.Anchor(bar, new Vector2(0.14f, 0.22f), new Vector2(0.36f, 0.29f), Vector2.zero, Vector2.zero);
                TextMeshProUGUI relTxt = UiKit.Text(head.transform, UiKit.Escape(summary), 12f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(relTxt.gameObject, new Vector2(0.375f, 0.06f), new Vector2(0.98f, 0.34f), Vector2.zero, Vector2.zero);
            }

            int memCount = c.Memory != null ? c.Memory.Count : 0;
            Button memBtn = UiKit.BorderButton(head.transform, showPersonaCard ? L.T("看聊天", "Chat") : L.T("人设/记忆(" + memCount + ")", "Bio/Mem(" + memCount + ")"), 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                showPersonaCard = !showPersonaCard;
                RefreshAll();
            });
            UiKit.Anchor(memBtn.gameObject, new Vector2(0.635f, debugRel ? 0.42f : 0.22f), new Vector2(0.805f, debugRel ? 0.86f : 0.78f), Vector2.zero, Vector2.zero);

            string invText = L.T("约ta见面", "Meet Up");
            Color invCol = UiKit.Primary;
            bool invEnabled = true;
            if (NpcPresenceManager.IsActiveFor(c.Id))
            {
                if (NpcPresenceManager.Phase == VisitPhase.Arrived || NpcPresenceManager.Phase == VisitPhase.Following || NpcPresenceManager.Phase == VisitPhase.Lookout)
                {
                    invText = L.T("当面告别", "Say Bye");
                    invCol = UiKit.Ok;
                }
                else if (NpcPresenceManager.Phase == VisitPhase.Walking)
                {
                    invText = L.T("取消邀约", "Cancel");
                    invCol = UiKit.Danger;
                }
                else if (NpcPresenceManager.Phase == VisitPhase.Intimate)
                {
                    invText = L.T("互动中", "Busy");
                    invCol = UiKit.Card2;
                    invEnabled = false;
                }
                else
                {
                    invText = L.T("离开中", "Leaving");
                    invCol = UiKit.Card2;
                    invEnabled = false;
                }
            }
            else if (NpcPresenceManager.IsActive)
            {
                invText = L.T("他人到访中", "Visiting");
                invCol = UiKit.Card2;
                invEnabled = false;
            }

            Button invBtn = UiKit.Button(head.transform, invText, 14f, invCol, Color.white, OnInviteClicked);
            invBtn.interactable = invEnabled;
            UiKit.Anchor(invBtn.gameObject, new Vector2(0.818f, debugRel ? 0.40f : 0.20f), new Vector2(0.985f, debugRel ? 0.88f : 0.80f), Vector2.zero, Vector2.zero);

            bool showCrisis = !showPersonaCard && c.Channel == "local" && c.Suspicion >= 35f && !c.KnowsSecret;
            bool showProposal = !showPersonaCard && !showCrisis && !string.IsNullOrEmpty(c.PendingProposalType);
            string bannerMsg = noticeText;
            if (string.IsNullOrEmpty(bannerMsg) && !showCrisis && !showProposal && c.Channel == "local" && c.Suspicion >= 15f && !c.KnowsSecret)
            {
                bannerMsg = L.T("现实侧怀疑值：" + Math.Round(c.Suspicion) + "/100 —— 注意不要让她在现实中察觉你的秘密。", "Real-life Suspicion: " + Math.Round(c.Suspicion) + "/100 — be careful not to blow your cover.");
            }

            float scrollTop = headBottom - 0.01f;
            if (showCrisis)
            {
                bool isShowdown = c.Suspicion >= 80f;
                float crisisBottom = headBottom - 0.132f;
                scrollTop = crisisBottom - 0.01f;
                GameObject crisis = UiKit.CardPanel(mainBody.transform, "ExposureCrisis", UiKit.WarnBg, isShowdown ? UiKit.Danger : UiKit.WarnLine, 1.5f);
                UiKit.Anchor(crisis, new Vector2(0f, crisisBottom), new Vector2(1f, headBottom - 0.008f), Vector2.zero, Vector2.zero);

                string cTitle = isShowdown
                    ? L.T("[身份即将拆穿！怀疑值 " + Math.Round(c.Suspicion) + "/100] " + c.Name + " 正在等待你的正面回应：", "[COVER NEARLY BLOWN! Suspicion " + Math.Round(c.Suspicion) + "/100] " + c.Name + " awaits your answer:")
                    : L.T("[注意] " + c.Name + " 对你似乎起疑了（怀疑值 " + Math.Round(c.Suspicion) + "/100）— 选择如何应对：", "[Heads Up] " + c.Name + " seems suspicious (Suspicion " + Math.Round(c.Suspicion) + "/100) — choose how to respond:");
                TextMeshProUGUI cTxt = UiKit.Text(crisis.transform, UiKit.Escape(cTitle), 13f, UiKit.WarnAmberInk, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(cTxt.gameObject, new Vector2(0.02f, 0.54f), new Vector2(0.98f, 0.96f), Vector2.zero, Vector2.zero);

                NpcContact targetNpc = c;
                Button denyBtn = UiKit.BorderButton(crisis.transform, isShowdown ? L.T("强行否认(极难)", "Hard Deny (Very Hard)") : L.T("装傻否认", "Play Dumb"), 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
                {
                    ChatService.ResolveExposureChoice(targetNpc, "deny", delegate { RefreshAll(); });
                });
                denyBtn.interactable = !busy;
                UiKit.Anchor(denyBtn.gameObject, new Vector2(0.02f, 0.08f), new Vector2(0.32f, 0.50f), Vector2.zero, Vector2.zero);

                Button defBtn = UiKit.BorderButton(crisis.transform, isShowdown ? L.T("硬岔话题", "Force Deflect") : L.T("转移话题", "Deflect"), 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
                {
                    ChatService.ResolveExposureChoice(targetNpc, "deflect", delegate { RefreshAll(); });
                });
                defBtn.interactable = !busy;
                UiKit.Anchor(defBtn.gameObject, new Vector2(0.34f, 0.08f), new Vector2(0.65f, 0.50f), Vector2.zero, Vector2.zero);

                Button confBtn = UiKit.BorderButton(crisis.transform, isShowdown ? L.T("干脆坦白(解围)", "Confess (Settle)") : L.T("干脆坦白", "Confess"), 13f, UiKit.Primary, UiKit.Pink, Color.white, delegate
                {
                    ChatService.ResolveExposureChoice(targetNpc, "confess", delegate { RefreshAll(); });
                });
                confBtn.interactable = !busy;
                UiKit.Anchor(confBtn.gameObject, new Vector2(0.67f, 0.08f), new Vector2(0.98f, 0.50f), Vector2.zero, Vector2.zero);
            }
            else if (showProposal)
            {
                float propBottom = headBottom - 0.115f;
                scrollTop = propBottom - 0.01f;
                GameObject prop = UiKit.CardPanel(mainBody.transform, "ProposalCard", UiKit.Card2, UiKit.Purple, 1.5f);
                UiKit.Anchor(prop, new Vector2(0f, propBottom), new Vector2(1f, headBottom - 0.008f), Vector2.zero, Vector2.zero);

                string pLabel = string.IsNullOrEmpty(c.PendingProposalText) ? (c.Name + L.T(" 发出了一个主动提议", " sent a suggestion")) : c.PendingProposalText;
                TextMeshProUGUI pTxt = UiKit.Text(prop.transform, "<color=#ff5fa2>" + L.T("[TA 的提议]", "[Suggestion]") + "</color> " + UiKit.Escape(pLabel), 13f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(pTxt.gameObject, new Vector2(0.02f, 0.50f), new Vector2(0.98f, 0.96f), Vector2.zero, Vector2.zero);

                NpcContact targetNpc = c;
                Button accBtn = UiKit.Button(prop.transform, L.T("答应她", "Accept"), 13f, UiKit.Primary, Color.white, delegate
                {
                    ChatService.ResolveProposal(targetNpc, true, delegate { RefreshAll(); });
                });
                UiKit.Anchor(accBtn.gameObject, new Vector2(0.02f, 0.08f), new Vector2(0.48f, 0.46f), Vector2.zero, Vector2.zero);

                Button decBtn = UiKit.BorderButton(prop.transform, L.T("下次再说", "Later"), 13f, UiKit.Card, UiKit.Line, UiKit.Muted, delegate
                {
                    ChatService.ResolveProposal(targetNpc, false, delegate { RefreshAll(); });
                });
                UiKit.Anchor(decBtn.gameObject, new Vector2(0.52f, 0.08f), new Vector2(0.98f, 0.46f), Vector2.zero, Vector2.zero);
            }
            else if (!string.IsNullOrEmpty(bannerMsg))
            {
                float warnBottom = headBottom - 0.07f;
                scrollTop = warnBottom - 0.01f;
                GameObject warn = UiKit.CardPanel(mainBody.transform, "NoticeBanner", UiKit.WarnBg, UiKit.WarnLine, 1.5f);
                UiKit.Anchor(warn, new Vector2(0f, warnBottom), new Vector2(1f, headBottom - 0.008f), Vector2.zero, Vector2.zero);
                TextMeshProUGUI warnTxt = UiKit.Text(warn.transform, UiKit.Escape(bannerMsg), 13f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
                UiKit.Stretch(warnTxt.gameObject, 12f, 2f, 12f, 2f);
            }

            if (!showPersonaCard && NpcPresenceManager.IsActiveFor(c.Id) && NpcPresenceManager.Phase != VisitPhase.Leaving && NpcPresenceManager.Phase != VisitPhase.Intimate)
            {
                float visitTop = scrollTop;
                float visitBottom = visitTop - 0.068f;
                scrollTop = visitBottom - 0.01f;

                GameObject vBar = UiKit.CardPanel(mainBody.transform, "VisitTrackBar", UiKit.Card2, UiKit.Ok, 1.5f);
                UiKit.Anchor(vBar, new Vector2(0f, visitBottom), new Vector2(1f, visitTop), Vector2.zero, Vector2.zero);

                float distM;
                string dirHint;
                string locInfo;
                if (NpcPresenceManager.TryGetActiveDistanceAndDir(out distM, out dirHint))
                {
                    locInfo = NpcPresenceManager.StatusTextFor(c.Id) + L.T(" · 约 ", " · ~") + Math.Round(distM) + "m" + L.T("（", " (") + dirHint + L.T("）", ")");
                }
                else
                {
                    locInfo = NpcPresenceManager.StatusTextFor(c.Id);
                }

                TextMeshProUGUI vTxt = UiKit.Text(vBar.transform, "<color=#54d18b>●</color> " + L.T("3D 现场：", "3D Scene: ") + UiKit.Escape(locInfo), 13f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(vTxt.gameObject, new Vector2(0.02f, 0.06f), new Vector2(0.585f, 0.94f), Vector2.zero, Vector2.zero);

                Button summonBtn = UiKit.Button(vBar.transform, L.T("召到身前并查看", "Summon & Look"), 13f, UiKit.Primary, Color.white, delegate
                {
                    string sMsg;
                    if (NpcPresenceManager.SummonCloser(out sMsg))
                    {
                        Close();
                    }
                    else
                    {
                        ShowToast(sMsg);
                        RefreshAll();
                    }
                });
                UiKit.Anchor(summonBtn.gameObject, new Vector2(0.595f, 0.14f), new Vector2(0.845f, 0.86f), Vector2.zero, Vector2.zero);

                Button cancelVBtn = UiKit.BorderButton(vBar.transform, L.T("结束/取消", "End/Cancel"), 12f, UiKit.Card, UiKit.Line, UiKit.Muted, delegate
                {
                    NpcPresenceManager.CancelOrEndEarly();
                    RefreshAll();
                });
                UiKit.Anchor(cancelVBtn.gameObject, new Vector2(0.855f, 0.14f), new Vector2(0.985f, 0.86f), Vector2.zero, Vector2.zero);
            }

            bool hasQuoteBar = !showPersonaCard && !string.IsNullOrEmpty(replyToChatText);
            float scrollBottom = hasQuoteBar ? 0.162f : 0.105f;
            RectTransform chatContent;
            chatScroll = UiKit.Scroll(mainBody.transform, out chatContent);
            UiKit.Anchor(chatScroll.gameObject, new Vector2(0f, scrollBottom), new Vector2(1f, scrollTop), Vector2.zero, Vector2.zero);

            if (showPersonaCard)
            {
                BuildPersonaAndMemory(chatContent, c);
            }
            else
            {
                BuildChatBubbles(chatContent, c);
            }

            if (hasQuoteBar)
            {
                GameObject qBar = UiKit.CardPanel(mainBody.transform, "QuoteBar", UiKit.Card2, UiKit.Line, 1f);
                UiKit.Anchor(qBar, new Vector2(0f, 0.103f), new Vector2(1f, 0.155f), Vector2.zero, Vector2.zero);
                string qShow = replyToChatText.Length > 34 ? replyToChatText.Substring(0, 34) + "..." : replyToChatText;
                TextMeshProUGUI qTxt = UiKit.Text(qBar.transform, "<color=#a06bff>" + L.T("引用：", "Quote: ") + "</color>" + UiKit.Escape(qShow), 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(qTxt.gameObject, new Vector2(0.02f, 0f), new Vector2(0.88f, 1f), Vector2.zero, Vector2.zero);
                Button clrQBtn = UiKit.Button(qBar.transform, "×", 16f, new Color(0f, 0f, 0f, 0f), UiKit.Muted, delegate
                {
                    replyToChatText = "";
                    RefreshAll();
                });
                UiKit.Anchor(clrQBtn.gameObject, new Vector2(0.90f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero);
            }

            GameObject inputBar = UiKit.Panel(mainBody.transform, "ChatInputBar", new Color(0f, 0f, 0f, 0f));
            UiKit.Anchor(inputBar, new Vector2(0f, 0f), new Vector2(1f, 0.098f), Vector2.zero, Vector2.zero);

            GameObject inputLine = UiKit.Panel(inputBar.transform, "InputLine", UiKit.Line);
            inputLine.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(inputLine, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1.5f), Vector2.zero);

            chatInput = UiKit.Input(inputBar.transform, inPerson ? L.T("面对面说点什么（Enter 发送）...", "Say something face-to-face (Enter)...") : L.T("发消息（Enter 发送）...", "Message (Enter to send)..."));
            chatInput.text = draftChatText ?? "";
            UiKit.Anchor(chatInput.gameObject, new Vector2(0f, 0.12f), new Vector2(0.585f, 0.88f), Vector2.zero, Vector2.zero);

            NpcContact photoContact = c;
            Button photoBtn = UiKit.BorderButton(inputBar.transform, L.T("拍照", "Snap"), 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                if (ChatService.IsBusy(photoContact.Id)) return;
                string pErr;
                if (!PhotoCameraDirector.StartCamera(false, CameraReturnMode.SendToContact, photoContact.Id, out pErr))
                {
                    ShowToast(pErr);
                }
            });
            photoBtn.interactable = !busy && !showPersonaCard;
            UiKit.Anchor(photoBtn.gameObject, new Vector2(0.598f, 0.12f), new Vector2(0.712f, 0.88f), Vector2.zero, Vector2.zero);

            Button albumBtn = UiKit.BorderButton(inputBar.transform, L.T("相册", "Album"), 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                if (ChatService.IsBusy(photoContact.Id)) return;
                albumPickerMode = "dm";
                detailPhotoId = null;
                activeTab = 2;
                RefreshAll();
            });
            albumBtn.interactable = !busy && !showPersonaCard;
            UiKit.Anchor(albumBtn.gameObject, new Vector2(0.724f, 0.12f), new Vector2(0.838f, 0.88f), Vector2.zero, Vector2.zero);

            Button sendBtn = UiKit.Button(inputBar.transform, L.T("发送", "Send"), 16f, UiKit.Primary, Color.white, OnSendChatClicked);
            sendBtn.interactable = !busy && !showPersonaCard;
            UiKit.Anchor(sendBtn.gameObject, new Vector2(0.85f, 0.12f), new Vector2(1f, 0.88f), Vector2.zero, Vector2.zero);
        }

        private void BuildChatBubbles(Transform parent, NpcContact c)
        {
            List<SocialChatMessage> msgs;
            lock (SocialStore.Sync)
            {
                msgs = c.Chat != null ? new List<SocialChatMessage>(c.Chat) : new List<SocialChatMessage>();
            }

            if (msgs.Count == 0)
            {
                AddInfoRow(parent, L.T("还没有聊天，发一句试试。", "No messages yet. Say hi!"), 54f);
                return;
            }

            for (int i = 0; i < msgs.Count; i++)
            {
                SocialChatMessage m = msgs[i];
                string text = string.IsNullOrEmpty(m.Text) ? "" : m.Text;
                bool hasQuote = !string.IsNullOrEmpty(m.ReplyToText);
                int lines = text.Length / 28 + 1;
                bool hasPhoto = !string.IsNullOrEmpty(m.ImagePath) && PhotoService.LoadTextureCached(m.ImagePath) != null;
                float photoH = hasPhoto ? 148f : 0f;
                float textH = 38f + lines * 22f + (hasQuote ? 22f : 0f);
                if (textH < 54f) textH = 54f;
                if (textH > 220f) textH = 220f;
                float bubbleH = textH + (hasPhoto ? (photoH + 18f) : 0f);

                bool hasRel = !m.FromMe && !string.IsNullOrEmpty(m.RelationNote);
                float totalH = bubbleH + (hasRel ? 22f : 0f);

                GameObject row = UiKit.Row(parent, totalH, new Color(0f, 0f, 0f, 0f), null);
                row.GetComponent<Image>().raycastTarget = false;

                Color fill = m.FromMe ? UiKit.MyBubble : UiKit.Card2;
                Color border = m.FromMe ? UiKit.Primary : UiKit.Line;
                GameObject bubble = UiKit.CardPanel(row.transform, "Bubble", fill, border, 1.5f);

                float relFrac = hasRel ? (22f / totalH) : 0f;
                if (m.FromMe)
                {
                    UiKit.Anchor(bubble, new Vector2(0.24f, relFrac), new Vector2(0.99f, 1f), Vector2.zero, Vector2.zero);
                }
                else
                {
                    UiKit.Anchor(bubble, new Vector2(0.01f, relFrac), new Vector2(0.76f, 1f), Vector2.zero, Vector2.zero);
                }

                float topPad = 5f;
                if (hasPhoto)
                {
                    string mImg = m.ImagePath;
                    string mDesc = string.IsNullOrEmpty(m.ImageDesc) ? text : m.ImageDesc;
                    GameObject photoObj = UiKit.Photo(bubble.transform, mImg, photoH, delegate
                    {
                        ShowLightbox(mImg, mDesc);
                    });
                    if (photoObj != null)
                    {
                        UiKit.Anchor(photoObj, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(10f, -8f - photoH), new Vector2(-10f, -8f));
                        topPad = photoH + 12f;
                    }
                }

                string hhmm = TimeFmt.Hhmm(m.Unix);
                string meta = m.FromMe ? ((string.IsNullOrEmpty(hhmm) ? "" : (hhmm + " · ")) + L.T("已读", "Read")) : hhmm;
                string quoteHdr = hasQuote ? ("<color=#9a93ad><size=12>" + L.T("「引用」", "[Quote] ") + UiKit.Escape(m.ReplyToText) + "</size></color>\n") : "";
                string body = quoteHdr + UiKit.Escape(text) + (string.IsNullOrEmpty(meta) ? "" : ("\n<color=#9a93ad><size=11>" + meta + "</size></color>"));
                TextMeshProUGUI label = UiKit.Text(
                    bubble.transform,
                    body,
                    15f,
                    m.System ? UiKit.Muted : UiKit.Ink,
                    TextAlignmentOptions.MidlineLeft);
                UiKit.Stretch(label.gameObject, 12f, 5f, 44f, topPad);

                string qText = text;
                Button quoteBtn = UiKit.Button(bubble.transform, L.T("引用", "Quote"), 11f, new Color(0f, 0f, 0f, 0f), UiKit.Muted, delegate
                {
                    replyToChatText = qText;
                    RefreshAll();
                });
                UiKit.Anchor(quoteBtn.gameObject, new Vector2(0.84f, 0.04f), new Vector2(0.98f, 0.34f), Vector2.zero, Vector2.zero);

                if (hasRel)
                {
                    TextMeshProUGUI relNote = UiKit.Text(row.transform, UiKit.Escape(m.RelationNote), 12f, UiKit.Purple, TextAlignmentOptions.MidlineLeft);
                    UiKit.Anchor(relNote.gameObject, new Vector2(0.02f, 0f), new Vector2(0.82f, relFrac), Vector2.zero, Vector2.zero);
                }
            }

            Canvas.ForceUpdateCanvases();
            if (chatScroll != null) chatScroll.verticalNormalizedPosition = 0f;
        }

        private void BuildPersonaAndMemory(Transform parent, NpcContact c)
        {
            string stages = (c.PreferredStages != null && c.PreferredStages.Count > 0)
                ? string.Join(L.T("、", ", "), c.PreferredStages.ToArray())
                : L.T("任意公共区域", "Any public area");

            string secretStatus = c.KnowsSecret ? L.T("已坦白全部秘密", "Knows your full secret") : (c.KnowsPrivate ? L.T("见过私人照片/大胆一面", "Has seen private photos / bold side") : L.T("只知道普通日常面", "Only knows your everyday side"));
            string info = "<b>" + L.T("人设", "Persona") + "</b>\n" + UiKit.Escape(c.Personality) +
                          "\n\n<b>" + L.T("说话风格", "Voice / Style") + "</b>\n" + UiKit.Escape(c.Style) +
                          "\n\n<b>" + L.T("当前阶段", "Stage") + "</b>：" + c.StageLabel() + L.T("（见面 " + c.Visits + " 次 · " + secretStatus + "）", " (Met " + c.Visits + "x · " + secretStatus + ")") +
                          "\n<b>" + L.T("常去地点", "Hangouts") + "</b>：" + UiKit.Escape(stages);

            GameObject card = UiKit.CardRow(parent, 210f, UiKit.Card, UiKit.Line, null);
            TextMeshProUGUI txt = UiKit.Text(card.transform, info, 15f, UiKit.Ink, TextAlignmentOptions.TopLeft);
            UiKit.Stretch(txt.gameObject, 14f, 12f, 14f, 12f);

            AddSectionTitle(parent, L.T("TA 的记忆", "Memories"));
            List<string> mems;
            lock (SocialStore.Sync)
            {
                mems = c.Memory != null ? new List<string>(c.Memory) : new List<string>();
            }
            if (mems.Count == 0)
            {
                AddInfoRow(parent, L.T("暂无记忆记录。", "No memories recorded yet."), 46f);
                return;
            }
            for (int i = mems.Count - 1; i >= 0; i--)
            {
                string line = "• " + mems[i];
                int lines = line.Length / 40 + 1;
                float h = 22f + lines * 21f;
                if (h < 42f) h = 42f;
                GameObject mRow = UiKit.CardRow(parent, h, UiKit.Card, UiKit.Line, null);
                TextMeshProUGUI mTxt = UiKit.Text(mRow.transform, UiKit.Escape(line), 14f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
                UiKit.Stretch(mTxt.gameObject, 12f, 4f, 12f, 4f);
            }
        }

        private void BuildRoomView()
        {
            SocialRoom r = SocialStore.RoomById(activeRoomId);
            if (r == null)
            {
                activeRoomId = null;
                BuildMessageListView();
                return;
            }

            bool busy = ChatService.IsBusy(r.Id);

            GameObject head = UiKit.Panel(mainBody.transform, "RoomHead", UiKit.Card);
            UiKit.Anchor(head, new Vector2(0f, 0.875f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            GameObject headLine = UiKit.Panel(head.transform, "HeadLine", UiKit.Line);
            headLine.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(headLine, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1.5f));

            Button backBtn = UiKit.Button(head.transform, "‹", 28f, new Color(0f, 0f, 0f, 0f), UiKit.Ink, delegate
            {
                activeRoomId = null;
                RefreshAll();
            });
            UiKit.Anchor(backBtn.gameObject, new Vector2(0.005f, 0.14f), new Vector2(0.065f, 0.86f), Vector2.zero, Vector2.zero);

            TextMeshProUGUI nameTxt = UiKit.Text(head.transform, UiKit.Escape(r.Name), 19f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(nameTxt.gameObject, new Vector2(0.08f, 0.50f), new Vector2(0.60f, 0.94f), Vector2.zero, Vector2.zero);

            int memberCount = r.Members != null ? r.Members.Count + 1 : 1;
            TextMeshProUGUI subTxt = UiKit.Text(head.transform, memberCount + L.T(" 人 · ", " members · ") + UiKit.Escape(r.Desc) + (busy ? L.T(" · 群友输入中...", " · Members typing...") : ""), 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(subTxt.gameObject, new Vector2(0.08f, 0.10f), new Vector2(0.60f, 0.50f), Vector2.zero, Vector2.zero);

            Button invRoomBtn = UiKit.BorderButton(head.transform, L.T("+拉人", "+Invite"), 13f, UiKit.Card2, showRoomInviteBar ? UiKit.Purple : UiKit.Line, UiKit.Ink, delegate
            {
                showRoomInviteBar = !showRoomInviteBar;
                RefreshAll();
            });
            UiKit.Anchor(invRoomBtn.gameObject, new Vector2(0.61f, 0.22f), new Vector2(0.725f, 0.78f), Vector2.zero, Vector2.zero);

            Button chatterBtn = UiKit.BorderButton(head.transform, L.T("聊两句", "Chatter"), 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                ChatService.TriggerRoomChatter(r, delegate { RefreshAll(); });
            });
            chatterBtn.interactable = !busy;
            UiKit.Anchor(chatterBtn.gameObject, new Vector2(0.735f, 0.22f), new Vector2(0.862f, 0.78f), Vector2.zero, Vector2.zero);

            bool confirmDel = confirmDeleteRoomId == r.Id;
            string delRid = r.Id;
            Button delRoomBtn = UiKit.BorderButton(head.transform, confirmDel ? L.T("确认删?", "Sure?") : L.T("删群", "Delete"), 13f, confirmDel ? UiKit.Danger : UiKit.Card2, confirmDel ? UiKit.Danger : UiKit.Line, UiKit.Ink, delegate
            {
                if (confirmDeleteRoomId != delRid)
                {
                    confirmDeleteRoomId = delRid;
                    RefreshAll();
                    return;
                }
                confirmDeleteRoomId = "";
                SocialStore.DeleteRoom(delRid);
                activeRoomId = null;
                ShowToast(L.T("已删除群聊", "Group chat deleted"));
                RefreshAll();
            });
            UiKit.Anchor(delRoomBtn.gameObject, new Vector2(0.872f, 0.22f), new Vector2(0.99f, 0.78f), Vector2.zero, Vector2.zero);

            // Member chips strip
            GameObject chipsRow = UiKit.Panel(mainBody.transform, "MemberChips", new Color(0f, 0f, 0f, 0f));
            chipsRow.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(chipsRow, new Vector2(0f, 0.815f), new Vector2(1f, 0.870f), Vector2.zero, Vector2.zero);

            if (r.Members != null)
            {
                float x = 0.005f;
                for (int i = 0; i < r.Members.Count && i < 5; i++)
                {
                    string mName = r.Members[i];
                    NpcContact linked = SocialStore.ContactByName(mName);
                    string label = linked != null ? L.T(mName + " (私聊)", mName + " (DM)") : mName;
                    Button chip = UiKit.BorderButton(chipsRow.transform, label, 12f, UiKit.Card2, linked != null ? UiKit.Purple : UiKit.Line, UiKit.Ink, delegate
                    {
                        if (linked != null) OpenChatByContactId(linked.Id);
                        else ShowToast(L.T(mName + " 只是群里常驻群友，不能单独私聊", mName + " is a group regular and cannot be DM'd directly"));
                    });
                    float w = Math.Min(0.24f, Math.Max(0.14f, label.Length * 0.021f));
                    if (x + w > 0.99f) break;
                    UiKit.Anchor(chip.gameObject, new Vector2(x, 0.12f), new Vector2(x + w, 0.88f), Vector2.zero, Vector2.zero);
                    x += w + 0.012f;
                }
            }

            float roomScrollTop = 0.810f;
            if (showRoomInviteBar)
            {
                roomScrollTop = 0.745f;
                GameObject invStrip = UiKit.CardPanel(mainBody.transform, "RoomInviteStrip", UiKit.Card2, UiKit.Purple, 1f);
                UiKit.Anchor(invStrip, new Vector2(0f, 0.752f), new Vector2(1f, 0.808f), Vector2.zero, Vector2.zero);

                List<NpcContact> npcs = SocialStore.SnapshotContacts();
                float ix = 0.015f;
                int invCount = 0;
                for (int i = 0; i < npcs.Count; i++)
                {
                    NpcContact candidate = npcs[i];
                    if (r.Members != null && r.Members.Contains(candidate.Name)) continue;
                    invCount++;
                    string cName = candidate.Name;
                    string rId = r.Id;
                    Button addBtn = UiKit.BorderButton(invStrip.transform, L.T("+ 拉" + cName, "+ " + cName), 12f, UiKit.Card, UiKit.Line, UiKit.Ink, delegate
                    {
                        if (SocialStore.InviteToRoom(rId, cName))
                        {
                            ShowToast(L.T("已邀请 " + cName + " 加入群聊", "Invited " + cName + " to the group"));
                        }
                        showRoomInviteBar = false;
                        RefreshAll();
                    });
                    float w = 0.24f;
                    UiKit.Anchor(addBtn.gameObject, new Vector2(ix, 0.12f), new Vector2(ix + w, 0.88f), Vector2.zero, Vector2.zero);
                    ix += w + 0.015f;
                }
                if (invCount == 0)
                {
                    TextMeshProUGUI fullTxt = UiKit.Text(invStrip.transform, L.T("全部独立 NPC 都在这个群里了", "All interactive NPCs are already in this group"), 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
                    UiKit.Stretch(fullTxt.gameObject, 12f, 2f, 12f, 2f);
                }
            }

            RectTransform roomContent;
            roomScroll = UiKit.Scroll(mainBody.transform, out roomContent);
            UiKit.Anchor(roomScroll.gameObject, new Vector2(0f, 0.105f), new Vector2(1f, roomScrollTop), Vector2.zero, Vector2.zero);

            List<SocialRoomMessage> msgs;
            lock (SocialStore.Sync)
            {
                msgs = r.Messages != null ? new List<SocialRoomMessage>(r.Messages) : new List<SocialRoomMessage>();
            }
            for (int i = 0; i < msgs.Count; i++)
            {
                SocialRoomMessage m = msgs[i];
                string text = string.IsNullOrEmpty(m.Text) ? "" : m.Text;
                int lines = text.Length / 28 + 1;
                bool hasPhoto = !string.IsNullOrEmpty(m.ImagePath) && PhotoService.LoadTextureCached(m.ImagePath) != null;
                float photoH = hasPhoto ? 148f : 0f;
                float h = (m.FromMe ? 38f : 56f) + lines * 22f + (hasPhoto ? (photoH + 16f) : 0f);
                if (h < 56f) h = 56f;

                GameObject row = UiKit.Row(roomContent, h, new Color(0f, 0f, 0f, 0f), null);
                row.GetComponent<Image>().raycastTarget = false;

                Color fill = m.FromMe ? UiKit.MyBubble : UiKit.Card2;
                Color border = m.FromMe ? UiKit.Primary : UiKit.Line;
                GameObject bubble = UiKit.CardPanel(row.transform, "RoomBubble", fill, border, 1.5f);
                if (m.FromMe) UiKit.Anchor(bubble, new Vector2(0.24f, 0f), new Vector2(0.99f, 1f), Vector2.zero, Vector2.zero);
                else UiKit.Anchor(bubble, new Vector2(0.01f, 0f), new Vector2(0.78f, 1f), Vector2.zero, Vector2.zero);

                float topPad = 5f;
                if (hasPhoto)
                {
                    string mImg = m.ImagePath;
                    string mDesc = string.IsNullOrEmpty(m.ImageDesc) ? text : m.ImageDesc;
                    GameObject pObj = UiKit.Photo(bubble.transform, mImg, photoH, delegate { ShowLightbox(mImg, mDesc); });
                    if (pObj != null)
                    {
                        UiKit.Anchor(pObj, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(10f, -8f - photoH), new Vector2(-10f, -8f));
                        topPad = photoH + 12f;
                    }
                }

                string sender = m.FromMe ? "" : ("<color=#a06bff><b>" + UiKit.Escape(m.From) + "</b></color>\n");
                string hhmm = TimeFmt.Hhmm(m.Unix);
                string body = sender + UiKit.Escape(text) + (string.IsNullOrEmpty(hhmm) ? "" : ("\n<color=#9a93ad><size=11>" + hhmm + "</size></color>"));
                TextMeshProUGUI label = UiKit.Text(bubble.transform, body, 15f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
                UiKit.Stretch(label.gameObject, 12f, 5f, 12f, topPad);
            }
            Canvas.ForceUpdateCanvases();
            if (roomScroll != null) roomScroll.verticalNormalizedPosition = 0f;

            GameObject inputBar = UiKit.Panel(mainBody.transform, "RoomInputBar", new Color(0f, 0f, 0f, 0f));
            UiKit.Anchor(inputBar, new Vector2(0f, 0f), new Vector2(1f, 0.098f), Vector2.zero, Vector2.zero);

            roomInput = UiKit.Input(inputBar.transform, L.T("在群里说点什么（Enter 发送）...", "Message group (Enter to send)..."));
            roomInput.text = draftRoomText ?? "";
            UiKit.Anchor(roomInput.gameObject, new Vector2(0f, 0.12f), new Vector2(0.705f, 0.88f), Vector2.zero, Vector2.zero);

            Button roomAlbumBtn = UiKit.BorderButton(inputBar.transform, L.T("相册", "Album"), 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                if (ChatService.IsBusy(r.Id)) return;
                albumPickerMode = "room";
                detailPhotoId = null;
                activeTab = 2;
                RefreshAll();
            });
            roomAlbumBtn.interactable = !busy;
            UiKit.Anchor(roomAlbumBtn.gameObject, new Vector2(0.715f, 0.12f), new Vector2(0.838f, 0.88f), Vector2.zero, Vector2.zero);

            Button sendBtn = UiKit.Button(inputBar.transform, L.T("发送", "Send"), 16f, UiKit.Primary, Color.white, OnSendRoomClicked);
            sendBtn.interactable = !busy;
            UiKit.Anchor(sendBtn.gameObject, new Vector2(0.85f, 0.12f), new Vector2(1f, 0.88f), Vector2.zero, Vector2.zero);
        }

        private void OnInviteClicked()
        {
            NpcContact c = SocialStore.ContactById(chatContactId);
            if (c == null) return;

            if (NpcPresenceManager.IsActiveFor(c.Id))
            {
                NpcPresenceManager.CancelOrEndEarly();
                noticeText = "";
                RefreshAll();
                return;
            }

            string reason;
            if (NpcPresenceManager.TryInvite(c, out reason))
            {
                noticeText = "";
                Close();
            }
            else
            {
                noticeText = reason;
                RefreshAll();
            }
        }

        private void OnSendChatClicked()
        {
            NpcContact c = SocialStore.ContactById(chatContactId);
            if (c == null || chatInput == null || showPersonaCard) return;
            if (ChatService.IsBusy(c.Id)) return;

            string text = chatInput.text == null ? "" : chatInput.text.Trim();
            if (text.Length == 0) return;

            string quote = replyToChatText ?? "";
            chatInput.text = "";
            draftChatText = "";
            replyToChatText = "";
            noticeText = "";
            bool inPerson = NpcPresenceManager.IsArrivedFor(c.Id);

            ChatService.SendPlayerMessage(c, text, inPerson, quote, delegate
            {
                RefreshAll();
            });
        }

        private void OnSendRoomClicked()
        {
            if (string.IsNullOrEmpty(activeRoomId) || roomInput == null) return;
            SocialRoom r = SocialStore.RoomById(activeRoomId);
            if (r == null || ChatService.IsBusy(r.Id)) return;

            string text = roomInput.text == null ? "" : roomInput.text.Trim();
            if (text.Length == 0) return;

            roomInput.text = "";
            draftRoomText = "";
            ChatService.SendRoomMessage(r, text, delegate
            {
                RefreshAll();
            });
        }
    }
}
