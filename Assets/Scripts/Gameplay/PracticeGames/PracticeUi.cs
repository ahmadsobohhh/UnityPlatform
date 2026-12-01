using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ImagineQuest.Gameplay.PracticeGames
{
    /// <summary>Small uGUI/TMP builders shared by the practice overlays (pixel layout from a card's top-left).</summary>
    public static class PracticeUi
    {
        public static readonly Color Dim = new Color(.015f, .02f, .035f, .84f);
        public static readonly Color CardColor = new Color(.075f, .095f, .13f, .985f);
        public static readonly Color CellColor = new Color(.125f, .155f, .205f, 1f);
        public static readonly Color FieldColor = new Color(.04f, .055f, .08f, 1f);
        public static readonly Color Cream = new Color(.95f, .94f, .89f);
        public static readonly Color Muted = new Color(.66f, .72f, .78f);
        public static readonly Color Gold = new Color(1f, .76f, .36f);
        public static readonly Color Teal = new Color(.38f, .88f, .78f);
        public static readonly Color Rose = new Color(.98f, .48f, .5f);
        public static readonly Color GoodFill = new Color(.13f, .38f, .29f, 1f);
        public static readonly Color BadFill = new Color(.47f, .13f, .15f, 1f);
        public static readonly Color ButtonFill = new Color(.16f, .28f, .34f, 1f);
        public static readonly Color AccentFill = new Color(.55f, .36f, .1f, 1f);

        /// <summary>Places a rect at (x, y) measured from the parent's top-left corner, in reference pixels.</summary>
        public static RectTransform Place(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static RectTransform Stretch(string name, Transform parent, float inset = 0f)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            return rect;
        }

        public static Image Fill(RectTransform rect, Color color, bool blocksRaycasts = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = blocksRaycasts;
            return image;
        }

        public static Image Panel(string name, Transform parent, float x, float y, float width, float height, Color color, bool blocksRaycasts = false)
        {
            return Fill(Place(name, parent, x, y, width, height), color, blocksRaycasts);
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string value, float x, float y, float width, float height,
            float size, Color color, TMP_FontAsset font, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var text = Place(name, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            Style(text, value, size, color, font, alignment);
            return text;
        }

        public static TextMeshProUGUI FillText(string name, Transform parent, string value, float size, Color color, TMP_FontAsset font,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center, float inset = 4f)
        {
            var text = Stretch(name, parent, inset).gameObject.AddComponent<TextMeshProUGUI>();
            Style(text, value, size, color, font, alignment);
            return text;
        }

        private static void Style(TextMeshProUGUI text, string value, float size, Color color, TMP_FontAsset font, TextAlignmentOptions alignment)
        {
            if (font != null) text.font = font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.richText = true;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
        }

        /// <summary>Lets long expressions shrink to fit instead of spilling out of their cell.</summary>
        public static void AutoSize(TMP_Text text, float min)
        {
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = min;
            text.enableAutoSizing = true;
        }

        public static Button Button(string name, Transform parent, string label, float x, float y, float width, float height,
            TMP_FontAsset font, Action clicked, Color? fill = null, float fontSize = 24f)
        {
            var image = Panel(name, parent, x, y, width, height, fill ?? ButtonFill, true);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.12f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(.75f, .86f, .84f);
            colors.disabledColor = new Color(.78f, .78f, .78f, .85f);
            button.colors = colors;
            FillText("Label", image.transform, label, fontSize, Cream, font, TextAlignmentOptions.Center, 6f);
            if (clicked != null) button.onClick.AddListener(() => clicked());
            return button;
        }

        public static TMP_Text ButtonLabel(Button button)
        {
            return button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
        }

        /// <summary>Builds a single-line TMP_InputField without needing prefabs from TMP's editor menu.</summary>
        public static TMP_InputField Input(string name, Transform parent, string placeholder, float x, float y, float width, float height,
            TMP_FontAsset font, float fontSize, TMP_InputField.ContentType contentType, int characterLimit = 0)
        {
            var image = Panel(name, parent, x, y, width, height, FieldColor, true);
            var go = image.gameObject;
            go.SetActive(false); // configure fully before TMP_InputField.OnEnable runs
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, .45f);
            outline.effectDistance = new Vector2(2f, -2f);

            var area = Stretch("Text Area", go.transform);
            area.offsetMin = new Vector2(14f, 4f);
            area.offsetMax = new Vector2(-14f, -4f);
            area.gameObject.AddComponent<RectMask2D>();

            var hint = FillText("Placeholder", area, placeholder, fontSize * .82f, new Color(Muted.r, Muted.g, Muted.b, .7f), font,
                TextAlignmentOptions.MidlineLeft, 0f);
            hint.fontStyle = FontStyles.Italic;
            hint.textWrappingMode = TextWrappingModes.NoWrap;
            var value = FillText("Text", area, "", fontSize, Cream, font, TextAlignmentOptions.MidlineLeft, 0f);
            value.richText = false;
            value.textWrappingMode = TextWrappingModes.NoWrap;

            var field = go.AddComponent<TMP_InputField>();
            field.targetGraphic = image;
            field.textViewport = area;
            field.textComponent = value;
            field.placeholder = hint;
            if (font != null) field.fontAsset = font;
            field.pointSize = fontSize;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.contentType = contentType;
            field.characterLimit = characterLimit;
            field.richText = false;
            field.caretColor = Gold;
            field.customCaretColor = true;
            field.selectionColor = new Color(Teal.r, Teal.g, Teal.b, .35f);
            go.SetActive(true);
            return field;
        }

        /// <summary>Quick horizontal shake used for wrong answers (unscaled time so a paused game still animates).</summary>
        public static IEnumerator Shake(RectTransform rect, float duration = .38f, float strength = 12f)
        {
            if (rect == null) yield break;
            // Overlapping shakes share the original resting position so the element never drifts.
            if (!ShakeHomes.TryGetValue(rect, out Vector2 home)) ShakeHomes[rect] = home = rect.anchoredPosition;
            int token = ++shakeToken;
            ShakeOwners[rect] = token;
            float t = 0f;
            while (t < duration && rect != null && ShakeOwners.TryGetValue(rect, out int owner) && owner == token)
            {
                t += Time.unscaledDeltaTime;
                float fade = 1f - t / duration;
                rect.anchoredPosition = home + new Vector2(Mathf.Sin(t * 70f) * strength * fade, 0f);
                yield return null;
            }
            if (ShakeOwners.TryGetValue(rect, out int last) && last == token)
            {
                ShakeOwners.Remove(rect);
                ShakeHomes.Remove(rect);
                if (rect != null) rect.anchoredPosition = home;
            }
        }

        private static readonly System.Collections.Generic.Dictionary<RectTransform, Vector2> ShakeHomes =
            new System.Collections.Generic.Dictionary<RectTransform, Vector2>();
        private static readonly System.Collections.Generic.Dictionary<RectTransform, int> ShakeOwners =
            new System.Collections.Generic.Dictionary<RectTransform, int>();
        private static int shakeToken;

        /// <summary>Small scale "pop" when a letter is revealed.</summary>
        public static IEnumerator Pop(Transform target, float duration = .32f, float amount = .28f)
        {
            if (target == null) yield break;
            float t = 0f;
            while (t < duration && target != null)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI);
                target.localScale = Vector3.one * (1f + amount * k);
                yield return null;
            }
            if (target != null) target.localScale = Vector3.one;
        }

        /// <summary>Lower-case, accent-free letters and digits only, so "J'aime les maths!" == "jaime les maths".</summary>
        public static string Normalize(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var builder = new System.Text.StringBuilder(value.Length);
            foreach (char raw in value.ToLowerInvariant())
            {
                char c = raw;
                switch (c)
                {
                    case 'à': case 'á': case 'â': case 'ä': case 'ã': c = 'a'; break;
                    case 'é': case 'è': case 'ê': case 'ë': c = 'e'; break;
                    case 'î': case 'ï': case 'í': case 'ì': c = 'i'; break;
                    case 'ô': case 'ö': case 'ó': case 'ò': c = 'o'; break;
                    case 'û': case 'ü': case 'ú': case 'ù': c = 'u'; break;
                    case 'ç': c = 'c'; break;
                    case 'œ': builder.Append("oe"); continue;
                    case 'æ': builder.Append("ae"); continue;
                }
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) builder.Append(c);
            }
            return builder.ToString();
        }
    }
}
