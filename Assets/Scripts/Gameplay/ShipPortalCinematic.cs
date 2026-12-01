using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ImagineQuest.Gameplay
{
    /// <summary>What the ship scene hands to <see cref="ShipPortalCinematic"/>.</summary>
    internal sealed class ShipPortalStage
    {
        public Transform ShipRoot;
        public float WaterLevel = .2f;
        public CelestialClockPlayerController Player;
        public Canvas Hud;
        public GameObject[] HiddenDuring = Array.Empty<GameObject>();
        public bool HasHelm;
        public Vector3 HelmPosition;
        public float HelmYaw;
        /// <summary>Used when the migrated ship prefab is missing (the primitive placeholder ship).</summary>
        public Bounds FallbackShipBounds = new Bounds(new Vector3(0f, 5.8f, 2f), new Vector3(6f, 11.6f, 20.8f));
    }

    /// <summary>
    /// The Aurora sailing through a massive portal. The ship and everything standing on it
    /// (deck colliders, crew, player, chart table, lanterns) are temporarily gathered under one
    /// "voyage" root which slides along +Z (the bow direction) across the static ocean, so the
    /// waves, horizon and sky stay put and the ship visibly sails. Everything is restored to its
    /// exact original pose afterwards (or on skip/failure).
    /// Departure: portal grows ahead of the bow, ship sails in, swirl transition, quest loads.
    /// Return: ship bursts out of an open portal behind the stern, portal closes, camera eases
    /// back to the student at the helm.
    /// </summary>
    public sealed class ShipPortalCinematic : MonoBehaviour
    {
        private enum Mode { Departure, Return }

        private const float SkipDelay = 1f;
        private const float DepartureApproach = 6.2f;
        private const float ReturnEmerge = 5.2f;
        private const float ReturnBlend = 1.8f;
        private static readonly Color Gold = new Color(1f, .78f, .38f);
        private static readonly Color Cream = new Color(.96f, .94f, .86f);

        /// <summary>True while a ship cinematic owns the camera and input.</summary>
        public static bool IsPlaying => current != null;
        private static ShipPortalCinematic current;

        private Mode mode;
        private ShipPortalStage stage;
        private Bounds ship;
        private float water, length, height, radius, gap, startOffset;
        private Vector3 portalCenter;
        private VoyageRig rig;
        private QuestPortal portal;
        private Camera cam, deckCamera;
        private AudioListener deckListener;
        private bool deckListenerWasEnabled, hudWasEnabled;
        private readonly List<GameObject> hidden = new List<GameObject>();
        private readonly List<ParticleSystem> wake = new List<ParticleSystem>();
        private Material wakeMaterial;
        private RectTransform topBar, bottomBar;
        private TMP_Text caption, skipHint;
        private float time, skipClock;
        private bool cleaned, crossed, launched, loading, portalOpened, portalClosing, emerged, aborted;
        private float launchTime, blendTime;
        private Vector3 blendFromPosition;
        private Quaternion blendFromRotation;
        private float blendFromFov;
        private string sceneName;
        private float launchTimeout;
        private Action<ShipPortalCinematic> launch;
        private Action<string> abortedCallback;
        private Action finishedCallback;

        /// <summary>True when the quest scene can actually be loaded in this build.</summary>
        /// <summary>Automated test runs skip the cinematics so scene-load deadlines stay short.</summary>
        private static bool SkipForTests => Environment.GetEnvironmentVariable("IMAGINEQUEST_OFFLINE_TESTS") == "1";

        public static bool CanLoadScene(string scene) => !string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene);

        /// <summary>
        /// Starts the departure. <paramref name="launch"/> runs while the portal swirl covers the screen
        /// (after <see cref="QuestPortalHandoff.MarkDeparting"/>); it must start a scene load. If no load
        /// starts within <paramref name="timeout"/> seconds, or <see cref="Abort"/> is called, the deck is
        /// restored and <paramref name="aborted"/> runs. Returns false (nothing changed) when the
        /// cinematic cannot play, so the caller should launch the old way.
        /// </summary>
        internal static bool PlayDeparture(ShipPortalStage stage, string captionText, string scene,
            Action<ShipPortalCinematic> launch, float timeout, Action<string> aborted)
        {
            if (SkipForTests || current != null || stage == null || launch == null || !CanLoadScene(scene) ||
                PortalTransition.Active || SceneTransition.IsTransitioning)
                return false;
            var cinematic = Create(Mode.Departure, stage, captionText);
            if (cinematic == null) return false;
            cinematic.sceneName = scene;
            cinematic.launch = launch;
            cinematic.launchTimeout = Mathf.Max(1.5f, timeout);
            cinematic.abortedCallback = aborted;
            return true;
        }

        /// <summary>Starts the return arrival; returns null when it cannot play (caller uses its normal arrival).</summary>
        internal static ShipPortalCinematic PlayReturn(ShipPortalStage stage, string captionText, Action finished)
        {
            if (SkipForTests || current != null || stage == null) return null;
            var cinematic = Create(Mode.Return, stage, captionText);
            if (cinematic != null) cinematic.finishedCallback = finished;
            return cinematic;
        }

        /// <summary>Cancels a departure whose launch failed (e.g. the assignment check said no).</summary>
        public void Abort(string message = null)
        {
            if (aborted || mode != Mode.Departure) return;
            aborted = true;
            PortalTransition.Release();
            QuestPortalHandoff.ConsumeArrival(); // clear the flag set at the peak
            Cleanup();
            abortedCallback?.Invoke(message);
        }

        private static ShipPortalCinematic Create(Mode mode, ShipPortalStage stage, string captionText)
        {
            var host = new GameObject(mode == Mode.Departure ? "Ship Departure Cinematic" : "Ship Return Cinematic");
            var cinematic = host.AddComponent<ShipPortalCinematic>();
            cinematic.mode = mode;
            cinematic.stage = stage;
            current = cinematic;
            try
            {
                if (!cinematic.Setup(captionText)) throw new InvalidOperationException("Ship cinematic has no camera to take over.");
                return cinematic;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[Ship Portal] Cinematic unavailable: " + error.Message);
                cinematic.Cleanup();
                return null;
            }
        }

        private bool Setup(string captionText)
        {
            if (stage.Player != null)
                deckCamera = stage.Player.GetComponentInChildren<Camera>(true);
            if (deckCamera == null) deckCamera = Camera.main;
            if (deckCamera == null) return false;

            ship = MeasureShip();
            water = stage.WaterLevel;
            length = Mathf.Max(ship.size.z, 6f);
            height = Mathf.Max(ship.max.y - water, 4f);
            // MASSIVE: comfortably taller than the main mast.
            radius = height * 1.2f;

            if (stage.Player != null) stage.Player.SetInputEnabled(false);
            rig = VoyageRig.Gather(ship, water, transform);

            if (stage.Hud != null)
            {
                hudWasEnabled = stage.Hud.enabled;
                stage.Hud.enabled = false;
            }
            foreach (var item in stage.HiddenDuring)
                if (item != null && item.activeSelf)
                {
                    hidden.Add(item);
                    item.SetActive(false);
                }

            cam = new GameObject("Ship Cinematic Camera").AddComponent<Camera>();
            cam.CopyFrom(deckCamera);
            cam.fieldOfView = 50f;
            cam.nearClipPlane = .3f;
            cam.farClipPlane = Mathf.Max(deckCamera.farClipPlane, 700f);
            cam.depth = deckCamera.depth + 1;
            cam.gameObject.tag = "MainCamera";
            cam.gameObject.AddComponent<ShipBackdrop>();
            deckListener = deckCamera.GetComponent<AudioListener>();
            if (deckListener != null)
            {
                deckListenerWasEnabled = deckListener.enabled;
                deckListener.enabled = false;
            }
            cam.gameObject.AddComponent<AudioListener>();
            deckCamera.enabled = false;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            BuildOverlay(captionText);
            CreateWake();

            if (mode == Mode.Departure)
            {
                gap = Mathf.Max(radius * 2.6f, 34f);
                portalCenter = new Vector3(ship.center.x, water + radius * .88f, ship.max.z + gap);
                portal = QuestPortal.Create("Aurora Departure Portal", null, portalCenter,
                    Quaternion.LookRotation(Vector3.back), radius, QuestPortal.Teal, QuestPortal.Violet);
                portal.SetHumVolume(.7f, 12f);
                TickDeparture(0f);
            }
            else
            {
                float behind = Mathf.Max(radius * .45f, 6f);
                portalCenter = new Vector3(ship.center.x, water + radius * .88f, ship.min.z - behind);
                // The bow starts just behind the portal plane, so the whole ship is still "inside".
                startOffset = portalCenter.z - ship.max.z - .5f;
                portal = QuestPortal.Create("Aurora Return Portal", null, portalCenter,
                    Quaternion.LookRotation(Vector3.forward), radius, QuestPortal.Teal, QuestPortal.Violet, true);
                portal.SetHumVolume(.7f, 12f);
                TickReturn(0f);
            }
            return true;
        }

        private Bounds MeasureShip()
        {
            if (stage.ShipRoot != null)
            {
                bool any = false;
                var bounds = new Bounds();
                foreach (var renderer in stage.ShipRoot.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled || renderer is ParticleSystemRenderer) continue;
                    if (!any) { bounds = renderer.bounds; any = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
                if (any && bounds.size.z > 2f) return bounds;
            }
            return stage.FallbackShipBounds;
        }

        private void Update()
        {
            if (cleaned) return;
            try
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
                if (mode == Mode.Departure) TickDeparture(dt);
                else TickReturn(dt);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Fail();
            }
        }

        private void Fail()
        {
            if (cleaned) return;
            if (mode == Mode.Return)
            {
                FinishReturn();
                return;
            }
            if (launched) { Abort(); return; }
            // Old behaviour: launch immediately without the show.
            Cleanup();
            launched = true;
            try { launch?.Invoke(null); }
            catch (Exception error) { Debug.LogException(error); abortedCallback?.Invoke(null); }
        }

        // ---------------------------------------------------------------- departure

        private float DepartureOffset(float t)
        {
            if (t <= DepartureApproach)
            {
                float u = t / DepartureApproach;
                // Already under way, gathering speed as the portal pulls her in.
                return gap * (.3f * u + .7f * u * u);
            }
            float endSpeed = gap * 1.7f / DepartureApproach;
            return gap + endSpeed * (t - DepartureApproach);
        }

        private void TickDeparture(float dt)
        {
            time += dt;
            UpdateOverlay(dt);
            if (!portalOpened && time >= .35f)
            {
                portalOpened = true;
                portal.Open(2.2f);
            }

            float s = DepartureOffset(time);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / DepartureApproach));
            rig.Pose(s, time, 1f);

            var forward = Vector3.forward * s;
            var centre = ship.center + forward;
            var wide = ship.center + new Vector3(-1.25f * length, .75f * height, -1.05f * length);
            var close = ship.center + new Vector3(-.6f * length, .32f * height, -.55f * length);
            var position = Vector3.Lerp(wide, close, k) + forward + Vector3.up * (Mathf.Sin(time * .8f) * .15f);
            position.y = Mathf.Max(position.y, water + 1.6f);
            var bow = new Vector3(ship.center.x, water + .45f * height, ship.max.z) + forward;
            var look = Vector3.Lerp(Vector3.Lerp(centre, portalCenter, .5f), Vector3.Lerp(bow, portalCenter, .35f), k);
            cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(look - position, Vector3.up));

            if (!crossed && (time >= DepartureApproach || SkipPressed(dt)))
            {
                // The bow crosses the portal plane: the swirl covers the screen while she sails on in.
                crossed = true;
                PortalTransition.Play(QuestPortal.Teal, OnDeparturePeak, null, true);
            }

            if (launched && !loading)
            {
                if (SceneTransition.IsTransitioning) loading = true;
                else if (time - launchTime > launchTimeout)
                {
                    Debug.LogWarning("[Ship Portal] The quest scene did not start loading; returning to the deck.");
                    Abort();
                }
            }
        }

        private void OnDeparturePeak()
        {
            if (cleaned || launched) return;
            launched = true;
            launchTime = time;
            QuestPortalHandoff.MarkDeparting();
            try { launch?.Invoke(this); }
            catch (Exception error)
            {
                Debug.LogException(error);
                Abort();
            }
        }

        // ---------------------------------------------------------------- return

        private void TickReturn(float dt)
        {
            // Hold the opening shot until the scene fade has cleared.
            if (SceneTransition.IsTransitioning) dt = 0f;
            time += dt;
            UpdateOverlay(dt);
            if (dt > 0 && SkipPressed(dt))
            {
                FinishReturn();
                return;
            }

            if (!emerged)
            {
                float u = Mathf.Clamp01(time / ReturnEmerge);
                float eased = 1f - Mathf.Pow(1f - u, 2.4f);
                float s = startOffset * (1f - eased);
                rig.Pose(s, time, 1f - eased);
                if (time > 0f && time - dt <= 0f) portal.PlayEnterSound();
                if (!portalClosing && s + ship.min.z > portalCenter.z + radius * .12f)
                {
                    portalClosing = true;
                    portal.Close(1.3f);
                }

                var forward = Vector3.forward * s;
                float k = Mathf.SmoothStep(0f, 1f, u);
                var opening = new Vector3(ship.center.x - .95f * length, water + .32f * height, portalCenter.z + 1.05f * length);
                var settled = new Vector3(ship.center.x - 1.0f * length, water + .62f * height, ship.center.z + .95f * length);
                var position = Vector3.Lerp(opening, settled, k);
                var shipNow = ship.center + forward;
                var look = Vector3.Lerp(portalCenter + Vector3.down * radius * .2f,
                    Vector3.Lerp(shipNow, portalCenter, .3f), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.4f)));
                cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(look - position, Vector3.up));

                if (u >= 1f)
                {
                    emerged = true;
                    if (!portalClosing) { portalClosing = true; portal.Close(1.3f); }
                    SettleShip();
                    blendTime = 0f;
                    blendFromPosition = cam.transform.position;
                    blendFromRotation = cam.transform.rotation;
                    blendFromFov = cam.fieldOfView;
                }
                return;
            }

            // Ease from the wide shot down to the student's own third-person view at the helm.
            blendTime += dt;
            float b = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(blendTime / ReturnBlend));
            var target = deckCamera.transform;
            cam.transform.SetPositionAndRotation(Vector3.Lerp(blendFromPosition, target.position, b),
                Quaternion.Slerp(blendFromRotation, target.rotation, b));
            cam.fieldOfView = Mathf.Lerp(blendFromFov, deckCamera.fieldOfView, b);
            if (blendTime >= ReturnBlend) FinishReturn();
        }

        /// <summary>Ship home, deck physics back, student at the helm (input stays off until the greeting closes).</summary>
        private void SettleShip()
        {
            DetachWake();
            rig?.Restore();
            if (stage.Player != null)
            {
                stage.Player.enabled = true;
                if (stage.HasHelm) stage.Player.PlaceAt(stage.HelmPosition, stage.HelmYaw);
                stage.Player.SetInputEnabled(false);
            }
        }

        private void FinishReturn()
        {
            if (cleaned) return;
            if (!emerged)
            {
                emerged = true;
                SettleShip();
            }
            if (portal != null) portal.Hide();
            Cleanup();
            finishedCallback?.Invoke();
        }

        // ---------------------------------------------------------------- shared

        private bool SkipPressed(float dt)
        {
            skipClock += dt;
            if (skipClock < SkipDelay || GameSettingsOverlay.BlocksInput) return false;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            return (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame ||
                                         keyboard.enterKey.wasPressedThisFrame)) ||
                   (mouse != null && mouse.leftButton.wasPressedThisFrame);
        }

        private void Cleanup()
        {
            if (cleaned) return;
            cleaned = true;
            try
            {
                DetachWake();
                rig?.Restore();
                if (stage?.Player != null) stage.Player.enabled = true;
                if (deckCamera != null) deckCamera.enabled = true;
                // Turn the cinematic listener off first so two listeners are never active together.
                if (cam != null)
                {
                    var cinematicListener = cam.GetComponent<AudioListener>();
                    if (cinematicListener != null) cinematicListener.enabled = false;
                }
                if (deckListener != null) deckListener.enabled = deckListenerWasEnabled;
                if (cam != null) Destroy(cam.gameObject);
                if (mode == Mode.Departure && !loading) PortalTransition.Release();
                if (stage?.Hud != null) stage.Hud.enabled = hudWasEnabled;
                foreach (var item in hidden)
                    if (item != null) item.SetActive(true);
                if (portal != null)
                    Destroy(portal.gameObject, portal.State == QuestPortal.PortalState.Closing ? 1.5f : 0f);
            }
            catch (Exception error) { Debug.LogException(error); }
            if (current == this) current = null;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
            if (wakeMaterial != null) Destroy(wakeMaterial);
        }

        // ---------------------------------------------------------------- wake

        private void CreateWake()
        {
            if (rig == null) return;
            wakeMaterial = new Material(PortalTextures.Shader) { mainTexture = PortalTextures.Glow };
            float halfWidth = Mathf.Max(ship.extents.x * .55f, .8f);
            for (int side = -1; side <= 1; side += 2)
            {
                var host = new GameObject(side < 0 ? "Port bow wake" : "Starboard bow wake");
                host.transform.SetParent(rig.Root, false);
                host.transform.position = new Vector3(ship.center.x + side * halfWidth, water + .15f, ship.max.z - Mathf.Min(2.5f, length * .12f));
                host.transform.rotation = Quaternion.LookRotation(new Vector3(side, .25f, -.45f));
                var system = host.AddComponent<ParticleSystem>();
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = system.main;
                main.loop = true;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 2.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(.7f, 1.6f);
                main.startColor = new Color(.92f, .97f, 1f, .55f);
                main.maxParticles = 300;
                var emission = system.emission;
                emission.rateOverTime = 55f;
                var shape = system.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 22f;
                shape.radius = .35f;
                var size = system.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .6f, 1f, 2.4f));
                var fade = system.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(.9f, 0f), new GradientAlphaKey(.5f, .5f), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;
                var renderer = host.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = wakeMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                system.Play();
                wake.Add(system);
            }
        }

        private void DetachWake()
        {
            foreach (var system in wake)
            {
                if (system == null) continue;
                system.transform.SetParent(null, true);
                system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(system.gameObject, 3f);
            }
            wake.Clear();
        }

        // ---------------------------------------------------------------- letterbox

        private void BuildOverlay(string captionText)
        {
            var root = new GameObject("Ship cinematic overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Under the portal swirl (998) and scene fade (999).
            canvas.sortingOrder = 950;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = .5f;
            topBar = Bar(root.transform, true);
            bottomBar = Bar(root.transform, false);
            caption = CelestialClockQuestBootstrap.CreateText("Cinematic caption", root.transform, new Vector2(.5f, 0f),
                new Vector2(.5f, 0f), new Vector2(0f, 20f), new Vector2(1200f, 40f), 25f, TextAlignmentOptions.Center, Gold);
            caption.text = captionText ?? string.Empty;
            caption.fontStyle = FontStyles.Bold;
            caption.characterSpacing = 6f;
            caption.alpha = 0f;
            skipHint = CelestialClockQuestBootstrap.CreateText("Skip hint", root.transform, new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-26f, -22f), new Vector2(380f, 28f), 15f, TextAlignmentOptions.Right, Cream);
            skipHint.text = "SPACE  •  SKIP";
            skipHint.alpha = 0f;
        }

        private static RectTransform Bar(Transform parent, bool top)
        {
            var bar = new GameObject(top ? "Top letterbox" : "Bottom letterbox", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(parent, false);
            var rect = bar.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rect.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rect.pivot = new Vector2(.5f, top ? 1f : 0f);
            rect.sizeDelta = Vector2.zero;
            var image = bar.GetComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            return rect;
        }

        private void UpdateOverlay(float dt)
        {
            if (topBar == null) return;
            float bars = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / .6f));
            topBar.sizeDelta = bottomBar.sizeDelta = new Vector2(0f, 78f * bars);
            float captionIn = Mathf.Clamp01((time - .5f) / .8f);
            float captionOut = mode == Mode.Departure ? Mathf.Clamp01((time - (DepartureApproach - .8f)) / .6f)
                : Mathf.Clamp01((time - (ReturnEmerge - .6f)) / .6f);
            caption.alpha = captionIn * (1f - captionOut);
            skipHint.alpha = skipClock >= SkipDelay && !crossed && !emerged ? .7f : Mathf.MoveTowards(skipHint.alpha, 0f, dt * 3f);
        }

        // ---------------------------------------------------------------- voyage rig

        /// <summary>Temporarily parents the ship and everything on it to one root that can sail.</summary>
        private sealed class VoyageRig
        {
            public Transform Root { get; private set; }
            private readonly List<(Transform item, Vector3 position, Quaternion rotation)> items =
                new List<(Transform, Vector3, Quaternion)>();
            private readonly List<Collider> colliders = new List<Collider>();
            private readonly List<Behaviour> behaviours = new List<Behaviour>();
            private bool restored;

            public static VoyageRig Gather(Bounds ship, float water, Transform cinematic)
            {
                var rig = new VoyageRig();
                var zone = new Bounds();
                zone.SetMinMax(new Vector3(ship.min.x - 1.5f, water - 3f, ship.min.z - 1.5f),
                    new Vector3(ship.max.x + 1.5f, ship.max.y + 3f, ship.max.z + 1.5f));
                var roots = SceneManager.GetActiveScene().GetRootGameObjects();
                rig.Root = new GameObject("Aurora voyage rig").transform;
                foreach (var root in roots)
                {
                    if (root == null || !root.activeInHierarchy || root.transform == cinematic) continue;
                    if (root.GetComponent<ShipBackdrop>() != null || root.GetComponent<QuestPortal>() != null ||
                        root.GetComponent<EventSystem>() != null || root.GetComponent<Camera>() != null) continue;
                    var canvas = root.GetComponent<Canvas>();
                    if (canvas != null && canvas.renderMode != RenderMode.WorldSpace) continue;
                    var light = root.GetComponent<Light>();
                    if (light != null && light.type == LightType.Directional) continue;
                    bool onDeck = root.CompareTag("Player");
                    if (!onDeck)
                    {
                        Vector3 probe = root.transform.position;
                        if (TryBounds(root, out var bounds))
                        {
                            // The ocean, sky and star field are far larger than the ship: they stay put.
                            if (bounds.size.x > ship.size.x * 3f + 6f || bounds.size.z > ship.size.z * 2f + 6f) continue;
                            probe = bounds.center;
                        }
                        onDeck = zone.Contains(probe);
                    }
                    if (!onDeck) continue;
                    rig.items.Add((root.transform, root.transform.position, root.transform.rotation));
                }

                foreach (var (item, _, _) in rig.items)
                {
                    // Nothing on deck needs collision while she sails; moving static mesh colliders is costly.
                    foreach (var collider in item.GetComponentsInChildren<Collider>())
                        if (collider.enabled) { collider.enabled = false; rig.colliders.Add(collider); }
                    // These write world positions every frame and would pin people to the old spot.
                    foreach (var behaviour in item.GetComponentsInChildren<Behaviour>())
                        if (behaviour.enabled && (behaviour is AuroraCrewRoutine || behaviour is CelestialClockPlayerController))
                        { behaviour.enabled = false; rig.behaviours.Add(behaviour); }
                    item.SetParent(rig.Root, true);
                }
                return rig;
            }

            private static bool TryBounds(GameObject root, out Bounds bounds)
            {
                bounds = new Bounds();
                bool any = false;
                foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled || renderer is ParticleSystemRenderer) continue;
                    if (!any) { bounds = renderer.bounds; any = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
                foreach (var collider in root.GetComponentsInChildren<Collider>())
                {
                    if (!collider.enabled) continue;
                    if (!any) { bounds = collider.bounds; any = true; }
                    else bounds.Encapsulate(collider.bounds);
                }
                return any;
            }

            /// <summary>Slides the ship forward and adds a gentle sea pitch/roll (scaled by <paramref name="swell"/>).</summary>
            public void Pose(float forward, float clock, float swell)
            {
                if (restored || Root == null) return;
                Root.SetPositionAndRotation(new Vector3(0f, Mathf.Sin(clock * 1.1f) * .08f * swell, forward),
                    Quaternion.Euler(Mathf.Sin(clock * .9f) * .6f * swell, 0f, Mathf.Sin(clock * .7f + 1f) * .8f * swell));
            }

            public void Restore()
            {
                if (restored) return;
                restored = true;
                if (Root != null) Root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var (item, position, rotation) in items)
                {
                    if (item == null) continue;
                    item.SetParent(null, true);
                    item.SetPositionAndRotation(position, rotation);
                }
                foreach (var collider in colliders)
                    if (collider != null) collider.enabled = true;
                foreach (var behaviour in behaviours)
                    if (behaviour != null) behaviour.enabled = true;
                Physics.SyncTransforms();
                if (Root != null) UnityEngine.Object.Destroy(Root.gameObject);
            }
        }
    }

    /// <summary>
    /// Marks sky/backdrop objects that never sail with the ship. With <see cref="FollowCamera"/>
    /// set, keeps the object centred on the active camera (sky dome, sun disc).
    /// </summary>
    public sealed class ShipBackdrop : MonoBehaviour
    {
        public bool FollowCamera;
        public Vector3 Offset;

        private void LateUpdate()
        {
            if (!FollowCamera) return;
            var camera = Camera.main;
            if (camera != null) transform.position = camera.transform.position + Offset;
        }
    }
}
