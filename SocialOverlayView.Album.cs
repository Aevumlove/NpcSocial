using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NpcSocial
{
    public partial class SocialOverlayView
    {
        private void BuildAlbumView()
        {
            if (!string.IsNullOrEmpty(detailPhotoId))
            {
                BuildPhotoDetailView();
                return;
            }

            List<SocialPhoto> photos = SocialStore.SnapshotPhotos();
            bool isPicker = albumPickerMode == "feed" || albumPickerMode == "dm" || albumPickerMode == "comment" || albumPickerMode == "room";

            GameObject head = UiKit.Panel(mainBody.transform, "AlbumHead", new Color(0f, 0f, 0f, 0f));
            head.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(head, new Vector2(0f, 0.91f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            float titleX0 = 0.01f;
            if (isPicker)
            {
                Button backPickerBtn = UiKit.BorderButton(head.transform, "‹ 返回", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
                {
                    string backMode = albumPickerMode;
                    albumPickerMode = "";
                    activeTab = (backMode == "feed" || backMode == "comment") ? 0 : 1;
                    RefreshAll();
                });
                UiKit.Anchor(backPickerBtn.gameObject, new Vector2(0.005f, 0.14f), new Vector2(0.135f, 0.86f), Vector2.zero, Vector2.zero);
                titleX0 = 0.15f;
            }

            string camKey = Plugin.CameraKey != null && !string.IsNullOrWhiteSpace(Plugin.CameraKey.Value) ? Plugin.CameraKey.Value.Trim().ToUpper() : "P";
            string titleStr = isPicker
                ? ("点击选择照片（共 " + photos.Count + " 张）")
                : ("相册（" + photos.Count + " 张）  <color=#9a93ad><size=13>" + UiKit.Escape(camKey) + " 键自由拍照</size></color>");
            TextMeshProUGUI title = UiKit.Text(head.transform, titleStr, 19f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(title.gameObject, new Vector2(titleX0, 0f), new Vector2(0.60f, 1f), Vector2.zero, Vector2.zero);

            Button freeCamBtn = UiKit.Button(head.transform, "自由拍照", 14f, UiKit.Primary, Color.white, delegate
            {
                CameraReturnMode rm = albumPickerMode == "feed"
                    ? CameraReturnMode.AttachFeed
                    : (albumPickerMode == "dm" ? CameraReturnMode.SendToContact : CameraReturnMode.OpenAlbumDetail);
                string target = albumPickerMode == "feed" ? activeChannel : (albumPickerMode == "dm" ? (chatContactId ?? "") : "");
                string err;
                if (!PhotoCameraDirector.StartCamera(false, rm, target, out err))
                {
                    ShowToast(err);
                }
            });
            UiKit.Anchor(freeCamBtn.gameObject, new Vector2(0.615f, 0.14f), new Vector2(0.80f, 0.86f), Vector2.zero, Vector2.zero);

            Button freezeCamBtn = UiKit.BorderButton(head.transform, "时停拍照", 14f, UiKit.Card2, UiKit.Purple, UiKit.Ink, delegate
            {
                CameraReturnMode rm = albumPickerMode == "feed"
                    ? CameraReturnMode.AttachFeed
                    : (albumPickerMode == "dm" ? CameraReturnMode.SendToContact : CameraReturnMode.OpenAlbumDetail);
                string target = albumPickerMode == "feed" ? activeChannel : (albumPickerMode == "dm" ? (chatContactId ?? "") : "");
                string err;
                if (!PhotoCameraDirector.StartCamera(true, rm, target, out err))
                {
                    ShowToast(err);
                }
            });
            UiKit.Anchor(freezeCamBtn.gameObject, new Vector2(0.815f, 0.14f), new Vector2(0.995f, 0.86f), Vector2.zero, Vector2.zero);

            RectTransform listContent;
            ScrollRect scroll = UiKit.Scroll(mainBody.transform, out listContent);
            UiKit.Anchor(scroll.gameObject, new Vector2(0f, 0f), new Vector2(1f, 0.90f), Vector2.zero, Vector2.zero);

            if (photos.Count == 0)
            {
                AddInfoRow(listContent, "相册里还没有照片。\n在场景里按 " + UiKit.Escape(camKey) + " 键（轻按流动 / 长按时停）或点右上角「自由拍照」取景，确认后会自动存入相册并生成 AI 识图文字描述。", 96f);
                return;
            }

            for (int i = 0; i < photos.Count; i++)
            {
                SocialPhoto ph = photos[i];
                SocialPhoto captured = ph;

                GameObject card = UiKit.CardRow(listContent, 152f, UiKit.Card, ph.IsNsfw ? UiKit.Pink : UiKit.Line, delegate
                {
                    OnAlbumPhotoCardClicked(captured);
                });

                GameObject thumb = UiKit.Photo(card.transform, ph.ImagePath, 134f);
                if (thumb != null)
                {
                    UiKit.Anchor(thumb, new Vector2(0.02f, 0.06f), new Vector2(0.37f, 0.94f), Vector2.zero, Vector2.zero);
                }
                else
                {
                    GameObject phBox = UiKit.CardPanel(card.transform, "MissingPhoto", UiKit.Card2, UiKit.Line, 1f);
                    UiKit.Anchor(phBox, new Vector2(0.02f, 0.06f), new Vector2(0.37f, 0.94f), Vector2.zero, Vector2.zero);
                    TextMeshProUGUI mTxt = UiKit.Text(phBox.transform, "图片文件不存在", 13f, UiKit.Muted, TextAlignmentOptions.Center);
                    UiKit.Stretch(mTxt.gameObject, 4f, 4f, 4f, 4f);
                }

                string stage = string.IsNullOrEmpty(ph.StageDisplay) ? "未知地点" : ph.StageDisplay;
                string timeStr = TimeFmt.Hhmm(ph.Unix);
                string nsfwBadge = ph.IsNsfw ? "  <color=#ff5fa2>[18+]</color>" : "";
                TextMeshProUGUI metaTxt = UiKit.Text(card.transform, UiKit.Escape(stage) + " · " + (ph.Daytime ? "白天" : "夜晚") + " · " + timeStr + nsfwBadge, 14f, UiKit.Purple, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(metaTxt.gameObject, new Vector2(0.39f, 0.72f), new Vector2(0.97f, 0.94f), Vector2.zero, Vector2.zero);

                string statusColor = ph.AiAnalyzed ? "#54d18b" : "#a06bff";
                string statusText = string.IsNullOrEmpty(ph.AiStatus) ? (ph.AiAnalyzed ? "AI 已识图" : "未识图") : ph.AiStatus;
                string coBadge = string.IsNullOrEmpty(ph.CompanionName) ? "" : ("  <color=#54d18b>[与" + UiKit.Escape(ph.CompanionName) + "合照]</color>");
                TextMeshProUGUI aiBadge = UiKit.Text(card.transform, "<color=" + statusColor + ">[" + UiKit.Escape(statusText) + "]</color>" + coBadge, 13f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
                UiKit.Anchor(aiBadge.gameObject, new Vector2(0.39f, 0.52f), new Vector2(0.97f, 0.72f), Vector2.zero, Vector2.zero);

                string descPreview = ph.EffectiveDescription();
                if (descPreview.Length > 72) descPreview = descPreview.Substring(0, 72) + "...";
                TextMeshProUGUI descTxt = UiKit.Text(card.transform, UiKit.Escape(descPreview), 14f, UiKit.Ink, TextAlignmentOptions.TopLeft);
                UiKit.Anchor(descTxt.gameObject, new Vector2(0.39f, 0.06f), new Vector2(0.97f, 0.51f), Vector2.zero, Vector2.zero);
            }
        }

        private void OnAlbumPhotoCardClicked(SocialPhoto ph)
        {
            if (ph == null) return;
            if (albumPickerMode == "feed")
            {
                OpenFeedWithPhoto(activeChannel, ph);
                return;
            }
            if (albumPickerMode == "comment")
            {
                pendingCommentPhoto = ph;
                albumPickerMode = "";
                activeTab = 0;
                ShowToast("已选入评论配图");
                RefreshAll();
                return;
            }
            if (albumPickerMode == "room" && !string.IsNullOrEmpty(activeRoomId))
            {
                SocialRoom r = SocialStore.RoomById(activeRoomId);
                albumPickerMode = "";
                activeTab = 1;
                if (r != null)
                {
                    ChatService.SendRoomPhoto(r, ph, delegate { RefreshAll(); });
                    ShowToast("已发送照片到群聊");
                }
                RefreshAll();
                return;
            }
            if (albumPickerMode == "dm" && !string.IsNullOrEmpty(chatContactId))
            {
                NpcContact target = SocialStore.ContactById(chatContactId);
                albumPickerMode = "";
                activeTab = 1;
                if (target != null)
                {
                    ChatService.SendAlbumPhoto(target, ph, NpcPresenceManager.IsArrivedFor(target.Id), delegate { RefreshAll(); });
                    ShowToast("已发送相册照片");
                }
                RefreshAll();
                return;
            }
            detailPhotoId = ph.Id;
            RefreshAll();
        }

        private void BuildPhotoDetailView()
        {
            SocialPhoto ph = SocialStore.PhotoById(detailPhotoId);
            if (ph == null)
            {
                detailPhotoId = null;
                BuildAlbumView();
                return;
            }

            GameObject head = UiKit.Panel(mainBody.transform, "PhotoDetailHead", new Color(0f, 0f, 0f, 0f));
            head.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(head, new Vector2(0f, 0.91f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            Button backBtn = UiKit.BorderButton(head.transform, "‹ 返回相册", 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                detailPhotoId = null;
                RefreshAll();
            });
            UiKit.Anchor(backBtn.gameObject, new Vector2(0.005f, 0.14f), new Vector2(0.18f, 0.86f), Vector2.zero, Vector2.zero);

            string stage = string.IsNullOrEmpty(ph.StageDisplay) ? "照片详情" : ph.StageDisplay;
            TextMeshProUGUI titleTxt = UiKit.Text(head.transform, UiKit.Escape(stage) + " · " + (ph.Daytime ? "白天" : "夜晚") + " · " + TimeFmt.Hhmm(ph.Unix), 16f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(titleTxt.gameObject, new Vector2(0.20f, 0f), new Vector2(0.82f, 1f), Vector2.zero, Vector2.zero);

            SocialPhoto captured = ph;
            Button delBtn = UiKit.BorderButton(head.transform, "删除", 14f, UiKit.Card2, UiKit.Danger, UiKit.Ink, delegate
            {
                SocialStore.DeletePhoto(captured.Id);
                detailPhotoId = null;
                ShowToast("已从相册移除记录");
                RefreshAll();
            });
            UiKit.Anchor(delBtn.gameObject, new Vector2(0.84f, 0.14f), new Vector2(0.995f, 0.86f), Vector2.zero, Vector2.zero);

            RectTransform content;
            ScrollRect scroll = UiKit.Scroll(mainBody.transform, out content);
            UiKit.Anchor(scroll.gameObject, new Vector2(0f, 0f), new Vector2(1f, 0.90f), Vector2.zero, Vector2.zero);

            // Large preview
            GameObject previewCard = UiKit.CardRow(content, 260f, UiKit.Card, UiKit.Line, null);
            GameObject bigPhoto = UiKit.Photo(previewCard.transform, ph.ImagePath, 244f, delegate
            {
                ShowLightbox(captured.ImagePath, captured.EffectiveDescription());
            });
            if (bigPhoto != null)
            {
                UiKit.Stretch(bigPhoto, 8f, 8f, 8f, 8f);
            }
            else
            {
                TextMeshProUGUI miss = UiKit.Text(previewCard.transform, "无法加载照片文件：" + UiKit.Escape(ph.ImagePath), 14f, UiKit.Muted, TextAlignmentOptions.Center);
                UiKit.Stretch(miss.gameObject, 12f, 12f, 12f, 12f);
            }

            // AI Vision Text Description Card
            string aiText = ph.AiAnalyzed
                ? ph.AiDescription
                : ("尚未完成 AI 识图（场景记录：" + ph.SceneMeta + "）。点击右上角「重新识图」即可生成 AI 画面描述。");
            int textLines = aiText.Length / 38 + 1;
            float descCardH = Math.Max(124f, 74f + textLines * 24f);
            GameObject descCard = UiKit.CardRow(content, descCardH, UiKit.Card, ph.AiAnalyzed ? UiKit.Ok : UiKit.Purple, null);

            string stColor = ph.AiAnalyzed ? "#54d18b" : "#a06bff";
            string stStr = string.IsNullOrEmpty(ph.AiStatus) ? (ph.AiAnalyzed ? "AI 已识图" : "未识图") : ph.AiStatus;
            TextMeshProUGUI descHeader = UiKit.Text(descCard.transform, "<b>AI 识图文字描述</b>  <color=" + stColor + "><size=13>[" + UiKit.Escape(stStr) + "]</size></color>", 16f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(descHeader.gameObject, new Vector2(0.03f, 1f), new Vector2(0.74f, 1f), new Vector2(0f, -44f), new Vector2(0f, -10f));

            bool analyzing = ChatService.IsBusy("photo_ai_" + ph.Id);
            Button reAiBtn = UiKit.BorderButton(descCard.transform, analyzing ? "识图中..." : "↻ 重新识图", 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                ChatService.AnalyzeAlbumPhotoAsync(captured, delegate { RefreshAll(); });
            });
            reAiBtn.interactable = !analyzing;
            UiKit.Anchor(reAiBtn.gameObject, new Vector2(0.76f, 1f), new Vector2(0.97f, 1f), new Vector2(0f, -44f), new Vector2(0f, -10f));

            TextMeshProUGUI descBody = UiKit.Text(descCard.transform, UiKit.Escape(aiText), 15f, UiKit.Ink, TextAlignmentOptions.TopLeft);
            UiKit.Anchor(descBody.gameObject, new Vector2(0.03f, 0f), new Vector2(0.97f, 1f), new Vector2(0f, 12f), new Vector2(0f, -52f));

            // Action Buttons (动态 + 全部联系人直发)
            GameObject actRow = UiKit.Row(content, 48f, new Color(0f, 0f, 0f, 0f), null);
            Button toFeedBtn = UiKit.Button(actRow.transform, "发到动态", 14f, UiKit.Primary, Color.white, delegate
            {
                OpenFeedWithPhoto(activeChannel, captured);
            });
            UiKit.Anchor(toFeedBtn.gameObject, new Vector2(0f, 0f), new Vector2(0.24f, 1f), Vector2.zero, Vector2.zero);

            List<NpcContact> npcs = SocialStore.SnapshotContacts();
            int btnCount = Math.Min(3, npcs.Count);
            if (btnCount > 0)
            {
                float span = 0.74f / btnCount;
                for (int i = 0; i < btnCount; i++)
                {
                    NpcContact targetNpc = npcs[i];
                    float x0 = 0.255f + i * span;
                    float x1 = x0 + span - 0.012f;
                    Button sendBtn = UiKit.BorderButton(actRow.transform, "发给" + targetNpc.Name, 13f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
                    {
                        OpenChatByContactId(targetNpc.Id);
                        ChatService.SendAlbumPhoto(targetNpc, captured, NpcPresenceManager.IsArrivedFor(targetNpc.Id), delegate { RefreshAll(); });
                        ShowToast("已发送给 " + targetNpc.Name);
                    });
                    UiKit.Anchor(sendBtn.gameObject, new Vector2(x0, 0f), new Vector2(x1, 1f), Vector2.zero, Vector2.zero);
                }
            }
        }
    }
}
