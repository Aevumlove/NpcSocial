using System;
using System.Collections.Generic;
using SFM_custom_mission_v2;
using SFM_custom_mission_v2.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NpcSocial
{
    public partial class SocialOverlayView
    {
        private readonly GameObject rootObject;

        // OS Home screen & main shell
        private GameObject appShell;
        private GameObject homeScreen;
        private TextMeshProUGUI homeClockText;
        private TextMeshProUGUI homeDateText;
        private TextMeshProUGUI homeSkyBadge;
        private TextMeshProUGUI homeMsgBadge;
        private TextMeshProUGUI homeAlbumBadge;
        private TextMeshProUGUI homeGameLocText;
        private TextMeshProUGUI homeTitleText;
        private TextMeshProUGUI homeAlbumAvText;
        private TextMeshProUGUI homeAlbumTitleText;
        private TextMeshProUGUI homeHintText;
        private TextMeshProUGUI taskbarTimeText;

        // Topbar & navigation
        private TextMeshProUGUI brandText;
        private Button switchAppBtn;
        private TextMeshProUGUI switchAppLabel;
        private TextMeshProUGUI meHandleText;
        private TextMeshProUGUI meSubText;
        private Button bellBtn;
        private TextMeshProUGUI bellLabel;
        private Button pauseBtn;
        private TextMeshProUGUI pauseLabel;

        private readonly List<Button> tabButtons = new List<Button>();
        private readonly List<TextMeshProUGUI> tabLabels = new List<TextMeshProUGUI>();
        private GameObject mainBody;

        // Floating toast
        private GameObject toastObj;
        private TextMeshProUGUI toastLabel;
        private float toastUntil;

        // UI State
        private string activeChannel = "local"; // "local" (Message) or "online" (Skyline)
        private int activeTab = 1; // 0=首页/动态, 1=消息, 2=相册, 3=通知, 4=我, 5=设置
        private bool homeVisible;
        private GameObject lightboxObj;
        private string viewingUserName;

        // Album state
        private string detailPhotoId;
        private string albumPickerMode = ""; // "" | "feed" | "dm" | "comment" | "room"
        private bool editingPhotoDesc;
        private string editPhotoDescText = "";
        private TMP_InputField photoDescInput;

        // Feed & post detail state + drafts
        private string feedFilter = "all"; // "all" | "mine" | "nsfw"
        private string feedSearch = "";
        private string activeTagFilter = "";
        private bool trendingExpanded = true;
        private bool composerNsfw;
        private string composerVis = "public";
        private bool composerLocalVisible;
        private bool composerHideLocalKnown;
        private bool composerAutoMosaic;
        private string detailPostId;
        private string replyToUser = "";
        private SocialPhoto pendingCommentPhoto;
        private string draftFeedText = "";
        private string draftCommentText = "";
        private readonly List<SocialPhoto> draftExtraPhotos = new List<SocialPhoto>();
        private string draftPhotoPath = "";
        private string draftPhotoDesc = "";
        private bool draftPhotoNsfw;
        private TMP_InputField feedSearchInput;
        private TMP_InputField feedInput;
        private TMP_InputField commentInput;

        // Messaging / room / chat state + drafts
        private string msgSearch = "";
        private string chatContactId;
        private string activeRoomId;
        private bool showPersonaCard;
        private string noticeText = "";
        private string replyToChatText = "";
        private bool creatingRoom;
        private string draftNewRoomName = "";
        private bool showRoomInviteBar;
        private string confirmDeleteRoomId = "";
        private string draftChatText = "";
        private string draftRoomText = "";
        private TMP_InputField msgSearchInput;
        private TMP_InputField newRoomNameInput;
        private TMP_InputField chatInput;
        private TMP_InputField roomInput;
        private ScrollRect chatScroll;
        private ScrollRect roomScroll;

        // Profile & Settings state + drafts
        private bool editingProfile;
        private string editBio = "";
        private string editPersona = "";
        private TMP_InputField profileBioInput;
        private TMP_InputField profilePersonaInput;
        private bool confirmReset;
        private string confirmClearKey = "";
        private bool editAiEnabled;
        private bool editShowRelDebug;
        private bool editShowNpcHud = true;
        private bool editEnableShutterFlash = true;
        private bool editAutoEncounters;
        private bool editProactiveDms;
        private bool editAutoAmbientFeed;
        private bool editEnableIntimateMode;
        private bool editEnableWitnessPosts;
        private bool editWitnessAutoMosaic;
        private bool editUseVisualExposure = true;
        private bool editPauseBackground;
        private bool confirmDemoteDynamic;
        private bool skylineBootRefreshed;
        private string editToggleKey = "J";
        private string editCameraKey = "P";
        private TMP_InputField cfgToggleKeyInput;
        private TMP_InputField cfgCamKeyInput;
        private string editApiUrl = "";
        private string editApiKey = "";
        private string editModel = "";
        private bool showApiKeyPlain;
        private TMP_InputField cfgUrlInput;
        private TMP_InputField cfgKeyInput;
        private TMP_InputField cfgModelInput;
        private bool editJudgeEnabled;
        private bool editJudgeVision;
        private string editJudgeUrl = "";
        private string editJudgeKey = "";
        private string editJudgeModel = "";
        private bool showJudgeKeyPlain;
        private TMP_InputField cfgJudgeUrlInput;
        private TMP_InputField cfgJudgeKeyInput;
        private TMP_InputField cfgJudgeModelInput;
        private string editCustomPrompt = "";
        private string editCustomPromptMode = "prepend";
        private bool editCustomPromptJudge = true;
        private bool editBlockGameShortcuts = true;
        private int editContextChatCount = 40;
        private int editContextMemoryCount = 24;
        private TMP_InputField cfgCustomPromptInput;
        private bool cfgInitialized;

        private bool closed;
        private bool disposed;
        private CursorLockMode oldLock;
        private bool oldVisible;

        public SocialOverlayView(GameObject root)
        {
            rootObject = root;
        }

        public bool IsViewingContact(string contactId)
        {
            return !homeVisible && activeTab == 1 && string.IsNullOrEmpty(detailPostId) &&
                   string.IsNullOrEmpty(activeRoomId) && !string.IsNullOrEmpty(chatContactId) && chatContactId == contactId;
        }

        public bool IsViewingRoom(string roomId)
        {
            return !homeVisible && activeTab == 1 && string.IsNullOrEmpty(detailPostId) &&
                   string.IsNullOrEmpty(chatContactId) && !string.IsNullOrEmpty(activeRoomId) && activeRoomId == roomId;
        }

        public bool IsInputFocused()
        {
            if (chatInput != null && chatInput.isFocused) return true;
            if (roomInput != null && roomInput.isFocused) return true;
            if (feedInput != null && feedInput.isFocused) return true;
            if (feedSearchInput != null && feedSearchInput.isFocused) return true;
            if (commentInput != null && commentInput.isFocused) return true;
            if (msgSearchInput != null && msgSearchInput.isFocused) return true;
            if (newRoomNameInput != null && newRoomNameInput.isFocused) return true;
            if (cfgUrlInput != null && cfgUrlInput.isFocused) return true;
            if (cfgKeyInput != null && cfgKeyInput.isFocused) return true;
            if (cfgModelInput != null && cfgModelInput.isFocused) return true;
            if (cfgJudgeUrlInput != null && cfgJudgeUrlInput.isFocused) return true;
            if (cfgJudgeKeyInput != null && cfgJudgeKeyInput.isFocused) return true;
            if (cfgJudgeModelInput != null && cfgJudgeModelInput.isFocused) return true;
            if (cfgCustomPromptInput != null && cfgCustomPromptInput.isFocused) return true;
            if (cfgToggleKeyInput != null && cfgToggleKeyInput.isFocused) return true;
            if (cfgCamKeyInput != null && cfgCamKeyInput.isFocused) return true;
            if (profileBioInput != null && profileBioInput.isFocused) return true;
            if (profilePersonaInput != null && profilePersonaInput.isFocused) return true;
            if (photoDescInput != null && photoDescInput.isFocused) return true;
            try
            {
                EventSystem es = EventSystem.current;
                if (es != null && es.currentSelectedGameObject != null)
                {
                    TMP_InputField sel = es.currentSelectedGameObject.GetComponent<TMP_InputField>();
                    if (sel != null && sel.isFocused) return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public void ShowToast(string msg)
        {
            if (toastObj == null || toastLabel == null || string.IsNullOrEmpty(msg)) return;
            toastLabel.text = UiKit.Escape(msg);
            toastObj.SetActive(true);
            toastUntil = Time.unscaledTime + 2.6f;
        }

        public void Begin(string initialContactId)
        {
            oldLock = SocialOverlay.SavedLock;
            oldVisible = SocialOverlay.SavedVisible;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            try
            {
                UiKit.Font = PluginFonts.Sans;
                if (UiKit.Font == null) UiKit.Font = TMP_Settings.defaultFontAsset;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: font setup failed: " + e.Message);
            }

            if (EventSystem.current == null)
            {
                Plugin.Log.LogWarning("NpcSocial: no EventSystem found; UI clicks may not respond");
            }

            BuildShell();

            if (!string.IsNullOrEmpty(initialContactId))
            {
                OpenChatByContactId(initialContactId);
            }
            else
            {
                homeVisible = false;
                activeTab = 1;
                chatContactId = null;
                activeRoomId = null;
                detailPostId = null;
                RefreshAll();
            }
        }

        public void OpenChatByContactId(string contactId)
        {
            NpcContact c = SocialStore.ContactById(contactId);
            if (c != null)
            {
                activeChannel = c.Channel == "online" ? "online" : "local";
                chatContactId = c.Id;
                lock (SocialStore.Sync)
                {
                    c.Unread = false;
                }
                SocialStore.MarkDirty();
            }
            homeVisible = false;
            viewingUserName = null;
            detailPostId = null;
            detailPhotoId = null;
            albumPickerMode = "";
            activeRoomId = null;
            activeTab = 1;
            showPersonaCard = false;
            replyToChatText = "";
            noticeText = "";
            RefreshAll();
        }

        public void OpenAlbum(string photoId)
        {
            homeVisible = false;
            viewingUserName = null;
            detailPostId = null;
            detailPhotoId = string.IsNullOrEmpty(photoId) ? null : photoId;
            editingPhotoDesc = false;
            albumPickerMode = "";
            activeTab = 2;
            noticeText = "";
            RefreshAll();
        }

        public void OpenFeedWithPhoto(string channel, SocialPhoto photo)
        {
            if (!string.IsNullOrEmpty(channel))
            {
                activeChannel = channel == "online" ? "online" : "local";
            }
            homeVisible = false;
            viewingUserName = null;
            detailPostId = null;
            detailPhotoId = null;
            albumPickerMode = "";
            activeTab = 0;
            noticeText = "";
            if (photo != null && !string.IsNullOrWhiteSpace(photo.ImagePath))
            {
                bool exists = false;
                for (int i = 0; i < draftExtraPhotos.Count; i++)
                {
                    if (draftExtraPhotos[i].ImagePath == photo.ImagePath) { exists = true; break; }
                }
                if (!exists && draftExtraPhotos.Count < 4)
                {
                    draftExtraPhotos.Add(photo);
                }
                draftPhotoPath = draftExtraPhotos[0].ImagePath ?? "";
                draftPhotoDesc = draftExtraPhotos[0].EffectiveDescription();
                draftPhotoNsfw = draftPhotoNsfw || photo.IsNsfw;
                if (activeChannel == "online" && photo.IsNsfw) composerNsfw = true;
            }
            RefreshAll();
            if (photo != null) ShowToast(L.T("已加入配图（", "Photo attached (") + draftExtraPhotos.Count + "/4" + L.T("）", ")"));
        }

        public void OpenRoomById(string roomId)
        {
            SocialRoom r = SocialStore.RoomById(roomId);
            if (r != null)
            {
                activeChannel = r.Channel == "online" ? "online" : "local";
                activeRoomId = r.Id;
                lock (SocialStore.Sync)
                {
                    r.Unread = false;
                }
                SocialStore.MarkDirty();
            }
            homeVisible = false;
            viewingUserName = null;
            detailPostId = null;
            detailPhotoId = null;
            albumPickerMode = "";
            showRoomInviteBar = false;
            confirmDeleteRoomId = "";
            chatContactId = null;
            activeTab = 1;
            RefreshAll();
        }

        public void Tick()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            if (toastObj != null && toastObj.activeSelf && Time.unscaledTime > toastUntil)
            {
                toastObj.SetActive(false);
            }

            if (homeVisible)
            {
                UpdateHomeClock();
            }

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (IsLightboxOpen)
                    {
                        HideLightbox();
                        return;
                    }
                    if (IsInputFocused())
                    {
                        try
                        {
                            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                        }
                        catch
                        {
                        }
                        return;
                    }
                    Close();
                    return;
                }
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    if (chatInput != null && chatInput.isFocused) OnSendChatClicked();
                    else if (roomInput != null && roomInput.isFocused) OnSendRoomClicked();
                    else if (feedInput != null && feedInput.isFocused) OnPublishPostClicked();
                    else if (commentInput != null && commentInput.isFocused) OnSendCommentClicked();
                }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            closed = true;
        }

        private void Close()
        {
            if (closed) return;
            closed = true;
            SocialOverlay.Close();
        }

        private void SyncDraftsFromActiveInputs()
        {
            if (feedInput != null) draftFeedText = feedInput.text ?? "";
            if (feedSearchInput != null) feedSearch = feedSearchInput.text ?? "";
            if (commentInput != null) draftCommentText = commentInput.text ?? "";
            if (chatInput != null) draftChatText = chatInput.text ?? "";
            if (roomInput != null) draftRoomText = roomInput.text ?? "";
            if (msgSearchInput != null) msgSearch = msgSearchInput.text ?? "";
            if (newRoomNameInput != null) draftNewRoomName = newRoomNameInput.text ?? "";
            if (profileBioInput != null) editBio = profileBioInput.text ?? "";
            if (profilePersonaInput != null) editPersona = profilePersonaInput.text ?? "";
            if (photoDescInput != null) editPhotoDescText = photoDescInput.text ?? "";
            SyncSettingsDraftFromInputs();
        }

        private void SyncSettingsDraftFromInputs()
        {
            if (cfgUrlInput != null) editApiUrl = cfgUrlInput.text ?? "";
            if (cfgKeyInput != null) editApiKey = cfgKeyInput.text ?? "";
            if (cfgModelInput != null) editModel = cfgModelInput.text ?? "";
            if (cfgJudgeUrlInput != null) editJudgeUrl = cfgJudgeUrlInput.text ?? "";
            if (cfgJudgeKeyInput != null) editJudgeKey = cfgJudgeKeyInput.text ?? "";
            if (cfgJudgeModelInput != null) editJudgeModel = cfgJudgeModelInput.text ?? "";
            if (cfgCustomPromptInput != null) editCustomPrompt = cfgCustomPromptInput.text ?? "";
            if (cfgToggleKeyInput != null) editToggleKey = cfgToggleKeyInput.text ?? "";
            if (cfgCamKeyInput != null) editCameraKey = cfgCamKeyInput.text ?? "";
        }

        public void RefreshAll()
        {
            if (closed) return;
            SyncDraftsFromActiveInputs();
            if (homeScreen != null) homeScreen.SetActive(homeVisible);
            if (homeVisible)
            {
                UpdateHomeScreen();
                return;
            }
            UpdateTopbarAndTabs();
            RebuildMainBody();
        }

        private void BuildShell()
        {
            GameObject backdrop = UiKit.Panel(rootObject.transform, "Backdrop", UiKit.Backdrop);
            backdrop.GetComponent<Image>().raycastTarget = true;
            UiKit.Stretch(backdrop, 0f, 0f, 0f, 0f);

            appShell = UiKit.CardPanel(rootObject.transform, "AppShell", UiKit.Bg, UiKit.Line, 2f);
            UiKit.Anchor(appShell, new Vector2(0.22f, 0.04f), new Vector2(0.78f, 0.96f), Vector2.zero, Vector2.zero);

            // Topbar (.topbar) with subtle purple radial-echo tint
            GameObject topbar = UiKit.Panel(appShell.transform, "Topbar", UiKit.TopbarBg);
            UiKit.Anchor(topbar, new Vector2(0f, 0.915f), new Vector2(1f, 1f), new Vector2(2f, 0f), new Vector2(-2f, -2f));

            GameObject topLine = UiKit.Panel(topbar.transform, "TopLine", UiKit.Line);
            topLine.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(topLine, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1.5f));

            Button homeBtn = UiKit.BorderButton(topbar.transform, L.T("主", "OS"), 18f, UiKit.Card, UiKit.Line, UiKit.Ink, delegate
            {
                homeVisible = true;
                RefreshAll();
            });
            UiKit.Anchor(homeBtn.gameObject, new Vector2(0.015f, 0.18f), new Vector2(0.07f, 0.82f), Vector2.zero, Vector2.zero);

            brandText = UiKit.Text(topbar.transform, "Message", 23f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(brandText.gameObject, new Vector2(0.085f, 0.10f), new Vector2(0.24f, 0.90f), Vector2.zero, Vector2.zero);

            switchAppBtn = UiKit.BorderButton(topbar.transform, L.T("切到 Skyline", "To Skyline"), 14f, UiKit.Card2, UiKit.Line, UiKit.Ink, delegate
            {
                EnterApp(activeChannel == "online" ? "local" : "online");
            });
            UiKit.Anchor(switchAppBtn.gameObject, new Vector2(0.245f, 0.22f), new Vector2(0.41f, 0.78f), Vector2.zero, Vector2.zero);
            switchAppLabel = switchAppBtn.GetComponentInChildren<TextMeshProUGUI>();

            meHandleText = UiKit.Text(topbar.transform, L.PlayerLocalName(), 19f, UiKit.Ink, TextAlignmentOptions.MidlineRight);
            UiKit.Anchor(meHandleText.gameObject, new Vector2(0.42f, 0.48f), new Vector2(0.715f, 0.92f), Vector2.zero, Vector2.zero);

            meSubText = UiKit.Text(topbar.transform, "", 13f, UiKit.Muted, TextAlignmentOptions.MidlineRight);
            UiKit.Anchor(meSubText.gameObject, new Vector2(0.42f, 0.10f), new Vector2(0.715f, 0.50f), Vector2.zero, Vector2.zero);

            pauseBtn = UiKit.BorderButton(topbar.transform, L.T("免打扰", "DND"), 13f, UiKit.Card, UiKit.Line, UiKit.Muted, delegate
            {
                bool nextPaused = !(Plugin.PauseBackgroundEvents != null && Plugin.PauseBackgroundEvents.Value);
                if (Plugin.PauseBackgroundEvents != null) Plugin.PauseBackgroundEvents.Value = nextPaused;
                editPauseBackground = nextPaused;
                try
                {
                    if (Plugin.PluginConfig != null) Plugin.PluginConfig.Save();
                }
                catch
                {
                }
                ShowToast(nextPaused
                    ? L.T("已开启免打扰：已暂停主动私信、偶遇、自动刷帖与路人偷拍", "DND enabled: proactive DMs, encounters, auto feed & street candids paused")
                    : L.T("已恢复后台活动（主动私信/偶遇/自动刷帖/路人偷拍）", "Background activity resumed (DMs, encounters, feed & street candids)"));
                RefreshAll();
            });
            UiKit.Anchor(pauseBtn.gameObject, new Vector2(0.725f, 0.20f), new Vector2(0.820f, 0.80f), Vector2.zero, Vector2.zero);
            pauseLabel = pauseBtn.GetComponentInChildren<TextMeshProUGUI>();

            bellBtn = UiKit.BorderButton(topbar.transform, L.T("通知", "Alerts"), 14f, UiKit.Card, UiKit.Line, UiKit.Ink, delegate
            {
                viewingUserName = null;
                detailPostId = null;
                detailPhotoId = null;
                albumPickerMode = "";
                chatContactId = null;
                activeRoomId = null;
                activeTab = 3;
                SocialStore.MarkNotificationsRead(activeChannel);
                RefreshAll();
            });
            UiKit.Anchor(bellBtn.gameObject, new Vector2(0.830f, 0.20f), new Vector2(0.918f, 0.80f), Vector2.zero, Vector2.zero);
            bellLabel = bellBtn.GetComponentInChildren<TextMeshProUGUI>();

            Button closeBtn = UiKit.BorderButton(topbar.transform, "×", 22f, UiKit.Card, UiKit.Line, UiKit.Ink, Close);
            UiKit.Anchor(closeBtn.gameObject, new Vector2(0.928f, 0.20f), new Vector2(0.985f, 0.80f), Vector2.zero, Vector2.zero);

            // Tabs (.tabs)
            GameObject tabsBar = UiKit.Panel(appShell.transform, "TabsBar", UiKit.TopbarBg);
            UiKit.Anchor(tabsBar, new Vector2(0f, 0.855f), new Vector2(1f, 0.915f), new Vector2(2f, 0f), new Vector2(-2f, 0f));

            GameObject tabLine = UiKit.Panel(tabsBar.transform, "TabLine", UiKit.Line);
            tabLine.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(tabLine, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1.5f));

            string[] tabNames = new string[]
            {
                L.T("首页", "Home"),
                L.T("消息", "Chats"),
                L.T("相册", "Album"),
                L.T("通知", "Alerts"),
                L.T("我", "Me"),
                L.T("设置", "Settings")
            };
            tabButtons.Clear();
            tabLabels.Clear();
            float step = 0.96f / tabNames.Length;
            for (int i = 0; i < tabNames.Length; i++)
            {
                int idx = i;
                float x0 = 0.02f + i * step + 0.004f;
                float x1 = 0.02f + (i + 1) * step - 0.004f;
                Button b = UiKit.BorderButton(tabsBar.transform, tabNames[i], 15f, UiKit.Card, UiKit.Line, UiKit.Muted, delegate
                {
                    activeTab = idx;
                    viewingUserName = null;
                    detailPostId = null;
                    if (idx != 1)
                    {
                        chatContactId = null;
                        activeRoomId = null;
                    }
                    if (idx != 2)
                    {
                        detailPhotoId = null;
                        albumPickerMode = "";
                        editingPhotoDesc = false;
                    }
                    if (idx == 3)
                    {
                        SocialStore.MarkNotificationsRead(activeChannel);
                    }
                    confirmReset = false;
                    confirmClearKey = "";
                    if (idx != 5) cfgInitialized = false;
                    noticeText = "";
                    RefreshAll();
                });
                UiKit.Anchor(b.gameObject, new Vector2(x0, 0.16f), new Vector2(x1, 0.84f), Vector2.zero, Vector2.zero);
                tabButtons.Add(b);
                tabLabels.Add(b.GetComponentInChildren<TextMeshProUGUI>());
            }

            // Main Body
            mainBody = UiKit.Panel(appShell.transform, "MainBody", new Color(0f, 0f, 0f, 0f));
            mainBody.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(mainBody, new Vector2(0f, 0f), new Vector2(1f, 0.855f), new Vector2(10f, 8f), new Vector2(-10f, -4f));

            // OS Desktop Home Screen overlay inside appShell
            BuildHomeScreen();

            // Floating Toast
            toastObj = UiKit.CardPanel(appShell.transform, "Toast", UiKit.Card2, UiKit.Purple, 1.5f);
            UiKit.Anchor(toastObj, new Vector2(0.18f, 0.03f), new Vector2(0.82f, 0.09f), Vector2.zero, Vector2.zero);
            toastLabel = UiKit.Text(toastObj.transform, "", 15f, UiKit.Ink, TextAlignmentOptions.Center);
            UiKit.Stretch(toastLabel.gameObject, 10f, 4f, 10f, 4f);
            toastObj.SetActive(false);
        }

        private void BuildHomeScreen()
        {
            homeScreen = UiKit.Panel(appShell.transform, "HomeScreen", UiKit.HomeBg);
            UiKit.Stretch(homeScreen, 2f, 2f, 2f, 2f);

            homeClockText = UiKit.Text(homeScreen.transform, "--:--", 16f, UiKit.Ink, TextAlignmentOptions.MidlineRight);
            UiKit.Anchor(homeClockText.gameObject, new Vector2(0.60f, 0.93f), new Vector2(0.91f, 0.98f), Vector2.zero, Vector2.zero);

            homeDateText = UiKit.Text(homeScreen.transform, "", 13f, UiKit.Muted, TextAlignmentOptions.MidlineRight);
            UiKit.Anchor(homeDateText.gameObject, new Vector2(0.55f, 0.89f), new Vector2(0.91f, 0.935f), Vector2.zero, Vector2.zero);

            Button homeClose = UiKit.BorderButton(homeScreen.transform, "×", 20f, UiKit.Card, UiKit.Line, UiKit.Ink, Close);
            UiKit.Anchor(homeClose.gameObject, new Vector2(0.925f, 0.915f), new Vector2(0.98f, 0.975f), Vector2.zero, Vector2.zero);

            homeTitleText = UiKit.Text(homeScreen.transform, L.T("Skyline OS  ·  游戏内终端", "Skyline OS  ·  In-Game Terminal"), 26f, UiKit.Ink, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(homeTitleText.gameObject, new Vector2(0.06f, 0.88f), new Vector2(0.60f, 0.96f), Vector2.zero, Vector2.zero);

            homeGameLocText = UiKit.Text(homeScreen.transform, "", 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(homeGameLocText.gameObject, new Vector2(0.06f, 0.82f), new Vector2(0.85f, 0.88f), Vector2.zero, Vector2.zero);

            // Skyline App Tile
            GameObject skyTile = UiKit.CardPanel(homeScreen.transform, "AppSkyline", UiKit.Card, UiKit.Line, 1.5f);
            UiKit.Anchor(skyTile, new Vector2(0.06f, 0.56f), new Vector2(0.33f, 0.77f), Vector2.zero, Vector2.zero);
            Button skyBtn = skyTile.AddComponent<Button>();
            skyBtn.targetGraphic = skyTile.GetComponent<Image>();
            UiKit.ApplyHoverColors(skyBtn);
            skyBtn.onClick.AddListener(UnityActionFactory.From(delegate { EnterApp("online"); }));

            GameObject skyAv = UiKit.Avatar(skyTile.transform, "S", UiKit.Primary, 28f);
            UiKit.Anchor(skyAv, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(-28f, -28f), new Vector2(28f, 28f));

            TextMeshProUGUI skyTitle = UiKit.Text(skyTile.transform, "Skyline", 18f, UiKit.Ink, TextAlignmentOptions.Center);
            UiKit.Anchor(skyTitle.gameObject, new Vector2(0.05f, 0.18f), new Vector2(0.95f, 0.38f), Vector2.zero, Vector2.zero);

            homeSkyBadge = UiKit.Text(skyTile.transform, "", 13f, UiKit.Pink, TextAlignmentOptions.Center);
            UiKit.Anchor(homeSkyBadge.gameObject, new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.20f), Vector2.zero, Vector2.zero);

            // Message App Tile
            GameObject msgTile = UiKit.CardPanel(homeScreen.transform, "AppMessage", UiKit.Card, UiKit.Line, 1.5f);
            UiKit.Anchor(msgTile, new Vector2(0.365f, 0.56f), new Vector2(0.635f, 0.77f), Vector2.zero, Vector2.zero);
            Button msgBtn = msgTile.AddComponent<Button>();
            msgBtn.targetGraphic = msgTile.GetComponent<Image>();
            UiKit.ApplyHoverColors(msgBtn);
            msgBtn.onClick.AddListener(UnityActionFactory.From(delegate { EnterApp("local"); }));

            GameObject msgAv = UiKit.Avatar(msgTile.transform, "M", UiKit.AvatarLocal, 28f);
            UiKit.Anchor(msgAv, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(-28f, -28f), new Vector2(28f, 28f));

            TextMeshProUGUI msgTitle = UiKit.Text(msgTile.transform, "Message", 18f, UiKit.Ink, TextAlignmentOptions.Center);
            UiKit.Anchor(msgTitle.gameObject, new Vector2(0.05f, 0.18f), new Vector2(0.95f, 0.38f), Vector2.zero, Vector2.zero);

            homeMsgBadge = UiKit.Text(msgTile.transform, "", 13f, UiKit.Pink, TextAlignmentOptions.Center);
            UiKit.Anchor(homeMsgBadge.gameObject, new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.20f), Vector2.zero, Vector2.zero);

            // Album App Tile
            GameObject albTile = UiKit.CardPanel(homeScreen.transform, "AppAlbum", UiKit.Card, UiKit.Line, 1.5f);
            UiKit.Anchor(albTile, new Vector2(0.67f, 0.56f), new Vector2(0.94f, 0.77f), Vector2.zero, Vector2.zero);
            Button albBtn = albTile.AddComponent<Button>();
            albBtn.targetGraphic = albTile.GetComponent<Image>();
            UiKit.ApplyHoverColors(albBtn);
            albBtn.onClick.AddListener(UnityActionFactory.From(delegate { OpenAlbum(null); }));

            GameObject albAv = UiKit.Avatar(albTile.transform, L.T("相", "P"), new Color(0.18f, 0.36f, 0.34f, 1f), 26f);
            UiKit.Anchor(albAv, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(-28f, -28f), new Vector2(28f, 28f));
            homeAlbumAvText = albAv.GetComponentInChildren<TextMeshProUGUI>();

            homeAlbumTitleText = UiKit.Text(albTile.transform, L.T("相册", "Album"), 18f, UiKit.Ink, TextAlignmentOptions.Center);
            UiKit.Anchor(homeAlbumTitleText.gameObject, new Vector2(0.05f, 0.18f), new Vector2(0.95f, 0.38f), Vector2.zero, Vector2.zero);

            homeAlbumBadge = UiKit.Text(albTile.transform, "", 13f, UiKit.Ok, TextAlignmentOptions.Center);
            UiKit.Anchor(homeAlbumBadge.gameObject, new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.20f), Vector2.zero, Vector2.zero);

            homeHintText = UiKit.Text(homeScreen.transform, L.T("点图标进入应用 · Skyline 为网友线（M-chan），Message 为现实熟人线（真菜香）", "Click an app icon · Skyline is online acquaintances (M-chan), Message is real-life contacts (Manaka)"), 14f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(homeHintText.gameObject, new Vector2(0.06f, 0.10f), new Vector2(0.94f, 0.16f), Vector2.zero, Vector2.zero);

            // Taskbar
            GameObject taskbar = UiKit.Panel(homeScreen.transform, "Taskbar", new Color(0.047f, 0.039f, 0.078f, 0.95f));
            UiKit.Anchor(taskbar, new Vector2(0f, 0f), new Vector2(1f, 0.065f), Vector2.zero, Vector2.zero);

            TextMeshProUGUI tbBrand = UiKit.Text(taskbar.transform, "Skyline OS", 14f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(tbBrand.gameObject, new Vector2(0.03f, 0f), new Vector2(0.45f, 1f), Vector2.zero, Vector2.zero);

            taskbarTimeText = UiKit.Text(taskbar.transform, "", 14f, UiKit.Muted, TextAlignmentOptions.MidlineRight);
            UiKit.Anchor(taskbarTimeText.gameObject, new Vector2(0.55f, 0f), new Vector2(0.97f, 1f), Vector2.zero, Vector2.zero);

            homeScreen.SetActive(false);
        }

        private void EnterApp(string channel)
        {
            activeChannel = channel == "online" ? "online" : "local";
            homeVisible = false;
            detailPostId = null;
            detailPhotoId = null;
            albumPickerMode = "";
            chatContactId = null;
            activeRoomId = null;
            activeTab = activeChannel == "online" ? 0 : 1;
            noticeText = "";
            confirmDemoteDynamic = false;
            RefreshAll();
            bool bgPaused = Plugin.PauseBackgroundEvents != null && Plugin.PauseBackgroundEvents.Value;
            if (activeChannel == "online" && !skylineBootRefreshed && !bgPaused && (Plugin.AutoAmbientFeed == null || Plugin.AutoAmbientFeed.Value))
            {
                skylineBootRefreshed = true;
                List<SocialPost> existingOnline = SocialStore.SnapshotPosts("online");
                if (existingOnline.Count < 8)
                {
                    ChatService.GenerateAmbientFeedBatch("online", 3, true, delegate { RefreshAll(); });
                }
            }
        }

        private void UpdateHomeScreen()
        {
            UpdateHomeClock();
            if (homeGameLocText != null)
            {
                string stageDisplay = StageNames.Display(PlayerData.stage.ToString());
                string timeLabel = PlayerData.isdaytime ? L.T("白天", "Day") : L.T("夜晚", "Night");
                string activeVisit = NpcPresenceManager.IsActive ? L.T(" · 正在与 " + NpcPresenceManager.ActiveContact.Name + " 见面中", " · Meeting with " + NpcPresenceManager.ActiveContact.Name) : "";
                homeGameLocText.text = L.T("当前游戏位置：", "Current Location: ") + stageDisplay + " (" + timeLabel + ")" + activeVisit;
            }
            int skyUnread = SocialStore.CountUnread("online");
            int msgUnread = SocialStore.CountUnread("local");
            int photoCount = SocialStore.SnapshotPhotos().Count;
            if (homeTitleText != null) homeTitleText.text = L.T("Skyline OS  ·  游戏内终端", "Skyline OS  ·  In-Game Terminal");
            if (homeAlbumAvText != null) homeAlbumAvText.text = L.T("相", "P");
            if (homeAlbumTitleText != null) homeAlbumTitleText.text = L.T("相册", "Album");
            if (homeHintText != null) homeHintText.text = L.T("点图标进入应用 · Skyline 为网友线（M-chan），Message 为现实熟人线（真菜香）", "Click an app icon · Skyline is online acquaintances (M-chan), Message is real-life contacts (Manaka)");
            if (homeSkyBadge != null) homeSkyBadge.text = skyUnread > 0 ? ("● " + skyUnread + L.T(" 条未读", " unread")) : L.T("M-chan 网友线", "M-chan Online");
            if (homeMsgBadge != null) homeMsgBadge.text = msgUnread > 0 ? ("● " + msgUnread + L.T(" 条未读", " unread")) : L.T("真菜香 现实线", "Manaka Real-Life");
            if (homeAlbumBadge != null) homeAlbumBadge.text = photoCount + L.T(" 张照片", photoCount == 1 ? " photo" : " photos");
        }

        private void UpdateHomeClock()
        {
            DateTime now = DateTime.Now;
            string hm = now.ToString("HH:mm");
            if (homeClockText != null) homeClockText.text = hm;
            if (taskbarTimeText != null) taskbarTimeText.text = hm;
            if (homeDateText != null)
            {
                homeDateText.text = L.IsEn
                    ? now.ToString("MMM dd, ddd", System.Globalization.CultureInfo.InvariantCulture)
                    : now.ToString("MM月dd日 dddd");
            }
        }

        private void UpdateTopbarAndTabs()
        {
            bool isOnline = activeChannel == "online";
            int skyUnread = SocialStore.CountUnread("online");
            int msgUnread = SocialStore.CountUnread("local");
            int currentUnread = isOnline ? skyUnread : msgUnread;
            int otherUnread = isOnline ? msgUnread : skyUnread;

            if (brandText != null)
            {
                brandText.text = isOnline ? "Skyline" : "Message";
            }
            if (switchAppLabel != null)
            {
                string otherName = isOnline ? L.T("切到 Message", "To Message") : L.T("切到 Skyline", "To Skyline");
                switchAppLabel.text = otherName + (otherUnread > 0 ? " <color=#ff5fa2>●</color>" : "");
            }
            if (meHandleText != null)
            {
                meHandleText.text = L.PlayerNameFor(activeChannel);
            }
            bool paused = Plugin.PauseBackgroundEvents != null && Plugin.PauseBackgroundEvents.Value;
            if (meSubText != null)
            {
                string stageDisplay = StageNames.Display(PlayerData.stage.ToString());
                string timeLabel = PlayerData.isdaytime ? L.T("白天", "Day") : L.T("夜晚", "Night");
                string aiLabel = ChatService.IsConfigured() ? L.T("AI 已连接", "AI Ready") : L.T("本地测试", "Offline");
                meSubText.text = stageDisplay + " · " + timeLabel + " · " + aiLabel + (paused ? L.T(" · 免打扰", " · DND") : "");
            }
            if (pauseBtn != null)
            {
                pauseBtn.GetComponent<Image>().color = paused ? UiKit.Pink : UiKit.Line;
                Transform innerP = pauseBtn.transform.Find("Inner");
                if (innerP != null) innerP.GetComponent<Image>().color = paused ? UiKit.Card2 : UiKit.Card;
            }
            if (pauseLabel != null)
            {
                pauseLabel.text = paused ? L.T("已暂停", "Paused") : L.T("免打扰", "DND");
                pauseLabel.color = paused ? UiKit.Ink : UiKit.Muted;
            }
            if (bellLabel != null)
            {
                string aTxt = L.T("通知", "Alerts");
                bellLabel.text = currentUnread > 0 ? (aTxt + " <color=#ff5fa2>" + currentUnread + "</color>") : aTxt;
            }

            if (tabLabels.Count >= 6)
            {
                if (tabLabels[0] != null) tabLabels[0].text = isOnline ? L.T("首页", "Home") : L.T("动态", "Feed");
                if (tabLabels[1] != null) tabLabels[1].text = L.T("消息", "Chats");
                if (tabLabels[2] != null) tabLabels[2].text = L.T("相册", "Album");
                if (tabLabels[3] != null) tabLabels[3].text = L.T("通知", "Alerts");
                if (tabLabels[4] != null) tabLabels[4].text = L.T("我", "Me");
                if (tabLabels[5] != null) tabLabels[5].text = L.T("设置", "Settings");
            }

            for (int i = 0; i < tabButtons.Count; i++)
            {
                bool active = i == activeTab && string.IsNullOrEmpty(detailPostId);
                tabButtons[i].GetComponent<Image>().color = active ? UiKit.Primary : UiKit.Line;
                Transform inner = tabButtons[i].transform.Find("Inner");
                if (inner != null) inner.GetComponent<Image>().color = active ? UiKit.Primary : UiKit.Bg;
                if (tabLabels[i] != null)
                {
                    tabLabels[i].color = active ? Color.white : UiKit.Muted;
                }
            }
        }

        private void RebuildMainBody()
        {
            if (mainBody == null) return;
            UiKit.Clear(mainBody.transform);
            feedSearchInput = null;
            feedInput = null;
            commentInput = null;
            msgSearchInput = null;
            newRoomNameInput = null;
            chatInput = null;
            roomInput = null;
            chatScroll = null;
            roomScroll = null;
            cfgUrlInput = null;
            cfgKeyInput = null;
            cfgModelInput = null;
            cfgJudgeUrlInput = null;
            cfgJudgeKeyInput = null;
            cfgJudgeModelInput = null;
            cfgCustomPromptInput = null;
            cfgToggleKeyInput = null;
            cfgCamKeyInput = null;
            profileBioInput = null;
            profilePersonaInput = null;
            photoDescInput = null;

            if (!string.IsNullOrEmpty(viewingUserName))
            {
                BuildUserProfileView();
                return;
            }
            if (!string.IsNullOrEmpty(detailPostId))
            {
                BuildPostDetailView();
                return;
            }

            if (activeTab == 0) BuildFeedView();
            else if (activeTab == 1) BuildMessagesView();
            else if (activeTab == 2) BuildAlbumView();
            else if (activeTab == 3) BuildNotificationsView();
            else if (activeTab == 4) BuildProfileView();
            else BuildSettingsView();
        }

        private void AddSectionTitle(Transform parent, string title)
        {
            GameObject row = UiKit.Row(parent, 28f, new Color(0f, 0f, 0f, 0f), null);
            TextMeshProUGUI label = UiKit.Text(row.transform, UiKit.Escape(title), 14f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            UiKit.Stretch(label.gameObject, 6f, 0f, 6f, 0f);
        }

        private void AddInfoRow(Transform parent, string text, float height)
        {
            GameObject row = UiKit.Row(parent, height, new Color(0f, 0f, 0f, 0f), null);
            TextMeshProUGUI label = UiKit.Text(row.transform, UiKit.Escape(text), 15f, UiKit.Muted, TextAlignmentOptions.MidlineLeft);
            UiKit.Stretch(label.gameObject, 8f, 2f, 8f, 2f);
        }
    }
}
