using KaijuBeatCity.Analysis;
using KaijuBeatCity.Listening;
using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>Womp. It takes one stride per beat, so faster music means a faster kaiju.</summary>
    public sealed class Kaiju : MonoBehaviour
    {
        public const float HalfRoad = 27f;

        const float NormalRadius = 2.8f;
        const float RageSize = 0.35f, RageSpeed = 0.3f;
        const float SlamSeconds = 0.42f;
        const float RageEaseSeconds = 0.35f;

        [Header("Moving")]
        [SerializeField] float stride = 5f;
        [SerializeField] float slowest = 7f, fastest = 13f;
        [SerializeField] float steerSpeed = 20f;
        [SerializeField] float steerEaseSeconds = 0.08f;
        [SerializeField, Range(0f, 1f)] float blockedSpeed = 0.35f;

        [Header("Posing")]
        [SerializeField] float legSwing = 26f;
        [SerializeField] float legLift = 1.5f;
        [SerializeField] float armSwing = 20f;
        [SerializeField] float conePump = 0.3f;

        [Header("Parts")]
        [SerializeField] Transform body;
        [SerializeField] Transform head, jaw, mouth, tail;
        [SerializeField] Transform leftLeg, rightLeg, leftArm, rightArm;
        [SerializeField] Transform[] cones;

        MeshRenderer[] skins;
        Vector3 bodyRest, leftLegRest, rightLegRest;
        Vector3[] coneRest, coneOut;
        float sideSpeed, sideVelocity, sinceSlam = 9f, slamSize, rage, roar, bass, jawOpen, idle, hurt;
        Vector3 gaze;
        float gazeLeft;
        bool leftSlam;

        public Vector3 Position => transform.position;
        public Vector3 Mouth => mouth.position;
        public float ForwardSpeed { get; private set; }

        /// <summary>1, and larger in rage mode.</summary>
        public float Size => 1f + RageSize * rage;
        public float Radius => NormalRadius * Size;

        /// <summary>Bigger and faster while this is true.</summary>
        public bool Raging { get; set; }

        /// <summary>From 0 to 1, easing in and out.</summary>
        public float Rage => rage;

        /// <summary>How fast it walks when nothing is in the way and nothing hurries it.</summary>
        public float UsualSpeed { get; private set; }

        /// <summary>Speeds the walk up or down a little, to reach a landmark on time.</summary>
        public float Pace { get; set; } = 1f;

        void Awake()
        {
            bodyRest = body.localPosition;
            leftLegRest = leftLeg.localPosition;
            rightLegRest = rightLeg.localPosition;
            coneRest = new Vector3[cones.Length];
            coneOut = new Vector3[cones.Length];
            for (int i = 0; i < cones.Length; i++)
            {
                coneRest[i] = cones[i].localPosition;
                coneOut[i] = cones[i].localRotation * Vector3.up;
            }
            skins = GetComponentsInChildren<MeshRenderer>();
        }

        public void Place(Vector3 position)
        {
            transform.position = position;
            sideSpeed = sideVelocity = ForwardSpeed = rage = roar = gazeLeft = hurt = 0f;
            sinceSlam = 9f;
            Raging = false;
            Pace = 1f;
        }

        public void Walk(float steer, bool blocked, BeatClock beat, float deltaTime)
        {
            UsualSpeed = Mathf.Clamp(stride / (float)beat.Interval, slowest, fastest) * (1f + RageSpeed * rage);
            ForwardSpeed = UsualSpeed * Pace * (blocked ? Mathf.Lerp(blockedSpeed, 0.75f, rage) : 1f);
            sideSpeed = Mathf.SmoothDamp(sideSpeed, steer * steerSpeed, ref sideVelocity, steerEaseSeconds, Mathf.Infinity, deltaTime);
            Vector3 position = transform.position;
            position.z += ForwardSpeed * deltaTime;
            position.x = Mathf.Clamp(position.x + sideSpeed * deltaTime, -HalfRoad, HalfRoad);
            transform.position = position;
        }

        public void Slam(bool fullPower)
        {
            sinceSlam = 0f;
            slamSize = fullPower ? 1f : 0.45f;
            leftSlam = !leftSlam;
        }

        public void Roar(float seconds)
        {
            roar = Mathf.Max(roar, seconds);
        }

        public void LookAt(Vector3 point, float seconds)
        {
            gaze = point;
            gazeLeft = seconds;
        }

        public void ShowHurt()
        {
            hurt = 1f;
        }

        /// <summary>Poses the body from the beat, so a foot reaches the ground exactly as it lands.</summary>
        public void Pose(BeatClock beat, double songTime, bool walking, MusicFrame music, float deltaTime)
        {
            float phase = beat.Phase(songTime);
            rage = Mathf.MoveTowards(rage, Raging ? 1f : 0f, deltaTime / RageEaseSeconds);
            roar = Mathf.Max(0f, roar - deltaTime);
            hurt = Mathf.MoveTowards(hurt, 0f, deltaTime * 5f);
            sinceSlam += deltaTime;
            idle += deltaTime;
            bass = Mathf.Lerp(bass, music.Bass, 1f - Mathf.Exp(-24f * deltaTime));
            transform.localScale = Vector3.one * Size;

            bool leftSwings = beat.Index % 2 == 0;
            float landed = Mathf.Exp(-phase * 6f);
            float step = Mathf.SmoothStep(0f, 1f, phase);
            float side = leftSwings ? -1f : 1f;
            float walk = walking ? 1f : 0f;

            // The swinging leg goes up quickly and comes down hard at the end of the beat.
            float swing = Mathf.Lerp(-legSwing, legSwing, step) * walk;
            float lift = Mathf.Sin(Mathf.Pow(phase, 0.8f) * Mathf.PI) * legLift * walk;
            PoseLeg(leftLeg, leftLegRest, leftSwings ? swing : -swing, leftSwings ? lift : 0f);
            PoseLeg(rightLeg, rightLegRest, leftSwings ? -swing : swing, leftSwings ? 0f : lift);

            // One blow: up at once, down within a tenth of a second, then a slow recovery.
            float blow = sinceSlam / SlamSeconds;
            float raise = blow < 0.12f ? 1f : blow < 0.3f ? 1f - (blow - 0.12f) / 0.18f : 0f;
            float strike = blow < 0.3f ? 0f : Mathf.Clamp01(1f - (blow - 0.3f) / 0.7f);
            raise *= slamSize;
            strike = strike * strike * slamSize;

            float squash = landed * (walking ? 0.075f : 0.035f) + strike * 0.07f;
            float breathe = Mathf.Sin(idle * 1.7f) * 0.012f * (1f - walk);
            body.localScale = new Vector3(1f + squash * 0.6f - breathe, 1f - squash + breathe * 1.5f, 1f + squash * 0.6f - breathe);
            float bob = (Mathf.Sin(phase * Mathf.PI) * 0.45f - landed * 0.35f) * walk;
            body.localPosition = bodyRest + new Vector3(side * -0.28f * Mathf.Sin(phase * Mathf.PI) * walk, bob - strike * 0.8f + raise * 0.6f, strike * 0.9f - hurt * 0.5f);
            body.localRotation = Quaternion.Euler(
                5f * walk + strike * 20f - raise * 14f - hurt * 9f,
                sideSpeed * 1.2f + side * 4f * Mathf.Cos(phase * Mathf.PI) * walk,
                side * 3.5f * Mathf.Sin(phase * Mathf.PI) * walk - sideSpeed * 0.7f);

            float arms = Mathf.Lerp(-armSwing, armSwing, step) * walk;
            float both = raise * 150f + strike * 62f;
            PoseArm(leftArm, (leftSwings ? arms : -arms) - both, 1f + (leftSlam ? 0.15f : 0f));
            PoseArm(rightArm, (leftSwings ? -arms : arms) - both, -1f - (leftSlam ? 0f : 0.15f));

            PoseHead(phase, landed, walk, music, deltaTime);

            float wag = Mathf.Cos(phase * Mathf.PI) * (leftSwings ? 1f : -1f);
            tail.localRotation = Quaternion.Euler(-landed * 7f - strike * 16f, wag * (walking ? 13f : 8f) - sideSpeed * 1.4f, 0f);

            float pump = (bass * 0.75f + landed * 0.35f) * conePump * (1f + rage);
            for (int i = 0; i < cones.Length; i++)
            {
                cones[i].localPosition = coneRest[i] + coneOut[i] * pump;
            }

            uint look = Look.Pack(hurt * 0.6f, 0f, true, true);
            foreach (MeshRenderer skin in skins)
            {
                skin.SetShaderUserValue(look);
            }
        }

        void PoseHead(float phase, float landed, float walk, MusicFrame music, float deltaTime)
        {
            bool busy = roar > 0f || gazeLeft > 0f;
            float wanted = busy ? 1f : Mathf.Clamp01(music.Mid * 0.45f + rage * 0.35f);
            jawOpen = Mathf.Lerp(jawOpen, wanted, 1f - Mathf.Exp(-(busy ? 26f : 14f) * deltaTime));
            jaw.localRotation = Quaternion.Euler(jawOpen * 27f, 0f, 0f);

            var pose = Quaternion.Euler(landed * 9f - roar * 10f - 3f * walk, sideSpeed * 1.2f, 0f);
            if (gazeLeft > 0f)
            {
                gazeLeft -= deltaTime;
                Vector3 local = body.InverseTransformPoint(gaze) - head.localPosition;
                Vector3 angles = Quaternion.LookRotation(local).eulerAngles;
                pose = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x), -35f, 30f), Mathf.Clamp(Mathf.DeltaAngle(0f, angles.y), -60f, 60f), 0f);
            }
            head.localRotation = Quaternion.Slerp(head.localRotation, pose, 1f - Mathf.Exp(-22f * deltaTime));
        }

        static void PoseLeg(Transform leg, Vector3 rest, float angle, float lift)
        {
            leg.localPosition = rest + new Vector3(0f, lift, 0f);
            leg.localRotation = Quaternion.Euler(-angle, 0f, 0f);
        }

        static void PoseArm(Transform arm, float angle, float inward)
        {
            float raised = Mathf.Clamp01(-angle / 90f);
            arm.localRotation = Quaternion.Euler(angle, 0f, inward * raised * 12f);
        }
    }
}
