using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;

namespace KaijuBeatCity.Game
{
    /// <summary>Circles Womp behind the menus, follows it during a round, and pulls back in rage mode.</summary>
    public sealed class CameraDirector : MonoBehaviour
    {
        const float OrbitSpeed = 7f;
        // The menu is on the left, so Womp stands on the right.
        const float MenuSide = 5f;

        [SerializeField] RoundController round;
        [SerializeField] Kaiju kaiju;
        [SerializeField] Look look;
        [SerializeField] CinemachineCamera follow, orbit;
        [SerializeField] CinemachineFollow followBody;
        [SerializeField] Volume rageVolume;
        [SerializeField] Vector3 offset = new Vector3(0f, 20f, -33f);
        [SerializeField] Vector3 rageOffset = new Vector3(0f, 24f, -39f);
        [SerializeField] Vector3 orbitOffset = new Vector3(0f, 8.5f, 25f);
        [SerializeField] float orbitHeight = 7.2f;
        [SerializeField] float fieldOfView = 46f, ragePush = 6f;

        float angle = 24f, breakTint;

        void LateUpdate()
        {
            bool circling = round.State == RoundState.Title;
            follow.Priority = circling ? 0 : 10;
            orbit.Priority = circling ? 10 : 0;
            if (circling)
            {
                angle += OrbitSpeed * Time.unscaledDeltaTime;
                Vector3 center = kaiju.Position;
                Vector3 position = center + Quaternion.Euler(0f, angle, 0f) * orbitOffset;
                var toward = Quaternion.LookRotation(center + Vector3.up * orbitHeight - position);
                orbit.transform.SetPositionAndRotation(position + toward * Vector3.left * MenuSide, toward);
            }
            followBody.FollowOffset = Vector3.Lerp(offset, rageOffset, kaiju.Rage);
            float push = look.BeatPulse * 1.2f * kaiju.Rage;
            follow.Lens.FieldOfView = fieldOfView + ragePush * kaiju.Rage - push;
            rageVolume.weight = kaiju.Rage;
            breakTint = Mathf.MoveTowards(breakTint, round.OnBreak ? 0.45f : 0f, Time.deltaTime);
            look.Rage = Mathf.Max(kaiju.Rage, breakTint);
        }
    }
}
