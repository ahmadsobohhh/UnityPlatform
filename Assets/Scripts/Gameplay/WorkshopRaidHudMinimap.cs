using System;
using TMPro;
using UnityEngine;

namespace ImagineQuest.Gameplay
{
    /// <summary>
    /// Owns the raid minimap's top-down camera and its RenderTexture, and releases
    /// both when the scene unloads. The camera sits just under the crypt ceiling so it
    /// draws the floor plan, chests and skeletons around the player.
    /// </summary>
    internal sealed class WorkshopRaidHudMinimap : MonoBehaviour
    {
        /// <summary>Map "up" is world -z, the direction the crypt runs.</summary>
        public static readonly Quaternion MapRotation = Quaternion.Euler(90f, 180f, 0f);

        private const float CameraHeight = 3.1f;
        private Transform target;
        private float height;

        public RenderTexture Texture { get; private set; }
        public Camera MapCamera { get; private set; }

        /// <summary>Half the visible map height in metres.</summary>
        public float ViewSize
        {
            get => MapCamera != null ? MapCamera.orthographicSize : 1f;
            set { if (MapCamera != null) MapCamera.orthographicSize = Mathf.Max(1f, value); }
        }

        public Vector3 Centre => transform.position;

        public static WorkshopRaidHudMinimap Create(Transform parent, Transform target, Camera mainCamera, int resolution)
        {
            var go = new GameObject("Raid minimap camera");
            go.transform.SetParent(parent, false);
            var map = go.AddComponent<WorkshopRaidHudMinimap>();
            map.target = target;
            map.Texture = new RenderTexture(resolution, resolution, 16, RenderTextureFormat.ARGB32)
            {
                name = "Raid minimap",
                filterMode = FilterMode.Bilinear,
                antiAliasing = 1,
                useMipMap = false
            };
            map.Texture.Create();

            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 14f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.055f, .04f, .032f, 1f);
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 6f;
            camera.depth = (mainCamera != null ? mainCamera.depth : 0f) + 1f;
            camera.targetTexture = map.Texture;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.useOcclusionCulling = false;
            camera.cullingMask &= ~(1 << 5); // Leave world-space UI labels off the map.
            var listener = go.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = false;
            map.MapCamera = camera;
            map.Follow();
            return map;
        }

        private void LateUpdate() => Follow();

        private void Follow()
        {
            if (target == null) return;
            // Stay just under whatever ceiling is overhead (forge roof, crypt vaults) so the
            // map shows the floor plan rather than the roof.
            float wanted = CameraHeight;
            if (Physics.Raycast(target.position + Vector3.up, Vector3.up, out var hit, CameraHeight + .5f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                wanted = Mathf.Clamp(hit.distance + 1f - .2f, 1.9f, CameraHeight);
            height = height <= 0f ? wanted : Mathf.MoveTowards(height, wanted, Time.unscaledDeltaTime * 4f);
            transform.SetPositionAndRotation(target.position + Vector3.up * height, MapRotation);
        }

        /// <summary>Converts a world position to a map-space offset in UI units, for a map <paramref name="halfSize"/> wide from its centre.</summary>
        public Vector2 ToMap(Vector3 world, float halfSize)
        {
            float scale = halfSize / ViewSize;
            Vector3 delta = world - transform.position;
            // MapRotation turns world -x to screen right and world -z to screen up.
            return new Vector2(-delta.x * scale, -delta.z * scale);
        }

        private void OnDestroy()
        {
            if (MapCamera != null) MapCamera.targetTexture = null;
            if (Texture != null)
            {
                Texture.Release();
                Destroy(Texture);
                Texture = null;
            }
        }
    }

    /// <summary>Relays <see cref="GameplaySettings.Changed"/> while its GameObject lives, unsubscribing on its own.</summary>
    internal sealed class WorkshopRaidHudSettingsHook : MonoBehaviour
    {
        public Action Changed;

        private void OnEnable() => GameplaySettings.Changed += Relay;

        private void OnDisable() => GameplaySettings.Changed -= Relay;

        private void Relay() => Changed?.Invoke();
    }

    /// <summary>
    /// Sizes the subtle plate behind the raid's interaction prompt to the prompt's text each frame, and hides it
    /// whenever the prompt is empty or hidden (modals hide the prompt). Long prompts shrink to stay on one line.
    /// Lives on the always-active HUD canvas so it keeps running while the plate itself is hidden.
    /// </summary>
    internal sealed class WorkshopRaidHudPromptPlate : MonoBehaviour
    {
        public TMP_Text Prompt;
        public RectTransform Plate;
        public float MaxWidth = 820f, Padding = 52f, FontMax = 22f, FontMin = 15f;
        private string sized;

        private void LateUpdate()
        {
            if (Prompt == null || Plate == null) return;
            string text = Prompt.text;
            bool show = Prompt.gameObject.activeInHierarchy && !string.IsNullOrEmpty(text);
            if (Plate.gameObject.activeSelf != show) Plate.gameObject.SetActive(show);
            if (!show || text == sized) return;
            sized = text;
            Prompt.fontSize = FontMax;
            float room = MaxWidth - Padding;
            float width = Prompt.GetPreferredValues(text).x;
            if (width > room)
            {
                Prompt.fontSize = Mathf.Max(FontMin, FontMax * room / width);
                width = Mathf.Min(room, Prompt.GetPreferredValues(text).x);
            }
            Plate.sizeDelta = new Vector2(width + Padding, Plate.sizeDelta.y);
        }
    }

    /// <summary>Small runtime-generated sprites for the raid HUD (hearts, dots, the map arrow).</summary>
    internal static class WorkshopRaidHudSprites
    {
        private static Sprite heart, dot, arrow;

        public static Sprite Heart => heart != null ? heart : heart = Build("Raid HUD heart", 64, (x, y) =>
        {
            // Classic implicit heart: (x² + y² − 1)³ − x²y³ ≤ 0.
            float hx = x * 1.32f, hy = y * 1.32f + .18f;
            float a = hx * hx + hy * hy - 1f;
            return a * a * a - hx * hx * hy * hy * hy;
        });

        public static Sprite Dot => dot != null ? dot : dot = Build("Raid HUD dot", 32, (x, y) => x * x + y * y - .92f);

        public static Sprite Arrow => arrow != null ? arrow : arrow = Build("Raid HUD arrow", 48, (x, y) =>
        {
            // Upward arrowhead with a notched tail.
            float halfWidth = (.95f - y) * .52f;
            float notch = -.55f + Mathf.Abs(x) * .7f;
            return y > .95f || y < notch || Mathf.Abs(x) > halfWidth ? 1f : -1f;
        });

        private static Sprite Build(string name, int size, Func<float, float, float> field)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            var pixels = new Color32[size * size];
            const int samples = 3;
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    int inside = 0;
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                        {
                            float x = ((px + (sx + .5f) / samples) / size) * 2f - 1f;
                            float y = ((py + (sy + .5f) / samples) / size) * 2f - 1f;
                            if (field(x, y) <= 0f) inside++;
                        }
                    pixels[py * size + px] = new Color32(255, 255, 255, (byte)(255 * inside / (samples * samples)));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }
    }
}
