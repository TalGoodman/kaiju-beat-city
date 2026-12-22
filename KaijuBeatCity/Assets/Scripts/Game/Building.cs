using UnityEngine;

namespace KaijuBeatCity.Game
{
    public enum BuildingKind
    {
        House,
        MidRise,
        Tower
    }

    /// <summary>One box in the city. It sinks as it takes damage, and flattens when destroyed.</summary>
    public sealed class Building : MonoBehaviour
    {
        const float FlashSeconds = 0.07f;
        const float FallSeconds = 0.3f;
        const float LowerPerSecond = 90f;
        const float PassedHeight = 4f;

        [SerializeField] Transform box;
        [SerializeField] MeshRenderer boxRenderer;
        [SerializeField] Material[] materials;
        [SerializeField] Material flashMaterial;

        float fullHeight, fullHealth, flash, shownHeight;

        public BuildingKind Kind { get; private set; }
        public float HalfWidth { get; private set; }
        public float Health { get; private set; }
        public float Value { get; private set; }
        public bool Standing => Health > 0f;

        /// <summary>True once it has flattened and can be reused.</summary>
        public bool Gone => !Standing && shownHeight <= 0.01f;

        public void Raise(BuildingKind kind, Vector3 position, float width, float height, float health, float value)
        {
            Kind = kind;
            HalfWidth = width * 0.5f;
            fullHeight = shownHeight = height;
            fullHealth = Health = health;
            Value = value;
            flash = 0f;
            transform.position = position;
            boxRenderer.sharedMaterial = materials[(int)kind];
            Show();
            gameObject.SetActive(true);
        }

        public void Hurt(float damage, bool showFlash)
        {
            Health = Mathf.Max(0f, Health - damage);
            if (showFlash)
            {
                flash = FlashSeconds;
                boxRenderer.sharedMaterial = flashMaterial;
            }
        }

        /// <param name="passed">Behind the kaiju, so it ducks out of the camera's way.</param>
        public void Tick(bool passed, float deltaTime)
        {
            if (flash > 0f)
            {
                flash -= deltaTime;
                if (flash <= 0f)
                {
                    boxRenderer.sharedMaterial = materials[(int)Kind];
                }
            }

            float target = Standing ? fullHeight * Mathf.Lerp(0.6f, 1f, Health / fullHealth) : 0f;
            float speed = Standing ? LowerPerSecond : fullHeight / FallSeconds;
            if (passed)
            {
                target = Mathf.Min(target, PassedHeight);
            }
            if (!Mathf.Approximately(shownHeight, target))
            {
                shownHeight = Mathf.MoveTowards(shownHeight, target, speed * deltaTime);
                Show();
            }
        }

        void Show()
        {
            float height = Mathf.Max(shownHeight, 0.01f);
            box.localScale = new Vector3(HalfWidth * 2f, height, HalfWidth * 2f);
            box.localPosition = new Vector3(0f, height * 0.5f, 0f);
        }
    }
}
