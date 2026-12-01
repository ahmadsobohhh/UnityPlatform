using System;
using UnityEngine;
using UnityEngine.UI;

namespace ImagineQuest.Gameplay
{
    /// <summary>
    /// Full-screen "travelling through the portal" effect: a swirl rushes toward the viewer,
    /// spins faster, flashes bright, then clears. <c>atPeak</c> runs while the screen is fully
    /// covered, which is the moment to teleport, open content or load a scene.
    /// </summary>
    public sealed class PortalTransition : MonoBehaviour
    {
        private const float InTime = .85f, HoldTime = .15f, OutTime = .7f;

        public static bool Active => current != null;
        private static PortalTransition current;

        private RawImage swirlA, swirlB, flash;
        private Image veil;
        private Color tint;
        private Action atPeak, finished;
        private float time;
        private bool peaked;
        private bool holdAtPeak;

        /// <summary>
        /// Plays the effect. When <paramref name="holdUntilReleased"/> is true the screen stays covered
        /// after the peak until <see cref="Release"/> is called (e.g. while content is prepared).
        /// </summary>
        public static PortalTransition Play(Color tint, Action atPeak, Action finished = null, bool holdUntilReleased = false)
        {
            if (current != null) Destroy(current.gameObject);
            var root = new GameObject("Portal transition", typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Just under SceneTransition's fade (999) so a scene load fades from the swirl to black.
            canvas.sortingOrder = 998;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;
            current = root.AddComponent<PortalTransition>();
            current.tint = tint;
            current.atPeak = atPeak;
            current.finished = finished;
            current.holdAtPeak = holdUntilReleased;
            current.Build();
            return current;
        }

        /// <summary>Ends a held transition so the swirl clears.</summary>
        public static void Release()
        {
            if (current != null) current.holdAtPeak = false;
        }

        private void Build()
        {
            veil = new GameObject("Veil", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Stretch(veil.rectTransform);
            veil.color = Color.clear;
            veil.raycastTarget = true; // block clicks while travelling
            swirlA = Swirl("Swirl A", PortalTextures.Swirl);
            swirlB = Swirl("Swirl B", PortalTextures.Swirl);
            flash = Swirl("Flash", PortalTextures.Glow);
            ProceduralSfxHost.Play(Sfx.PortalEnter);
        }

        private RawImage Swirl(string label, Texture texture)
        {
            var image = new GameObject(label, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(transform, false);
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(900, 900);
            image.texture = texture;
            image.raycastTarget = false;
            image.color = Color.clear;
            return image;
        }

        private void Stretch(RectTransform rect)
        {
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void Update()
        {
            // Unscaled so it still plays while gameplay is paused behind a modal.
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (!(peaked && holdAtPeak && time >= InTime + HoldTime)) time += dt;

            float cover;
            if (time < InTime)
            {
                float t = time / InTime;
                cover = t * t;
            }
            else if (time < InTime + HoldTime) cover = 1;
            else cover = 1 - Mathf.SmoothStep(0, 1, (time - InTime - HoldTime) / OutTime);

            if (!peaked && time >= InTime)
            {
                peaked = true;
                try { atPeak?.Invoke(); }
                catch (Exception error) { Debug.LogException(error); }
            }

            float spin = time * (220f + 380f * cover);
            float size = Mathf.Lerp(120f, 4200f, cover);
            swirlA.rectTransform.sizeDelta = Vector2.one * size;
            swirlA.rectTransform.localRotation = Quaternion.Euler(0, 0, spin);
            swirlB.rectTransform.sizeDelta = Vector2.one * size * .7f;
            swirlB.rectTransform.localRotation = Quaternion.Euler(0, 0, -spin * 1.4f);
            swirlA.color = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(cover * 1.4f));
            var second = Color.Lerp(tint, Color.white, .5f);
            swirlB.color = new Color(second.r, second.g, second.b, Mathf.Clamp01(cover * 1.2f) * .8f);
            float bright = Mathf.Clamp01(1 - Mathf.Abs(time - InTime) / .35f);
            flash.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(600, 5200, cover);
            flash.color = new Color(1, 1, 1, bright * .95f);
            var deep = new Color(tint.r * .12f, tint.g * .1f, tint.b * .18f);
            veil.color = new Color(deep.r, deep.g, deep.b, Mathf.Clamp01(cover * 1.1f));
            veil.raycastTarget = cover > .05f;

            if (time >= InTime + HoldTime + OutTime)
            {
                var done = finished;
                Destroy(gameObject);
                done?.Invoke();
            }
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
        }
    }

    /// <summary>A 2D audio source for UI-level sounds that may outlive the scene's own audio.</summary>
    internal static class ProceduralSfxHost
    {
        private static AudioSource source;

        public static void Play(Sfx sfx, float volume = 1f)
        {
            if (source == null)
            {
                var host = new GameObject("Procedural sfx host");
                UnityEngine.Object.DontDestroyOnLoad(host);
                source = host.AddComponent<AudioSource>();
                source.spatialBlend = 0;
                source.playOnAwake = false;
            }
            ProceduralSfx.Play(source, sfx, volume);
        }
    }
}
