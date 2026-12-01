using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ImagineQuest.Gameplay
{
    /// <summary>
    /// Turns the Aurora's ship hub (QuestArena) into a bright, warm sunny day: gradient sky dome,
    /// soft fair-weather clouds, a warm sun with soft shadows, trilight ambient, light-blue haze and
    /// a turquoise sea. The night-only pieces (moon, stars, moon glow) are hidden and the lanterns dimmed.
    /// Everything is generated at runtime with shaders that are always in the build (Sprites/Default),
    /// so it looks the same in the editor and in the WebGL player. The built-in "Skybox/Procedural"
    /// shader is deliberately not used: it is not in Always Included Shaders and would be stripped
    /// from player builds, making the editor and WebGL skies differ.
    /// </summary>
    internal static class ShipDaytimeLook
    {
        public static readonly Color SkyZenith = new Color(.27f, .55f, .93f);
        public static readonly Color SkyHorizon = new Color(.74f, .87f, .97f);
        private static readonly Color SkyBelow = new Color(.58f, .75f, .86f);
        private static readonly Color Sea = new Color(.04f, .36f, .45f);
        private static readonly Color SeaReflection = new Color(.55f, .76f, .93f);
        private const float DomeRadius = 290f;
        private const float FarClip = 320f;

        public static void Apply(Camera deckCamera)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.68f, .78f, .93f);
            RenderSettings.ambientEquatorColor = new Color(.68f, .71f, .70f);
            RenderSettings.ambientGroundColor = new Color(.42f, .38f, .32f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = SkyHorizon;
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 285f;

            Light sun = null;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                switch (root.name)
                {
                    case "Moonlight":
                        sun = root.GetComponent<Light>();
                        break;
                    case "Celestial Moon":
                    case "Moon Glow":
                    case "Constellation Field":
                        root.SetActive(false);
                        break;
                    case "Astral Ocean":
                        TintOcean(root.GetComponent<Renderer>());
                        break;
                    case "Distant sea rock":
                        var rock = root.GetComponent<Renderer>();
                        if (rock != null && rock.sharedMaterial != null) rock.sharedMaterial.color = new Color(.42f, .44f, .40f);
                        break;
                    case "Lantern Light":
                        // Lanterns stay lit for charm but no longer flood the deck in orange.
                        var flicker = root.GetComponent<AuroraLanternFlicker>();
                        if (flicker != null) flicker.enabled = false;
                        var lantern = root.GetComponent<Light>();
                        if (lantern != null) { lantern.intensity = .9f; lantern.range = 3.5f; }
                        break;
                }
            }

            if (sun == null) sun = new GameObject("Sun").AddComponent<Light>();
            sun.name = "Sun";
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .94f, .84f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .72f;
            // ~45° high, behind the port quarter: the deck and the cinematic wide shots are front-lit.
            sun.transform.rotation = Quaternion.Euler(45f, 35f, 0f);
            RenderSettings.sun = sun;

            if (deckCamera != null)
            {
                deckCamera.clearFlags = CameraClearFlags.SolidColor;
                deckCamera.backgroundColor = SkyHorizon;
                deckCamera.farClipPlane = Mathf.Max(deckCamera.farClipPlane, FarClip);
            }

            CreateSkyDome(sun.transform.forward);
            CreateClouds();
        }

        private static void TintOcean(Renderer ocean)
        {
            if (ocean == null) return;
            var material = ocean.sharedMaterial;
            if (material != null && material.HasProperty("_HorizonTint"))
            {
                bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
                var colors = new MaterialPropertyBlock();
                ocean.GetPropertyBlock(colors);
                colors.SetColor("_Color", Sea);
                colors.SetVector("_HorizonTint", linear ? SkyHorizon.linear : SkyHorizon);
                colors.SetVector("_ReflectionTint", linear ? SeaReflection.linear : SeaReflection);
                colors.SetFloat("_HazeDensity", .0085f);
                ocean.SetPropertyBlock(colors);
            }
            else if (material != null)
            {
                material.color = new Color(.06f, .45f, .55f);
            }
        }

        private static void CreateSkyDome(Vector3 sunForward)
        {
            var shader = PortalTextures.Shader;
            if (shader == null) return;

            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "Daytime Sky Dome";
            Object.Destroy(dome.GetComponent<Collider>());
            dome.transform.localScale = Vector3.one * DomeRadius * 2f;
            var marker = dome.AddComponent<ShipBackdrop>();
            marker.FollowCamera = true;
            var renderer = dome.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var material = new Material(shader) { name = "Daytime sky", mainTexture = SkyGradient() };
            // Drawn first and without depth so every other object paints over it.
            material.renderQueue = 1000;
            renderer.sharedMaterial = material;

            // A soft warm glow where the sun sits.
            var disc = GameObject.CreatePrimitive(PrimitiveType.Quad);
            disc.name = "Sun Glow";
            Object.Destroy(disc.GetComponent<Collider>());
            disc.transform.localScale = Vector3.one * 70f;
            var follow = disc.AddComponent<ShipBackdrop>();
            follow.FollowCamera = true;
            follow.Offset = -sunForward.normalized * (DomeRadius * .9f);
            disc.AddComponent<CelestialBillboard>();
            var discRenderer = disc.GetComponent<Renderer>();
            discRenderer.shadowCastingMode = ShadowCastingMode.Off;
            discRenderer.receiveShadows = false;
            var glow = new Material(shader) { name = "Sun glow", mainTexture = PortalTextures.Glow, color = new Color(1f, .97f, .86f, .95f) };
            glow.renderQueue = 1001;
            discRenderer.sharedMaterial = glow;
        }

        private static Texture2D SkyGradient()
        {
            const int size = 128;
            var texture = new Texture2D(4, size, TextureFormat.RGBA32, false)
            {
                name = "Daytime sky gradient",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[4 * size];
            for (int y = 0; y < size; y++)
            {
                // The sphere's V runs from the bottom pole (0) to the top pole (1).
                float latitude = (y + .5f) / size * 2f - 1f;
                Color color = latitude >= 0
                    ? Color.Lerp(SkyHorizon, SkyZenith, Mathf.Pow(latitude, .55f))
                    : Color.Lerp(SkyHorizon, SkyBelow, Mathf.Clamp01(-latitude * 4f));
                color.a = 1f;
                for (int x = 0; x < 4; x++) pixels[y * 4 + x] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static void CreateClouds()
        {
            var shader = PortalTextures.Shader;
            if (shader == null) return;
            var root = new GameObject("Fair-weather clouds");
            root.AddComponent<ShipBackdrop>();
            var material = new Material(shader) { name = "Cloud puff", mainTexture = PortalTextures.Glow, color = new Color(1f, 1f, 1f, .92f) };
            material.renderQueue = 1001;
            var shade = new Material(shader) { name = "Cloud underside", mainTexture = PortalTextures.Glow, color = new Color(.84f, .89f, .95f, .85f) };
            shade.renderQueue = 1001;
            var random = new System.Random(4127);
            for (int index = 0; index < 11; index++)
            {
                float angle = index / 11f * Mathf.PI * 2f + (float)random.NextDouble() * .35f;
                float distance = 215f + (float)random.NextDouble() * 35f;
                float altitude = 38f + (float)random.NextDouble() * 48f;
                var cloud = new GameObject("Cloud " + (index + 1));
                cloud.transform.SetParent(root.transform, false);
                cloud.transform.position = new Vector3(Mathf.Sin(angle) * distance, altitude, Mathf.Cos(angle) * distance);
                cloud.AddComponent<CelestialBillboard>();
                float scale = 22f + (float)random.NextDouble() * 16f;
                int puffs = 4 + random.Next(3);
                for (int puff = 0; puff < puffs; puff++)
                {
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    quad.name = "Cloud puff";
                    Object.Destroy(quad.GetComponent<Collider>());
                    quad.transform.SetParent(cloud.transform, false);
                    float spread = (puff - (puffs - 1) * .5f) * scale * .42f;
                    bool under = puff % 2 == 1;
                    quad.transform.localPosition = new Vector3(spread, under ? -scale * .08f : (float)random.NextDouble() * scale * .18f,
                        under ? .5f : 0f);
                    quad.transform.localScale = Vector3.one * scale * (under ? .9f : .7f + (float)random.NextDouble() * .5f);
                    var renderer = quad.GetComponent<Renderer>();
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.sharedMaterial = under ? shade : material;
                }
            }
        }
    }
}
