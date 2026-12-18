using System;
using System.Collections.Generic;
using SFM_custom_mission_v2;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NpcSocial
{
    public partial class SocialOverlayView
    {
        private void BuildFeedView()
        {
            bool isOnline = activeChannel == "online";

            // .feed-tabs bar
            GameObject ftabs = UiKit.Panel(mainBody.transform, "FeedTabs", new Color(0f, 0f, 0f, 0f));
            ftabs.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(ftabs, new Vector2(0f, 0.942f), new Vector2(1f, 0.996f), Vector2.zero, Vector2.zero);

            BuildFeedTabBtn(ftabs.transform, 0.00f, 0.16f, L.T("全部", "All"), "all");
            BuildFeedTabBtn(ftabs.transform, 0.17f, 0.33f, L.T("我的", "Mine"), "mine");
            if (isOnline)
            {
                BuildFeedTabBtn(ftabs.transform, 0.34f, 0.50f, "18+", "nsfw");
            }

            Button reloadBtn = UiKit.BorderButton(ftabs.transform, L.T("刷新", "Refresh"), 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                RefreshAll();
                ShowToast(L.T("已刷新", "Refreshed"));
            });
            UiKit.Anchor(reloadBtn.gameObject, new Vector2(0.64f, 0.08f), new Vector2(0.80f, 0.92f), Vector2.zero, Vector2.zero);

            Button genBtn = UiKit.BorderButton(ftabs.transform, L.T("+ 刷一批", "+ New Posts"), 14f, UiKit.Card2, UiKit.Line, UiKit.Pink, delegate
            {
                ShowToast(L.T("正在由 AI 生成社区动态...", "Generating community posts via AI..."));
                ChatService.GenerateCommunityPost(activeChannel, delegate { RefreshAll(); });
            });
            UiKit.Anchor(genBtn.gameObject, new Vector2(0.815f, 0.08f), new Vector2(0.995f, 0.92f), Vector2.zero, Vector2.zero);

            // Search & Trending Tags strip
            GameObject searchRow = UiKit.Panel(mainBody.transform, "FeedSearchRow", new Color(0f, 0f, 0f, 0f));
            searchRow.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(searchRow, new Vector2(0f, 0.884f), new Vector2(1f, 0.936f), Vector2.zero, Vector2.zero);

            feedSearchInput = UiKit.Input(searchRow.transform, L.T("搜帖子/关键词...", "Search posts/keywords..."));
            feedSearchInput.text = feedSearch ?? "";
            UiKit.Anchor(feedSearchInput.gameObject, new Vector2(0f, 0.06f), new Vector2(0.32f, 0.94f), Vector2.zero, Vector2.zero);

            Button fSearchBtn = UiKit.BorderButton(searchRow.transform, L.T("搜", "Go"), 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                feedSearch = feedSearchInput != null ? (feedSearchInput.text ?? "").Trim() : "";
                RefreshAll();
            });
            UiKit.Anchor(fSearchBtn.gameObject, new Vector2(0.33f, 0.06f), new Vector2(0.41f, 0.94f), Vector2.zero, Vector2.zero);

            List<string> trends = SocialStore.SnapshotTrendingTags(activeChannel);
            float tx = 0.425f;
            for (int tIdx = 0; tIdx < trends.Count && tx < 0.90f; tIdx++)
            {
                string tagName = trends[tIdx];
                bool isSel = string.Equals(activeTagFilter, tagName, StringComparison.OrdinalIgnoreCase);
                float tw = Math.Min(0.20f, Math.Max(0.11f, tagName.Length * 0.024f + 0.04f));
                if (tx + tw > 0.92f) break;
                Button tBtn = UiKit.BorderButton(searchRow.transform, "#" + tagName, 12f, isSel ? UiKit.Primary : UiKit.Card2, isSel ? UiKit.Pink : UiKit.Line, UiKit.Ink, delegate
                {
                    activeTagFilter = isSel ? "" : tagName;
                    RefreshAll();
                });
                UiKit.Anchor(tBtn.gameObject, new Vector2(tx, 0.08f), new Vector2(tx + tw, 0.92f), Vector2.zero, Vector2.zero);
                tx += tw + 0.01f;
            }

            if (!string.IsNullOrEmpty(feedSearch) || !string.IsNullOrEmpty(activeTagFilter))
            {
                Button clrBtn = UiKit.BorderButton(searchRow.transform, "×", 13f, UiKit.Card2, UiKit.Line, UiKit.Pink, delegate
                {
                    feedSearch = "";
                    activeTagFilter = "";
                    if (feedSearchInput != null) feedSearchInput.text = "";
                    RefreshAll();
                });
                UiKit.Anchor(clrBtn.gameObject, new Vector2(0.935f, 0.08f), new Vector2(1f, 0.92f), Vector2.zero, Vector2.zero);
            }

            // .composer
            int photoCount = draftExtraPhotos.Count > 0 ? draftExtraPhotos.Count : (!string.IsNullOrEmpty(draftPhotoPath) ? 1 : 0);
            bool hasPhoto = photoCount > 0;
            bool showLocalWarn = isOnline && composerLocalVisible && composerVis == "public";
            bool showComposerFooter = showLocalWarn || hasPhoto;
            float compBottom = showComposerFooter ? 0.652f : 0.696f;
            GameObject composer = UiKit.CardPanel(mainBody.transform, "Composer", UiKit.Card, UiKit.Line, 1.5f);
            UiKit.Anchor(composer, new Vector2(0f, compBottom), new Vector2(1f, 0.876f), Vector2.zero, Vector2.zero);

            feedInput = UiKit.Input(composer.transform, isOnline ? L.T("发条 Skyline 动态（支持 #话题 标签）...", "Write a Skyline post (supports #hashtags)...") : L.T("分享现实日常（支持 #话题 标签）...", "Share a real-life update (supports #hashtags)..."));
            feedInput.text = draftFeedText ?? "";
            UiKit.Anchor(feedInput.gameObject, new Vector2(0.02f, showComposerFooter ? 0.52f : 0.44f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero);

            float btnY0 = showComposerFooter ? 0.24f : 0.08f;
            float btnY1 = showComposerFooter ? 0.47f : 0.37f;

            if (isOnline)
            {
                Button nsfwBtn = UiKit.ToggleButton(composer.transform, "18+", composerNsfw, delegate
                {
                    composerNsfw = !composerNsfw;
                    RefreshAll();
                });
                UiKit.Anchor(nsfwBtn.gameObject, new Vector2(0.02f, btnY0), new Vector2(0.105f, btnY1), Vector2.zero, Vector2.zero);

                string visText = composerVis == "followers" ? L.T("仅粉丝", "Fans Only") : L.T("公开", "Public");
                Button visBtn = UiKit.BorderButton(composer.transform, visText, 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
                {
                    composerVis = composerVis == "public" ? "followers" : "public";
                    if (composerVis == "followers") composerLocalVisible = false;
                    RefreshAll();
                });
                UiKit.Anchor(visBtn.gameObject, new Vector2(0.111f, btnY0), new Vector2(0.198f, btnY1), Vector2.zero, Vector2.zero);

                Button locVisBtn = UiKit.ToggleButton(composer.transform, L.T("熟人可见", "Locals See"), composerLocalVisible && composerVis == "public", delegate
                {
                    if (composerVis != "public") return;
                    composerLocalVisible = !composerLocalVisible;
                    RefreshAll();
                });
                UiKit.Anchor(locVisBtn.gameObject, new Vector2(0.204f, btnY0), new Vector2(0.324f, btnY1), Vector2.zero, Vector2.zero);

                if (composerLocalVisible && composerVis == "public")
                {
                    Button hideRinBtn = UiKit.ToggleButton(composer.transform, L.T("屏熟人", "Hide IRL"), composerHideLocalKnown, delegate
                    {
                        composerHideLocalKnown = !composerHideLocalKnown;
                        RefreshAll();
                    });
                    UiKit.Anchor(hideRinBtn.gameObject, new Vector2(0.330f, btnY0), new Vector2(0.418f, btnY1), Vector2.zero, Vector2.zero);
                }

                if (hasPhoto)
                {
                    float mx0 = (composerLocalVisible && composerVis == "public") ? 0.424f : 0.332f;
                    float mx1 = (composerLocalVisible && composerVis == "public") ? 0.522f : 0.448f;
                    Button mosaicToggleBtn = UiKit.ToggleButton(composer.transform, L.T("脸部打码", "Blur Face"), composerAutoMosaic, delegate
                    {
                        composerAutoMosaic = !composerAutoMosaic;
                        RefreshAll();
                    });
                    UiKit.Anchor(mosaicToggleBtn.gameObject, new Vector2(mx0, btnY0), new Vector2(mx1, btnY1), Vector2.zero, Vector2.zero);
                }
            }
            else
            {
                string stageDisplay = StageNames.Display(PlayerData.stage.ToString());
                TextMeshProUGUI locTxt = UiKit.Text(composer.transform, L.T("位置：", "Location: ") + stageDisplay + L.T(" · 现实好友可见", " · Visible to RL friends"), 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(locTxt.gameObject, new Vector2(0.025f, btnY0), new Vector2(0.485f, btnY1), Vector2.zero, Vector2.zero);
            }

            float snapX0 = (isOnline && hasPhoto && composerLocalVisible && composerVis == "public") ? 0.528f : 0.515f;
            Button snapBtn = UiKit.BorderButton(composer.transform, hasPhoto ? L.T("+拍图", "+Snap") : L.T("拍照", "Snap"), 13f, UiKit.Card2, hasPhoto ? UiKit.Ok : UiKit.Line, hasPhoto ? UiKit.Ok : UiKit.Ink, delegate
            {
                string pErr;
                if (!PhotoCameraDirector.StartCamera(false, CameraReturnMode.AttachFeed, activeChannel, out pErr))
                {
                    ShowToast(pErr);
                }
            });
            UiKit.Anchor(snapBtn.gameObject, new Vector2(snapX0, btnY0), new Vector2(0.618f, btnY1), Vector2.zero, Vector2.zero);

            Button albumPickBtn = UiKit.BorderButton(composer.transform, hasPhoto ? L.T("相册(" + photoCount + ")", "Album(" + photoCount + ")") : L.T("相册", "Album"), 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                albumPickerMode = "feed";
                detailPhotoId = null;
                activeTab = 2;
                RefreshAll();
            });
            UiKit.Anchor(albumPickBtn.gameObject, new Vector2(0.622f, btnY0), new Vector2(hasPhoto ? 0.728f : 0.768f, btnY1), Vector2.zero, Vector2.zero);

            if (hasPhoto)
            {
                Button clearPhotoBtn = UiKit.BorderButton(composer.transform, "×", 14f, UiKit.Card2, UiKit.Line, UiKit.Muted, delegate
                {
                    draftExtraPhotos.Clear();
                    draftPhotoPath = "";
                    draftPhotoDesc = "";
                    draftPhotoNsfw = false;
                    RefreshAll();
                });
                UiKit.Anchor(clearPhotoBtn.gameObject, new Vector2(0.734f, btnY0), new Vector2(0.772f, btnY1), Vector2.zero, Vector2.zero);
            }

            Button pubBtn = UiKit.Button(composer.transform, L.T("发帖", "Post"), 16f, UiKit.Primary, Color.white, OnPublishPostClicked);
            UiKit.Anchor(pubBtn.gameObject, new Vector2(0.785f, btnY0), new Vector2(0.98f, btnY1), Vector2.zero, Vector2.zero);

            if (showComposerFooter)
            {
                string footTxt = "";
                if (hasPhoto) footTxt = "<color=#54d18b>" + L.T("[已附 " + photoCount + "/4 张照]", "[" + photoCount + "/4 photo(s)]") + "</color> " + UiKit.Escape(draftPhotoDesc);
                if (showLocalWarn)
                {
                    if (!string.IsNullOrEmpty(footTxt)) footTxt += "  ·  ";
                    footTxt += composerHideLocalKnown
                        ? "<color=#a06bff>" + L.T("已勾选屏蔽全部现实熟人，不会推给现实侧联系人。", "Hidden from all real-life contacts.") + "</color>"
                        : "<color=#ffcf8a>" + L.T("注意：未屏蔽的现实熟人可能刷到这条。", "Note: unblocked real-life contacts may see this post.") + "</color>";
                }
                TextMeshProUGUI warn = UiKit.Text(composer.transform, footTxt, 12f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(warn.gameObject, new Vector2(0.025f, 0.03f), new Vector2(0.975f, 0.21f), Vector2.zero, Vector2.zero);
            }

            // Posts list
            RectTransform postsContent;
            ScrollRect scroll = UiKit.Scroll(mainBody.transform, out postsContent);
            UiKit.Anchor(scroll.gameObject, new Vector2(0f, 0f), new Vector2(1f, compBottom - 0.012f), Vector2.zero, Vector2.zero);

            if (isOnline && feedFilter == "all" && string.IsNullOrEmpty(feedSearch))
            {
                BuildTrendingBoardCard(postsContent);
            }

            List<SocialPost> raw = SocialStore.SnapshotPosts(activeChannel);
            List<SocialPost> list = new List<SocialPost>();
            string q = (feedSearch ?? "").Trim().ToLowerInvariant();
            for (int i = 0; i < raw.Count; i++)
            {
                SocialPost p = raw[i];
                if (feedFilter == "mine" && p.AuthorId != "me") continue;
                if (feedFilter == "nsfw" && !p.Nsfw) continue;
                if (!string.IsNullOrEmpty(activeTagFilter))
                {
                    bool hasTag = p.Tags != null && p.Tags.Contains(activeTagFilter);
                    if (!hasTag && (p.Caption == null || !p.Caption.Contains("#" + activeTagFilter))) continue;
                }
                if (!string.IsNullOrEmpty(q))
                {
                    bool hit = (p.Caption ?? "").ToLowerInvariant().Contains(q)
                        || (p.AuthorName ?? "").ToLowerInvariant().Contains(q)
                        || (p.StageDisplay ?? "").ToLowerInvariant().Contains(q);
                    if (!hit) continue;
                }
                list.Add(p);
            }

            if (list.Count == 0)
            {
                AddInfoRow(postsContent, L.T("这里还没有帖子，发一条试试看。", "No posts here yet. Try posting something!"), 60f);
                return;
            }

            string lastBucket = "";
            for (int i = 0; i < list.Count; i++)
            {
                string bucket = TimeBucketLabel(list[i].Unix);
                if (bucket != lastBucket)
                {
                    lastBucket = bucket;
                    AddSectionTitle(postsContent, bucket);
                }
                BuildPostCard(postsContent, list[i], true);
            }
        }

        private void BuildTrendingBoardCard(Transform parent)
        {
            List<TrendingTopic> topics = SocialStore.SnapshotTrendingTopics("online", 5);
            if (topics.Count == 0) return;

            float cardH = trendingExpanded ? (44f + topics.Count * 32f) : 40f;
            GameObject board = UiKit.CardRow(parent, cardH, UiKit.Card2, UiKit.Purple, null);

            TextMeshProUGUI hdr = UiKit.Text(board.transform, L.T("<color=#ff5fa2><b>Skyline 实时热搜话题榜</b></color>  <color=#9a93ad><size=12>带热门 #标签 发帖可获更高曝光</size></color>", "<color=#ff5fa2><b>Skyline Trending Topics</b></color>  <color=#9a93ad><size=12>Use hot #tags for more reach</size></color>"), 14f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(hdr.gameObject, new Vector2(0.025f, 1f), new Vector2(0.84f, 1f), new Vector2(0f, -34f), new Vector2(0f, -6f));

            Button foldBtn = UiKit.BorderButton(board.transform, trendingExpanded ? L.T("收起", "Hide") : L.T("展开", "Show"), 12f, UiKit.Card, UiKit.Line, UiKit.Ink, delegate
            {
                trendingExpanded = !trendingExpanded;
                RefreshAll();
            });
            UiKit.Anchor(foldBtn.gameObject, new Vector2(0.86f, 1f), new Vector2(0.975f, 1f), new Vector2(0f, -33f), new Vector2(0f, -7f));

            if (!trendingExpanded) return;

            for (int i = 0; i < topics.Count; i++)
            {
                TrendingTopic tp = topics[i];
                float yTop = -40f - i * 32f;
                float yBot = yTop - 28f;

                string rankColor = i == 0 ? "#ff5fa2" : (i == 1 ? "#ffcf8a" : (i == 2 ? "#a06bff" : "#9a93ad"));
                string badge = tp.IsExplosive ? (" <color=#ff5fa2>" + L.T("[爆]", "[VIRAL]") + "</color>") : (tp.IsHot ? (" <color=#ffcf8a>" + L.T("[热]", "[HOT]") + "</color>") : "");
                bool isSelected = string.Equals(activeTagFilter, tp.Tag, StringComparison.OrdinalIgnoreCase);

                string tagTitle = "<color=" + rankColor + "><b>" + (i + 1) + ".</b></color> #" + UiKit.Escape(tp.Tag) + badge;
                string capturedTag = tp.Tag;
                Button tagFilterBtn = UiKit.Button(board.transform, tagTitle, 13.5f, isSelected ? UiKit.Primary : new Color(0f, 0f, 0f, 0f), UiKit.Ink, delegate
                {
                    activeTagFilter = isSelected ? "" : capturedTag;
                    RefreshAll();
                });
                TextMeshProUGUI tfTxt = tagFilterBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (tfTxt != null)
                {
                    tfTxt.alignment = TextAlignmentOptions.MidlineLeft;
                    UiKit.Stretch(tfTxt.gameObject, 4f, 1f, 4f, 1f);
                }
                UiKit.Anchor(tagFilterBtn.gameObject, new Vector2(0.025f, 1f), new Vector2(0.56f, 1f), new Vector2(0f, yBot), new Vector2(0f, yTop));

                TextMeshProUGUI heatTxt = UiKit.Text(board.transform, L.T("热度 " + tp.Heat + " · " + tp.PostCount + "帖", "Heat " + tp.Heat + " · " + tp.PostCount), 12f, UiKit.Muted, TextAlignmentOptions.MidlineRight);
                UiKit.Anchor(heatTxt.gameObject, new Vector2(0.57f, 1f), new Vector2(0.84f, 1f), new Vector2(0f, yBot), new Vector2(0f, yTop));

                Button joinBtn = UiKit.BorderButton(board.transform, L.T("参与", "Use"), 12f, UiKit.Card, UiKit.Line, UiKit.Pink, delegate
                {
                    if (feedInput != null) draftFeedText = feedInput.text ?? "";
                    string token = "#" + capturedTag;
                    if (string.IsNullOrEmpty(draftFeedText)) draftFeedText = token + " ";
                    else if (draftFeedText.IndexOf(token, StringComparison.OrdinalIgnoreCase) < 0) draftFeedText = draftFeedText.TrimEnd() + " " + token + " ";
                    if (feedInput != null) feedInput.text = draftFeedText;
                    ShowToast(L.T("已填入话题 " + token, "Added tag " + token));
                });
                UiKit.Anchor(joinBtn.gameObject, new Vector2(0.86f, 1f), new Vector2(0.975f, 1f), new Vector2(0f, yBot), new Vector2(0f, yTop));
            }
        }

        private static string TimeBucketLabel(double unix)
        {
            if (unix <= 0) return L.T("今天", "Today");
            try
            {
                DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                DateTime local = epoch.AddSeconds(unix).ToLocalTime().Date;
                DateTime today = DateTime.Now.Date;
                if (local == today) return L.T("今天", "Today");
                if (local == today.AddDays(-1)) return L.T("昨天", "Yesterday");
                return L.T("更早", "Earlier");
            }
            catch
            {
                return L.T("今天", "Today");
            }
        }

        private void BuildFeedTabBtn(Transform parent, float x0, float x1, string label, string mode)
        {
            bool active = feedFilter == mode;
            Button b = UiKit.BorderButton(parent, label, 14f, active ? UiKit.Card2 : UiKit.Card, active ? UiKit.Pink : UiKit.Line, active ? UiKit.Ink : UiKit.Muted, delegate
            {
                feedFilter = mode;
                RefreshAll();
            });
            UiKit.Anchor(b.gameObject, new Vector2(x0, 0.08f), new Vector2(x1, 0.92f), Vector2.zero, Vector2.zero);
        }

        private void BuildPostCard(Transform parent, SocialPost post, bool previewMode)
        {
            string caption = string.IsNullOrEmpty(post.Caption) ? "" : post.Caption;
            int capLines = caption.Length / 42 + 1;
            int totalComments = post.Comments != null ? post.Comments.Count : 0;
            int shownComments = previewMode ? Math.Min(3, totalComments) : totalComments;
            int startIdx = previewMode ? Math.Max(0, totalComments - shownComments) : 0;

            List<string> allImgs = new List<string>();
            if (!string.IsNullOrEmpty(post.ImagePath) && PhotoService.LoadTextureCached(post.ImagePath) != null)
            {
                allImgs.Add(post.ImagePath);
            }
            if (post.ExtraImages != null)
            {
                for (int e = 0; e < post.ExtraImages.Count && allImgs.Count < 4; e++)
                {
                    if (!string.IsNullOrEmpty(post.ExtraImages[e]) && PhotoService.LoadTextureCached(post.ExtraImages[e]) != null)
                    {
                        allImgs.Add(post.ExtraImages[e]);
                    }
                }
            }

            bool hasBadges = post.Nsfw || post.IsWitnessPost || post.FaceCensored || post.Visibility == "followers" || (post.Channel == "online" && post.LocalVisible) || (post.HiddenFrom != null && post.HiddenFrom.Count > 0);
            float badgeExtra = hasBadges ? 26f : 0f;
            float photoAreaH = 0f;
            if (allImgs.Count == 1) photoAreaH = previewMode ? 172f : 230f;
            else if (allImgs.Count == 2) photoAreaH = 132f;
            else if (allImgs.Count > 2) photoAreaH = 270f;
            float photoExtra = photoAreaH > 0f ? (photoAreaH + 10f) : 0f;

            float cmtExtra = 0f;
            for (int c = startIdx; c < totalComments; c++)
            {
                bool cmHasImg = !previewMode && post.Comments[c] != null && !string.IsNullOrEmpty(post.Comments[c].ImagePath) && PhotoService.LoadTextureCached(post.Comments[c].ImagePath) != null;
                cmtExtra += cmHasImg ? 116f : 30f;
            }
            float baseH = 114f + capLines * 24f + photoExtra + badgeExtra + cmtExtra + (shownComments > 0 ? 12f : 0f);

            GameObject card = UiKit.CardRow(parent, baseH, UiKit.Card, UiKit.Line, null);

            string letter = string.IsNullOrEmpty(post.AuthorName) ? "?" : post.AuthorName.Substring(0, 1);
            Color avCol = post.AuthorId == "me" ? UiKit.Primary : (post.Channel == "local" ? UiKit.AvatarLocal : UiKit.AvatarOnline);
            GameObject av = UiKit.Avatar(card.transform, letter, avCol, 18f);
            UiKit.Anchor(av, new Vector2(0.025f, 1f), new Vector2(0.025f, 1f), new Vector2(0f, -50f), new Vector2(38f, -12f));

            string handleStr = post.AuthorId == "me" ? ("@" + L.PlayerNameFor(post.Channel)) : ("@" + post.AuthorName);
            bool isFormalAuthor = post.AuthorId == "me"
                || SocialStore.ContactById(post.AuthorId) != null
                || SocialStore.ContactByName(post.AuthorName) != null;
            string roleMark = isFormalAuthor ? "" : L.T(" · 路人", " · Passerby");
            string headText = UiKit.Escape(post.AuthorName) + " <color=#9a93ad><size=13>" + UiKit.Escape(handleStr + roleMark) + " · " + TimeFmt.Ago(post.Unix) + "</size></color>";
            string authorClickName = post.AuthorName;
            Button authorBtn = UiKit.Button(card.transform, headText, 16f, new Color(0f, 0f, 0f, 0f), UiKit.Ink, delegate
            {
                OpenUserProfile(authorClickName);
            });
            TextMeshProUGUI authorTxt = authorBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (authorTxt != null)
            {
                authorTxt.alignment = TextAlignmentOptions.MidlineLeft;
                UiKit.Stretch(authorTxt.gameObject, 0f, 0f, 0f, 0f);
            }
            UiKit.Anchor(authorBtn.gameObject, new Vector2(0.025f, 1f), new Vector2(0.75f, 1f), new Vector2(44f, -50f), new Vector2(0f, -12f));

            string placePart = string.IsNullOrEmpty(post.StageDisplay) ? "" : ("[" + UiKit.Escape(post.StageDisplay) + "]");
            TextMeshProUGUI stagePill = UiKit.Text(card.transform, placePart, 12.5f, UiKit.Purple, TextAlignmentOptions.MidlineRight);
            UiKit.Anchor(stagePill.gameObject, new Vector2(0.755f, 1f), new Vector2(0.975f, 1f), new Vector2(0f, -50f), new Vector2(0f, -12f));

            float capHeight = capLines * 24f + 6f;
            TextMeshProUGUI capTxt = UiKit.Text(card.transform, UiKit.Escape(caption), 16f, UiKit.Ink, TextAlignmentOptions.TopLeft);
            UiKit.Anchor(capTxt.gameObject, new Vector2(0.03f, 1f), new Vector2(0.97f, 1f), new Vector2(0f, -56f - capHeight), new Vector2(0f, -56f));

            float curY = -56f - capHeight;
            if (allImgs.Count == 1)
            {
                string onePath = allImgs[0];
                string capStr = caption;
                GameObject photoObj = UiKit.Photo(card.transform, onePath, photoAreaH, delegate { ShowLightbox(onePath, capStr); });
                if (photoObj != null)
                {
                    UiKit.Anchor(photoObj, new Vector2(0.03f, 1f), new Vector2(0.97f, 1f), new Vector2(0f, curY - photoAreaH), new Vector2(0f, curY));
                    curY -= (photoAreaH + 8f);
                }
            }
            else if (allImgs.Count >= 2)
            {
                for (int imgIdx = 0; imgIdx < allImgs.Count; imgIdx++)
                {
                    int col = imgIdx % 2;
                    int row = imgIdx / 2;
                    float x0 = col == 0 ? 0.03f : 0.51f;
                    float x1 = col == 0 ? 0.49f : 0.97f;
                    float topY = curY - row * 136f;
                    string pPath = allImgs[imgIdx];
                    string capStr = caption;
                    GameObject cell = UiKit.Photo(card.transform, pPath, 128f, delegate { ShowLightbox(pPath, capStr); });
                    if (cell != null)
                    {
                        UiKit.Anchor(cell, new Vector2(x0, 1f), new Vector2(x1, 1f), new Vector2(0f, topY - 128f), new Vector2(0f, topY));
                    }
                }
                curY -= (photoAreaH + 8f);
            }
            if (hasBadges)
            {
                List<string> bParts = new List<string>();
                if (post.IsWitnessPost)
                {
                    bParts.Add("<color=#ff5fa2>" + L.T("[路人目击偷拍]", "[Street Candid]") + "</color>");
                    if (!post.WitnessMasked)
                    {
                        bParts.Add("<color=#ffcf8a>" + L.T("[露脸高危]", "[Face Visible!]") + "</color>");
                    }
                    else if (post.WitnessFaceHiddenReason == "back")
                    {
                        bParts.Add("<color=#54d18b>" + L.T("[背面未露脸]", "[Back View]") + "</color>");
                    }
                    else if (post.WitnessFaceHiddenReason == "mosaic")
                    {
                        bParts.Add("<color=#54d18b>" + L.T("[面部已打码]", "[Face Blurred]") + "</color>");
                    }
                    else if (post.WitnessFaceHiddenReason == "eyemask")
                    {
                        bParts.Add("<color=#54d18b>" + L.T("[戴眼罩未露脸]", "[Blindfold]") + "</color>");
                    }
                    else
                    {
                        bParts.Add("<color=#54d18b>" + L.T("[已遮脸]", "[Face Hidden]") + "</color>");
                    }
                }
                else if (post.FaceCensored)
                {
                    bParts.Add("<color=#54d18b>" + L.T("[面部已打码]", "[Face Blurred]") + "</color>");
                }
                if (post.Nsfw) bParts.Add("<color=#ff5fa2>[18+]</color>");
                if (post.Visibility == "followers") bParts.Add("<color=#a06bff>" + L.T("[仅粉丝]", "[Fans Only]") + "</color>");
                if (post.Channel == "online" && post.LocalVisible && !post.IsWitnessPost) bParts.Add("<color=#ffcf8a>" + L.T("[现实熟人可见]", "[Visible to IRL]") + "</color>");
                if (post.HiddenFrom != null && post.HiddenFrom.Count > 0) bParts.Add("<color=#9a93ad>" + L.T("[已对 " + string.Join("、", post.HiddenFrom.ToArray()) + " 隐藏]", "[Hidden from " + string.Join(", ", post.HiddenFrom.ToArray()) + "]") + "</color>");
                TextMeshProUGUI bTxt = UiKit.Text(card.transform, string.Join("  ", bParts.ToArray()), 13f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(bTxt.gameObject, new Vector2(0.03f, 1f), new Vector2(0.97f, 1f), new Vector2(0f, curY - 22f), new Vector2(0f, curY));
                curY -= 26f;
            }

            float actionY = curY - 34f;
            SocialPost capturedPost = post;
            Button likeBtn = UiKit.BorderButton(card.transform, "♥ " + post.Likes, 13f, UiKit.Card2, post.LikedByMe ? UiKit.Pink : UiKit.Line, post.LikedByMe ? UiKit.Pink : UiKit.Ink, delegate
            {
                lock (SocialStore.Sync)
                {
                    capturedPost.LikedByMe = !capturedPost.LikedByMe;
                    capturedPost.Likes += capturedPost.LikedByMe ? 1 : -1;
                    if (capturedPost.Likes < 0) capturedPost.Likes = 0;
                }
                SocialStore.SaveNow();
                RefreshAll();
            });
            UiKit.Anchor(likeBtn.gameObject, new Vector2(0.03f, 1f), new Vector2(0.14f, 1f), new Vector2(0f, actionY), new Vector2(0f, actionY + 28f));

            if (previewMode)
            {
                Button detailBtn = UiKit.BorderButton(card.transform, L.T("评论 (" + totalComments + ")", "Comments (" + totalComments + ")"), 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
                {
                    detailPostId = capturedPost.Id;
                    replyToUser = "";
                    RefreshAll();
                });
                UiKit.Anchor(detailBtn.gameObject, new Vector2(0.155f, 1f), new Vector2(0.32f, 1f), new Vector2(0f, actionY), new Vector2(0f, actionY + 28f));
            }

            float nextX = previewMode ? 0.335f : 0.155f;
            Button moreCmtBtn = UiKit.BorderButton(card.transform, L.T("刷评论", "+Replies"), 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                ChatService.RequestMoreComments(capturedPost, delegate { RefreshAll(); });
            });
            UiKit.Anchor(moreCmtBtn.gameObject, new Vector2(nextX, 1f), new Vector2(nextX + 0.14f, 1f), new Vector2(0f, actionY), new Vector2(0f, actionY + 28f));
            nextX += 0.155f;

            if (post.AuthorId == "me")
            {
                Button delBtn = UiKit.BorderButton(card.transform, L.T("删除", "Delete"), 13f, UiKit.Card2, UiKit.Line, UiKit.Muted, delegate
                {
                    SocialStore.DeletePost(capturedPost.Id);
                    if (detailPostId == capturedPost.Id) detailPostId = null;
                    ShowToast(L.T("已删除动态", "Post deleted"));
                    RefreshAll();
                });
                UiKit.Anchor(delBtn.gameObject, new Vector2(nextX, 1f), new Vector2(nextX + 0.10f, 1f), new Vector2(0f, actionY), new Vector2(0f, actionY + 28f));
                nextX += 0.115f;
            }
            else
            {
                string dmCap = capturedPost.Caption;
                if (previewMode)
                {
                    Button dmBtn = UiKit.BorderButton(card.transform, L.T("私信TA", "DM"), 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
                    {
                        OpenOrPromoteChat(capturedPost.AuthorId, capturedPost.AuthorName, capturedPost.Channel, dmCap);
                    });
                    UiKit.Anchor(dmBtn.gameObject, new Vector2(nextX, 1f), new Vector2(nextX + 0.115f, 1f), new Vector2(0f, actionY), new Vector2(0f, actionY + 28f));
                    nextX += 0.125f;
                }

                if (capturedPost.IsWitnessPost)
                {
                    Button tdBtn = UiKit.BorderButton(card.transform, L.T("交涉删帖", "Ask Delete"), 13f, UiKit.Card2, UiKit.Pink, UiKit.Pink, delegate
                    {
                        NpcContact wit = SocialStore.ContactById(capturedPost.AuthorId) ?? SocialStore.ContactByName(capturedPost.AuthorName);
                        if (wit != null && (wit.Affection >= 30f || wit.Trust >= 25f))
                        {
                            lock (SocialStore.Sync)
                            {
                                wit.AddMemory(L.T("答应了真菜香的请求，删掉了之前在 Skyline 发的偷拍帖", "Agreed to Manaka's request and deleted the candid Skyline post."));
                            }
                            SocialStore.DeletePost(capturedPost.Id);
                            if (detailPostId == capturedPost.Id) detailPostId = null;
                            ShowToast(L.T("已说服 " + capturedPost.AuthorName + " 删除了这条偷拍帖！", "Persuaded " + capturedPost.AuthorName + " to delete the candid post!"));
                            RefreshAll();
                        }
                        else
                        {
                            OpenOrPromoteChat(capturedPost.AuthorId, capturedPost.AuthorName, capturedPost.Channel, dmCap);
                            ShowToast(L.T("需先将目击者好感≥30 或信任≥25 才能要求 TA 删帖", "Requires witness Affection >= 30 or Trust >= 25 to request takedown"));
                        }
                    });
                    UiKit.Anchor(tdBtn.gameObject, new Vector2(nextX, 1f), new Vector2(nextX + 0.135f, 1f), new Vector2(0f, actionY), new Vector2(0f, actionY + 28f));
                    nextX += 0.145f;
                }
            }

            TextMeshProUGUI statsTxt = UiKit.Text(card.transform, post.Views + L.T(" 浏览", " views"), 12f, UiKit.Muted, TextAlignmentOptions.MidlineRight);
            statsTxt.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.Anchor(statsTxt.gameObject, new Vector2(nextX, 1f), new Vector2(0.97f, 1f), new Vector2(0f, actionY), new Vector2(0f, actionY + 28f));

            if (shownComments > 0)
            {
                GameObject cmtLine = UiKit.Panel(card.transform, "CmtLine", UiKit.Line);
                cmtLine.GetComponent<Image>().raycastTarget = false;
                UiKit.Anchor(cmtLine, new Vector2(0.03f, 1f), new Vector2(0.97f, 1f), new Vector2(0f, actionY - 5f), new Vector2(0f, actionY - 3.5f));

                float cy = actionY - 12f;
                for (int c = startIdx; c < totalComments; c++)
                {
                    SocialPostComment cm = post.Comments[c];
                    string rpl = string.IsNullOrEmpty(cm.ReplyTo) ? "" : (" <color=#9a93ad>" + L.T("回复 @", "reply @") + UiKit.Escape(cm.ReplyTo) + "</color>");
                    string cmLine = "<color=#a06bff><b>" + UiKit.Escape(cm.AuthorName) + "</b></color>" + rpl + "  " + UiKit.Escape(cm.Text);
                    bool cmHasImg = !previewMode && !string.IsNullOrEmpty(cm.ImagePath) && PhotoService.LoadTextureCached(cm.ImagePath) != null;

                    if (previewMode)
                    {
                        TextMeshProUGUI cmTxt = UiKit.Text(card.transform, cmLine, 14f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
                        UiKit.Anchor(cmTxt.gameObject, new Vector2(0.035f, 1f), new Vector2(0.965f, 1f), new Vector2(0f, cy - 28f), new Vector2(0f, cy));
                        cy -= 30f;
                    }
                    else
                    {
                        TextMeshProUGUI cmTxt = UiKit.Text(card.transform, cmLine, 14f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
                        UiKit.Anchor(cmTxt.gameObject, new Vector2(0.035f, 1f), new Vector2(0.75f, 1f), new Vector2(0f, cy - 28f), new Vector2(0f, cy));

                        string targetUser = cm.AuthorName;
                        Button profBtn = UiKit.Button(card.transform, L.T("主页", "Profile"), 12f, new Color(0f, 0f, 0f, 0f), UiKit.Muted, delegate
                        {
                            OpenUserProfile(targetUser);
                        });
                        UiKit.Anchor(profBtn.gameObject, new Vector2(0.76f, 1f), new Vector2(0.86f, 1f), new Vector2(0f, cy - 26f), new Vector2(0f, cy - 2f));

                        Button rplBtn = UiKit.Button(card.transform, L.T("回复", "Reply"), 12f, new Color(0f, 0f, 0f, 0f), UiKit.Muted, delegate
                        {
                            replyToUser = targetUser;
                            RefreshAll();
                        });
                        UiKit.Anchor(rplBtn.gameObject, new Vector2(0.87f, 1f), new Vector2(0.97f, 1f), new Vector2(0f, cy - 26f), new Vector2(0f, cy - 2f));
                        cy -= 30f;

                        if (cmHasImg)
                        {
                            string cmImg = cm.ImagePath;
                            string cmDesc = cm.ImageDesc;
                            GameObject cmPhoto = UiKit.Photo(card.transform, cmImg, 82f, delegate { ShowLightbox(cmImg, cmDesc); });
                            if (cmPhoto != null)
                            {
                                UiKit.Anchor(cmPhoto, new Vector2(0.05f, 1f), new Vector2(0.45f, 1f), new Vector2(0f, cy - 82f), new Vector2(0f, cy));
                            }
                            cy -= 86f;
                        }
                    }
                }
            }
        }

        private void BuildPostDetailView()
        {
            SocialPost post = SocialStore.PostById(detailPostId);
            if (post == null)
            {
                detailPostId = null;
                BuildFeedView();
                return;
            }

            GameObject head = UiKit.Panel(mainBody.transform, "PostHead", new Color(0f, 0f, 0f, 0f));
            head.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(head, new Vector2(0f, 0.92f), new Vector2(1f, 0.995f), Vector2.zero, Vector2.zero);

            TextMeshProUGUI title = UiKit.Text(head.transform, L.T("帖子详情", "Post Detail"), 20f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(title.gameObject, new Vector2(0.01f, 0f), new Vector2(0.50f, 1f), Vector2.zero, Vector2.zero);

            Button backBtn = UiKit.BorderButton(head.transform, L.T("返回", "Back"), 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                detailPostId = null;
                replyToUser = "";
                RefreshAll();
            });
            UiKit.Anchor(backBtn.gameObject, new Vector2(0.84f, 0.12f), new Vector2(0.99f, 0.88f), Vector2.zero, Vector2.zero);

            bool hasReplyBar = !string.IsNullOrEmpty(replyToUser) || pendingCommentPhoto != null;
            float scrollBottom = hasReplyBar ? 0.165f : 0.105f;

            RectTransform content;
            ScrollRect scroll = UiKit.Scroll(mainBody.transform, out content);
            UiKit.Anchor(scroll.gameObject, new Vector2(0f, scrollBottom), new Vector2(1f, 0.91f), Vector2.zero, Vector2.zero);
            BuildPostCard(content, post, false);

            if (hasReplyBar)
            {
                GameObject rBar = UiKit.CardPanel(mainBody.transform, "ReplyBar", UiKit.Card2, UiKit.Line, 1.5f);
                UiKit.Anchor(rBar, new Vector2(0f, 0.105f), new Vector2(1f, 0.158f), Vector2.zero, Vector2.zero);
                string rbMsg = !string.IsNullOrEmpty(replyToUser) ? (L.T("回复 ", "Reply to ") + "<color=#ff5fa2><b>@" + UiKit.Escape(replyToUser) + "</b></color>") : "";
                if (pendingCommentPhoto != null)
                {
                    if (!string.IsNullOrEmpty(rbMsg)) rbMsg += "  ·  ";
                    rbMsg += "<color=#54d18b>" + L.T("[已附相册图]", "[Photo attached]") + "</color>";
                }
                TextMeshProUGUI rTxt = UiKit.Text(rBar.transform, rbMsg, 14f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(rTxt.gameObject, new Vector2(0.025f, 0f), new Vector2(0.85f, 1f), Vector2.zero, Vector2.zero);
                Button cancelRpl = UiKit.Button(rBar.transform, "×", 16f, new Color(0f, 0f, 0f, 0f), UiKit.Muted, delegate
                {
                    replyToUser = "";
                    pendingCommentPhoto = null;
                    RefreshAll();
                });
                UiKit.Anchor(cancelRpl.gameObject, new Vector2(0.90f, 0.1f), new Vector2(0.98f, 0.9f), Vector2.zero, Vector2.zero);
            }

            GameObject bar = UiKit.Panel(mainBody.transform, "CommentInputBar", new Color(0f, 0f, 0f, 0f));
            UiKit.Anchor(bar, new Vector2(0f, 0f), new Vector2(1f, 0.098f), Vector2.zero, Vector2.zero);

            commentInput = UiKit.Input(bar.transform, string.IsNullOrEmpty(replyToUser) ? L.T("回复评论（Enter 发送）...", "Write a comment (Enter to send)...") : (L.T("回复 @", "Reply @") + replyToUser + "..."));
            commentInput.text = draftCommentText ?? "";
            UiKit.Anchor(commentInput.gameObject, new Vector2(0f, 0.10f), new Vector2(0.705f, 0.90f), Vector2.zero, Vector2.zero);

            Button cAlbumBtn = UiKit.BorderButton(bar.transform, pendingCommentPhoto != null ? L.T("重选图", "Change") : L.T("相册", "Album"), 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                albumPickerMode = "comment";
                detailPhotoId = null;
                activeTab = 2;
                RefreshAll();
            });
            UiKit.Anchor(cAlbumBtn.gameObject, new Vector2(0.715f, 0.10f), new Vector2(0.835f, 0.90f), Vector2.zero, Vector2.zero);

            Button sendBtn = UiKit.Button(bar.transform, L.T("发送", "Send"), 16f, UiKit.Primary, Color.white, OnSendCommentClicked);
            UiKit.Anchor(sendBtn.gameObject, new Vector2(0.85f, 0.10f), new Vector2(1f, 0.90f), Vector2.zero, Vector2.zero);
        }

        private void OnPublishPostClicked()
        {
            if (feedInput == null) return;
            string caption = feedInput.text == null ? "" : feedInput.text.Trim();
            int photoCount = draftExtraPhotos.Count > 0 ? draftExtraPhotos.Count : (!string.IsNullOrEmpty(draftPhotoPath) ? 1 : 0);
            if (caption.Length == 0 && photoCount == 0)
            {
                ShowToast(L.T("写点内容或选张照片再发帖", "Write something or attach a photo before posting"));
                return;
            }
            string pPath = draftPhotoPath ?? "";
            string pDesc = draftPhotoDesc ?? "";
            bool pNsfw = draftPhotoNsfw;
            List<string> extraPaths = new List<string>();
            for (int i = 1; i < draftExtraPhotos.Count; i++)
            {
                extraPaths.Add(draftExtraPhotos[i].ImagePath);
            }

            bool applyAutoMosaic = activeChannel == "online" && composerAutoMosaic && photoCount > 0;
            bool postFaceCensored = false;
            if (draftExtraPhotos.Count > 0)
            {
                bool allAlreadyCensored = true;
                for (int i = 0; i < draftExtraPhotos.Count; i++)
                {
                    SocialPhoto sp = draftExtraPhotos[i];
                    if (sp == null) continue;
                    string usePath = sp.ImagePath;
                    if (applyAutoMosaic && !sp.IsFaceCensored)
                    {
                        float fu = sp.FaceVisible ? sp.FaceU : 0.5f;
                        float fv = sp.FaceVisible ? sp.FaceV : 0.72f;
                        float fr = sp.FaceVisible ? sp.FaceRadius : 0.085f;
                        string mPath, mErr;
                        if (PhotoService.CreateFaceMosaicCopy(sp.ImagePath, fu, fv, fr, out mPath, out mErr))
                        {
                            usePath = mPath;
                        }
                        else
                        {
                            allAlreadyCensored = false;
                        }
                    }
                    else if (!sp.IsFaceCensored)
                    {
                        allAlreadyCensored = false;
                    }
                    if (i == 0) pPath = usePath;
                    else if (i - 1 < extraPaths.Count) extraPaths[i - 1] = usePath;
                }
                postFaceCensored = allAlreadyCensored;
            }
            else if (applyAutoMosaic && !string.IsNullOrEmpty(pPath))
            {
                string mPath, mErr;
                if (PhotoService.CreateFaceMosaicCopy(pPath, 0.5f, 0.72f, 0.085f, out mPath, out mErr))
                {
                    pPath = mPath;
                    postFaceCensored = true;
                }
            }

            List<string> hiddenList = new List<string>();
            if (activeChannel == "online" && composerLocalVisible && composerVis == "public" && composerHideLocalKnown)
            {
                List<NpcContact> allForHide = SocialStore.SnapshotContacts();
                for (int h = 0; h < allForHide.Count; h++)
                {
                    if (allForHide[h].Channel == "local")
                    {
                        hiddenList.Add(allForHide[h].Name);
                    }
                }
            }

            feedInput.text = "";
            draftFeedText = "";
            draftExtraPhotos.Clear();
            draftPhotoPath = "";
            draftPhotoDesc = "";
            draftPhotoNsfw = false;

            bool nsfw = activeChannel == "online" && (composerNsfw || pNsfw);
            string vis = activeChannel == "online" ? composerVis : "public";
            bool localVis = activeChannel == "online" ? (vis == "public" && composerLocalVisible) : true;
            ChatService.PublishPlayerPost(activeChannel, caption, nsfw, vis, localVis, pPath, pDesc, extraPaths, hiddenList, postFaceCensored, "", delegate { RefreshAll(); });
            ShowToast(L.T("已发布", "Posted"));
        }

        private void OnSendCommentClicked()
        {
            if (commentInput == null || string.IsNullOrEmpty(detailPostId)) return;
            SocialPost post = SocialStore.PostById(detailPostId);
            if (post == null) return;
            string text = commentInput.text == null ? "" : commentInput.text.Trim();
            if (text.Length == 0 && pendingCommentPhoto == null) return;

            string target = replyToUser;
            SocialPhoto photo = pendingCommentPhoto;
            commentInput.text = "";
            draftCommentText = "";
            replyToUser = "";
            pendingCommentPhoto = null;
            ChatService.ReplyToPostWithPhoto(post, target, text, photo, delegate { RefreshAll(); });
        }
    }
}
