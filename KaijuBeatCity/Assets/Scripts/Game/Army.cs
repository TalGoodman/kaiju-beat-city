using System;
using System.Collections.Generic;
using KaijuBeatCity.Analysis;
using UnityEngine;
using Random = UnityEngine.Random;

namespace KaijuBeatCity.Game
{
    /// <summary>
    /// Tanks wait in the streets and helicopters hover in front. Both aim at where the kaiju is now,
    /// so steering away dodges a shot.
    /// </summary>
    public sealed class Army : MonoBehaviour
    {
        const float SafeSeconds = 6f;
        const float HelicoptersAfterSeconds = 25f;
        const float TankAhead = 95f;
        const float TankRange = 75f;
        const float ShotRadius = 0.7f;
        const float AimHeight = 5f;

        [SerializeField] Transform tankPrefab, helicopterPrefab, shotPrefab;
        [SerializeField] Debris debris;
        [SerializeField] int mostTanks = 7, mostHelicopters = 3;
        [SerializeField] float firstGapSeconds = 6f, lastGapSeconds = 2.6f, gapShrinkSeconds = 200f;
        [SerializeField] float quietGapFactor = 0.7f;
        [SerializeField] float tankReload = 3.2f, helicopterReload = 3f;
        [SerializeField] float shotSpeed = 34f;
        [SerializeField] float tankDamage = 7f, helicopterDamage = 5f;

        readonly List<Vehicle> vehicles = new List<Vehicle>();
        readonly List<Shot> shots = new List<Shot>();
        readonly Stack<Transform> spareTanks = new Stack<Transform>();
        readonly Stack<Transform> spareHelicopters = new Stack<Transform>();
        readonly Stack<Transform> spareShots = new Stack<Transform>();
        float untilNext;
        int sent;

        public event Action Fired;

        /// <summary>Nobody shoots and nobody new arrives.</summary>
        public bool HoldFire { get; set; }

        sealed class Vehicle
        {
            public Transform Body, Turret, Rotor;
            public bool Flies;
            public float Reload, Age, Side;
        }

        struct Shot
        {
            public Transform Body;
            public Vector3 Speed;
            public float Damage, Life;
        }

        public void Clear()
        {
            foreach (Vehicle vehicle in vehicles)
            {
                Store(vehicle);
            }
            vehicles.Clear();
            foreach (Shot shot in shots)
            {
                Store(shot.Body, spareShots);
            }
            shots.Clear();
            untilNext = SafeSeconds;
            sent = 0;
            HoldFire = false;
        }

        /// <returns>Damage the kaiju took this frame.</returns>
        public float Tick(Kaiju kaiju, float roundSeconds, MusicSection section, float deltaTime)
        {
            if (!HoldFire)
            {
                untilNext -= deltaTime * (section == MusicSection.Calm ? 1f / quietGapFactor : 1f);
            }
            if (untilNext <= 0f)
            {
                untilNext = Mathf.Lerp(firstGapSeconds, lastGapSeconds, roundSeconds / gapShrinkSeconds);
                Send(kaiju.Position, roundSeconds);
            }
            for (int i = vehicles.Count - 1; i >= 0; i--)
            {
                if (!TickVehicle(vehicles[i], kaiju, deltaTime))
                {
                    Store(vehicles[i]);
                    vehicles.RemoveAt(i);
                }
            }
            return TickShots(kaiju, deltaTime);
        }

        public Wreckage Damage(Vector3 center, float radius)
        {
            var wreckage = new Wreckage();
            for (int i = vehicles.Count - 1; i >= 0; i--)
            {
                Vector3 away = vehicles[i].Body.position - center;
                if (away.x * away.x + away.z * away.z > radius * radius)
                {
                    continue;
                }
                wreckage.Add(vehicles[i].Flies ? 5f : 3f);
                Vector3 wreck = vehicles[i].Body.position;
                debris.Burst(wreck, 1.5f, 5);
                debris.Spark(wreck, 14, 13f);
                debris.Puff(wreck, 5f, Vector3.up * 4f);
                Store(vehicles[i]);
                vehicles.RemoveAt(i);
            }
            return wreckage;
        }

        void Send(Vector3 kaiju, float roundSeconds)
        {
            int helicopters = 0;
            foreach (Vehicle vehicle in vehicles)
            {
                helicopters += vehicle.Flies ? 1 : 0;
            }
            sent++;
            bool flies = roundSeconds > HelicoptersAfterSeconds && sent % 3 == 0 && helicopters < mostHelicopters;
            if (!flies && vehicles.Count - helicopters >= mostTanks)
            {
                return;
            }

            float side = Mathf.Clamp(kaiju.x + Random.Range(-16f, 16f), -Kaiju.HalfRoad, Kaiju.HalfRoad);
            Transform body = Take(flies ? spareHelicopters : spareTanks, flies ? helicopterPrefab : tankPrefab);
            body.position = flies ? new Vector3(side * 2f, 24f, kaiju.z + 90f) : new Vector3(side, 0f, kaiju.z + TankAhead);
            body.rotation = Quaternion.LookRotation(Vector3.back);
            vehicles.Add(new Vehicle
            {
                Body = body,
                Turret = body.Find("Turret"),
                Rotor = body.Find("Rotor"),
                Flies = flies,
                Reload = Random.Range(0.5f, 1.5f),
                Side = Random.Range(0f, Mathf.PI * 2f)
            });
        }

        bool TickVehicle(Vehicle vehicle, Kaiju kaiju, float deltaTime)
        {
            vehicle.Age += deltaTime;
            Vector3 target = kaiju.Position;
            Vector3 position = vehicle.Body.position;
            if (vehicle.Flies)
            {
                // It swoops in and out, so a well-timed smash can reach it.
                float ahead = 23f + 9f * Mathf.Sin(vehicle.Age * 0.9f + vehicle.Side);
                var hover = new Vector3(target.x + 15f * Mathf.Sin(vehicle.Age * 0.6f + vehicle.Side), 11f, target.z + ahead);
                position = Vector3.Lerp(position, hover, 1f - Mathf.Exp(-2.2f * deltaTime));
                vehicle.Body.position = position;
                vehicle.Rotor.Rotate(0f, 1100f * deltaTime, 0f, Space.Self);
            }
            Vector3 toKaiju = target - position;
            toKaiju.y = 0f;
            if (toKaiju.sqrMagnitude > 0.01f)
            {
                // A tank turns its turret, a helicopter turns and dips its nose.
                Quaternion aim = Quaternion.LookRotation(toKaiju);
                if (vehicle.Flies)
                {
                    vehicle.Body.rotation = aim * Quaternion.Euler(9f, 0f, 0f);
                }
                else
                {
                    vehicle.Turret.rotation = aim;
                }
            }

            float distance = position.z - target.z;
            vehicle.Reload -= deltaTime;
            if (vehicle.Reload <= 0f && !HoldFire && distance > 9f && distance < TankRange)
            {
                vehicle.Reload = vehicle.Flies ? helicopterReload : tankReload;
                Fire(vehicle, kaiju);
            }
            return distance > -20f;
        }

        void Fire(Vehicle vehicle, Kaiju kaiju)
        {
            Transform gun = vehicle.Flies ? vehicle.Body : vehicle.Turret;
            Vector3 from = gun.position + (vehicle.Flies ? Vector3.down : Vector3.up * 0.4f) + gun.forward * 2.6f;
            Vector3 aim = kaiju.Position + Vector3.up * AimHeight;
            float seconds = Vector3.Distance(from, aim) / (shotSpeed + kaiju.ForwardSpeed);
            aim.z += kaiju.ForwardSpeed * seconds;

            Transform body = Take(spareShots, shotPrefab);
            body.position = from;
            body.rotation = Quaternion.LookRotation(aim - from);
            body.GetComponent<TrailRenderer>().Clear();
            debris.Spark(from, 4, 6f);
            Fired?.Invoke();
            shots.Add(new Shot
            {
                Body = body,
                Speed = (aim - from).normalized * shotSpeed,
                Damage = vehicle.Flies ? helicopterDamage : tankDamage,
                Life = 4f
            });
        }

        float TickShots(Kaiju kaiju, float deltaTime)
        {
            float damage = 0f;
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                Shot shot = shots[i];
                shot.Life -= deltaTime;
                Vector3 position = shot.Body.position + shot.Speed * deltaTime;
                shot.Body.position = position;
                shots[i] = shot;

                float x = position.x - kaiju.Position.x, z = position.z - kaiju.Position.z;
                float reach = kaiju.Radius + ShotRadius;
                bool hit = x * x + z * z < reach * reach;
                if (hit)
                {
                    damage += shot.Damage;
                    debris.Spark(position, 12, 11f);
                    debris.Puff(position, 2.5f, Vector3.up * 2f);
                }
                if (hit || shot.Life <= 0f || z < -15f)
                {
                    Store(shot.Body, spareShots);
                    shots[i] = shots[shots.Count - 1];
                    shots.RemoveAt(shots.Count - 1);
                }
            }
            return damage;
        }

        Transform Take(Stack<Transform> spare, Transform prefab)
        {
            Transform body = spare.Count > 0 ? spare.Pop() : Instantiate(prefab, transform);
            body.gameObject.SetActive(true);
            return body;
        }

        void Store(Vehicle vehicle)
        {
            Store(vehicle.Body, vehicle.Flies ? spareHelicopters : spareTanks);
        }

        static void Store(Transform body, Stack<Transform> spare)
        {
            body.gameObject.SetActive(false);
            spare.Push(body);
        }
    }
}
