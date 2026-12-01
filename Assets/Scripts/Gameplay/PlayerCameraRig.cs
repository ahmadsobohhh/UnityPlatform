using UnityEngine;

namespace ImagineQuest.Gameplay
{
    /// <summary>
    /// Switches a first-person head pivot between first and third person. The head pivot keeps
    /// aiming, interaction and combat logic; only the child camera (the "eye") moves back on a
    /// collision-aware boom, and the student's avatar is shown in third person.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class PlayerCameraRig : MonoBehaviour
    {
        // Centred behind the head: combat and interactions aim from the head, so a sideways
        // offset would make the crosshair miss targets it sits on.
        private static readonly Vector3 ThirdPersonOffset = new Vector3(0f, .3f, -2.4f);
        private const float AvatarHeight = 1.72f;
        // A held sword is drawn slightly smaller on the avatar than in the first-person view.
        private const float ThirdPersonSwordScale = .9f;
        // The simple capsule figure swings its sword about this shoulder point (player space).
        private static readonly Vector3 CapsuleShoulder = new Vector3(.34f, 1.34f, .02f);
        private const float CapsuleArm = .62f;
        // Elbows bend outwards, down and back (avatar space, in arm lengths).
        private static readonly Vector3 ElbowHint = new Vector3(.9f, -.8f, -.45f);

        // Third-person poses: hand targets relative to the right shoulder in arm lengths
        // (x right, y up, z forward of the avatar) and the blade's direction.
        private static readonly SwordKey ThirdPersonReady = new SwordKey(new Vector3(.08f, -.62f, .5f),
            new Vector3(-.08f, .72f, .69f), new Vector3(0, -.69f, .72f));
        private static readonly SwordKey ThirdPersonGuard = new SwordKey(new Vector3(-.32f, -.12f, .62f),
            new Vector3(-1f, .18f, .12f), new Vector3(0, .35f, 1f));
        private static readonly SwordSlash[] ThirdPersonSlashes =
        {
            // Forehand: right shoulder, down across the body to the left hip.
            SwordSlash.Through(new Vector3(.38f, .42f, -.02f), new Vector3(.35f, .55f, -.75f),
                new Vector3(-.12f, -.04f, .9f), new Vector3(-.5f, .08f, .86f),
                new Vector3(-.62f, -.58f, .35f), new Vector3(-.7f, -.6f, .25f)),
            // Backhand: from the left shoulder out to the right side.
            SwordSlash.Through(new Vector3(-.55f, .28f, .3f), new Vector3(-.4f, .6f, -.7f),
                new Vector3(.22f, -.04f, .88f), new Vector3(.5f, .08f, .86f),
                new Vector3(.58f, -.6f, .12f), new Vector3(.72f, -.6f, -.2f)),
            // Overhead slam for a jumping (critical) strike.
            SwordSlash.Through(new Vector3(.12f, .82f, .04f), new Vector3(0, .5f, -.87f),
                new Vector3(0, .06f, .92f), new Vector3(0, .25f, .97f),
                new Vector3(.02f, -.66f, .52f), new Vector3(0, -.75f, .65f)),
        };

        private Transform head, eye;
        private Camera eyeCamera;
        private CharacterController body;
        private GameObject avatar;
        private Animator animator;
        private Renderer[] avatarRenderers;
        private Transform upperArm, lowerArm, rightHand, weaponSocket;
        private float boomDistance;
        private Vector3 lastPosition;
        private readonly RaycastHit[] hits = new RaycastHit[8];
        private readonly System.Collections.Generic.HashSet<string> floatParameters = new System.Collections.Generic.HashSet<string>();
        private readonly System.Collections.Generic.HashSet<string> boolParameters = new System.Collections.Generic.HashSet<string>();

        public Camera Camera => eyeCamera;

        /// <summary>The third-person avatar's Animator (null until third person is first shown, or for the capsule figure).</summary>
        public Animator AvatarAnimator => animator;

        /// <summary>
        /// The humanoid avatar's right-hand bone, or the sword mount beside the simple capsule figure.
        /// Null until the avatar exists (third person has been selected at least once).
        /// </summary>
        public Transform RightHand => rightHand != null ? rightHand : weaponSocket;

        public bool IsThirdPerson => GameplaySettings.Perspective == CameraPerspective.ThirdPerson;

        /// <summary>Raised after a settings change (perspective, field of view) has been applied.</summary>
        public event System.Action PerspectiveApplied;

        /// <summary>Where a held sword's grip is parented in third person (grip space: +Y blade, -X leading edge).</summary>
        internal Transform WeaponSocket => weaponSocket;

        /// <summary>The weapon whose swing the avatar's arm follows in third person.</summary>
        internal IHeldWeapon HeldWeapon { get; set; }

        /// <summary>Moves the camera from <paramref name="headPivot"/> onto a new child eye and applies settings.</summary>
        public static PlayerCameraRig Attach(CharacterController player, Transform headPivot)
        {
            var rig = player.gameObject.AddComponent<PlayerCameraRig>();
            rig.body = player;
            rig.head = headPivot;
            var existing = headPivot.GetComponent<Camera>();
            var eyeObject = new GameObject("Player Eye");
            eyeObject.tag = "MainCamera";
            eyeObject.transform.SetParent(headPivot, false);
            rig.eye = eyeObject.transform;
            rig.eyeCamera = eyeObject.AddComponent<Camera>();
            if (existing != null)
            {
                rig.eyeCamera.CopyFrom(existing);
                DestroyImmediate(existing);
            }
            headPivot.tag = "Untagged";
            var listener = headPivot.GetComponent<AudioListener>();
            if (listener != null) DestroyImmediate(listener);
            eyeObject.AddComponent<AudioListener>();
            rig.lastPosition = player.transform.position;
            GameplaySettings.Changed += rig.Apply;
            rig.Apply();
            return rig;
        }

        private void Apply()
        {
            if (eyeCamera == null) return;
            eyeCamera.fieldOfView = GameplaySettings.ActiveFov;
            bool third = GameplaySettings.Perspective == CameraPerspective.ThirdPerson;
            if (third && avatar == null) CreateAvatar();
            if (avatarRenderers != null)
                foreach (var renderer in avatarRenderers)
                    if (renderer != null) renderer.forceRenderingOff = !third;
            if (!third)
            {
                eye.localPosition = Vector3.zero;
                eye.localRotation = Quaternion.identity;
                boomDistance = 0;
            }
            // Lets a held sword move between the first-person view and the avatar's hand at once.
            PerspectiveApplied?.Invoke();
        }

        private void CreateAvatar()
        {
            try
            {
                if (ImagineQuest.Characters.StudentCharacterCatalog.Load() != null)
                {
                    var appearance = ImagineQuest.Characters.StudentAppearance.FromAvatarId(StudentAvatarIdentity.AvatarId);
                    avatar = ImagineQuest.Characters.StudentCharacterAvatar.Create(transform, appearance, 1f).gameObject;
                }
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("Third-person avatar unavailable, using a simple figure. " + error.Message);
                avatar = null;
            }
            if (avatar == null)
            {
                avatar = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                avatar.transform.SetParent(transform, false);
                avatar.transform.localPosition = Vector3.up * .9f;
                avatar.transform.localScale = new Vector3(.55f, .9f, .55f);
            }
            avatar.name = "Third Person Avatar";
            foreach (var collider in avatar.GetComponentsInChildren<Collider>(true)) Destroy(collider);
            avatarRenderers = avatar.GetComponentsInChildren<Renderer>(true);
            animator = avatar.GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null)
                foreach (var parameter in animator.parameters)
                {
                    if (parameter.type == AnimatorControllerParameterType.Float) floatParameters.Add(parameter.name);
                    else if (parameter.type == AnimatorControllerParameterType.Bool) boolParameters.Add(parameter.name);
                }
            FitAvatar();
            BuildWeaponSocket();
        }

        private void FitAvatar()
        {
            if (avatarRenderers == null || avatarRenderers.Length == 0 || animator == null) return;
            var bounds = avatarRenderers[0].bounds;
            foreach (var renderer in avatarRenderers) bounds.Encapsulate(renderer.bounds);
            if (bounds.size.y > .1f) avatar.transform.localScale *= AvatarHeight / bounds.size.y;
            CelestialClockQuestBootstrap.AlignVisualFeetToPlayerRoot(avatar, transform);
            // The controller rests skinWidth above the ground; drop the feet by that much so they touch it.
            if (body != null) avatar.transform.position += Vector3.down * body.skinWidth;
        }

        // A socket inside the right fist whose axes match a sword grip: +Y along the blade (out of the
        // thumb side of the fist), -X towards the knuckles (the leading edge), at world scale.
        private void BuildWeaponSocket()
        {
            if (animator != null && animator.isHuman)
            {
                upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                lowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            }
            if (upperArm == null || lowerArm == null || rightHand == null)
            {
                upperArm = lowerArm = rightHand = null;
                weaponSocket = new GameObject("Sword mount").transform;
                weaponSocket.SetParent(transform, false);
                weaponSocket.localPosition = CapsuleShoulder + ThirdPersonReady.Position * CapsuleArm;
                weaponSocket.localRotation = ThirdPersonReady.Rotation;
                weaponSocket.localScale = Vector3.one * ThirdPersonSwordScale;
                return;
            }
            // Proximal finger bones sit at fixed offsets in the hand's space, whatever the animation does.
            var middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var index = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var little = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            float unit = 1f / Mathf.Max(.0001f, Mathf.Abs(rightHand.lossyScale.x));
            var knuckle = middle != null ? middle : index != null ? index : little;
            Vector3 knuckles = knuckle != null ? rightHand.InverseTransformPoint(knuckle.position)
                : rightHand.InverseTransformDirection(rightHand.position - lowerArm.position).normalized * (.08f * unit);
            Vector3 fingers = knuckles.normalized;
            // Little finger towards index is the thumb side; at bind pose (T-pose) that is the avatar's forward.
            Vector3 thumbSide = index != null && little != null
                ? rightHand.InverseTransformPoint(index.position) - rightHand.InverseTransformPoint(little.position)
                : rightHand.InverseTransformDirection(transform.forward);
            Vector3 blade = Vector3.ProjectOnPlane(thumbSide, fingers);
            if (blade.sqrMagnitude < 1e-8f) blade = Vector3.ProjectOnPlane(Vector3.up, fingers);
            if (blade.sqrMagnitude < 1e-8f) blade = Vector3.ProjectOnPlane(Vector3.forward, fingers);
            blade.Normalize();
            // For a right hand, fingers x thumb side points out of the palm.
            Vector3 palm = Vector3.Cross(fingers, blade);
            weaponSocket = new GameObject("Sword socket").transform;
            weaponSocket.SetParent(rightHand, false);
            weaponSocket.localPosition = knuckles * .62f + palm * (.028f * unit);
            weaponSocket.localRotation = Quaternion.LookRotation(Vector3.Cross(-fingers, blade), blade);
            weaponSocket.localScale = Vector3.one * (ThirdPersonSwordScale * unit);
        }

        private void LateUpdate()
        {
            if (eye == null || head == null) return;
            UpdateAnimator();
            if (GameplaySettings.Perspective != CameraPerspective.ThirdPerson) return;
            // After the Animator has written this frame's pose.
            PoseHeldWeapon();

            // Pull the eye back along the boom, stopping short of walls so it never clips through.
            Vector3 target = head.TransformPoint(ThirdPersonOffset);
            Vector3 direction = target - head.position;
            float wanted = direction.magnitude;
            float allowed = wanted;
            int count = Physics.SphereCastNonAlloc(head.position, .22f, direction / wanted, hits, wanted,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider == null || hits[i].transform.IsChildOf(transform)) continue;
                if (hits[i].distance <= 0) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(.25f, hits[i].distance - .05f));
            }
            boomDistance = allowed < boomDistance ? allowed : Mathf.MoveTowards(boomDistance, allowed, Time.deltaTime * 4f);
            eye.position = head.position + direction / wanted * boomDistance;
            eye.localRotation = Quaternion.identity;
        }

        // Holds the sword in a ready stance and drives the right arm through the same swing curve
        // the first-person view uses. Visual only: strikes are still aimed from the head.
        private void PoseHeldWeapon()
        {
            var weapon = HeldWeapon;
            if (weapon == null || weaponSocket == null) return;
            var held = weapon.Weapon;
            if (held == null || held.parent != weaponSocket) return;
            float pitch = Mathf.Clamp(Mathf.DeltaAngle(0, head.localEulerAngles.x), -50, 50) * .35f;
            var frame = transform.rotation * Quaternion.Euler(pitch, 0, 0);
            SwordMotion.Pose(weapon.SwingProgress, ThirdPersonSlashes[Mathf.Clamp(weapon.SwingStyle, 0, 2)],
                ThirdPersonReady.Position, ThirdPersonReady.Rotation, out var reach, out var grip, out _);
            float guard = Mathf.Clamp01(weapon.Guard);
            reach = Vector3.Lerp(reach, ThirdPersonGuard.Position, guard);
            grip = Quaternion.Slerp(grip, ThirdPersonGuard.Rotation, guard);
            var swordRotation = frame * grip;
            if (rightHand == null)
            {
                // Simple figure: the mount swings about a shoulder point at the capsule's right side.
                weaponSocket.SetPositionAndRotation(transform.TransformPoint(CapsuleShoulder) + frame * (reach * CapsuleArm), swordRotation);
                return;
            }
            Vector3 shoulder = upperArm.position;
            float upper = Vector3.Distance(shoulder, lowerArm.position);
            float lower = Vector3.Distance(lowerArm.position, rightHand.position);
            float arm = upper + lower;
            if (upper < .001f || lower < .001f) return;
            SolveArm(shoulder + frame * (reach * arm), shoulder + frame * (ElbowHint * arm), upper, lower);
            rightHand.rotation = swordRotation * Quaternion.Inverse(weaponSocket.localRotation);
        }

        // Two-bone IK: bends the elbow towards the pole so the wrist reaches the target.
        private void SolveArm(Vector3 target, Vector3 pole, float upper, float lower)
        {
            Vector3 shoulder = upperArm.position;
            Vector3 toTarget = target - shoulder;
            Vector3 direction = toTarget.sqrMagnitude > 1e-8f ? toTarget.normalized : transform.forward;
            float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upper - lower) + .001f, (upper + lower) * .999f);
            Vector3 bend = Vector3.ProjectOnPlane(pole - shoulder, direction);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(-transform.up, direction);
            bend.Normalize();
            float cos = Mathf.Clamp((upper * upper + distance * distance - lower * lower) / (2 * upper * distance), -1, 1);
            Vector3 elbow = shoulder + direction * (cos * upper) + bend * (Mathf.Sqrt(1 - cos * cos) * upper);
            upperArm.rotation = Quaternion.FromToRotation(lowerArm.position - shoulder, elbow - shoulder) * upperArm.rotation;
            lowerArm.rotation = Quaternion.FromToRotation(rightHand.position - lowerArm.position,
                shoulder + direction * distance - lowerArm.position) * lowerArm.rotation;
        }

        private void UpdateAnimator()
        {
            if (animator == null || !animator.isActiveAndEnabled) { lastPosition = transform.position; return; }
            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            float dt = Mathf.Max(Time.deltaTime, .0001f);
            float speed = new Vector2(delta.x, delta.z).magnitude / dt;
            float blend = speed < .1f ? 0 : speed < 3.2f ? speed / 2.8f : 1f + (speed - 2.8f) / 1.2f;
            bool grounded = body == null || body.isGrounded;
            SetFloat("Speed", Mathf.Clamp(blend, 0, 2));
            SetFloat("inputMagnitude", Mathf.Clamp01(speed / 2.8f));
            SetBool("isGrounded", grounded);
            SetBool("isIdling", speed < .1f);
            SetBool("isJumping", !grounded && delta.y > 0);
            SetBool("isFalling", !grounded && delta.y <= 0);
        }

        private void SetFloat(string name, float value)
        {
            if (floatParameters.Contains(name)) animator.SetFloat(name, value);
        }

        private void SetBool(string name, bool value)
        {
            if (boolParameters.Contains(name)) animator.SetBool(name, value);
        }

        private void OnDestroy()
        {
            GameplaySettings.Changed -= Apply;
        }
    }

    /// <summary>A sword the player holds; the camera rig poses the avatar's arm from it in third person.</summary>
    internal interface IHeldWeapon
    {
        /// <summary>The sword's grip root (null when no sword is equipped).</summary>
        Transform Weapon { get; }
        /// <summary>0 when idle, otherwise 0..1 through the current swing.</summary>
        float SwingProgress { get; }
        /// <summary>0 forehand (right to left), 1 backhand (left to right), 2 overhead slam.</summary>
        int SwingStyle { get; }
        /// <summary>0..1 blend into the blocking pose.</summary>
        float Guard { get; }
    }

    /// <summary>One sword pose: grip position and blade orientation (+Y blade, -X leading edge).</summary>
    internal readonly struct SwordKey
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;

        public SwordKey(Vector3 position, Vector3 along, Vector3 lead)
        {
            Position = position;
            Rotation = SwordMotion.Blade(along, lead);
        }
    }

    /// <summary>Wind-up, impact and follow-through poses of one slash; the grip travels a curved path.</summary>
    internal readonly struct SwordSlash
    {
        public readonly SwordKey Wind, Impact, Follow;
        private readonly Vector3 control;

        public SwordSlash(SwordKey wind, SwordKey impact, SwordKey follow)
        {
            Wind = wind;
            Impact = impact;
            Follow = follow;
            // Quadratic Bezier control point that puts the grip on the impact pose at ImpactArc.
            const float t = SwordMotion.ImpactArc;
            control = (impact.Position - (1 - t) * (1 - t) * wind.Position - t * t * follow.Position) / (2 * t * (1 - t));
        }

        /// <summary>Builds a slash whose leading edge always faces the way the blade is travelling.</summary>
        public static SwordSlash Through(Vector3 windGrip, Vector3 windBlade, Vector3 impactGrip, Vector3 impactBlade,
            Vector3 followGrip, Vector3 followBlade)
        {
            windBlade.Normalize();
            impactBlade.Normalize();
            followBlade.Normalize();
            return new SwordSlash(new SwordKey(windGrip, windBlade, impactBlade - windBlade),
                new SwordKey(impactGrip, impactBlade, followBlade - windBlade),
                new SwordKey(followGrip, followBlade, followBlade - impactBlade));
        }

        public void Sample(float arc, out Vector3 position, out Quaternion rotation)
        {
            float u = 1 - arc;
            position = u * u * Wind.Position + 2 * arc * u * control + arc * arc * Follow.Position;
            rotation = arc < SwordMotion.ImpactArc
                ? Quaternion.Slerp(Wind.Rotation, Impact.Rotation, arc / SwordMotion.ImpactArc)
                : Quaternion.Slerp(Impact.Rotation, Follow.Rotation, (arc - SwordMotion.ImpactArc) / (1 - SwordMotion.ImpactArc));
        }
    }

    /// <summary>
    /// Timing of a sword swing shared by the first-person view and the third-person avatar:
    /// a short wind-up, a fast slash that crosses the centre exactly when the strike resolves,
    /// a decelerating follow-through and a recovery back to the resting pose.
    /// </summary>
    internal static class SwordMotion
    {
        public const float WindEnd = .18f, FollowEnd = .74f, ImpactArc = .6f;
        /// <summary>Swing progress at which the strike resolves (the combat timing contract).</summary>
        public const float Impact = 1f - WorkshopRaidCombat.StrikeTime / WorkshopRaidCombat.SwingDuration;

        /// <summary>Grip rotation with the blade along <paramref name="along"/> and the leading edge towards <paramref name="lead"/>.</summary>
        public static Quaternion Blade(Vector3 along, Vector3 lead)
        {
            along.Normalize();
            Vector3 edge = Vector3.ProjectOnPlane(lead, along);
            if (edge.sqrMagnitude < 1e-6f) edge = Vector3.ProjectOnPlane(Vector3.forward, along);
            Vector3 x = -edge.normalized;
            return Quaternion.LookRotation(Vector3.Cross(x, along), along);
        }

        /// <summary>True during the fast part of the slash, when the swing trail should draw.</summary>
        public static bool TrailActive(float progress) => progress > WindEnd + .03f && progress < .66f;

        /// <summary>Position along the slash (0 wind-up pose, ImpactArc at the strike, 1 follow-through).</summary>
        public static float Arc(float progress)
        {
            if (progress <= Impact)
                return ImpactArc * Mathf.Pow(Mathf.Clamp01((progress - WindEnd) / (Impact - WindEnd)), 1.4f);
            float u = Mathf.Clamp01((progress - Impact) / (FollowEnd - Impact));
            return ImpactArc + (1 - ImpactArc) * (1 - Mathf.Pow(1 - u, 2.5f));
        }

        /// <summary>
        /// Samples the swing at <paramref name="progress"/> (0 or 1 = rest). <paramref name="recovery"/>
        /// runs 0..1 while returning to rest after the follow-through and is 0 otherwise.
        /// </summary>
        public static void Pose(float progress, in SwordSlash slash, Vector3 restPosition, Quaternion restRotation,
            out Vector3 position, out Quaternion rotation, out float recovery)
        {
            recovery = 0;
            if (progress <= 0 || progress >= 1)
            {
                position = restPosition;
                rotation = restRotation;
                return;
            }
            if (progress < WindEnd)
            {
                float w = Mathf.SmoothStep(0, 1, progress / WindEnd);
                position = Vector3.Lerp(restPosition, slash.Wind.Position, w);
                rotation = Quaternion.Slerp(restRotation, slash.Wind.Rotation, w);
                return;
            }
            if (progress < FollowEnd)
            {
                slash.Sample(Arc(progress), out position, out rotation);
                return;
            }
            recovery = Mathf.SmoothStep(0, 1, (progress - FollowEnd) / (1 - FollowEnd));
            position = Vector3.Lerp(slash.Follow.Position, restPosition, recovery);
            rotation = Quaternion.Slerp(slash.Follow.Rotation, restRotation, recovery);
        }
    }
}
