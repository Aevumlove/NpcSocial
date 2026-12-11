using System;
using SFM_custom_mission_v2.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NpcSocial
{
    public static class UiKit
    {
        public static TMP_FontAsset Font;

        // Exact palette from social-platform/public/style.css
        public static readonly Color Backdrop = new Color(0.024f, 0.020f, 0.039f, 0.80f);
        public static readonly Color Bg = new Color(0.055f, 0.051f, 0.071f, 0.99f);
        public static readonly Color TopbarBg = new Color(0.105f, 0.075f, 0.165f, 0.96f);
        public static readonly Color HomeBg = new Color(0.078f, 0.062f, 0.125f, 1f);
        public static readonly Color Card = new Color(0.098f, 0.090f, 0.133f, 1f);
        public static readonly Color Card2 = new Color(0.129f, 0.118f, 0.173f, 1f);
        public static readonly Color Line = new Color(0.173f, 0.161f, 0.220f, 1f);
        public static readonly Color Ink = new Color(0.949f, 0.937f, 0.973f, 1f);
        public static readonly Color Muted = new Color(0.604f, 0.576f, 0.678f, 1f);
        public static readonly Color Pink = new Color(1.000f, 0.373f, 0.635f, 1f);
        public static readonly Color Purple = new Color(0.627f, 0.420f, 1.000f, 1f);
        public static readonly Color Primary = new Color(0.56f, 0.24f, 0.66f, 1f);
        public static readonly Color MyBubble = new Color(0.42f, 0.18f, 0.50f, 1f);
        public static readonly Color Ok = new Color(0.329f, 0.820f, 0.545f, 1f);
        public static readonly Color WarnBg = new Color(0.28f, 0.10f, 0.16f, 1f);
        public static readonly Color WarnLine = new Color(0.54f, 0.17f, 0.23f, 1f);
        public static readonly Color WarnAmberBg = new Color(0.29f, 0.18f, 0.055f, 1f);
        public static readonly Color WarnAmberInk = new Color(1.00f, 0.81f, 0.54f, 1f);
        public static readonly Color Danger = new Color(0.75f, 0.23f, 0.28f, 1f);
        public static readonly Color BarTrack = new Color(0.165f, 0.149f, 0.216f, 1f);
        public static readonly Color AvatarLocal = new Color(0.22f, 0.28f, 0.46f, 1f);
        public static readonly Color AvatarOnline = new Color(0.35f, 0.17f, 0.36f, 1f);

        private static Sprite roundedSprite;
        private static bool roundedTried;

        private static Sprite GetRoundedSprite()
        {
            if (!roundedTried)
            {
                roundedTried = true;
                try
                {
                    roundedSprite = Textures.Get("roundedCorners");
                }
                catch
                {
                    roundedSprite = null;
                }
            }
            return roundedSprite;
        }

        public static void TryRounded(Image img, float ppu)
        {
            if (img == null) return;
            Sprite sp = GetRoundedSprite();
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = ppu;
            }
        }

        public static void ApplyHoverColors(Button button)
        {
            if (button == null) return;
            try
            {
                ColorBlock cb = button.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.16f, 1.16f, 1.22f, 1f);
                cb.pressedColor = new Color(0.78f, 0.78f, 0.84f, 1f);
                cb.selectedColor = Color.white;
                cb.disabledColor = new Color(0.55f, 0.55f, 0.60f, 0.65f);
                cb.colorMultiplier = 1f;
                cb.fadeDuration = 0.08f;
                button.colors = cb;
            }
            catch
            {
            }
        }

        public static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value.Replace("<", "‹").Replace(">", "›");
        }

        public static GameObject Panel(Transform parent, string name, Color color)
        {
            GameObject go = new GameObject(name);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.color = color;
            return go;
        }

        public static GameObject CardPanel(Transform parent, string name, Color fillColor, Color borderColor, float borderPx)
        {
            GameObject outer = Panel(parent, name, borderColor);
            Image outerImg = outer.GetComponent<Image>();
            TryRounded(outerImg, 3.2f);

            GameObject inner = Panel(outer.transform, "Inner", fillColor);
            Image innerImg = inner.GetComponent<Image>();
            innerImg.raycastTarget = false;
            TryRounded(innerImg, 3.4f);
            Stretch(inner, borderPx, borderPx, borderPx, borderPx);
            return outer;
        }

        public static void Stretch(GameObject go, float left, float bottom, float right, float top)
        {
            if (go == null) return;
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void Anchor(GameObject go, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            if (go == null) return;
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        public static TextMeshProUGUI Text(Transform parent, string text, float size, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject("Text");
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (Font != null) tmp.font = Font;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.text = text;
            tmp.alignment = align;
            tmp.enableWordWrapping = true;
            tmp.richText = true;
            tmp.raycastTarget = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            return tmp;
        }

        public static Button Button(Transform parent, string label, Color bg, Color fg, Action onClick)
        {
            return Button(parent, label, 18f, bg, fg, onClick);
        }

        public static Button Button(Transform parent, string label, float fontSize, Color bg, Color fg, Action onClick)
        {
            GameObject go = Panel(parent, "Button", bg);
            Image image = go.GetComponent<Image>();
            image.raycastTarget = true;
            TryRounded(image, 4.0f);
            Button button = go.AddComponent<Button>();
            button.targetGraphic = image;
            ApplyHoverColors(button);
            if (onClick != null) AddClick(button, onClick);
            TextMeshProUGUI text = Text(go.transform, label, fontSize, fg, TextAlignmentOptions.Center);
            Stretch(text.gameObject, 6f, 2f, 6f, 2f);
            return button;
        }

        public static Button BorderButton(Transform parent, string label, float fontSize, Color bg, Color borderColor, Color fg, Action onClick)
        {
            GameObject outer = CardPanel(parent, "BorderButton", bg, borderColor, 1.5f);
            Image image = outer.GetComponent<Image>();
            image.raycastTarget = true;
            Button button = outer.AddComponent<Button>();
            button.targetGraphic = image;
            ApplyHoverColors(button);
            if (onClick != null) AddClick(button, onClick);
            TextMeshProUGUI text = Text(outer.transform, label, fontSize, fg, TextAlignmentOptions.Center);
            Stretch(text.gameObject, 6f, 2f, 6f, 2f);
            return button;
        }

        public static Button ToggleButton(Transform parent, string label, bool isOn, Action onClick)
        {
            string prefix = isOn ? "[✓] " : "[ ] ";
            Color bg = isOn ? Card2 : Bg;
            Color border = isOn ? Pink : Line;
            Color fg = isOn ? Ink : Muted;
            return BorderButton(parent, prefix + label, 13f, bg, border, fg, onClick);
        }

        public static GameObject Avatar(Transform parent, string letter, Color bgColor, float fontSize)
        {
            GameObject go = Panel(parent, "Avatar", bgColor);
            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            TryRounded(img, 1.6f);
            TextMeshProUGUI tmp = Text(go.transform, Escape(letter), fontSize, Color.white, TextAlignmentOptions.Center);
            Stretch(tmp.gameObject, 2f, 2f, 2f, 2f);
            return go;
        }

        public static GameObject ProgressBar(Transform parent, float ratio01)
        {
            float clamped = ratio01 < 0f ? 0f : (ratio01 > 1f ? 1f : ratio01);
            GameObject track = Panel(parent, "BarTrack", BarTrack);
            Image trackImg = track.GetComponent<Image>();
            trackImg.raycastTarget = false;
            TryRounded(trackImg, 5.0f);

            GameObject fill = Panel(track.transform, "BarFill", Pink);
            Image fillImg = fill.GetComponent<Image>();
            fillImg.raycastTarget = false;
            TryRounded(fillImg, 5.0f);
            Anchor(fill, new Vector2(0f, 0f), new Vector2(clamped, 1f), Vector2.zero, Vector2.zero);
            return track;
        }

        public static ScrollRect Scroll(Transform parent, out RectTransform content)
        {
            GameObject go = Panel(parent, "Scroll", new Color(0f, 0f, 0f, 0f));
            go.GetComponent<Image>().raycastTarget = true;
            go.AddComponent<RectMask2D>();
            ScrollRect scroll = go.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 55f;
            scroll.viewport = go.GetComponent<RectTransform>();

            GameObject contentGo = new GameObject("Content");
            RectTransform contentRect = contentGo.AddComponent<RectTransform>();
            contentRect.SetParent(go.transform, false);
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.offsetMin = new Vector2(0f, 0f);
            contentRect.offsetMax = new Vector2(0f, 0f);
            contentRect.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup layout = contentGo.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 10f;
            RectOffset padding = new RectOffset();
            padding.left = 8;
            padding.right = 8;
            padding.top = 8;
            padding.bottom = 12;
            layout.padding = padding;

            ContentSizeFitter fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = contentRect;
            content = contentRect;
            return scroll;
        }

        public static GameObject Row(Transform parent, float height, Color color, Action onClick)
        {
            GameObject go = Panel(parent, "Row", color);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, height);

            LayoutElement element = go.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            element.minHeight = height;
            element.flexibleHeight = 0f;

            Image image = go.GetComponent<Image>();
            if (onClick != null)
            {
                image.raycastTarget = true;
                Button button = go.AddComponent<Button>();
                button.targetGraphic = image;
                ApplyHoverColors(button);
                AddClick(button, onClick);
            }
            else
            {
                image.raycastTarget = false;
            }
            return go;
        }

        public static GameObject CardRow(Transform parent, float height, Color fillColor, Color borderColor, Action onClick)
        {
            GameObject go = CardPanel(parent, "CardRow", fillColor, borderColor, 1.5f);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, height);

            LayoutElement element = go.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            element.minHeight = height;
            element.flexibleHeight = 0f;

            Image image = go.GetComponent<Image>();
            if (onClick != null)
            {
                image.raycastTarget = true;
                Button button = go.AddComponent<Button>();
                button.targetGraphic = image;
                ApplyHoverColors(button);
                AddClick(button, onClick);
            }
            else
            {
                image.raycastTarget = false;
            }
            return go;
        }

        public static TMP_InputField Input(Transform parent, string placeholderText)
        {
            return Input(parent, placeholderText, false);
        }

        public static TMP_InputField Input(Transform parent, string placeholderText, bool isPassword)
        {
            GameObject outer = CardPanel(parent, "Input", Card2, Line, 1.5f);
            Image image = outer.GetComponent<Image>();
            image.raycastTarget = true;

            GameObject viewport = Panel(outer.transform, "Viewport", new Color(0f, 0f, 0f, 0f));
            viewport.GetComponent<Image>().raycastTarget = false;
            Stretch(viewport, 12f, 6f, 12f, 6f);
            viewport.AddComponent<RectMask2D>();

            TextMeshProUGUI placeholder = Text(viewport.transform, placeholderText, 17f, Muted, TextAlignmentOptions.MidlineLeft);
            placeholder.enableWordWrapping = false;
            Stretch(placeholder.gameObject, 0f, 0f, 0f, 0f);

            TextMeshProUGUI text = Text(viewport.transform, "", 17f, Ink, TextAlignmentOptions.MidlineLeft);
            text.enableWordWrapping = false;
            Stretch(text.gameObject, 0f, 0f, 0f, 0f);

            TMP_InputField input = outer.AddComponent<TMP_InputField>();
            input.targetGraphic = image;
            input.textViewport = viewport.GetComponent<RectTransform>();
            input.textComponent = text;
            input.placeholder = placeholder;
            input.lineType = TMP_InputField.LineType.SingleLine;
            if (Font != null) input.fontAsset = Font;
            input.pointSize = 17f;
            input.customCaretColor = true;
            input.caretColor = Pink;
            input.caretWidth = 2;
            input.selectionColor = new Color(0.627f, 0.420f, 1.0f, 0.35f);
            if (isPassword)
            {
                input.contentType = TMP_InputField.ContentType.Password;
            }
            input.text = "";
            return input;
        }

        public static GameObject Photo(Transform parent, string imagePath, float maxHeight)
        {
            return Photo(parent, imagePath, maxHeight, null);
        }

        public static GameObject Photo(Transform parent, string imagePath, float maxHeight, Action onClick)
        {
            try
            {
                Texture2D tex = PhotoService.LoadTextureCached(imagePath);
                if (tex == null) return null;

                float aspect = (float)tex.width / Math.Max(1f, (float)tex.height);
                float h = Math.Min(maxHeight, Math.Max(96f, 360f / Math.Max(0.4f, aspect)));

                GameObject frame = CardPanel(parent, "PhotoFrame", new Color(0.05f, 0.05f, 0.08f, 1f), Line, 1f);
                Image frameImg = frame.GetComponent<Image>();
                frameImg.raycastTarget = onClick != null;
                RectTransform frt = frame.GetComponent<RectTransform>();
                frt.sizeDelta = new Vector2(0f, h);

                LayoutElement element = frame.AddComponent<LayoutElement>();
                element.preferredHeight = h;
                element.minHeight = h;
                element.flexibleHeight = 0f;

                if (onClick != null)
                {
                    Button btn = frame.AddComponent<Button>();
                    btn.targetGraphic = frameImg;
                    ApplyHoverColors(btn);
                    AddClick(btn, onClick);
                }

                GameObject imgGo = new GameObject("PhotoRaw");
                RectTransform imgRt = imgGo.AddComponent<RectTransform>();
                imgRt.SetParent(frame.transform, false);
                Stretch(imgGo, 2f, 2f, 2f, 2f);
                RawImage raw = imgGo.AddComponent<RawImage>();
                raw.texture = tex;
                raw.raycastTarget = false;

                try
                {
                    AspectRatioFitter fitter = imgGo.AddComponent<AspectRatioFitter>();
                    fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                    fitter.aspectRatio = aspect;
                }
                catch
                {
                }

                return frame;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial UiKit.Photo failed: " + e.Message);
                return null;
            }
        }

        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
            }
        }

        private static void AddClick(Button button, Action action)
        {
            try
            {
                UnityAction listener = UnityActionFactory.From(delegate { action(); });
                if (listener != null) button.onClick.AddListener(listener);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("NpcSocial: button listener failed: " + e.Message);
            }
        }
    }
}
