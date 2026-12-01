using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ImagineQuest.Gameplay
{
    // Driven by the workshop so enemies, attack timing and input all pause with its menus.
    internal sealed class WorkshopRaidCombat : IHeldWeapon
    {
        public const int MaxHealth = 100;
        // A swing lasts SwingDuration; its strike resolves once StrikeTime of it remains.
        internal const float SwingDuration = .55f, StrikeTime = .31f;
        private const float StrikeReach = 2.05f, RecoveryTime = .52f;
        private const float StrikeRadius = .18f;
        private const float ArcaneRadius = 4.5f, WardenScale = 1.6f, FloaterLife = .8f;
        private const string WardenTitle = "Crypt Warden";
        // Forged quality 0..3: dagger, short sword, longsword, gem greatsword. The hilt keeps one
        // size so it always fits the fist; only the blade (metres from guard to tip) grows.
        private static readonly float[] TierBlade = { .36f, .55f, .72f, .88f };
        private static readonly float[] TierWidth = { .78f, .9f, 1.04f, 1.3f };
        private static readonly float[] TierGuard = { .62f, .85f, 1.1f, 1.45f };
        private static readonly string[] TierNames = { "Forged dagger", "Forged short sword", "Forged longsword", "Jewelled greatsword" };
        public int Health { get; private set; } = MaxHealth;
        public int Wave { get; private set; }
        public int Remaining => enemies.Count;
        public void RecoverHealth(int amount) => Health = Mathf.Min(MaxHealth, Health + Mathf.Max(0, amount));
        private readonly Transform player, camera;
        private readonly WorkshopRaidEffects effects;
        private readonly GameObject authoredSword;
        private readonly Func<int, bool> waveReady;
        private readonly Material glove, runnerCloth, runnerEyes;
        private readonly Material bone, dark, leather, steel, brass, cloth, eyes, flare;
        private readonly Material[] blades;
        private readonly Material gilt, ruby, sapphire, fullerGlow, wardenBone, wardenCloth, wardenEyes;
        private readonly List<Floater> floaters = new List<Floater>();
        private Raider warden;
        private Camera viewCamera;
        private float swordReach = 1.10f, swordTipX, invulnerable, damageScale = 1;
        private readonly Mesh bladeMesh;
        private readonly Mesh gauntletMesh;
        private readonly List<Raider> enemies = new List<Raider>();
        private readonly Dictionary<Collider, Raider> targets = new Dictionary<Collider, Raider>();
        private readonly RaycastHit[] strikeHits = new RaycastHit[32];
        private readonly List<GameObject> debris = new List<GameObject>();
        private readonly Dictionary<int, Mesh> stretchedBlades = new Dictionary<int, Mesh>();
        private HiltShape hilt;
        private Transform sword, weaponHand;
        private TrailRenderer trail;
        private PlayerCameraRig rig;
        private int damage, swingStyle;
        private float swing, poseTimer, nextWave, age, guardBlend, hitPause, recoil, strideTime, stridePace, airBlend, gauntletTwist;
        private Vector3 previousPosition;
        private bool strikePending, ended, reverseSwing;

        // ---- First-person sword poses (head space: x right, y up, z forward; metres at a 78 degree FOV) ----
        // The grip (fist) rests low on the right; the blade rises up and forward, right of the crosshair.
        private static readonly SwordKey FirstPersonRest = new SwordKey(new Vector3(.27f, -.29f, .62f),
            new Vector3(-.12f, .66f, .74f), new Vector3(-.6f, -.2f, .7f));
        // Off the ground the blade lifts and stands more upright, ready to slam.
        private static readonly SwordKey FirstPersonAirborne = new SwordKey(new Vector3(.27f, -.22f, .6f),
            new Vector3(-.1f, .85f, .5f), new Vector3(-.6f, -.2f, .7f));
        // Block: the blade held level across the view, edge towards the enemy.
        private static readonly SwordKey FirstPersonGuard = new SwordKey(new Vector3(.22f, -.2f, .5f),
            new Vector3(-.95f, .22f, .2f), new Vector3(0, .3f, 1f));
        private static readonly SwordSlash[] FirstPersonSlashes =
        {
            // Forehand diagonal: cocked over the right shoulder, the tip crosses the crosshair at impact.
            SwordSlash.Through(new Vector3(.34f, .02f, .45f), new Vector3(.55f, .8f, -.2f),
                new Vector3(.1f, -.1f, .66f), new Vector3(-.4f, .14f, .9f),
                new Vector3(-.3f, -.42f, .52f), new Vector3(-.68f, -.5f, .52f)),
            // Backhand diagonal from the upper left to the lower right.
            SwordSlash.Through(new Vector3(-.08f, .04f, .46f), new Vector3(-.55f, .8f, -.2f),
                new Vector3(.02f, -.1f, .66f), new Vector3(.4f, .14f, .9f),
                new Vector3(.42f, -.42f, .5f), new Vector3(.68f, -.5f, .52f)),
            // Overhead slam (a jumping strike is a critical hit).
            SwordSlash.Through(new Vector3(.14f, .16f, .4f), new Vector3(.06f, .92f, -.2f),
                new Vector3(.06f, -.08f, .7f), new Vector3(.02f, .3f, .95f),
                new Vector3(.05f, -.45f, .5f), new Vector3(0, -.6f, .8f)),
        };
        // The gauntlet's sleeve aims at this off-screen point, so the arm always enters from the lower right.
        private static readonly Vector3 ViewShoulder = new Vector3(.42f, -.62f, .05f);
        // Direction from the fist to the cuff in the gauntlet mesh.
        private static readonly Vector3 GauntletForearm = new Vector3(.33f, -.255f, .075f).normalized;
        private const float ReferenceFovTangent = .8098f; // tan(78 / 2 degrees)

        // Hilt measurements of the authored sword mesh (mesh space).
        private sealed class HiltShape
        {
            public Mesh Source;
            public bool Readable;
            public int Axis, Edge, Flat;
            public float Up, GuardTop, GuardBottom, GuardCentre, Pommel, Tip;
            public float GuardHalfEdge, GuardHalfFlat;
            public Vector3 Centre;
        }
        private Raider aimedRaider;
        private Vector3 aimedContact;
        private readonly List<Mesh> ownedMeshes;

        private enum RaiderKind { Swordsman, Skirmisher, Warder }

        private sealed class Raider
        {
            public Transform Root, LeftLeg, RightLeg, LeftShin, RightShin, SwordArm, FreeArm, Head, Flash, Body;
            public int Health, MaximumHealth;
            public Transform HealthBar;
            public RectTransform HealthFill;
            public RaiderKind Kind;
            public Vector3 AttackHeading;
            public Collider TorsoTarget, SkullTarget;
            public float Timer, Phase, Stagger, Recovery, Rise, Gait;
            public bool WindingUp, AttackPending, Boss;
            public TMP_Text HitsLabel;
            public float Windup => Boss ? 1.15f : Kind == RaiderKind.Warder ? .95f : Kind == RaiderKind.Skirmisher ? .43f : .66f;
            public float Engage => Boss ? 2.4f : Kind == RaiderKind.Skirmisher ? 2.65f : Kind == RaiderKind.Warder ? 1.75f : 1.60f;
            public bool ShieldRaised => Kind == RaiderKind.Warder && !WindingUp && Recovery <= 0 && Stagger <= 0;
        }

        private sealed class Floater
        {
            public TextMeshPro Text;
            public Vector3 Origin;
            public float Age, Size;
        }

        public WorkshopRaidCombat(Transform player, Transform camera, Func<Color, float, Material> surface,
            Func<Color, float, Material> glow, List<Mesh> ownedMeshes, WorkshopRaidEffects effects,
            GameObject authoredSword, Func<int, bool> waveReady)
        {
            this.player = player;
            this.camera = camera;
            this.effects = effects;
            this.authoredSword = authoredSword;
            this.waveReady = waveReady;
            this.ownedMeshes = ownedMeshes;
            bone = surface(new Color(.72f, .64f, .49f), 0);
            dark = surface(new Color(.045f, .035f, .026f), 0);
            leather = surface(new Color(.17f, .086f, .045f), 0);
            steel = surface(new Color(.41f, .47f, .49f), .32f);
            brass = surface(new Color(.62f, .39f, .15f), .26f);
            cloth = surface(new Color(.25f, .055f, .045f), 0);
            glove = surface(new Color(.126f, .094f, .073f), .06f);
            runnerCloth = surface(new Color(.083f, .22f, .22f), 0);
            runnerEyes = glow(new Color(.42f, .87f, 1f), 1.2f);
            eyes = glow(new Color(.19f, .9f, .71f), 1.1f);
            flare = glow(new Color(1f, .31f, .06f), 1.6f);
            blades = new[] { surface(new Color(.34f, .26f, .20f), .22f), steel,
                surface(new Color(.62f, .72f, .76f), .28f), glow(new Color(.56f, .80f, .81f), .28f) };
            bladeMesh = BuildBlade();
            ownedMeshes.Add(bladeMesh);
            gauntletMesh = BuildGauntlet();
            ownedMeshes.Add(gauntletMesh);
            gilt = surface(new Color(.86f, .64f, .22f), .55f);
            ruby = glow(new Color(1f, .13f, .24f), 2.2f);
            sapphire = glow(new Color(.22f, .52f, 1f), 2.2f);
            fullerGlow = glow(new Color(.47f, .93f, 1f), 1.7f);
            wardenBone = surface(new Color(.36f, .34f, .31f), .12f);
            wardenCloth = surface(new Color(.2f, .045f, .27f), 0);
            wardenEyes = glow(new Color(1f, .16f, .08f), 2.6f);
        }

        // The Camera component may live on a child of the aim transform (third-person rig).
        private Camera ViewCamera
        {
            get
            {
                if (viewCamera == null) viewCamera = camera.GetComponentInChildren<Camera>();
                if (viewCamera == null) viewCamera = Camera.main;
                return viewCamera;
            }
        }

        private Quaternion Billboard => ViewCamera != null ? ViewCamera.transform.rotation : camera.rotation;

        // ---- IHeldWeapon: read by the camera rig to pose the avatar's arm in third person ----
        Transform IHeldWeapon.Weapon => sword;
        public float SwingProgress => poseTimer > 0 ? 1 - poseTimer / SwingDuration : 0;
        public int SwingStyle => swingStyle;
        float IHeldWeapon.Guard => guardBlend;

        // The rig is attached to the player after combat is built, so look it up when first needed.
        private PlayerCameraRig Rig
        {
            get
            {
                if (rig == null && player != null && player.TryGetComponent(out rig))
                {
                    rig.HeldWeapon = this;
                    rig.PerspectiveApplied += PlaceSword;
                }
                return rig;
            }
        }

        public void Equip(int swordDamage)
        {
            DiscardSword();
            damage = swordDamage;
            int tier = SwordTier;
            swordTipX = 0;
            sword = authoredSword == null ? BuildGeneratedSword(tier) : BuildForgedSword(tier);
            foreach (var renderer in sword.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            weaponHand = BuildWeaponHand(sword);
            var tip = Joint(sword, "Sword swing trail", new Vector3(swordTipX, swordReach, 0));
            trail = tip.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = effects.ParticleMaterial;
            trail.time = .14f;
            trail.minVertexDistance = .025f;
            trail.startWidth = .09f + tier * .025f;
            trail.endWidth = 0;
            trail.startColor = tier >= 3 ? new Color(.72f, .97f, 1f, .9f) :
                damage >= 32 ? new Color(.57f, .94f, .91f, .8f) : new Color(1, .8f, .45f, .65f);
            trail.endColor = tier >= 3 ? new Color(.62f, .36f, 1f, 0) : new Color(.9f, .57f, .3f, 0);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.emitting = false;
            previousPosition = player.position;
            swing = guardBlend = recoil = airBlend = 0;
            strikePending = false;
            PoseSword(0, false, 1);
        }

        private void DiscardSword()
        {
            if (sword == null) return;
            // Detach first: Destroy is deferred, and a fresh sword may be built under the same pivot this frame.
            sword.SetParent(null, false);
            UnityEngine.Object.Destroy(sword.gameObject);
            sword = weaponHand = null;
            trail = null;
        }

        public void Begin(int swordDamage)
        {
            ClearEnemies();
            ClearDebris();
            if (sword == null) Equip(swordDamage);
            damage = swordDamage;
            Health = MaxHealth;
            Wave = 0;
            swing = poseTimer = age = guardBlend = hitPause = recoil = strideTime = airBlend = 0;
            previousPosition = player.position;
            trail.Clear();
            ended = strikePending = reverseSwing = false;
            aimedRaider = null;
            nextWave = .9f;
            damageScale = GameplaySettings.EnemyDamageScale;
            HealingPotions = GameplaySettings.StartingHealingPotions;
            SwiftnessPotions = MightPotions = 1;
            SwiftnessRemaining = MightRemaining = invulnerable = 0;
            Energy = 0;
            RevivedThisTick = false;
            ClearWarden();
        }

        public bool Tick(float dt, Mouse mouse)
        {
            RevivedThisTick = false;
            UpdateFloaters(dt);
            if (ended) return false;
            invulnerable = Mathf.Max(0, invulnerable - dt);
            SwiftnessRemaining = Mathf.Max(0, SwiftnessRemaining - dt);
            if (MightRemaining > 0)
            {
                MightRemaining = Mathf.Max(0, MightRemaining - dt);
                if (MightRemaining <= 0) RefreshHitLabels();
            }
            if (Remaining == 0 && Wave == 2)
            {
                ended = true;
                if (trail != null) trail.emitting = false;
                return true;
            }
            if (hitPause > 0)
            {
                float remaining = dt - hitPause;
                hitPause -= dt;
                if (remaining <= 0) return false;
                dt = remaining;
            }
            age += dt;
            swing = Mathf.Max(0, swing - dt);
            bool guard = mouse?.rightButton.isPressed == true && swing <= 0;
            if (!guard && swing <= 0 && mouse?.leftButton.wasPressedThisFrame == true)
            {
                swing = SwingDuration;
                strikePending = true;
                // Slashes alternate forehand / backhand; a jumping strike becomes an overhead slam.
                reverseSwing = !reverseSwing;
                swingStyle = PlayerAirborne ? 2 : reverseSwing ? 0 : 1;
                effects.Play(RaidCue.Swing);
            }
            if (strikePending && swing < StrikeTime)
            {
                strikePending = false;
                ResolveStrike();
            }
            PoseSword(swing, guard, dt);

            for (int i = enemies.Count - 1; i >= 0; i--)
                Advance(enemies[i], dt, guard);

            if (Health <= 0)
            {
                ended = true;
                ClearEnemies();
                return true;
            }
            if (Remaining != 0) return false;
            if (Wave == 2)
            {
                ended = true;
                return true;
            }
            nextWave -= dt;
            if (nextWave <= 0 && waveReady(Wave + 1))
            {
                Wave++;
                effects.Play(RaidCue.Wave);
                damageScale = GameplaySettings.EnemyDamageScale;
                int count = Wave == 1 ? 3 : 4;
                for (int i = 0; i < count; i++)
                    Spawn(new Vector3((i - (count - 1) * .5f) * 2.1f, .026f,
                        (Wave == 1 ? -22f : -47f) - i % 2 * 2.2f), i);
                // The final wave is led by the Crypt Warden, standing behind its four skeletons.
                if (Wave == 2) Spawn(new Vector3(0, .026f, -52.6f), count, true);
                nextWave = 1.6f;
            }
            return false;
        }

        private Raider TargetAlong(Vector3 direction, out Vector3 point)
        {
            // Prefer the reticle target, then allow for the width of a sword swing.
            var target = CastStrike(direction, 0, out point);
            return target ?? CastStrike(direction, StrikeRadius, out point);
        }

        private Raider CastStrike(Vector3 direction, float radius, out Vector3 point)
        {
            var origin = camera.position;
            float nearest = StrikeReach;
            Raider selected = null;
            point = default;
            int count = radius == 0
                ? Physics.RaycastNonAlloc(origin, direction, strikeHits, StrikeReach,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                : Physics.SphereCastNonAlloc(origin, radius, direction, strikeHits, StrikeReach - radius,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            if (count == strikeHits.Length) return null;
            for (int i = 0; i < count; i++)
            {
                var hit = strikeHits[i];
                if (hit.distance >= nearest || hit.transform.IsChildOf(player)) continue;
                bool enemyHit = targets.TryGetValue(hit.collider, out var foe);
                if (hit.collider.isTrigger && !enemyHit) continue;
                nearest = hit.distance;
                selected = foe;
                point = hit.point;
            }
            return selected;
        }

        private void CaptureStrike()
        {
            Physics.SyncTransforms();
            aimedRaider = TargetAlong(camera.forward, out aimedContact);
        }

        private void ResolveStrike()
        {
            // Resolve against the current pose at impact so moving into a swing counts.
            CaptureStrike();
            var foe = aimedRaider;
            aimedRaider = null;
            if (foe == null || foe.Health <= 0 || foe.Rise > 0) return;
            Strike(foe, aimedContact);
        }

        private void Strike(Raider foe, Vector3 contact)
        {
            Vector3 from = Vector3.ProjectOnPlane(player.position - foe.Root.position, Vector3.up).normalized;
            if (foe.ShieldRaised && Vector3.Dot(foe.Root.forward, from) > .53f)
            {
                effects.Burst(RaidCue.Guard, contact, -camera.forward);
                hitPause = .055f;
                recoil = 1;
                return;
            }
            // Striking while off the ground (mid-jump) is a critical hit.
            bool critical = PlayerAirborne;
            effects.Burst(critical ? RaidCue.Critical : RaidCue.Bone, contact, camera.right);
            hitPause = critical ? .09f : .045f;
            recoil = critical ? 1 : .85f;
            Wound(foe, StrikeDamage * (critical ? 2 : 1), critical ? 1 : 0, contact, camera.forward, .3f);
        }

        // Current per-swing damage including the Might potion bonus.
        private int StrikeDamage => Mathf.Max(1, Mathf.RoundToInt(damage * (MightRemaining > 0 ? 1.5f : 1f)));

        // style: 0 normal, 1 critical, 2 arcane.
        private void Wound(Raider foe, int dealt, int style, Vector3 contact, Vector3 push, float stagger)
        {
            foe.Health = Mathf.Max(0, foe.Health - dealt);
            foe.HealthFill.anchorMax = new Vector2((float)foe.Health / foe.MaximumHealth, 1f);
            foe.WindingUp = false;
            foe.AttackPending = false;
            foe.Recovery = 0;
            foe.Timer = .5f;
            foe.Stagger = foe.Boss ? stagger * .6f : stagger;
            RefreshHits(foe);
            SpawnFloater(foe, dealt, style);
            Energy = Mathf.Min(MaxEnergy, Energy + 8);
            if (foe == warden) BossHealthFraction = (float)foe.Health / foe.MaximumHealth;
            RaisePlayerHit(contact, dealt, style == 1);
            if (foe.Health > 0) return;
            Energy = Mathf.Min(MaxEnergy, Energy + 25);
            if (foe == warden) ClearWarden();
            RemoveTargets(foe);
            Collapse(foe, push);
            enemies.Remove(foe);
        }

        private void ClearWarden()
        {
            warden = null;
            BossActive = false;
            BossHealthFraction = 0;
        }

        private void HurtPlayer(int amount)
        {
            if (invulnerable > 0 || amount <= 0) return;
            Health = Mathf.Max(0, Health - amount);
            if (Health > 0 || HealingPotions <= 0) return;
            // A healing potion is drunk automatically instead of falling.
            HealingPotions--;
            Health = 50;
            RevivedThisTick = true;
            invulnerable = 1.5f;
            effects.Play(RaidCue.Potion);
            effects.Burst(RaidCue.Potion, camera.position + camera.forward * .8f, Vector3.up, false, new Color(1f, .35f, .45f, .7f));
        }

        private void Advance(Raider foe, float dt, bool guard)
        {
            Vector3 delta = player.position - foe.Root.position;
            delta.y = 0;
            float distance = delta.magnitude;
            Vector3 direction = distance > .01f ? delta / distance : Vector3.forward;
            var heading = foe.WindingUp || foe.Recovery > 0 ? foe.AttackHeading : direction;
            foe.Root.rotation = Quaternion.RotateTowards(foe.Root.rotation, Quaternion.LookRotation(heading), dt * 490);
            foe.HealthBar.rotation = Billboard;
            foe.Timer -= dt;
            foe.Stagger -= dt;
            if (foe.Rise > 0)
            {
                foe.Rise -= dt;
                float emerge = 1 - Mathf.Clamp01(foe.Rise / .48f);
                foe.Body.localPosition = Vector3.down * (.57f * (1 - emerge) * (1 - emerge));
                if (foe.Rise > 0) return;
            }
            if (foe.Stagger > 0)
            {
                foe.Flash.gameObject.SetActive(false);
                foe.Body.localRotation = Quaternion.Euler(-foe.Stagger * 67, 0, foe.Stagger * 38);
                foe.SwordArm.localRotation = Quaternion.Euler(-38 - foe.Stagger * 65, 0, 17);
                return;
            }
            foe.Body.localRotation = Quaternion.Slerp(foe.Body.localRotation, Quaternion.identity, 1 - Mathf.Exp(-dt * 9));
            if (foe.Recovery > 0)
            {
                foe.Recovery = Mathf.Max(0, foe.Recovery - dt);
                float release = 1 - foe.Recovery / RecoveryTime;
                if (foe.Kind == RaiderKind.Skirmisher && release < .38f && distance > .83f)
                    TryStep(foe, foe.AttackHeading, Mathf.Min(dt * 6.9f, distance - .76f));
                foe.SwordArm.localRotation = Quaternion.Euler(Mathf.Lerp(-115, 68, Mathf.SmoothStep(0, 1, Mathf.Min(1, release * 5))), 0, -20);
                foe.Body.localRotation = Quaternion.Euler(Mathf.Sin(release * Mathf.PI) * 14, -release * 21, 0);
                if (foe.AttackPending && release >= (foe.Kind == RaiderKind.Skirmisher ? .38f : .17f))
                {
                    foe.AttackPending = false;
                    Vector3 contact = Vector3.ProjectOnPlane(player.position - foe.Root.position, Vector3.up);
                    float range = foe.Boss ? 2.75f : foe.Kind == RaiderKind.Warder ? 2.06f : 1.84f;
                    if (contact.sqrMagnitude <= range * range && Vector3.Dot(foe.AttackHeading, contact.normalized) > .49f &&
                        player.position.z < -6.5f && ClearPathToPlayer(foe))
                    {
                        bool blocked = guard && Vector3.Dot(player.forward, -contact.normalized) > .2f;
                        int hit = foe.Boss ? 38 : foe.Kind == RaiderKind.Warder ? 26 : foe.Kind == RaiderKind.Skirmisher ? 13 : 18;
                        HurtPlayer(Mathf.RoundToInt(hit * damageScale / (blocked ? 5f : 1f)));
                        recoil = 1;
                        hitPause = .055f;
                        if (blocked) effects.Burst(RaidCue.Guard, camera.position + camera.forward * .7f - Vector3.up * .35f, -direction);
                        else effects.Play(RaidCue.Hurt);
                    }
                }
                return;
            }
            if (foe.WindingUp)
            {
                foe.Flash.gameObject.SetActive(true);
                float load = Mathf.SmoothStep(0, 1, 1 - Mathf.Clamp01(foe.Timer / foe.Windup));
                foe.SwordArm.localRotation = Quaternion.Euler(Mathf.Lerp(-22, -140, load), -load * 15, -12);
                foe.Body.localRotation = Quaternion.Euler(-load * 13, load * 28, 0);
                if (foe.Kind == RaiderKind.Warder) foe.FreeArm.localRotation = Quaternion.Euler(-12, 0, 25);
                if (foe.Timer > 0) return;
                foe.WindingUp = false;
                foe.Flash.gameObject.SetActive(false);
                foe.Timer = foe.Boss ? 1.75f : foe.Kind == RaiderKind.Warder ? 1.47f : 1.05f;
                foe.Recovery = RecoveryTime;
                foe.AttackPending = true;
                return;
            }
            if (distance < foe.Engage && foe.Timer <= 0 && player.position.z < -6.5f && ClearPathToPlayer(foe))
            {
                foe.AttackHeading = direction;
                foe.WindingUp = true;
                foe.Timer = foe.Windup;
                return;
            }
            Vector3 step = direction;
            if (foe.Kind == RaiderKind.Skirmisher && distance > 2.5f)
                step += Vector3.Cross(Vector3.up, direction) * (Mathf.Sin(age * 3.7f + foe.Phase) * .54f);
            foreach (var other in enemies)
            {
                if (other == foe) continue;
                Vector3 away = foe.Root.position - other.Root.position;
                if (away.sqrMagnitude < .65f && away.sqrMagnitude > .0001f) step += away.normalized * .65f;
            }
            bool walking = distance > (foe.Boss ? 2.0f : 1.43f);
            if (walking)
            {
                float speed = foe.Boss ? .88f : foe.Kind == RaiderKind.Skirmisher ? 2.48f : foe.Kind == RaiderKind.Warder ? 1.06f : 1.54f;
                float length = dt * (speed + Wave * .10f);
                if (!TryStep(foe, step.normalized, length))
                {
                    float dodge = foe.Phase % 2f > 1 ? -50f : 50f;
                    walking = TryStep(foe, Quaternion.Euler(0, dodge, 0) * direction, length) ||
                        TryStep(foe, Quaternion.Euler(0, -dodge, 0) * direction, length);
                }
            }
            foe.Gait = Mathf.MoveTowards(foe.Gait, walking ? 1 : 0, dt * 5);
            float phase = age * (foe.Kind == RaiderKind.Skirmisher ? 11f : foe.Kind == RaiderKind.Warder ? 6f : 8f) + foe.Phase;
            float stride = Mathf.Sin(phase) * 27 * foe.Gait;
            foe.Body.localPosition = Vector3.up * (.012f + Mathf.Abs(Mathf.Cos(phase)) * .035f * foe.Gait);
            foe.LeftLeg.localRotation = Quaternion.Euler(stride, 0, 0);
            foe.RightLeg.localRotation = Quaternion.Euler(-stride, 0, 0);
            foe.LeftShin.localRotation = Quaternion.Euler(Mathf.Max(0, -stride) * 1.35f, 0, 0);
            foe.RightShin.localRotation = Quaternion.Euler(Mathf.Max(0, stride) * 1.35f, 0, 0);
            foe.Head.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(age * 3 + foe.Phase) * 5);
            foe.SwordArm.localRotation = Quaternion.Euler(-20 - stride * .4f, 0, -8);
            foe.FreeArm.localRotation = foe.ShieldRaised ? Quaternion.Euler(-58, -13, 4) :
                Quaternion.Euler(-18 + stride * .65f, 0, 12);
        }

        private bool ClearPathToPlayer(Raider foe)
        {
            var origin = foe.Root.position + Vector3.up * .84f;
            var destination = player.position + Vector3.up * .84f;
            var end = Vector3.MoveTowards(destination, origin, .31f);
            return !Physics.Linecast(origin, end, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private static bool TryStep(Raider foe, Vector3 heading, float length)
        {
            var target = foe.Root.position + heading * length;
            if (target.z > -7.35f || target.z < -59.5f ||
                Physics.Linecast(foe.Root.position + Vector3.up * .65f, target + Vector3.up * .65f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                !Physics.Raycast(target + Vector3.up * .16f, Vector3.down, .23f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            foe.Root.position = target;
            return true;
        }

        public void UpdateHeldBlade(float dt)
        {
            age += dt;
            // A swing still in flight when combat stops (the last skeleton falls) plays out.
            swing = Mathf.Max(0, swing - dt);
            PoseSword(swing, false, dt);
            // Damage numbers from the final blow must still fade after combat stops ticking.
            UpdateFloaters(dt);
        }

        private void PoseSword(float timer, bool guard, float dt)
        {
            if (sword == null) return;
            Vector3 displacement = player.position - previousPosition;
            previousPosition = player.position;
            displacement.y = 0;
            float pace = Mathf.Clamp01(displacement.magnitude / Mathf.Max(dt * 2.5f, .001f));
            strideTime += dt * (5 + 4 * pace);
            if (pace > .6f && Mathf.FloorToInt(strideTime / Mathf.PI) !=
                Mathf.FloorToInt((strideTime - dt * (5 + 4 * pace)) / Mathf.PI)) effects.Play(RaidCue.Footstep);
            stridePace = pace;
            poseTimer = timer;
            guardBlend = Mathf.MoveTowards(guardBlend, guard ? 1 : 0, dt * 8);
            recoil = Mathf.MoveTowards(recoil, 0, dt * 6);
            airBlend = Mathf.MoveTowards(airBlend, PlayerAirborne && timer <= 0 ? 1 : 0, dt * 6);
            PlaceSword();
        }

        // Puts the sword where it belongs for the current perspective without advancing any timers.
        private void PlaceSword()
        {
            if (sword == null) return;
            float progress = SwingProgress;
            // The trail only draws during the fast part of the slash.
            if (trail != null) trail.emitting = SwordMotion.TrailActive(progress);
            // On the avatar, the camera rig poses the arm and sword after the Animator has run.
            if (!Mount()) return;

            var rest = FirstPersonRest.Position + new Vector3(Mathf.Sin(strideTime) * .03f * stridePace,
                Mathf.Sin(age * 2.5f) * .01f + Mathf.Abs(Mathf.Cos(strideTime)) * .026f * stridePace, 0);
            var restRotation = FirstPersonRest.Rotation;
            if (airBlend > 0)
            {
                rest += (FirstPersonAirborne.Position - FirstPersonRest.Position) * airBlend;
                restRotation = Quaternion.Slerp(restRotation, FirstPersonAirborne.Rotation, airBlend);
            }
            SwordMotion.Pose(progress, FirstPersonSlashes[swingStyle], rest, restRotation,
                out var position, out var rotation, out float recovery);
            // Recover with a small dip below the view rather than sweeping back across it.
            position += Vector3.down * (Mathf.Sin(recovery * Mathf.PI) * .09f);
            position = Vector3.Lerp(position, FirstPersonGuard.Position, guardBlend);
            rotation = Quaternion.Slerp(rotation, FirstPersonGuard.Rotation, guardBlend);
            // A hit or a block knocks the blade back towards the camera.
            position += new Vector3(0, .02f, -.09f) * recoil;
            rotation = Quaternion.AngleAxis(-16 * recoil, Vector3.right) * rotation;
            // Same framing on screen whatever field of view the player picked.
            var view = ViewCamera;
            float frame = view == null ? 1 : Mathf.Clamp(Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad) / ReferenceFovTangent, .62f, 1.4f);
            position.x *= frame;
            position.y *= frame;
            sword.localPosition = position;
            sword.localRotation = rotation;
            AimGauntlet();
        }

        // Parents the sword to the head pivot (first person) or the avatar's hand socket (third
        // person), moving the one sword between them. Returns true in first person.
        private bool Mount()
        {
            var cameraRig = Rig;
            var socket = cameraRig != null && cameraRig.IsThirdPerson ? cameraRig.WeaponSocket : null;
            var parent = socket != null ? socket : camera;
            if (sword.parent != parent)
            {
                sword.SetParent(parent, false);
                sword.localPosition = Vector3.zero;
                sword.localRotation = Quaternion.identity;
                sword.localScale = Vector3.one;
                // The gauntlet is first-person only; the avatar's own hand holds the hilt.
                if (weaponHand != null) weaponHand.gameObject.SetActive(socket == null);
                if (trail != null) trail.Clear();
            }
            return socket == null;
        }

        // Turns the gauntlet about the hilt so its sleeve always leads off screen towards the shoulder.
        private void AimGauntlet()
        {
            if (weaponHand == null) return;
            Vector3 toShoulder = sword.InverseTransformDirection(camera.TransformPoint(ViewShoulder) - sword.position);
            // Near the hilt's own axis the heading is unstable, so keep the last twist there.
            if (toShoulder.x * toShoulder.x + toShoulder.z * toShoulder.z > .12f * toShoulder.sqrMagnitude)
                gauntletTwist = (Mathf.Atan2(toShoulder.x, toShoulder.z) - Mathf.Atan2(GauntletForearm.x, GauntletForearm.z)) * Mathf.Rad2Deg;
            var turned = Quaternion.AngleAxis(gauntletTwist, Vector3.up);
            // A little wrist bend on top; more would pull the fist off the hilt.
            var bend = Quaternion.RotateTowards(Quaternion.identity,
                Quaternion.FromToRotation(turned * GauntletForearm, toShoulder), 25f);
            weaponHand.localRotation = bend * turned;
        }

        private Transform BuildGeneratedSword(int tier)
        {
            // Cutlass units: handle -.12..18, guard at .187, blade from .2 to 1.005 at length 1.
            const float size = .85f, gripAt = .095f;
            var grip = Joint(camera, TierNames[tier] + " grip", Vector3.zero);
            float length = TierBlade[tier] / (.805f * size);
            var cutlass = Cutlass(grip, blades[tier], tier >= 3 ? gilt : brass, leather, size, length, TierWidth[tier], TierGuard[tier]);
            cutlass.name = "Generated " + TierNames[tier].ToLowerInvariant();
            // The fist closes just under the crossguard.
            cutlass.localPosition = Vector3.down * (gripAt * size);
            swordReach = (.2f + .805f * length - gripAt) * size;
            swordTipX = .125f * TierWidth[tier] * size;
            if (tier >= 3) Adorn(cutlass, .187f, .143f * TierGuard[tier], .055f, -.15f, cutlass.Find("Beveled steel"));
            return grip;
        }

        // Tier-3 decoration: ruby and sapphire gems on guard and pommel, gilt studs and a glowing fuller.
        private void Adorn(Transform root, float guardY, float guardHalf, float guardFace, float pommelY, Transform blade)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Part(root, PrimitiveType.Sphere, new Vector3(0, guardY, sign * guardFace), new Vector3(.064f, .064f, .034f), ruby);
                Part(root, PrimitiveType.Sphere, new Vector3(sign * guardHalf, guardY, 0), Vector3.one * .082f, sapphire);
                Part(root, PrimitiveType.Cube, new Vector3(sign * guardHalf * .55f, guardY, 0),
                    new Vector3(.034f, .034f, guardFace * 2.15f), gilt).localRotation = Quaternion.Euler(0, 0, 45);
                if (blade != null)
                    Part(blade, PrimitiveType.Cube, new Vector3(.021f, .485f, sign * .016f),
                        new Vector3(.012f, .48f, .004f), fullerGlow).localRotation = Quaternion.Euler(0, 0, -5.1f);
            }
            Part(root, PrimitiveType.Sphere, new Vector3(0, pommelY, 0), Vector3.one * .075f, ruby);
        }

        private Transform BuildForgedSword(int tier)
        {
            var grip = Joint(camera, TierNames[tier] + " grip", Vector3.zero);
            var weapon = UnityEngine.Object.Instantiate(authoredSword, grip);
            weapon.name = "Authored " + TierNames[tier].ToLowerInvariant();
            var filter = weapon.GetComponentInChildren<MeshFilter>();
            var shape = MeasureHilt(filter.sharedMesh);
            int axis = shape.Axis;
            // Every tier gets the same fist-sized handle (.2 m from pommel to guard); only the blade grows.
            float total = Mathf.Max(1e-4f, Mathf.Abs(shape.Tip - shape.Pommel));
            float handle = Mathf.Max(1e-4f, Mathf.Abs(shape.GuardBottom - shape.Pommel));
            float scale = Mathf.Clamp(.2f / handle, .55f / total, 1.6f / total);
            float gripAt = shape.GuardBottom - shape.Up * Mathf.Min(.058f / scale, handle * .55f);
            float stretch = TierBlade[tier] / Mathf.Max(.01f, Mathf.Abs(shape.Tip - shape.GuardTop) * scale);
            var proportions = Vector3.one * scale;
            if (shape.Readable)
            {
                filter.sharedMesh = StretchedBlade(shape, tier, stretch, scale);
                swordReach = (shape.GuardTop - gripAt) * shape.Up * scale + TierBlade[tier];
            }
            else
            {
                // Without readable vertices the whole sword stretches about the fist, within limits.
                proportions[axis] *= Mathf.Clamp(stretch, .75f, 1.3f);
                proportions[shape.Edge] *= TierWidth[tier];
                proportions[shape.Flat] *= TierWidth[tier];
                swordReach = (shape.Tip - gripAt) * shape.Up * proportions[axis];
            }
            var up = Vector3.zero;
            up[axis] = shape.Up;
            var edge = Vector3.zero;
            edge[shape.Edge] = 1;
            // Mesh blade axis to +Y and edge axis to X, with the grip point on the origin (inside the fist).
            var placement = weapon.transform;
            placement.localRotation = Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(edge, up), up));
            placement.localScale = proportions;
            var gripPoint = shape.Centre;
            gripPoint[axis] = gripAt;
            placement.localPosition = -(placement.localRotation * Vector3.Scale(gripPoint, proportions));
            if (tier >= 3)
                Adorn(grip, (shape.GuardCentre - gripAt) * shape.Up * proportions[axis],
                    shape.GuardHalfEdge * proportions[shape.Edge], shape.GuardHalfFlat * proportions[shape.Flat] + .012f,
                    (shape.Pommel - gripAt) * shape.Up * proportions[axis] - .01f, null);
            var finish = new MaterialPropertyBlock();
            finish.SetColor("_BaseColor", tier == 0 ? new Color(.72f, .64f, .54f) : tier == 1 ? new Color(.89f, .91f, .95f) :
                tier == 2 ? new Color(.79f, .94f, 1f) : new Color(1f, .93f, .78f));
            foreach (var renderer in weapon.GetComponentsInChildren<Renderer>())
                renderer.SetPropertyBlock(finish);
            return grip;
        }

        // Finds the authored sword's guard (the widest band along its length), which side the blade
        // is on, the handle's centre line and the blade's edge direction, from the mesh itself.
        private HiltShape MeasureHilt(Mesh mesh)
        {
            if (hilt != null && hilt.Source == mesh) return hilt;
            const int bands = 32;
            var bounds = mesh.bounds;
            Vector3 size = bounds.size;
            int axis = size.x > size.y && size.x > size.z ? 0 : size.y > size.z ? 1 : 2;
            int a = (axis + 1) % 3, b = (axis + 2) % 3;
            float min = bounds.min[axis], span = Mathf.Max(1e-4f, size[axis]), band = span / bands;
            // Fallback when the vertices cannot be read: pommel at the minimum, guard a fifth of the way up.
            var shape = new HiltShape
            {
                Source = mesh, Readable = mesh.isReadable, Axis = axis, Up = 1, Centre = bounds.center,
                Pommel = min, Tip = min + span, GuardBottom = min + span * .17f, GuardTop = min + span * .23f,
                GuardCentre = min + span * .2f, Edge = size[a] >= size[b] ? a : b
            };
            shape.Flat = 3 - axis - shape.Edge;
            shape.GuardHalfEdge = size[shape.Edge] * .5f;
            shape.GuardHalfFlat = size[shape.Flat] * .5f;
            if (shape.Readable)
            {
                var low = new Vector2[bands];
                var high = new Vector2[bands];
                for (int i = 0; i < bands; i++)
                {
                    low[i] = Vector2.positiveInfinity;
                    high[i] = Vector2.negativeInfinity;
                }
                foreach (var vertex in mesh.vertices)
                {
                    int slot = Mathf.Clamp(Mathf.FloorToInt((vertex[axis] - min) / band), 0, bands - 1);
                    var section = new Vector2(vertex[a], vertex[b]);
                    low[slot] = Vector2.Min(low[slot], section);
                    high[slot] = Vector2.Max(high[slot], section);
                }
                float Width(int i) => high[i].x < low[i].x ? 0 : Mathf.Max(high[i].x - low[i].x, high[i].y - low[i].y);
                int guard = 0;
                for (int i = 1; i < bands; i++)
                    if (Width(i) > Width(guard)) guard = i;
                // The blade is on the longer side of the guard; the guard spans the neighbouring wide bands.
                int step = guard + .5f < bands * .5f ? 1 : -1;
                float limit = Width(guard) * .55f;
                int top = guard, bottom = guard;
                while (top + step >= 0 && top + step < bands && Width(top + step) >= limit) top += step;
                while (bottom - step >= 0 && bottom - step < bands && Width(bottom - step) >= limit) bottom -= step;
                shape.Up = step;
                shape.Pommel = step > 0 ? min : min + span;
                shape.Tip = step > 0 ? min + span : min;
                shape.GuardTop = min + (step > 0 ? top + 1 : top) * band;
                shape.GuardBottom = min + (step > 0 ? bottom : bottom + 1) * band;
                shape.GuardCentre = min + (guard + .5f) * band;
                // The handle's centre line: mean centre of the bands between guard and pommel.
                Vector2 sum = Vector2.zero;
                int count = 0;
                for (int i = bottom - step; i >= 0 && i < bands; i -= step)
                    if (high[i].x >= low[i].x)
                    {
                        sum += (low[i] + high[i]) * .5f;
                        count++;
                    }
                if (count > 0)
                {
                    shape.Centre[a] = sum.x / count;
                    shape.Centre[b] = sum.y / count;
                }
                // The blade's wider cross-section is its edge direction.
                float spanA = 0, spanB = 0;
                for (int i = top + step; i >= 0 && i < bands; i += step)
                    if (high[i].x >= low[i].x)
                    {
                        spanA = Mathf.Max(spanA, high[i].x - low[i].x);
                        spanB = Mathf.Max(spanB, high[i].y - low[i].y);
                    }
                if (spanA > 0 || spanB > 0) shape.Edge = spanA >= spanB ? a : b;
                shape.Flat = 3 - axis - shape.Edge;
                var guardSpan = high[guard] - low[guard];
                shape.GuardHalfEdge = (shape.Edge == a ? guardSpan.x : guardSpan.y) * .5f;
                shape.GuardHalfFlat = (shape.Edge == a ? guardSpan.y : guardSpan.x) * .5f;
            }
            return hilt = shape;
        }

        // A copy of the authored mesh whose blade (beyond the guard) is lengthened and broadened for
        // the tier, leaving the hilt untouched so it still fits the fist. Built once per tier.
        private Mesh StretchedBlade(HiltShape shape, int tier, float stretch, float scale)
        {
            if (stretchedBlades.TryGetValue(tier, out var cached) && cached != null) return cached;
            var source = shape.Source;
            var vertices = source.vertices;
            float widen = TierWidth[tier];
            for (int i = 0; i < vertices.Length; i++)
            {
                var vertex = vertices[i];
                float along = (vertex[shape.Axis] - shape.GuardTop) * shape.Up;
                if (along <= 0) continue;
                vertex[shape.Axis] = shape.GuardTop + shape.Up * along * stretch;
                // Ease the broadening in over the first few centimetres so the blade still meets the guard.
                float spread = Mathf.Lerp(1, widen, Mathf.SmoothStep(0, 1, along * scale / .06f));
                vertex[shape.Edge] = shape.Centre[shape.Edge] + (vertex[shape.Edge] - shape.Centre[shape.Edge]) * spread;
                vertex[shape.Flat] = shape.Centre[shape.Flat] + (vertex[shape.Flat] - shape.Centre[shape.Flat]) * spread;
                vertices[i] = vertex;
            }
            var mesh = UnityEngine.Object.Instantiate(source);
            mesh.name = source.name + " (" + TierNames[tier].ToLowerInvariant() + ")";
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            stretchedBlades[tier] = mesh;
            ownedMeshes.Add(mesh);
            return mesh;
        }

        private Transform BuildWeaponHand(Transform grip)
        {
            var hand = new GameObject("Right hand viewmodel", typeof(MeshFilter), typeof(MeshRenderer));
            hand.transform.SetParent(grip, false);
            hand.GetComponent<MeshFilter>().sharedMesh = gauntletMesh;
            var renderer = hand.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { glove, brass, cloth };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return hand.transform;
        }

        private static Mesh BuildGauntlet()
        {
            // Grip space: the handle runs along +Y through the origin. The fist closes around it
            // (fingers wrapping the -X side), the wrist bends and the sleeve runs back towards +X.
            var centres = new[] {
                new Vector3(-.046f, 0, 0), new Vector3(-.026f, .002f, .002f),
                new Vector3(.008f, .003f, .005f), new Vector3(.044f, -.004f, .009f),
                new Vector3(.084f, -.032f, .017f), new Vector3(.104f, -.048f, .021f),
                new Vector3(.124f, -.064f, .026f), new Vector3(.22f, -.148f, .05f),
                new Vector3(.33f, -.255f, .075f)
            };
            // x: half height along the handle, y: half thickness.
            var radii = new[] {
                new Vector2(.026f, .02f), new Vector2(.044f, .035f), new Vector2(.052f, .043f),
                new Vector2(.047f, .04f), new Vector2(.034f, .031f), new Vector2(.039f, .036f),
                new Vector2(.041f, .038f), new Vector2(.05f, .046f), new Vector2(.058f, .054f)
            };
            const int sides = 10;
            var vertices = new List<Vector3>();
            var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
            for (int i = 0; i < centres.Length; i++)
            {
                Vector3 along = (centres[Mathf.Min(i + 1, centres.Length - 1)] - centres[Mathf.Max(0, i - 1)]).normalized;
                Vector3 top = Vector3.ProjectOnPlane(Vector3.up, along).normalized;
                Vector3 across = Vector3.Cross(along, top);
                for (int j = 0; j < sides; j++)
                {
                    float theta = j * 2 * Mathf.PI / sides;
                    vertices.Add(centres[i] + top * (Mathf.Cos(theta) * radii[i].x) + across * (Mathf.Sin(theta) * radii[i].y));
                    if (i == centres.Length - 1) continue;
                    int a = i * sides + j, b = i * sides + (j + 1) % sides;
                    faces[i < 5 ? 0 : i == 5 ? 1 : 2].AddRange(new[] { a, b, b + sides, a, b + sides, a + sides });
                }
            }
            int last = (centres.Length - 1) * sides;
            for (int j = 1; j < sides - 1; j++)
            {
                faces[0].AddRange(new[] { 0, j + 1, j });
                faces[2].AddRange(new[] { last, last + j, last + j + 1 });
            }
            var mesh = new Mesh { name = "Fitted leather gauntlet and sleeve", subMeshCount = faces.Length };
            mesh.SetVertices(vertices);
            for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Spawn(Vector3 at, int index, bool boss = false)
        {
            var kind = boss ? RaiderKind.Warder : index % 3 == 1 ? RaiderKind.Skirmisher : index % 3 == 2 ? RaiderKind.Warder : RaiderKind.Swordsman;
            var name = boss ? WardenTitle : kind == RaiderKind.Skirmisher ? "Salt Skirmisher" : kind == RaiderKind.Warder ? "Iron Warder" : "Drowned Swordsman";
            var sash = boss ? wardenCloth : kind == RaiderKind.Skirmisher ? runnerCloth : cloth;
            var bone = boss ? wardenBone : this.bone;
            var eyes = boss ? wardenEyes : kind == RaiderKind.Skirmisher ? runnerEyes : this.eyes;
            var root = Joint(null, name, at);
            root.SetParent(player.parent, true);
            int baseHealth = boss ? 192 : kind == RaiderKind.Warder ? 64 : kind == RaiderKind.Skirmisher ? 32 : 48;
            var foe = new Raider { Root = root, Kind = kind, Boss = boss, AttackHeading = Vector3.forward,
                Health = Mathf.Max(1, Mathf.RoundToInt(baseHealth * GameplaySettings.EnemyHealthScale)),
                Timer = boss ? 2.2f : .7f + index * .22f, Phase = index * 2.1f, Rise = .48f };
            Part(root, PrimitiveType.Sphere, new Vector3(0, .91f, 0), new Vector3(.34f, .24f, .2f), bone);
            Part(root, PrimitiveType.Capsule, new Vector3(0, 1.16f, -.045f), new Vector3(.10f, .27f, .095f), bone);
            for (int i = 0; i < 4; i++)
            {
                float y = 1.07f + i * .082f, width = .205f - i * .013f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var outer = new Vector3(side * width, y, .035f);
                    Rib(root, new Vector3(0, y + .022f, -.068f), outer, bone);
                    Rib(root, outer, new Vector3(side * .055f, y - .025f, .119f), bone);
                }
            }
            Part(root, PrimitiveType.Cube, new Vector3(0, 1.22f, .106f), new Vector3(.1f, .32f, .08f), bone);
            Part(root, PrimitiveType.Cube, new Vector3(-.11f, .91f, .105f), new Vector3(.24f, .13f, .055f), sash).localRotation = Quaternion.Euler(0, 0, -12);
            if (kind == RaiderKind.Warder)
                Part(root, PrimitiveType.Cube, new Vector3(0, 1.25f, .09f), new Vector3(.43f, .29f, .19f), steel);
            if (boss)
                for (int side = -1; side <= 1; side += 2)
                    Part(root, PrimitiveType.Sphere, new Vector3(side * .27f, 1.41f, 0), new Vector3(.2f, .12f, .2f), gilt);
            foe.Head = Joint(root, "Skull", new Vector3(0, 1.57f, .018f));
            Part(foe.Head, PrimitiveType.Sphere, Vector3.up * .09f, new Vector3(.32f, .34f, .29f), bone);
            Part(foe.Head, PrimitiveType.Cube, new Vector3(0, -.046f, .048f), new Vector3(.19f, .12f, .16f), bone);
            Part(foe.Head, PrimitiveType.Cube, new Vector3(0, -.04f, .132f), new Vector3(.15f, .026f, .02f), dark);
            Part(foe.Head, PrimitiveType.Cube, new Vector3(0, .184f, .016f), new Vector3(.34f, .078f, .31f),
                kind == RaiderKind.Warder ? steel : sash);
            if (boss)
                for (int spike = -2; spike <= 2; spike++)
                    Part(foe.Head, PrimitiveType.Cube, new Vector3(spike * .068f, .27f + (2 - Mathf.Abs(spike)) * .025f, .02f),
                        new Vector3(.034f, .1f + (2 - Mathf.Abs(spike)) * .05f, .034f), gilt).localRotation = Quaternion.Euler(0, 0, -spike * 9);
            for (int side = -1; side <= 1; side += 2)
            {
                Part(foe.Head, PrimitiveType.Sphere, new Vector3(.074f * side, .079f, .129f), new Vector3(.084f, .081f, .053f), dark);
                Part(foe.Head, PrimitiveType.Sphere, new Vector3(.074f * side, .081f, .157f), Vector3.one * (boss ? .05f : .034f), eyes);
                var leg = Joint(root, "Leg", new Vector3(side * .13f, .88f, 0));
                Part(leg, PrimitiveType.Capsule, new Vector3(0, -.218f, 0), new Vector3(.091f, .24f, .092f), bone);
                Part(leg, PrimitiveType.Sphere, new Vector3(0, -.444f, .017f), Vector3.one * .112f, bone);
                var shin = Joint(leg, "Shin", new Vector3(0, -.444f, .017f));
                Part(shin, PrimitiveType.Capsule, new Vector3(0, -.199f, -.017f), new Vector3(.069f, .21f, .077f), bone);
                Part(shin, PrimitiveType.Sphere, new Vector3(0, -.397f, .041f), new Vector3(.126f, .07f, .22f), leather);
                var arm = Joint(root, "Arm", new Vector3(side * .252f, 1.36f, 0));
                arm.localRotation = Quaternion.Euler(-16, 0, side * 12);
                Part(arm, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .129f, bone);
                Part(arm, PrimitiveType.Capsule, new Vector3(0, -.17f, 0), new Vector3(.083f, .18f, .08f), bone);
                Part(arm, PrimitiveType.Capsule, new Vector3(0, -.405f, .057f), new Vector3(.071f, .15f, .08f), bone).localRotation = Quaternion.Euler(-25, 0, 0);
                if (side > 0)
                {
                    foe.RightLeg = leg;
                    foe.RightShin = shin;
                    foe.SwordArm = arm;
                    var blade = Cutlass(arm, steel, brass, leather,
                        kind == RaiderKind.Skirmisher ? .43f : kind == RaiderKind.Warder ? .78f : .66f);
                    blade.localPosition = new Vector3(0, -.51f, .12f);
                    blade.localRotation = Quaternion.Euler(105, 0, 0);
                }
                else
                {
                    foe.LeftLeg = leg;
                    foe.LeftShin = shin;
                    foe.FreeArm = arm;
                    if (kind == RaiderKind.Warder)
                    {
                        var shield = Joint(arm, "Iron warder's shield", new Vector3(0, -.37f, .115f));
                        Part(shield, PrimitiveType.Sphere, Vector3.zero, new Vector3(.49f, .58f, .105f), steel);
                        Part(shield, PrimitiveType.Sphere, Vector3.forward * .061f, new Vector3(.385f, .47f, .045f), dark);
                        Part(shield, PrimitiveType.Sphere, Vector3.forward * .087f, new Vector3(.147f, .147f, .081f), brass);
                    }
                }
            }
            foe.Flash = Part(foe.Head, PrimitiveType.Sphere, Vector3.up * .39f, Vector3.one * .103f, flare);
            foe.Flash.gameObject.SetActive(false);
            var body = Joint(root, "Animated bones", Vector3.zero);
            while (root.childCount > 1) root.GetChild(0).SetParent(body, false);
            body.localPosition = Vector3.down * .57f;
            foe.Body = body;
            var torso = body.gameObject.AddComponent<CapsuleCollider>();
            torso.center = new Vector3(0, .83f, .018f);
            torso.radius = kind == RaiderKind.Warder ? .28f : .24f;
            torso.height = 1.6f;
            torso.isTrigger = true;
            foe.TorsoTarget = torso;
            var skull = foe.Head.gameObject.AddComponent<SphereCollider>();
            skull.center = new Vector3(0, .049f, .02f);
            skull.radius = .19f;
            skull.isTrigger = true;
            foe.SkullTarget = skull;
            targets.Add(torso, foe);
            targets.Add(skull, foe);
            effects.Burst(RaidCue.Wave, at + Vector3.up * .14f, Vector3.up, false);
            foe.MaximumHealth = foe.Health;
            if (boss)
            {
                root.localScale = Vector3.one * WardenScale;
                effects.Burst(RaidCue.Collapse, at + Vector3.up * .3f, Vector3.up);
                warden = foe;
                BossName = WardenTitle;
                BossHealthFraction = 1;
                BossActive = true;
            }
            BuildEnemyHealthBar(foe);
            RefreshHits(foe);
            enemies.Add(foe);
        }

        private void BuildEnemyHealthBar(Raider foe)
        {
            var bar = new GameObject("Skeleton health bar", typeof(RectTransform), typeof(Canvas));
            bar.transform.SetParent(foe.Root, false);
            bar.transform.localPosition = Vector3.up * 2.14f;
            bar.transform.localScale = Vector3.one * .01f;
            bar.transform.rotation = Billboard;
            var canvas = bar.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = ViewCamera;
            bar.GetComponent<RectTransform>().sizeDelta = foe.Boss ? new Vector2(82f, 15f) : new Vector2(76f, 10f);
            foe.HealthBar = bar.transform;

            var border = new GameObject("Brass border", typeof(RectTransform), typeof(Image));
            border.transform.SetParent(bar.transform, false);
            var borderRect = border.GetComponent<RectTransform>();
            borderRect.anchorMin = Vector2.zero;
            borderRect.anchorMax = Vector2.one;
            borderRect.offsetMin = borderRect.offsetMax = Vector2.zero;
            border.GetComponent<Image>().color = new Color(.65f, .44f, .20f);
            border.GetComponent<Image>().raycastTarget = false;

            var track = new GameObject("Health track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(border.transform, false);
            var trackRect = track.GetComponent<RectTransform>();
            trackRect.anchorMin = Vector2.zero;
            trackRect.anchorMax = Vector2.one;
            trackRect.offsetMin = Vector2.one * 1.5f;
            trackRect.offsetMax = Vector2.one * -1.5f;
            track.GetComponent<Image>().color = new Color(.055f, .035f, .025f);
            track.GetComponent<Image>().raycastTarget = false;

            var fill = new GameObject("Remaining health", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            foe.HealthFill = fill.GetComponent<RectTransform>();
            foe.HealthFill.anchorMin = Vector2.zero;
            foe.HealthFill.anchorMax = Vector2.one;
            foe.HealthFill.offsetMin = foe.HealthFill.offsetMax = Vector2.zero;
            fill.GetComponent<Image>().color = foe.Boss ? new Color(.62f, .14f, .78f) : new Color(.78f, .18f, .12f);
            fill.GetComponent<Image>().raycastTarget = false;

            // "3 hits" readout: how many swings of the current sword this skeleton still needs.
            var hits = new GameObject("Hits to defeat", typeof(RectTransform), typeof(TextMeshProUGUI));
            hits.transform.SetParent(bar.transform, false);
            var hitsRect = hits.GetComponent<RectTransform>();
            hitsRect.anchorMin = hitsRect.anchorMax = new Vector2(.5f, 1f);
            hitsRect.pivot = new Vector2(.5f, 0f);
            hitsRect.anchoredPosition = new Vector2(0, 1.5f);
            hitsRect.sizeDelta = new Vector2(foe.Boss ? 180f : 110f, 14f);
            var label = hits.GetComponent<TextMeshProUGUI>();
            if (TMP_Settings.defaultFontAsset != null) label.font = TMP_Settings.defaultFontAsset;
            label.fontSize = 11;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Bottom;
            label.color = new Color(1f, .92f, .72f);
            label.raycastTarget = false;
            foe.HitsLabel = label;
        }

        private void RefreshHits(Raider foe)
        {
            if (foe.HitsLabel == null) return;
            int hits = Mathf.CeilToInt(foe.Health / (float)StrikeDamage);
            foe.HitsLabel.text = foe.Boss ? WardenTitle + "  -  " + hits + (hits == 1 ? " hit" : " hits") :
                hits == 1 ? "1 hit" : hits + " hits";
        }

        private void RefreshHitLabels()
        {
            foreach (var foe in enemies) RefreshHits(foe);
        }

        // ---------------- floating damage numbers ----------------
        private void SpawnFloater(Raider foe, int amount, int style)
        {
            var go = new GameObject(style == 1 ? "Critical hit number" : "Hit number", typeof(TextMeshPro));
            go.transform.SetParent(player.parent, false);
            var text = go.GetComponent<TextMeshPro>();
            if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
            text.rectTransform.sizeDelta = new Vector2(8f, 1.5f);
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.text = style == 1 ? "CRIT " + amount + "!" : amount.ToString();
            text.color = style == 1 ? new Color(1f, .8f, .18f) : style == 2 ? new Color(.78f, .55f, 1f) : new Color(1f, .97f, .9f);
            float size = style == 1 ? 4.4f : style == 2 ? 3.6f : 2.8f;
            text.fontSize = size;
            var origin = foe.Root.position + Vector3.up * (2.5f * foe.Root.localScale.y) +
                Billboard * new Vector3(UnityEngine.Random.Range(-.25f, .25f), 0, 0);
            go.transform.SetPositionAndRotation(origin, Billboard);
            floaters.Add(new Floater { Text = text, Origin = origin, Size = size });
        }

        private void UpdateFloaters(float dt)
        {
            var facing = Billboard;
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var floater = floaters[i];
                floater.Age += dt;
                float t = floater.Age / FloaterLife;
                if (floater.Text == null || t >= 1)
                {
                    if (floater.Text != null) UnityEngine.Object.Destroy(floater.Text.gameObject);
                    floaters.RemoveAt(i);
                    continue;
                }
                floater.Text.transform.SetPositionAndRotation(floater.Origin + Vector3.up * (.7f * (1 - (1 - t) * (1 - t))), facing);
                floater.Text.fontSize = floater.Size * (1 + .35f * Mathf.Max(0, 1 - t * 7));
                floater.Text.alpha = 1 - Mathf.SmoothStep(0, 1, (t - .5f) / .5f);
            }
        }

        private void Rib(Transform root, Vector3 a, Vector3 b, Material material)
        {
            var rib = Part(root, PrimitiveType.Capsule, (a + b) * .5f,
                new Vector3(.041f, Vector3.Distance(a, b) * .56f, .041f), material);
            rib.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
        }

        private Transform Cutlass(Transform parent, Material edge, Material hilt, Material grip, float size,
            float length = 1, float width = 1, float guard = 1)
        {
            var root = Joint(parent, "Cutlass", Vector3.zero);
            root.localScale = Vector3.one * size;
            Part(root, PrimitiveType.Capsule, new Vector3(0, .03f, 0), new Vector3(.075f, .15f, .073f), grip);
            Part(root, PrimitiveType.Sphere, new Vector3(0, -.098f, 0), new Vector3(.105f, .09f, .105f), hilt);
            Part(root, PrimitiveType.Cube, new Vector3(0, .187f, 0), new Vector3(.29f * guard, .049f, .10f), hilt);
            Part(root, PrimitiveType.Cube, new Vector3(-.131f * guard, .067f, 0), new Vector3(.047f, .25f, .057f), hilt).localRotation = Quaternion.Euler(0, 0, 14);
            for (int i = 0; i < 4; i++)
                Part(root, PrimitiveType.Cylinder, new Vector3(0, -.04f + i * .044f, 0),
                    new Vector3(.088f, .008f, .087f), dark).localRotation = Quaternion.Euler(0, 0, 11);
            Part(root, PrimitiveType.Sphere, new Vector3(.143f * guard, .183f, 0), Vector3.one * .072f, hilt);
            Part(root, PrimitiveType.Sphere, new Vector3(-.143f * guard, .183f, 0), Vector3.one * .072f, hilt);
            if (edge == blades[2] || edge == blades[3])
            {
                var inlay = edge == blades[3] ? eyes : brass;
                for (int i = 0; i < 3; i++)
                    for (int sign = -1; sign <= 1; sign += 2)
                        Part(root, PrimitiveType.Cube, new Vector3(.009f + i * .009f, .2f + (.14f + i * .11f) * length, sign * .012f),
                            new Vector3(.018f, .018f, .007f), inlay).localRotation = Quaternion.Euler(0, 0, 45);
            }
            var blade = new GameObject("Beveled steel", typeof(MeshFilter), typeof(MeshRenderer));
            blade.transform.SetParent(root, false);
            blade.GetComponent<MeshFilter>().sharedMesh = bladeMesh;
            blade.GetComponent<MeshRenderer>().sharedMaterial = edge;
            // Stretch from the guard (y = .2) so a short blade still meets the crossguard.
            blade.transform.localPosition = Vector3.up * (.2f * (1 - length));
            blade.transform.localScale = new Vector3(width, length, width);
            return root;
        }

        private static Mesh BuildBlade()
        {
            var rings = new[] { new Vector3(0, .2f, .048f), new Vector3(.014f, .45f, .061f),
                new Vector3(.042f, .72f, .073f), new Vector3(.079f, .89f, .047f),
                new Vector3(.125f, 1.005f, .001f) };
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            Vector3 Corner(Vector3 ring, int side)
            {
                float half = ring.z;
                if (side == 0) return new Vector3(ring.x - half, ring.y, 0);
                if (side == 1) return new Vector3(ring.x, ring.y, half * .23f);
                if (side == 2) return new Vector3(ring.x + half, ring.y, 0);
                return new Vector3(ring.x, ring.y, -half * .23f);
            }
            for (int i = 0; i < rings.Length - 1; i++)
                for (int side = 0; side < 4; side++)
                {
                    int next = (side + 1) % 4, start = vertices.Count;
                    vertices.Add(Corner(rings[i], side));
                    vertices.Add(Corner(rings[i], next));
                    vertices.Add(Corner(rings[i + 1], next));
                    vertices.Add(Corner(rings[i + 1], side));
                    indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
            var mesh = new Mesh { name = "Cutlass blade bevels" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Transform Joint(Transform parent, string label, Vector3 position)
        {
            var joint = new GameObject(label).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            return joint;
        }

        private static Transform Part(Transform parent, PrimitiveType type, Vector3 position, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            UnityEngine.Object.Destroy(collider);
            part.GetComponent<Renderer>().sharedMaterial = material;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            return part.transform;
        }

        private void RemoveTargets(Raider foe)
        {
            if (foe.TorsoTarget != null)
            {
                targets.Remove(foe.TorsoTarget);
                foe.TorsoTarget.enabled = false;
            }

            if (foe.SkullTarget != null)
            {
                targets.Remove(foe.SkullTarget);
                foe.SkullTarget.enabled = false;
            }

            if (aimedRaider == foe) aimedRaider = null;
        }

        private void ClearEnemies()
        {
            foreach (var foe in enemies)
            {
                RemoveTargets(foe);
                if (foe.Root != null)
                    UnityEngine.Object.Destroy(foe.Root.gameObject);
            }

            enemies.Clear();
            targets.Clear();
            aimedRaider = null;
            ClearWarden();
        }

        private void Collapse(Raider foe, Vector3 push)
        {
            effects.Burst(RaidCue.Collapse, foe.Root.position + Vector3.up, push);
            foe.Flash.gameObject.SetActive(false);
            var playerCollider = player.GetComponent<Collider>();
            var colliders = new List<Collider>(6);
            Drop(foe.Head, new Vector3(0, .06f, 0), new Vector3(.28f, .32f, .26f));
            Drop(foe.SwordArm, Vector3.down * .24f, new Vector3(.13f, .5f, .15f));
            Drop(foe.FreeArm, Vector3.down * .24f, new Vector3(.13f, .5f, .15f));
            Drop(foe.LeftLeg, Vector3.down * .42f, new Vector3(.13f, .81f, .14f));
            Drop(foe.RightLeg, Vector3.down * .42f, new Vector3(.13f, .81f, .14f));
            Drop(foe.Body, Vector3.up * 1.13f, new Vector3(.41f, .5f, .24f));
            UnityEngine.Object.Destroy(foe.Root.gameObject);

            void Drop(Transform segment, Vector3 center, Vector3 bounds)
            {
                var go = segment.gameObject;
                segment.SetParent(player.parent, true);
                go.name = "Fallen " + go.name;
                go.layer = 2; // Ignore Raycast: fallen bones never block a swing or pursuit.
                var collider = go.AddComponent<BoxCollider>();
                collider.center = center;
                collider.size = bounds;
                if (playerCollider != null) Physics.IgnoreCollision(playerCollider, collider);
                foreach (var other in colliders) Physics.IgnoreCollision(other, collider);
                colliders.Add(collider);
                var body = go.AddComponent<Rigidbody>();
                body.mass = .65f;
                body.angularDamping = .35f;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.AddForce(push * UnityEngine.Random.Range(.55f, 1.5f) + Vector3.up * UnityEngine.Random.Range(.6f, 1.3f)
                    + UnityEngine.Random.insideUnitSphere * .6f, ForceMode.VelocityChange);
                body.AddTorque(UnityEngine.Random.insideUnitSphere * 9, ForceMode.VelocityChange);
                debris.Add(go);
                UnityEngine.Object.Destroy(go, 6f);
            }
        }

        private void ClearDebris()
        {
            foreach (var part in debris)
                if (part != null) UnityEngine.Object.Destroy(part);
            debris.Clear();
            foreach (var floater in floaters)
                if (floater.Text != null) UnityEngine.Object.Destroy(floater.Text.gameObject);
            floaters.Clear();
        }

        public void Clear()
        {
            ClearEnemies();
            ClearDebris();
            DiscardSword();
            swing = poseTimer = 0;
            strikePending = false;
            SwiftnessRemaining = MightRemaining = invulnerable = 0;
            RevivedThisTick = false;
        }

        // ---------------------------------------------------------------------------------
        // Combat upgrade API (contract shared with the raid HUD in BlacksmithWorkshopRaid.cs).
        // The members below are the agreed surface. Bodies marked STUB are placeholders that
        // the combat work replaces; signatures must stay the same.
        // ---------------------------------------------------------------------------------

        public enum PotionKind { Healing, Swiftness, Might }

        public const int MaxEnergy = 100;

        /// <summary>Set every frame by the raid loop: true while the player is off the ground (jump crits).</summary>
        public bool PlayerAirborne { get; set; }

        /// <summary>Arcane energy, 0..MaxEnergy. Fills from hits and kills; spent by <see cref="TrySuperMove"/>.</summary>
        public int Energy { get; private set; }

        public int HealingPotions { get; private set; }
        public int SwiftnessPotions { get; private set; }
        public int MightPotions { get; private set; }

        /// <summary>Seconds left on the Swiftness / Might effects (0 when inactive).</summary>
        public float SwiftnessRemaining { get; private set; }
        public float MightRemaining { get; private set; }

        /// <summary>Movement multiplier the raid loop applies to walking speed (Swiftness potion).</summary>
        public float SpeedMultiplier => SwiftnessRemaining > 0 ? 1.45f : 1f;

        /// <summary>True for one Tick after a healing potion automatically saved the player from death.</summary>
        public bool RevivedThisTick { get; private set; }

        /// <summary>Boss state for the HUD boss bar.</summary>
        public bool BossActive { get; private set; }
        public float BossHealthFraction { get; private set; }
        public string BossName { get; private set; } = "";

        /// <summary>Sword tier 0..3 derived from the forged damage (0 = dagger, 3 = gem greatsword).</summary>
        public int SwordTier => Mathf.Clamp((damage - 16) / 8, 0, 3);

        /// <summary>Raised when the player lands a hit: world position, damage dealt, critical?</summary>
        public event Action<Vector3, int, bool> PlayerHit;

        /// <summary>Drink a potion. Returns false when none are left or the effect cannot apply.</summary>
        public bool DrinkPotion(PotionKind kind)
        {
            if (Health <= 0 || ended) return false;
            Color tint;
            switch (kind)
            {
                case PotionKind.Healing:
                    if (HealingPotions <= 0 || Health >= MaxHealth) return false;
                    HealingPotions--;
                    RecoverHealth(45);
                    tint = new Color(1f, .35f, .45f, .7f);
                    break;
                case PotionKind.Swiftness:
                    // Refused while already active so a second press never wastes a potion.
                    if (SwiftnessPotions <= 0 || SwiftnessRemaining > 0) return false;
                    SwiftnessPotions--;
                    SwiftnessRemaining = 12;
                    tint = new Color(.35f, .9f, 1f, .7f);
                    break;
                default:
                    if (MightPotions <= 0 || MightRemaining > 0) return false;
                    MightPotions--;
                    MightRemaining = 12;
                    RefreshHitLabels();
                    tint = new Color(1f, .62f, .18f, .7f);
                    break;
            }
            effects.Play(RaidCue.Potion);
            effects.Burst(RaidCue.Potion, camera.position + camera.forward * .8f - Vector3.up * .3f, Vector3.up, false, tint);
            return true;
        }

        /// <summary>Unleash the Arcane Burst when energy is full. Returns false if not ready.</summary>
        public bool TrySuperMove()
        {
            if (ended || sword == null || Health <= 0 || Energy < MaxEnergy) return false;
            Energy = 0;
            Vector3 centre = player.position;
            effects.Shockwave(centre + Vector3.up * .1f, ArcaneRadius);
            hitPause = .1f;
            recoil = 1;
            int blast = StrikeDamage * 2;
            // Copy: defeated raiders are removed from the list while the blast resolves.
            foreach (var foe in enemies.ToArray())
            {
                if (foe.Health <= 0 || foe.Root == null) continue;
                Vector3 away = foe.Root.position - centre;
                away.y = 0;
                if (away.sqrMagnitude > ArcaneRadius * ArcaneRadius) continue;
                Vector3 push = away.sqrMagnitude > .0001f ? away.normalized : camera.forward;
                // Knock back, stopping at walls and pillars.
                for (int step = 0; step < (foe.Boss ? 2 : 5); step++)
                    if (!TryStep(foe, push, .28f)) break;
                var contact = foe.Root.position + Vector3.up * (1.2f * foe.Root.localScale.y);
                Wound(foe, blast, 2, contact, push * 2.2f + Vector3.up, 1.1f);
            }
            return true;
        }

        private void RaisePlayerHit(Vector3 at, int amount, bool critical) => PlayerHit?.Invoke(at, amount, critical);
    }
}
