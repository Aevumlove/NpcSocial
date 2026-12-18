using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NpcSocial
{
    public partial class SocialOverlayView
    {
        public bool IsLightboxOpen
        {
            get { return lightboxObj != null; }
        }

        public void HideLightbox()
        {
            if (lightboxObj != null)
            {
                try { UnityEngine.Object.Destroy(lightboxObj); } catch { }
                lightboxObj = null;
            }
        }

        public void ShowLightbox(string imagePath, string caption)
        {
            HideLightbox();
            if (appShell == null || string.IsNullOrWhiteSpace(imagePath)) return;

            Texture2D tex = PhotoService.LoadTextureCached(imagePath);
            if (tex == null)
            {
                ShowToast(L.T("图片文件不可用", "Image file unavailable"));
                return;
            }

            lightboxObj = UiKit.Panel(appShell.transform, "LightboxModal", new Color(0.02f, 0.02f, 0.04f, 0.96f));
            lightboxObj.GetComponent<Image>().raycastTarget = true;
            UiKit.Stretch(lightboxObj, 0f, 0f, 0f, 0f);

            Button closeBtn = UiKit.BorderButton(lightboxObj.transform, L.T("× 关闭预览", "× Close"), 15f, UiKit.Card2, UiKit.Line, UiKit.Ink, HideLightbox);
            UiKit.Anchor(closeBtn.gameObject, new Vector2(0.76f, 0.92f), new Vector2(0.98f, 0.98f), Vector2.zero, Vector2.zero);

            GameObject imgGo = new GameObject("LightboxRaw");
            RectTransform rt = imgGo.AddComponent<RectTransform>();
            rt.SetParent(lightboxObj.transform, false);
            UiKit.Anchor(imgGo, new Vector2(0.03f, 0.14f), new Vector2(0.97f, 0.90f), Vector2.zero, Vector2.zero);
            RawImage raw = imgGo.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;

            try
            {
                AspectRatioFitter fitter = imgGo.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fitter.aspectRatio = (float)tex.width / Math.Max(1f, (float)tex.height);
            }
            catch
            {
            }

            string cap = string.IsNullOrWhiteSpace(caption) ? L.T("点击右上角关闭或按 Esc 返回", "Click Close or press Esc to go back") : caption.Trim();
            GameObject capBar = UiKit.CardPanel(lightboxObj.transform, "LightboxCap", UiKit.Card, UiKit.Line, 1f);
            UiKit.Anchor(capBar, new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.12f), Vector2.zero, Vector2.zero);
            TextMeshProUGUI capTxt = UiKit.Text(capBar.transform, UiKit.Escape(cap), 14f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Stretch(capTxt.gameObject, 12f, 4f, 12f, 4f);
        }

        public void OpenOrPromoteChat(string authorId, string authorName, string channel, string triggerCaption)
        {
            NpcContact npc = SocialStore.ContactById(authorId);
            if (npc == null && !string.IsNullOrWhiteSpace(authorName))
            {
                npc = SocialStore.ContactByName(authorName);
            }
            if (npc != null)
            {
                OpenChatByContactId(npc.Id);
                return;
            }

            NpcContact newNpc;
            bool newlyPromoted;
            string err;
            if (!SocialStore.PromoteAmbientToContact(authorId, authorName, channel, triggerCaption, out newNpc, out newlyPromoted, out err))
            {
                ShowToast(string.IsNullOrEmpty(err) ? L.T("无法开启私聊", "Unable to start DM") : err);
                return;
            }
            if (newlyPromoted)
            {
                ChatService.EnrichPromotedContactAsync(newNpc, triggerCaption, delegate { RefreshAll(); });
                ShowToast(L.T("「" + newNpc.Name + "」已转正为新联系人（固定 3D 形象与记忆已建立）", newNpc.Name + " added as a contact (persistent 3D look & memory created)"));
            }
            OpenChatByContactId(newNpc.Id);
        }

        public void OpenUserProfile(string userName)
        {
            if (string.IsNullOrWhiteSpace(userName)) return;
            viewingUserName = userName.Trim();
            confirmDemoteDynamic = false;
            homeVisible = false;
            detailPostId = null;
            detailPhotoId = null;
            albumPickerMode = "";
            noticeText = "";
            RefreshAll();
        }

        private void BuildUserProfileView()
        {
            string uName = viewingUserName;
            NpcContact npc = SocialStore.ContactByName(uName);
            AmbientAccount amb = npc == null ? SocialStore.AmbientByName(uName) : null;
            bool isMe = L.IsPlayerName(uName);
            bool following = SocialStore.IsFollowing(uName);
            bool blocked = SocialStore.IsBlocked(uName);

            GameObject head = UiKit.Panel(mainBody.transform, "UserProfHead", new Color(0f, 0f, 0f, 0f));
            head.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(head, new Vector2(0f, 0.915f), new Vector2(1f, 0.995f), Vector2.zero, Vector2.zero);

            Button backBtn = UiKit.BorderButton(head.transform, L.T("‹ 返回", "‹ Back"), 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                viewingUserName = null;
                confirmDemoteDynamic = false;
                RefreshAll();
            });
            UiKit.Anchor(backBtn.gameObject, new Vector2(0.005f, 0.12f), new Vector2(0.16f, 0.88f), Vector2.zero, Vector2.zero);

            TextMeshProUGUI titleTxt = UiKit.Text(head.transform, L.T(UiKit.Escape(uName) + " 的主页", UiKit.Escape(uName) + "'s Profile"), 19f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(titleTxt.gameObject, new Vector2(0.18f, 0f), new Vector2(0.98f, 1f), Vector2.zero, Vector2.zero);

            RectTransform content;
            ScrollRect scroll = UiKit.Scroll(mainBody.transform, out content);
            UiKit.Anchor(scroll.gameObject, new Vector2(0f, 0f), new Vector2(1f, 0.905f), Vector2.zero, Vector2.zero);

            float cardH = isMe ? 100f : (npc != null && npc.IsDynamic ? 196f : 162f);
            GameObject infoCard = UiKit.CardRow(content, cardH, UiKit.Card, blocked ? UiKit.Danger : UiKit.Line, null);
            string letter = uName.Length > 0 ? uName.Substring(0, 1) : "?";
            string chType = npc != null ? npc.Channel : (amb != null ? amb.Channel : activeChannel);
            Color avCol = chType == "online" ? UiKit.AvatarOnline : UiKit.AvatarLocal;
            GameObject av = UiKit.Avatar(infoCard.transform, letter, isMe ? UiKit.Primary : avCol, 22f);
            UiKit.Anchor(av, new Vector2(0.03f, 0.72f), new Vector2(0.03f, 0.72f), new Vector2(0f, -24f), new Vector2(48f, 24f));

            string genderIcon = "";
            if (npc != null) genderIcon = npc.AvatarType == "NewMale" ? " ♂" : " ♀";
            else if (amb != null) genderIcon = amb.Gender == "male" ? " ♂" : " ♀";

            string subTag = npc != null ? npc.Tag : (isMe ? L.T("我自己", "Me") : (amb != null ? amb.Tag : L.T("社区网友（背景板）", "Community User (Ambient)")));
            string nameLine = UiKit.Escape(uName + genderIcon) + "  <color=#9a93ad><size=13>" + UiKit.Escape(subTag) + "</size></color>";
            if (npc != null && npc.IsDynamic) nameLine += "  <color=#54d18b><size=12>" + L.T("[已转正]", "[Contact]") + "</size></color>";
            if (blocked) nameLine += "  <color=#ff5fa2>" + L.T("[已拉黑]", "[Blocked]") + "</color>";
            TextMeshProUGUI nTxt = UiKit.Text(infoCard.transform, nameLine, 18f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(nTxt.gameObject, new Vector2(0.03f, 0.75f), new Vector2(0.97f, 0.96f), new Vector2(58f, 0f), Vector2.zero);

            string bioText;
            if (npc != null)
            {
                bioText = npc.Personality + L.T("\n当前阶段：", "\nStage: ") + npc.StageLabel() + L.T(" · 见面 ", " · Met ") + npc.Visits + L.T(" 次", "x") + (npc.Channel == "local" ? (L.T(" · 怀疑值 ", " · Suspicion ") + Math.Round(npc.Suspicion) + "/100") : "");
            }
            else if (amb != null)
            {
                bioText = (string.IsNullOrWhiteSpace(amb.Bio) ? amb.Personality : amb.Bio) + L.T("\n背景板账号 · 点击下方「私信 TA（转正）」后将获得独立 3D 外貌、好感成长与长期记忆，可约线下见面。", "\nAmbient account · Click 'DM (Add Contact)' below to unlock a persistent 3D look, affection progression, memory, and meetups.");
            }
            else
            {
                bioText = isMe ? L.T("我的社交平台账号。", "My social platform account.") : L.T("同城社区账号 · 点击「私信 TA（转正）」即可成为可对话、可邀约见面的独立 NPC。", "Local community account · Click 'DM (Add Contact)' to make them an interactive NPC you can chat and meet with.");
            }
            float bioBottom = isMe ? 0.12f : (npc != null && npc.IsDynamic ? 0.44f : 0.34f);
            TextMeshProUGUI bTxt = UiKit.Text(infoCard.transform, UiKit.Escape(bioText), 13f, UiKit.Muted, TextAlignmentOptions.TopLeft);
            UiKit.Anchor(bTxt.gameObject, new Vector2(0.03f, bioBottom), new Vector2(0.97f, 0.73f), new Vector2(58f, 0f), Vector2.zero);

            List<SocialPost> allPosts = SocialStore.SnapshotPosts(null);
            string latestAuthorCaption = "";
            for (int i = 0; i < allPosts.Count; i++)
            {
                if (string.Equals(allPosts[i].AuthorName, uName, StringComparison.OrdinalIgnoreCase))
                {
                    latestAuthorCaption = allPosts[i].Caption;
                    break;
                }
            }

            if (!isMe)
            {
                string capturedName = uName;
                float actY0 = npc != null && npc.IsDynamic ? 0.23f : 0.08f;
                float actY1 = npc != null && npc.IsDynamic ? 0.41f : 0.30f;

                Button followBtn = UiKit.ToggleButton(infoCard.transform, following ? L.T("已关注", "Following") : L.T("+ 关注", "+ Follow"), following, delegate
                {
                    bool nowF = SocialStore.ToggleFollow(capturedName);
                    ShowToast(nowF ? (L.T("已关注 ", "Followed ") + capturedName) : (L.T("已取消关注 ", "Unfollowed ") + capturedName));
                    RefreshAll();
                });
                UiKit.Anchor(followBtn.gameObject, new Vector2(0.03f, actY0), new Vector2(0.28f, actY1), Vector2.zero, Vector2.zero);

                string dmLabel = npc != null ? L.T("私信 TA", "DM") : L.T("私信 TA（转正）", "DM (Add Contact)");
                string capturedAmbId = amb != null ? amb.Id : "";
                string capturedChannel = chType;
                string capturedCap = latestAuthorCaption;
                Button dmBtn = UiKit.Button(infoCard.transform, dmLabel, 14f, UiKit.Primary, Color.white, delegate
                {
                    viewingUserName = null;
                    confirmDemoteDynamic = false;
                    OpenOrPromoteChat(npc != null ? npc.Id : capturedAmbId, capturedName, capturedChannel, capturedCap);
                });
                UiKit.Anchor(dmBtn.gameObject, new Vector2(0.30f, actY0), new Vector2(0.64f, actY1), Vector2.zero, Vector2.zero);

                Button blockBtn = UiKit.BorderButton(infoCard.transform, blocked ? L.T("取消拉黑", "Unblock") : L.T("拉黑（防刷到动态）", "Block (Hide Feed)"), 13f, blocked ? UiKit.Danger : UiKit.Card2, blocked ? UiKit.Danger : UiKit.Line, UiKit.Ink, delegate
                {
                    bool nowB = SocialStore.ToggleBlock(capturedName);
                    if (nowB && npc != null && npc.Channel == "local" && !npc.KnowsSecret)
                    {
                        lock (SocialStore.Sync)
                        {
                            npc.Trust = Math.Max(0f, npc.Trust - 2f);
                            if (npc.Suspicion >= 20f) npc.Suspicion = Math.Min(100f, npc.Suspicion + 5f);
                            npc.AddMemory(L.T("突然发现真菜香在社交平台上把自己拉黑了，心里有点纳闷和在意。", "Noticed Manaka blocked me on the social app; feeling puzzled and a bit hurt."));
                        }
                        SocialStore.SaveNow();
                        ShowToast(L.T("已拉黑 " + capturedName + "（她刷不到你的 Skyline 帖了，但对你的信任略有下降）", "Blocked " + capturedName + " (they won't see your Skyline posts, slight trust drop)"));
                    }
                    else
                    {
                        ShowToast(nowB ? L.T("已拉黑 " + capturedName + "（现实侧将无法刷到你的 Skyline 帖）", "Blocked " + capturedName + " (hidden from your Skyline posts)") : L.T("已解除对 " + capturedName + " 的拉黑", "Unblocked " + capturedName));
                    }
                    RefreshAll();
                });
                UiKit.Anchor(blockBtn.gameObject, new Vector2(0.66f, actY0), new Vector2(0.97f, actY1), Vector2.zero, Vector2.zero);

                if (npc != null && npc.IsDynamic)
                {
                    string dynId = npc.Id;
                    Button demoteBtn = UiKit.BorderButton(infoCard.transform, confirmDemoteDynamic ? L.T("确认移出联系人？（保留旧动态）", "Confirm remove contact? (keeps old posts)") : L.T("移出联系人（退回背景板）", "Remove Contact (revert to ambient)"), 13f, confirmDemoteDynamic ? UiKit.Danger : UiKit.Card2, confirmDemoteDynamic ? UiKit.Danger : UiKit.Line, UiKit.Ink, delegate
                    {
                        if (!confirmDemoteDynamic)
                        {
                            confirmDemoteDynamic = true;
                            RefreshAll();
                            return;
                        }
                        confirmDemoteDynamic = false;
                        string err;
                        if (SocialStore.DemoteDynamicContact(dynId, out err))
                        {
                            if (chatContactId == dynId) chatContactId = null;
                            ShowToast(L.T("已将 " + capturedName + " 移出联系人列表", "Removed " + capturedName + " from contacts"));
                        }
                        else
                        {
                            ShowToast(err);
                        }
                        RefreshAll();
                    });
                    UiKit.Anchor(demoteBtn.gameObject, new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.19f), Vector2.zero, Vector2.zero);
                }
            }

            AddSectionTitle(content, L.T(uName + " 的全部动态", "Posts by " + uName));
            int hits = 0;
            for (int i = 0; i < allPosts.Count; i++)
            {
                if (string.Equals(allPosts[i].AuthorName, uName, StringComparison.OrdinalIgnoreCase))
                {
                    hits++;
                    BuildPostCard(content, allPosts[i], true);
                }
            }
            if (hits == 0)
            {
                AddInfoRow(content, L.T("TA 还没有发布过公开动态。", "No public posts yet."), 52f);
            }
        }
    }
}
