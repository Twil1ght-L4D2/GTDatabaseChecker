using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GtDatabaseChecker
{
    /// <summary>
    /// Custom notification HUD for the Database Checker. Shows stacked cards in
    /// front of the camera (visible in VR and on the desktop mirror):
    /// rounded dark card with a pulsing accent border and glow, a round badge
    /// icon ("!" for alerts, "i" for system), header, player name, flag label,
    /// a pill chip ("FLAGGED", "SYSTEM") and a drain bar for the remaining time.
    /// Cards slide in from the right and fade out when their time is up.
    /// </summary>
    internal sealed class NotificationUi : MonoBehaviour
    {
        public static NotificationUi? Instance { get; private set; }

        const float CardWidth = 720f;
        const float CardHeight = 136f;
        const float CardGap = 14f;
        const float TopMargin = 8f;
        const int MaxVisible = 4;

        const float InSeconds = 0.20f;
        const float OutSeconds = 0.28f;

        // Canvas size in UI units, scaled to ~0.72 m in front of the camera.
        const float CanvasWidth = 760f;
        const float CanvasHeight = 630f;
        const float CanvasScale = 0.00095f;
        const float CameraDistance = 1.15f;
        // Offsets from the view center so the cards sit in the top corner.
        const float CornerOffsetX = 0.24f;
        const float CornerOffsetY = 0.11f;

        // False = top-right corner (default), true = top-left corner.
        public static bool UseLeftSide;

        sealed class Toast
        {
            public RectTransform? Root;
            public CanvasGroup? Group;
            public Image? Border;
            public Image? Glow;
            public RectTransform? ProgressFill;
            public Color Accent;
            public float Duration;
            public float Age;
            public float CurrentY;
            public float TargetY;
            public float Phase;
        }

        readonly List<Toast> toasts = new List<Toast>(MaxVisible);
        Canvas? canvas;
        static Sprite? _roundedSprite;
        static Sprite? _glowSprite;
        static Sprite? _circleSprite;
        static Sprite? _pillSprite;

        void Awake()
        {
            Instance = this;
            EnsureCanvas();
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        // ======================== PUBLIC API ========================

        public void ShowAlert(string playerName, string label, Color accent, float duration)
        {
            AddToast("DATABASE CHECKER", playerName, label, "FLAGGED", "!",
                ResolveAlertAccent(accent), duration);
        }

        public void ShowInfo(string title, string subtitle, float duration)
        {
            AddToast("DATABASE CHECKER", title, subtitle, "SYSTEM", "i",
                new Color(1f, 0.48f, 0.85f), duration);
        }

        // ======================== ANIMATION ========================

        void LateUpdate()
        {
            UpdateCanvasTransform();

            if (toasts.Count == 0)
                return;

            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            for (var i = toasts.Count - 1; i >= 0; i--)
            {
                var toast = toasts[i];
                toast.Age += dt;

                // Re-stack smoothly when a newer/older card disappears.
                toast.TargetY = -TopMargin - i * (CardHeight + CardGap);
                toast.CurrentY = Mathf.Lerp(toast.CurrentY, toast.TargetY, 1f - Mathf.Exp(-16f * dt));

                var inT = Mathf.Clamp01(toast.Age / InSeconds);
                var ease = 1f - Mathf.Pow(1f - inT, 3f);
                var alpha = ease;
                var slide = (1f - ease) * 60f;

                var remaining = toast.Duration - toast.Age;
                if (remaining < OutSeconds)
                {
                    var outT = 1f - Mathf.Clamp01(remaining / OutSeconds);
                    alpha *= 1f - outT;
                    slide += outT * 30f;
                }

                if (toast.Group != null)
                    toast.Group.alpha = alpha;

                if (toast.Root != null)
                {
                    toast.Root.anchoredPosition = new Vector2(slide, toast.CurrentY);
                    var pop = Mathf.Lerp(0.94f, 1f, ease);
                    toast.Root.localScale = new Vector3(pop, pop, 1f);
                }

                if (toast.ProgressFill != null)
                {
                    toast.ProgressFill.localScale = new Vector3(
                        Mathf.Clamp01(remaining / toast.Duration), 1f, 1f);
                }

                if (toast.Border != null || toast.Glow != null)
                {
                    var pulse = Mathf.Sin(Time.time * 3.5f + toast.Phase);
                    if (toast.Border != null)
                    {
                        var c = toast.Accent;
                        c.a = 0.55f + 0.25f * pulse;
                        toast.Border.color = c;
                    }
                    if (toast.Glow != null)
                    {
                        var g = toast.Accent;
                        g.a = 0.50f + 0.16f * pulse;
                        toast.Glow.color = g;
                    }
                }

                if (toast.Age >= toast.Duration + OutSeconds)
                {
                    if (toast.Root != null)
                        Destroy(toast.Root.gameObject);
                    toasts.RemoveAt(i);
                }
            }
        }

        void UpdateCanvasTransform()
        {
            if (canvas == null)
                return;

            var cam = Camera.main;
            if (cam == null)
                return;

            canvas.worldCamera = cam;
            var camT = cam.transform;
            var t = canvas.transform;
            var side = UseLeftSide ? -1f : 1f;
            t.position = camT.position
                + camT.forward * CameraDistance
                + camT.right * (CornerOffsetX * side)
                + camT.up * CornerOffsetY;
            t.rotation = Quaternion.LookRotation(camT.forward, camT.up);
        }

        // ======================== LAYOUT ========================

        void EnsureCanvas()
        {
            if (canvas != null)
                return;

            var canvasGo = new GameObject("DatabaseCheckerNotifications");
            canvasGo.transform.SetParent(transform, false);

            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 8000;

            var rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);
            canvasGo.transform.localScale = Vector3.one * CanvasScale;
        }

        Toast AddToast(string header, string title, string subtitle, string chip, string glyph, Color accent, float duration)
        {
            EnsureCanvas();

            while (toasts.Count >= MaxVisible)
            {
                var oldest = toasts[0];
                if (oldest.Root != null)
                    Destroy(oldest.Root.gameObject);
                toasts.RemoveAt(0);
            }

            var cardGo = new GameObject("Toast");
            cardGo.transform.SetParent(canvas!.transform, false);

            var root = cardGo.AddComponent<RectTransform>();
            root.anchorMin = new Vector2(0.5f, 1f);
            root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.sizeDelta = new Vector2(CardWidth, CardHeight);

            var startY = -TopMargin - toasts.Count * (CardHeight + CardGap);
            root.anchoredPosition = new Vector2(0f, startY);

            var group = cardGo.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            var sprite = GetRoundedSprite();

            // Soft shadow under the card.
            CreateImage(cardGo.transform, "Shadow", sprite, new Color(0f, 0f, 0f, 0.40f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -5f),
                new Vector2(CardWidth + 10f, CardHeight + 12f), true);

            // Soft glow around the card; its alpha pulses in LateUpdate.
            var glow = CreateImage(cardGo.transform, "Glow", GetGlowSprite(), accent,
                new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(CardWidth + 36f, CardHeight + 36f), true);

            // Colored border; its alpha pulses in LateUpdate.
            var border = CreateImage(cardGo.transform, "Border", sprite, accent,
                new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(CardWidth, CardHeight), true);

            // Dark body inset by 3 units so the border shows as a thin outline.
            CreateImage(cardGo.transform, "Background", sprite, new Color(0.055f, 0.05f, 0.08f, 0.95f),
                new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(CardWidth - 6f, CardHeight - 6f), true);

            // Left accent bar.
            CreateImage(cardGo.transform, "AccentBar", null, accent,
                new Vector2(0f, 0.5f), new Vector2(20f, 0f),
                new Vector2(4f, CardHeight - 48f), false);

            // Round badge before the header: "!" for alerts, "i" for system cards.
            var circle = GetCircleSprite();
            CreateImage(cardGo.transform, "BadgeRing", circle, accent,
                new Vector2(0f, 1f), new Vector2(32f, -12f), new Vector2(24f, 24f), false);
            CreateImage(cardGo.transform, "BadgeFill", circle, new Color(0.055f, 0.05f, 0.08f, 1f),
                new Vector2(0f, 1f), new Vector2(34f, -14f), new Vector2(20f, 20f), false);
            CreateText(cardGo.transform, "BadgeGlyph", glyph, 15f, accent,
                TextAlignmentOptions.Center,
                new Vector2(0f, 1f), new Vector2(32f, -12f), new Vector2(24f, 24f));

            var headerText = CreateText(cardGo.transform, "Header", header, 14f,
                Color.Lerp(accent, Color.white, 0.35f), TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f), new Vector2(64f, -14f), new Vector2(340f, 19f));
            headerText.characterSpacing = 7f;

            // Pill chip at the top right ("FLAGGED", "SYSTEM").
            var pillSprite = GetPillSprite();
            var pillBorder = CreateImage(cardGo.transform, "ChipPill", pillSprite,
                new Color(accent.r, accent.g, accent.b, 0.65f),
                new Vector2(1f, 1f), new Vector2(-28f, -12f), new Vector2(96f, 24f), true);
            var pillFill = CreateImage(cardGo.transform, "ChipFill", pillSprite,
                new Color(
                    Mathf.Lerp(0.055f, accent.r, 0.14f),
                    Mathf.Lerp(0.05f, accent.g, 0.14f),
                    Mathf.Lerp(0.08f, accent.b, 0.14f), 0.95f),
                new Vector2(1f, 1f), new Vector2(-29.5f, -13.5f), new Vector2(93f, 21f), true);
            var chipText = CreateText(cardGo.transform, "Chip", chip, 12f, accent,
                TextAlignmentOptions.Center,
                new Vector2(1f, 1f), new Vector2(-28f, -12f), new Vector2(96f, 24f));
            chipText.characterSpacing = 5f;
            var chipWidth = Mathf.Clamp(chipText.GetPreferredValues(chip).x + 28f, 74f, 236f);
            pillBorder.rectTransform.sizeDelta = new Vector2(chipWidth, 24f);
            pillFill.rectTransform.sizeDelta = new Vector2(chipWidth - 3f, 21f);
            chipText.rectTransform.sizeDelta = new Vector2(chipWidth, 24f);

            var titleText = CreateText(cardGo.transform, "Title", title, 31f, Color.white,
                TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f), new Vector2(34f, -44f), new Vector2(560f, 36f));
            titleText.overflowMode = TextOverflowModes.Ellipsis;
            titleText.textWrappingMode = TextWrappingModes.NoWrap;

            var subText = CreateText(cardGo.transform, "Subtitle", subtitle, 18f,
                Color.Lerp(accent, Color.white, 0.6f), TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f), new Vector2(34f, -88f), new Vector2(652f, 24f));
            subText.overflowMode = TextOverflowModes.Ellipsis;
            subText.textWrappingMode = TextWrappingModes.NoWrap;

            // Drain bar at the bottom of the card.
            var track = CreateImage(cardGo.transform, "ProgressTrack", null, new Color(1f, 1f, 1f, 0.12f),
                new Vector2(0.5f, 0f), new Vector2(0f, 14f),
                new Vector2(CardWidth - 68f, 3f), false);

            var fillGo = new GameObject("ProgressFill");
            fillGo.transform.SetParent(track.transform, false);
            var fill = fillGo.AddComponent<Image>();
            fill.color = new Color(accent.r, accent.g, accent.b, 0.9f);
            fill.raycastTarget = false;
            var fillRt = fill.rectTransform;
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.anchoredPosition = Vector2.zero;
            fillRt.sizeDelta = new Vector2(CardWidth - 68f, 0f);
            fillRt.localScale = Vector3.one;

            var toast = new Toast
            {
                Root = root,
                Group = group,
                Border = border,
                Glow = glow,
                ProgressFill = fillRt,
                Accent = accent,
                Duration = Mathf.Max(1f, duration),
                Age = 0f,
                CurrentY = startY,
                TargetY = startY,
                Phase = toasts.Count * 1.7f,
            };
            toasts.Add(toast);
            return toast;
        }

        static Image CreateImage(Transform parent, string name, Sprite? sprite, Color color,
            Vector2 anchor, Vector2 anchoredPosition, Vector2 size, bool sliced)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            }

            var rt = image.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;
            return image;
        }

        static TextMeshProUGUI CreateText(Transform parent, string name, string text, float fontSize,
            Color color, TextAlignmentOptions alignment, Vector2 anchor, Vector2 anchoredPosition, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var label = go.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.fontStyle = FontStyles.Bold;
            label.richText = false;
            label.raycastTarget = false;

            var rt = label.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;
            return label;
        }

        // ======================== HELPERS ========================

        // Very dark colors (like #000000 in the list) would be invisible on
        // the dark card, so swap them for a vivid pink.
        static Color ResolveAlertAccent(Color color)
        {
            var max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            if (max < 0.35f)
                return new Color(1f, 0.24f, 0.45f);

            return new Color(color.r, color.g, color.b, 1f);
        }

        // Rounded rectangle sprite built at runtime (white, anti-aliased alpha)
        // and sliced for the card, border and shadow.
        static Sprite GetRoundedSprite()
        {
            if (_roundedSprite != null)
                return _roundedSprite;

            const int size = 48;
            const float radius = 14f;
            const float half = size * 0.5f;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "DatabaseChecker Rounded";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var px = Mathf.Abs(x + 0.5f - half);
                    var py = Mathf.Abs(y + 0.5f - half);
                    var dx = Mathf.Max(0f, px - (half - radius));
                    var dy = Mathf.Max(0f, py - (half - radius));
                    var dist = Mathf.Sqrt(dx * dx + dy * dy);
                    var alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            _roundedSprite = Sprite.Create(tex, new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(18f, 18f, 18f, 18f));
            return _roundedSprite;
        }

        // Soft halo drawn behind the card. The 18 px border fades from solid
        // (inside, hidden by the card) to transparent (outside).
        static Sprite GetGlowSprite()
        {
            if (_glowSprite != null)
                return _glowSprite;

            const int size = 64;
            const float border = 18f;
            const float coreHalf = size * 0.5f - border;
            const float coreRadius = 8f;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "DatabaseChecker Glow";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var px = Mathf.Abs(x + 0.5f - size * 0.5f);
                    var py = Mathf.Abs(y + 0.5f - size * 0.5f);
                    var dx = Mathf.Max(0f, px - (coreHalf - coreRadius));
                    var dy = Mathf.Max(0f, py - (coreHalf - coreRadius));
                    var dist = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dy * dy) - coreRadius);
                    var s = Mathf.Clamp01(1f - dist / border);
                    var alpha = s * s * (3f - 2f * s);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            _glowSprite = Sprite.Create(tex, new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            return _glowSprite;
        }

        // Filled disc used for the round badge (ring + dark fill).
        static Sprite GetCircleSprite()
        {
            if (_circleSprite != null)
                return _circleSprite;

            const int size = 64;
            const float radius = 30f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "DatabaseChecker Circle";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = x + 0.5f - half;
                    var dy = y + 0.5f - half;
                    var dist = Mathf.Sqrt(dx * dx + dy * dy);
                    var alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            _circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f), 100f);
            return _circleSprite;
        }

        // Capsule sprite for the pill chip (sliced horizontally).
        static Sprite GetPillSprite()
        {
            if (_pillSprite != null)
                return _pillSprite;

            const int width = 64;
            const int height = 32;
            const float half = 16f;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.name = "DatabaseChecker Pill";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var px = x + 0.5f - width * 0.5f;
                    var py = y + 0.5f - height * 0.5f;
                    var dx = Mathf.Max(0f, Mathf.Abs(px) - (width * 0.5f - half));
                    var dist = Mathf.Sqrt(dx * dx + py * py);
                    var alpha = Mathf.Clamp01(half - dist + 0.5f);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            _pillSprite = Sprite.Create(tex, new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(16f, 0f, 16f, 0f));
            return _pillSprite;
        }
    }
}
