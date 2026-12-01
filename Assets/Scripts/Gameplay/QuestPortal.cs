using System;
using System.Collections.Generic;
using UnityEngine;

namespace ImagineQuest.Gameplay
{
    /// <summary>
    /// A procedural 3D portal used across quests: hidden doorways in the escape room, teaching and
    /// practice portals, return portals and the giant ship portal.
    ///
    /// It is built as real geometry so it reads as an object in the world, not a flat picture:
    /// a weathered stone ring with rune stones and a keystone, an emissive energy rim, a swirling
    /// tunnel that recedes away from whoever is looking at it, camera-facing volumetric glow,
    /// mist and sparks that fly into the tunnel, orbiting stone fragments, and (on the ground)
    /// plinths with a glow pooled on the floor.
    ///
    /// Lifecycle: Dormant (the stone ring stands dark with faintly glowing runes: a hidden doorway)
    /// → Opening (runes ignite one by one, then the membrane grows with an overshoot) → Open →
    /// Closing → Closed (ring stays, membrane gone). <see cref="Hide"/> removes everything.
    /// The portal face lies in its local XY plane; it can be entered from either side.
    /// </summary>
    public sealed class QuestPortal : MonoBehaviour
    {
        public enum PortalState { Dormant, Opening, Open, Closing, Closed }

        public static readonly Color Teal = new Color(.25f, .95f, .85f);
        public static readonly Color Violet = new Color(.62f, .38f, 1f);
        public static readonly Color Gold = new Color(1f, .78f, .32f);
        public static readonly Color Emerald = new Color(.25f, 1f, .45f);
        public static readonly Color Azure = new Color(.3f, .62f, 1f);

        private const float DormantMembrane = .06f;
        private const int RuneCount = 8;
        private const int TunnelRings = 14, TunnelSegments = 40;

        public PortalState State { get; private set; } = PortalState.Dormant;
        public float Radius { get; private set; }
        public bool IsOpen => State == PortalState.Open;
        /// <summary>0 (closed) .. 1 (fully open); includes the opening overshoot.</summary>
        public float Openness => membrane == null ? 0 : membrane.localScale.x;

        public event Action Opened, Closed;

        private Transform frame, membrane, tunnel, halo, core, mist;
        private Transform[] spinners;
        private float[] spinSpeeds;
        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private Material swirlA, swirlB, coreMaterial, haloMaterial, tunnelMaterial, capMaterial, rimMaterial, floorGlowMaterial;
        private Material[] runeMaterials;
        private Transform[] fragments;
        private Vector3[] fragmentSpin;
        private Mesh tunnelMesh;
        private Vector2[] tunnelUv;
        private Light glow;
        private ParticleSystem sparks;
        private AudioSource hum, oneShots;
        private Color primary, secondary;
        private float stateTime, stateDuration, from, to;
        private float emitBudget;
        private float humVolume = .35f;
        private float frameScale = 1f;
        private bool hidden;
        // How far the tunnel may recede on each side before it would vanish into a wall (fraction of full depth).
        private float tunnelDepthFront = 1f, tunnelDepthBack = 1f;
        private Camera viewer;

        /// <summary>
        /// Creates a portal at <paramref name="position"/> whose face points along <paramref name="facing"/>'s forward.
        /// </summary>
        public static QuestPortal Create(string name, Transform parent, Vector3 position, Quaternion facing, float radius,
            Color primary, Color secondary, bool startOpen = false)
        {
            var root = new GameObject(name);
            if (parent != null) root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(position, facing);
            var portal = root.AddComponent<QuestPortal>();
            portal.Build(radius, primary, secondary);
            if (startOpen) portal.SnapOpen();
            else portal.SetDormant();
            return portal;
        }

        /// <summary>The stone doorway stands dark with faint runes: a hidden portal waiting to be woken.</summary>
        public void SetDormant()
        {
            gameObject.SetActive(true);
            hidden = false;
            State = PortalState.Dormant;
            membrane.localScale = Vector3.one * DormantMembrane;
            if (hum != null) hum.volume = humVolume * .12f;
        }

        /// <summary>Removes the portal and its stone ring from view (it can still be opened later).</summary>
        public void Hide()
        {
            hidden = true;
            State = PortalState.Closed;
            membrane.localScale = Vector3.zero;
            frameScale = 0;
            frame.localScale = Vector3.zero;
            if (hum != null) hum.volume = 0;
        }

        /// <summary>Activate: the runes ignite one after another, then the membrane grows open.</summary>
        public void Open(float duration = 1.6f)
        {
            if (State == PortalState.Open || State == PortalState.Opening) return;
            gameObject.SetActive(true);
            hidden = false;
            Begin(PortalState.Opening, duration, Mathf.Max(membrane.localScale.x, .02f), 1f);
            ProceduralSfx.Play(oneShots, Sfx.PortalOpen, 1.2f);
        }

        public void SnapOpen()
        {
            hidden = false;
            frameScale = 1;
            frame.localScale = Vector3.one;
            State = PortalState.Open;
            membrane.localScale = Vector3.one;
            if (hum != null) hum.volume = humVolume;
        }

        public void Close(float duration = .8f)
        {
            if (State == PortalState.Closed || State == PortalState.Closing) return;
            Begin(PortalState.Closing, duration, membrane.localScale.x, 0f);
        }

        /// <summary>Recolour (e.g. gold once a portal's challenge is completed).</summary>
        public void SetColors(Color newPrimary, Color newSecondary)
        {
            primary = newPrimary;
            secondary = newSecondary;
            ApplyColors();
        }

        /// <summary>Hum loudness at full size (the giant ship portal can be louder).</summary>
        public void SetHumVolume(float volume, float maxDistanceInRadii = 8f)
        {
            humVolume = volume;
            if (hum == null) return;
            hum.maxDistance = Radius * maxDistanceInRadii;
            hum.volume = humVolume * Mathf.Clamp01(membrane.localScale.x);
        }

        /// <summary>True when <paramref name="worldPoint"/> is passing through the open portal face.</summary>
        public bool Contains(Vector3 worldPoint, float depth = .6f)
        {
            if (State != PortalState.Open) return false;
            var local = transform.InverseTransformPoint(worldPoint);
            float radial = new Vector2(local.x, local.y).magnitude;
            return Mathf.Abs(local.z) < depth && radial < Radius * .85f;
        }

        /// <summary>Like <see cref="Contains"/> but for a walking player's root (feet) position.</summary>
        public bool ContainsWalker(Vector3 feet, float bodyHeight = 1.6f, float depth = .6f)
        {
            return Contains(feet + Vector3.up * Mathf.Min(bodyHeight * .55f, Radius * .8f), depth);
        }

        public void PlayEnterSound() => ProceduralSfx.Play(oneShots, Sfx.PortalEnter, 1.1f);

        private void Begin(PortalState state, float duration, float start, float end)
        {
            State = state;
            stateTime = 0;
            stateDuration = Mathf.Max(.05f, duration);
            from = start;
            to = end;
        }

        // ------------------------------------------------------------------ construction

        private void Build(float radius, Color primaryColor, Color secondaryColor)
        {
            Radius = radius;
            primary = primaryColor;
            secondary = secondaryColor;

            frame = new GameObject("Portal frame").transform;
            frame.SetParent(transform, false);
            BuildFrame();
            BuildGroundAnchor();

            membrane = new GameObject("Portal membrane").transform;
            membrane.SetParent(transform, false);
            BuildTunnel();
            swirlA = Layer("Swirl outer", PortalTextures.Swirl, .97f, .01f, 4, out var a);
            swirlB = Layer("Swirl inner", PortalTextures.Swirl, .74f, .02f, 5, out var b);
            b.localRotation = Quaternion.Euler(0, 0, 60);
            spinners = new[] { a, b };
            spinSpeeds = new[] { 34f, -63f };

            // Camera-facing glows give the energy volume from every angle.
            haloMaterial = Billboard("Halo", PortalTextures.Glow, 2.1f, 1, out halo);
            coreMaterial = Billboard("Core glow", PortalTextures.Glow, .85f, 7, out core);
            Billboard("Mist", PortalTextures.Glow, 1.35f, 6, out mist).color = Color.clear;

            var lightObject = new GameObject("Portal light");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.localPosition = Vector3.zero;
            glow = lightObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = radius * 4f;
            glow.shadows = LightShadows.None;

            BuildSparks();
            BuildAudio();
            ApplyColors();
        }

        private void BuildFrame()
        {
            var stone = LitMaterial(new Color(.36f, .34f, .32f), .12f, PortalTextures.StoneNoise);
            var darkStone = LitMaterial(new Color(.24f, .23f, .22f), .1f, PortalTextures.StoneNoise);
            rimMaterial = LitMaterial(Color.black, .6f, null);
            rimMaterial.EnableKeyword("_EMISSION");

            float ringRadius = Radius * 1.05f, thickness = Radius * .09f;
            MeshPart("Stone ring", Torus(ringRadius, thickness, 56, 10), stone, frame);
            MeshPart("Energy rim", Torus(Radius * .985f, Radius * .022f, 56, 6), rimMaterial, frame);

            // Rune stones set into the ring, each with a glowing rune on both faces.
            runeMaterials = new Material[RuneCount];
            for (int i = 0; i < RuneCount; i++)
            {
                float angle = (90f + i * 360f / RuneCount) * Mathf.Deg2Rad;
                var outward = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                bool keystone = i == 0;
                var block = Cube(keystone ? "Keystone" : "Rune stone", frame, darkStone);
                block.localPosition = outward * (ringRadius + thickness * .35f);
                block.localRotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg - 90f);
                block.localScale = new Vector3(Radius * (keystone ? .26f : .19f), Radius * (keystone ? .3f : .2f), Radius * (keystone ? .3f : .25f));
                var rune = LitMaterial(new Color(.2f, .19f, .18f), .3f, PortalTextures.StoneNoise);
                rune.EnableKeyword("_EMISSION");
                // Only the carved glyph glows.
                rune.SetTexture("_EmissionMap", PortalTextures.Rune);
                runeMaterials[i] = rune;
                foreach (float side in new[] { -1f, 1f })
                {
                    var glyph = Cube("Rune", block, rune);
                    glyph.localPosition = new Vector3(0, .05f, side * .505f);
                    glyph.localScale = new Vector3(.62f, .62f, .02f);
                }
            }

            // Fragments of the ring drift around it, held by the portal's pull.
            fragments = new Transform[Mathf.Clamp(Mathf.RoundToInt(5 + Radius), 6, 10)];
            fragmentSpin = new Vector3[fragments.Length];
            var random = new System.Random(Mathf.RoundToInt(Radius * 1000));
            for (int i = 0; i < fragments.Length; i++)
            {
                var piece = Cube("Floating fragment", frame, stone);
                float size = Radius * (.05f + (float)random.NextDouble() * .06f);
                piece.localScale = new Vector3(size * 1.4f, size, size * 1.1f);
                piece.localRotation = UnityEngine.Random.rotation;
                fragments[i] = piece;
                fragmentSpin[i] = new Vector3((float)random.NextDouble() * 60 - 30, (float)random.NextDouble() * 60 - 30, 0);
            }
        }

        private void BuildGroundAnchor()
        {
            // Standing portals get plinths and a pool of light on the floor; floating ones (the sea) don't.
            var bottom = transform.position - transform.up * Radius * 1.05f;
            if (!Physics.Raycast(bottom + Vector3.up * .3f, Vector3.down, out var hit, .3f + Radius * .6f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return;
            var stone = LitMaterial(new Color(.3f, .29f, .27f), .1f, PortalTextures.StoneNoise);
            foreach (float side in new[] { -1f, 1f })
            {
                var plinth = Cube("Plinth", frame, stone);
                var world = transform.position + transform.right * side * Radius * .78f;
                world.y = hit.point.y + Radius * .14f;
                plinth.position = world;
                plinth.rotation = transform.rotation * Quaternion.Euler(0, 0, side * -12f);
                plinth.localScale = new Vector3(Radius * .34f, Radius * .3f, Radius * .4f);
            }
            var pool = GameObject.CreatePrimitive(PrimitiveType.Quad);
            pool.name = "Floor glow";
            Destroy(pool.GetComponent<Collider>());
            pool.transform.SetParent(frame, true);
            pool.transform.position = hit.point + Vector3.up * .015f;
            pool.transform.rotation = Quaternion.LookRotation(Vector3.down, transform.forward);
            pool.transform.localScale = new Vector3(Radius * 3.2f, Radius * 2.2f, 1);
            floorGlowMaterial = UnlitMaterial(PortalTextures.Glow, 3095);
            Quiet(pool.GetComponent<Renderer>()).sharedMaterial = floorGlowMaterial;
        }

        private void BuildTunnel()
        {
            // A funnel of streaking energy behind the membrane; LateUpdate flips it away from the viewer.
            tunnelMesh = new Mesh { name = "Portal tunnel" };
            ownedMeshes.Add(tunnelMesh);
            int columns = TunnelSegments + 1;
            var vertices = new Vector3[(TunnelRings + 1) * columns];
            var colors = new Color[vertices.Length];
            tunnelUv = new Vector2[vertices.Length];
            var triangles = new List<int>(TunnelRings * TunnelSegments * 6);
            for (int ring = 0; ring <= TunnelRings; ring++)
            {
                float t = ring / (float)TunnelRings;
                float r = Mathf.Lerp(.96f, .07f, Mathf.Pow(t, .65f));
                float z = t * 1.7f;
                // Fade in from the membrane edge, brighten toward the far end.
                float alpha = Mathf.SmoothStep(0, 1, t / .18f) * Mathf.Lerp(.85f, 1f, t);
                var tint = Color.Lerp(new Color(.55f, .55f, .6f), Color.white, t * t);
                for (int s = 0; s <= TunnelSegments; s++)
                {
                    float angle = s / (float)TunnelSegments * Mathf.PI * 2;
                    int index = ring * columns + s;
                    vertices[index] = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, z);
                    colors[index] = new Color(tint.r, tint.g, tint.b, alpha);
                }
            }
            for (int ring = 0; ring < TunnelRings; ring++)
                for (int s = 0; s < TunnelSegments; s++)
                {
                    int a = ring * columns + s, b = a + 1, c = a + columns, d = c + 1;
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
            tunnelMesh.vertices = vertices;
            tunnelMesh.colors = colors;
            UpdateTunnelUv(0);
            tunnelMesh.SetTriangles(triangles, 0);
            tunnelMesh.RecalculateBounds();
            tunnelMesh.MarkDynamic();

            var go = new GameObject("Portal tunnel", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(membrane, false);
            go.transform.localScale = Vector3.one * Radius;
            go.GetComponent<MeshFilter>().sharedMesh = tunnelMesh;
            tunnelMaterial = UnlitMaterial(PortalTextures.Streaks, 3100);
            Quiet(go.GetComponent<MeshRenderer>()).sharedMaterial = tunnelMaterial;
            tunnel = go.transform;
            tunnelDepthFront = FreeDepth(transform.forward);
            tunnelDepthBack = FreeDepth(-transform.forward);

            // Bright light at the end of the tunnel.
            var cap = GameObject.CreatePrimitive(PrimitiveType.Quad);
            cap.name = "Tunnel end";
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(tunnel, false);
            cap.transform.localPosition = new Vector3(0, 0, 1.7f);
            cap.transform.localScale = Vector3.one * .45f;
            capMaterial = UnlitMaterial(PortalTextures.Glow, 3101);
            Quiet(cap.GetComponent<Renderer>()).sharedMaterial = capMaterial;
        }

        private float FreeDepth(Vector3 direction)
        {
            const float fullDepth = 1.7f;
            if (!Physics.Raycast(transform.position, direction, out var hit, Radius * fullDepth,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return 1f;
            return Mathf.Clamp((hit.distance - .08f) / (Radius * fullDepth), .12f, 1f);
        }

        private void UpdateTunnelUv(float time)
        {
            int columns = TunnelSegments + 1;
            for (int ring = 0; ring <= TunnelRings; ring++)
            {
                float t = ring / (float)TunnelRings;
                // Streaks rush down the tunnel and twist more the deeper they go.
                float v = t * 1.6f - time * .9f;
                float twist = t * 1.2f + time * .12f;
                for (int s = 0; s <= TunnelSegments; s++)
                    tunnelUv[ring * columns + s] = new Vector2(s / (float)TunnelSegments * 3f + twist, v);
            }
            tunnelMesh.uv = tunnelUv;
        }

        private Material Layer(string label, Texture2D texture, float scale, float depth, int order, out Transform layer)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = label;
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(membrane, false);
            quad.transform.localPosition = new Vector3(0, 0, -depth);
            quad.transform.localScale = Vector3.one * (Radius * 2f * scale);
            var material = UnlitMaterial(texture, 3100 + order);
            Quiet(quad.GetComponent<Renderer>()).sharedMaterial = material;
            layer = quad.transform;
            return material;
        }

        private Material Billboard(string label, Texture2D texture, float scale, int order, out Transform billboard)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = label;
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(membrane, false);
            quad.transform.localScale = Vector3.one * (Radius * 2f * scale);
            var material = UnlitMaterial(texture, 3100 + order);
            Quiet(quad.GetComponent<Renderer>()).sharedMaterial = material;
            billboard = quad.transform;
            return material;
        }

        private void BuildSparks()
        {
            var sparkObject = new GameObject("Portal sparks");
            sparkObject.transform.SetParent(transform, false);
            sparks = sparkObject.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 600;
            main.startSpeed = 0;
            var emission = sparks.emission;
            emission.enabled = false; // emitted by hand so they spiral in the portal's space
            var shape = sparks.shape;
            shape.enabled = false;
            var size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0));
            var renderer = sparkObject.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = UnlitMaterial(PortalTextures.Dot, 3110);
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            sparks.Play();
        }

        private void BuildAudio()
        {
            oneShots = gameObject.AddComponent<AudioSource>();
            oneShots.spatialBlend = .85f;
            oneShots.minDistance = Radius * 1.5f;
            oneShots.maxDistance = Radius * 25f;
            oneShots.playOnAwake = false;
            hum = gameObject.AddComponent<AudioSource>();
            hum.clip = ProceduralSfx.Clip(Sfx.PortalHum);
            hum.loop = true;
            hum.spatialBlend = 1f;
            hum.rolloffMode = AudioRolloffMode.Linear;
            hum.minDistance = Radius;
            hum.maxDistance = Radius * 8f;
            hum.volume = 0;
            hum.playOnAwake = false;
            hum.Play();
        }

        private void ApplyColors()
        {
            if (swirlA == null) return;
            swirlA.color = new Color(primary.r, primary.g, primary.b, .62f);
            swirlB.color = new Color(secondary.r, secondary.g, secondary.b, .5f);
            coreMaterial.color = Color.Lerp(primary, Color.white, .6f) * new Color(1, 1, 1, .55f);
            haloMaterial.color = new Color(primary.r, primary.g, primary.b, .22f);
            tunnelMaterial.color = Color.Lerp(primary, secondary, .4f);
            capMaterial.color = Color.Lerp(secondary, Color.white, .7f);
            if (floorGlowMaterial != null) floorGlowMaterial.color = new Color(primary.r, primary.g, primary.b, .45f);
            if (glow != null) glow.color = Color.Lerp(primary, secondary, .35f);
        }

        // ------------------------------------------------------------------ animation

        private void Update()
        {
            float dt = Time.deltaTime, time = Time.time;
            float progress = 1f;
            if (State == PortalState.Opening || State == PortalState.Closing)
            {
                stateTime += dt;
                progress = Mathf.Clamp01(stateTime / stateDuration);
                float value;
                if (State == PortalState.Opening)
                {
                    // Runes ignite during the first third, then the membrane bursts open.
                    float grow = Mathf.InverseLerp(.32f, 1f, progress);
                    value = Mathf.LerpUnclamped(from, to, EaseOutBack(grow));
                }
                else value = Mathf.Lerp(from, to, progress * progress);
                membrane.localScale = Vector3.one * Mathf.Max(0, value);
                if (progress >= 1)
                {
                    State = State == PortalState.Opening ? PortalState.Open : PortalState.Closed;
                    membrane.localScale = Vector3.one * to;
                    if (State == PortalState.Open) Opened?.Invoke();
                    else Closed?.Invoke();
                }
            }

            // The stone ring rises into place when a hidden portal is first revealed.
            float targetFrame = hidden ? 0f : 1f;
            if (!Mathf.Approximately(frameScale, targetFrame))
            {
                frameScale = Mathf.MoveTowards(frameScale, targetFrame, dt * 2.5f);
                frame.localScale = Vector3.one * EaseOutBack(frameScale);
            }

            float open = Mathf.Clamp01(membrane.localScale.x);
            for (int i = 0; i < spinners.Length; i++)
                spinners[i].Rotate(0, 0, spinSpeeds[i] * dt, Space.Self);
            tunnel.Rotate(0, 0, -22f * dt, Space.Self);
            UpdateTunnelUv(time);

            float pulse = 1 + Mathf.Sin(time * 3.1f) * .04f;
            spinners[0].localScale = Vector3.one * (Radius * 2f * .97f * pulse);

            if (State == PortalState.Dormant)
            {
                // A hidden doorway: the membrane is a faint flicker that glints now and then.
                float glint = Mathf.Pow(Mathf.Max(0, Mathf.Sin(time * 1.3f)), 12);
                membrane.localScale = Vector3.one * DormantMembrane * (1 + glint * 2f);
                glow.intensity = .35f + glint * 1.6f;
            }
            else glow.intensity = open * (2.4f + Mathf.Sin(time * 4f) * .45f);
            glow.enabled = !hidden && frameScale > .01f;
            if (hum != null && State != PortalState.Dormant) hum.volume = humVolume * open;

            UpdateRunes(time, progress, open);
            UpdateFragments(dt, time, open);
            EmitSparks(dt, open);
        }

        private void LateUpdate()
        {
            if (viewer == null || !viewer.isActiveAndEnabled) viewer = Camera.main;
            if (viewer == null) return;
            var eye = viewer.transform.position;
            // The tunnel always recedes away from the viewer, so the portal has depth from both sides.
            float side = transform.InverseTransformPoint(eye).z;
            // Shallower where a wall stands close behind the portal, so the tunnel never sinks into it.
            tunnel.localScale = new Vector3(Radius, Radius, Radius * (side > 0 ? -tunnelDepthBack : tunnelDepthFront));
            // Glows always face the camera so the energy looks volumetric, never paper-thin.
            var facing = Quaternion.LookRotation(halo.position - eye, viewer.transform.up);
            halo.rotation = facing;
            core.rotation = facing;
            mist.rotation = facing;
            core.position = transform.position + (eye - transform.position).normalized * Radius * .05f;
        }

        private void UpdateRunes(float time, float progress, float open)
        {
            for (int i = 0; i < runeMaterials.Length; i++)
            {
                float lit;
                if (State == PortalState.Opening)
                    lit = Mathf.Clamp01((progress - i * .035f) / .12f); // one after another around the ring
                else if (State == PortalState.Dormant) lit = .12f + .08f * Mathf.Sin(time * 1.6f + i);
                else lit = Mathf.Max(open, .15f);
                float flicker = 1 + Mathf.Sin(time * 5f + i * 1.7f) * .08f;
                runeMaterials[i].SetColor("_EmissionColor", Color.Lerp(primary, secondary, i / (float)RuneCount) * (2.2f * lit * flicker));
            }
            rimMaterial.SetColor("_EmissionColor", primary * (State == PortalState.Dormant ? .25f : .4f + 2.4f * open));
        }

        private void UpdateFragments(float dt, float time, float open)
        {
            float orbit = Radius * 1.38f;
            for (int i = 0; i < fragments.Length; i++)
            {
                float phase = i / (float)fragments.Length * Mathf.PI * 2 + time * (.18f + .12f * open);
                float wobble = Mathf.Sin(time * .9f + i * 2.1f);
                fragments[i].localPosition = new Vector3(Mathf.Cos(phase) * (orbit + wobble * Radius * .06f),
                    Mathf.Sin(phase) * (orbit + wobble * Radius * .06f), Mathf.Sin(time * .7f + i) * Radius * .18f);
                fragments[i].Rotate(fragmentSpin[i] * dt, Space.Self);
            }
        }

        private void EmitSparks(float dt, float open)
        {
            if (sparks == null || hidden) return;
            float rate = State == PortalState.Dormant ? 5f : 55f + 35f * open;
            float toward = viewer == null ? 1f : Mathf.Sign(transform.InverseTransformPoint(viewer.transform.position).z);
            emitBudget += rate * dt;
            var emit = new ParticleSystem.EmitParams();
            while (emitBudget >= 1)
            {
                emitBudget -= 1;
                float angle = UnityEngine.Random.value * Mathf.PI * 2;
                var outward = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                var tangent = new Vector3(-outward.y, outward.x, 0);
                bool mistPuff = State != PortalState.Dormant && UnityEngine.Random.value < .18f;
                if (mistPuff)
                {
                    // Soft mist spills out of the face toward the viewer.
                    emit.position = outward * Radius * open * UnityEngine.Random.Range(0f, .7f);
                    emit.velocity = (outward * .15f + Vector3.forward * toward * .35f) * Radius;
                    emit.startLifetime = UnityEngine.Random.Range(1.2f, 1.8f);
                    emit.startSize = Radius * UnityEngine.Random.Range(.25f, .45f);
                    var tint = Color.Lerp(primary, Color.white, .5f);
                    emit.startColor = new Color(tint.r, tint.g, tint.b, .18f);
                }
                else
                {
                    // Sparks spiral in from the rim and are pulled down the tunnel, away from the viewer.
                    float scale = State == PortalState.Dormant ? DormantMembrane * 3f : Mathf.Max(open, .2f);
                    emit.position = outward * Radius * scale * UnityEngine.Random.Range(.95f, 1.18f);
                    emit.velocity = (-outward * UnityEngine.Random.Range(.5f, .85f) + tangent * UnityEngine.Random.Range(.55f, 1f)
                                     - Vector3.forward * toward * UnityEngine.Random.Range(.2f, .6f)) * Radius * scale;
                    emit.startLifetime = UnityEngine.Random.Range(.7f, 1.1f);
                    emit.startSize = Radius * UnityEngine.Random.Range(.03f, .07f);
                    emit.startColor = Color.Lerp(Color.Lerp(primary, secondary, UnityEngine.Random.value), Color.white, .35f);
                }
                sparks.Emit(emit, 1);
            }
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2);
        }

        // ------------------------------------------------------------------ helpers

        private Material UnlitMaterial(Texture2D texture, int queue)
        {
            var material = new Material(PortalTextures.Shader) { mainTexture = texture, renderQueue = queue };
            ownedMaterials.Add(material);
            return material;
        }

        private Material LitMaterial(Color color, float smoothness, Texture2D texture)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { color = color };
            if (texture != null) material.mainTexture = texture;
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Glossiness", smoothness);
            ownedMaterials.Add(material);
            return material;
        }

        private static Renderer Quiet(Renderer renderer)
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private Transform Cube(string label, Transform parent, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = label;
            Destroy(cube.GetComponent<Collider>());
            cube.transform.SetParent(parent, false);
            cube.GetComponent<Renderer>().sharedMaterial = material;
            return cube.transform;
        }

        private void MeshPart(string label, Mesh mesh, Material material, Transform parent)
        {
            ownedMeshes.Add(mesh);
            var go = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static Mesh Torus(float major, float minor, int segments, int sides)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments * Mathf.PI * 2;
                var centre = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0) * major;
                var radial = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0);
                for (int j = 0; j <= sides; j++)
                {
                    float v = j / (float)sides * Mathf.PI * 2;
                    var normal = radial * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v);
                    vertices.Add(centre + normal * minor);
                    normals.Add(normal);
                    uv.Add(new Vector2(i / (float)segments * 8f, j / (float)sides));
                }
            }
            int stride = sides + 1;
            for (int i = 0; i < segments; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * stride + j, b = a + stride, c = a + 1, d = b + 1;
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(c); triangles.Add(d); triangles.Add(b);
                }
            var mesh = new Mesh { name = "Portal torus" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            foreach (var material in ownedMaterials) if (material != null) Destroy(material);
            foreach (var mesh in ownedMeshes) if (mesh != null) Destroy(mesh);
        }
    }

    /// <summary>Generated textures shared by every portal and the portal transition.</summary>
    public static class PortalTextures
    {
        private static Texture2D swirl, ring, glow, disc, dot, streaks, stoneNoise, rune;
        private static Shader shader;

        /// <summary>Alpha-blended, unlit, double-sided, tinted by vertex colour; always included in builds.</summary>
        public static Shader Shader => shader != null ? shader : shader = Shader.Find("Sprites/Default");

        public static Texture2D Swirl => swirl != null ? swirl : swirl = Make("Portal swirl", 256, (r, a) =>
        {
            if (r >= 1) return 0;
            float arms = .5f + .5f * Mathf.Sin(a * 3f + r * 11f);
            float fine = .5f + .5f * Mathf.Sin(a * 7f - r * 23f);
            float edge = Mathf.SmoothStep(1f, .78f, r);
            return edge * (.2f + .6f * Mathf.Pow(arms, 2.2f) + .2f * fine) * Mathf.SmoothStep(0f, .25f, r);
        });

        public static Texture2D Ring => ring != null ? ring : ring = Make("Portal ring", 256, (r, a) =>
        {
            float d = (r - .9f) / .045f;
            float wide = (r - .9f) / .14f;
            return Mathf.Clamp01(Mathf.Exp(-d * d) + .45f * Mathf.Exp(-wide * wide));
        });

        public static Texture2D Glow => glow != null ? glow : glow = Make("Portal glow", 128, (r, a) =>
            r >= 1 ? 0 : Mathf.Pow(1 - r, 2.2f));

        public static Texture2D Disc => disc != null ? disc : disc = Make("Portal disc", 128, (r, a) =>
            Mathf.SmoothStep(1f, .9f, r));

        public static Texture2D Dot => dot != null ? dot : dot = Make("Portal dot", 32, (r, a) =>
            r >= 1 ? 0 : Mathf.Pow(1 - r, 1.6f));

        /// <summary>Tileable energy streaks for the tunnel walls (wraps in both directions).</summary>
        public static Texture2D Streaks
        {
            get
            {
                if (streaks != null) return streaks;
                const int size = 128;
                streaks = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Portal streaks", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = x / (float)size * Mathf.PI * 2, v = y / (float)size * Mathf.PI * 2;
                        // Whole-period sines so the texture tiles seamlessly.
                        float band = .5f + .5f * Mathf.Sin(u * 5 + Mathf.Sin(v * 2) * 1.5f);
                        float fine = .5f + .5f * Mathf.Sin(u * 13 + v * 3);
                        float pulse = .5f + .5f * Mathf.Sin(v * 4 + u * 2);
                        float alpha = Mathf.Clamp01(.18f + .55f * Mathf.Pow(band, 3) + .2f * fine * pulse);
                        byte shade = (byte)(180 + 75 * band);
                        pixels[y * size + x] = new Color32(shade, shade, 255, (byte)(alpha * 255));
                    }
                streaks.SetPixels32(pixels);
                streaks.Apply(false, true);
                return streaks;
            }
        }

        /// <summary>Grainy, mottled stone for the frame (tiles).</summary>
        public static Texture2D StoneNoise
        {
            get
            {
                if (stoneNoise != null) return stoneNoise;
                const int size = 128;
                stoneNoise = new Texture2D(size, size, TextureFormat.RGBA32, true)
                {
                    name = "Portal stone", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
                };
                var pixels = new Color32[size * size];
                var random = new System.Random(7);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float n = Mathf.PerlinNoise(x * .06f, y * .06f) * .55f + Mathf.PerlinNoise(x * .21f + 40, y * .21f) * .3f +
                                  (float)random.NextDouble() * .15f;
                        float crack = Mathf.Abs(Mathf.PerlinNoise(x * .045f + 90, y * .045f) - .5f) < .018f ? .55f : 1f;
                        byte shade = (byte)(Mathf.Clamp01(.55f + n * .6f) * crack * 255);
                        pixels[y * size + x] = new Color32(shade, shade, (byte)(shade * .96f), 255);
                    }
                stoneNoise.SetPixels32(pixels);
                stoneNoise.Apply(true, true);
                return stoneNoise;
            }
        }

        /// <summary>A carved glyph (white strokes on black) used as the rune stones' emission pattern.</summary>
        public static Texture2D Rune => rune != null ? rune : rune = Make("Portal rune", 64, (r, a) =>
        {
            // A circle with a vertical stroke and two chevrons, like a simple carved sigil.
            float circle = Mathf.Abs(r - .72f) < .07f ? 1 : 0;
            float stroke = Mathf.Abs(Mathf.Cos(a)) * r < .06f && r < .72f ? 1 : 0;
            float chevron = Mathf.Abs(Mathf.Abs(Mathf.Sin(a) * r) - (.42f - Mathf.Abs(Mathf.Cos(a) * r) * .6f)) < .05f && r < .6f ? 1 : 0;
            return Mathf.Max(circle, Mathf.Max(stroke, chevron));
        }, opaqueBlack: true);

        private static Texture2D Make(string name, int size, Func<float, float, float> alpha, bool opaqueBlack = false)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size * 2 - 1, v = (y + .5f) / size * 2 - 1;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Atan2(v, u);
                    float value = Mathf.Clamp01(alpha(r, a));
                    pixels[y * size + x] = opaqueBlack
                        ? new Color32((byte)(value * 255), (byte)(value * 255), (byte)(value * 255), 255)
                        : new Color32(255, 255, 255, (byte)(value * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
