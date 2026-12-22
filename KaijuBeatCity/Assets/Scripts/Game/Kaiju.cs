using KaijuBeatCity.Listening;
using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>Walks one stride per beat, so faster music means a faster kaiju.</summary>
    public sealed class Kaiju : MonoBehaviour
    {
        public const float Radius = 2.8f;
        public const float HalfRoad = 27f;

        [SerializeField] Transform body;
        [SerializeField] Transform leftLeg, rightLeg, leftArm, rightArm;
        [SerializeField] float stride = 5f;
        [SerializeField] float slowest = 7f, fastest = 13f;
        [SerializeField] float steerSpeed = 20f;
        [SerializeField] float steerEaseSeconds = 0.08f;
        [SerializeField, Range(0f, 1f)] float blockedSpeed = 0.35f;

        const float HipHeight = 4f;
        const float LegSwing = 28f;
        const float SlamSeconds = 0.28f;

        float sideSpeed, sideVelocity, slam, slamSize;
        Vector3 bodyRest;

        public Vector3 Position => transform.position;
        public float ForwardSpeed { get; private set; }

        void Awake()
        {
            bodyRest = body.localPosition;
        }

        public void Place(Vector3 position)
        {
            transform.position = position;
            sideSpeed = sideVelocity = slam = ForwardSpeed = 0f;
        }

        public void Walk(float steer, bool blocked, BeatClock beat, float deltaTime)
        {
            ForwardSpeed = Mathf.Clamp(stride / (float)beat.Interval, slowest, fastest) * (blocked ? blockedSpeed : 1f);
            sideSpeed = Mathf.SmoothDamp(sideSpeed, steer * steerSpeed, ref sideVelocity, steerEaseSeconds, Mathf.Infinity, deltaTime);
            Vector3 position = transform.position;
            position.z += ForwardSpeed * deltaTime;
            position.x = Mathf.Clamp(position.x + sideSpeed * deltaTime, -HalfRoad, HalfRoad);
            transform.position = position;
        }

        public void Slam(bool fullPower)
        {
            slam = 1f;
            slamSize = fullPower ? 1f : 0.45f;
        }

        /// <summary>Poses the body from the beat, so a foot reaches the ground exactly as it lands.</summary>
        public void Pose(BeatClock beat, double songTime, bool walking, float deltaTime)
        {
            float phase = beat.Phase(songTime);
            bool leftSwings = beat.Index % 2 == 0;
            float swing = walking ? Mathf.Lerp(-LegSwing, LegSwing, Mathf.SmoothStep(0f, 1f, phase)) : 0f;
            float lift = walking ? Mathf.Sin(phase * Mathf.PI) * 1.1f : 0f;
            PoseLeg(leftLeg, leftSwings ? swing : -swing, leftSwings ? lift : 0f);
            PoseLeg(rightLeg, leftSwings ? -swing : swing, leftSwings ? 0f : lift);

            slam = Mathf.MoveTowards(slam, 0f, deltaTime / SlamSeconds);
            float hit = Mathf.Sin(slam * Mathf.PI) * slamSize;
            float squash = Mathf.Exp(-phase * 7f) * 0.5f;
            body.localPosition = bodyRest + new Vector3(0f, -squash - hit * 1.2f, hit * 1.5f);
            body.localRotation = Quaternion.Euler(hit * 24f, sideSpeed * 1.1f, -sideSpeed * 0.5f);
            leftArm.localRotation = Quaternion.Euler(-20f - swing * 0.5f - hit * 95f, 0f, 0f);
            rightArm.localRotation = Quaternion.Euler(-20f + swing * 0.5f - hit * 95f, 0f, 0f);
        }

        static void PoseLeg(Transform leg, float angle, float lift)
        {
            leg.localRotation = Quaternion.Euler(-angle, 0f, 0f);
            Vector3 position = leg.localPosition;
            position.y = HipHeight + lift;
            leg.localPosition = position;
        }
    }
}
