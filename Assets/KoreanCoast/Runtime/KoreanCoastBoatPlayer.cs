using LoveNPeace.Weather;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KoreanCoast
{
    [DisallowMultipleComponent]
    public sealed class KoreanCoastBoatPlayer : MonoBehaviour
    {
        [SerializeField] private Transform visual;
        [SerializeField] private KoreaSailingArea sailingArea;
        [SerializeField] private Camera movementCamera;
        [SerializeField] private StageWeatherPlayer stageWeather;
        [Tooltip("Boat drift in map units per second for each m/s of local wind.")]
        [SerializeField, Min(0f)] private float windDriftScale = 0.4f;
        [SerializeField] private float modelForwardYaw = -90f;
        [SerializeField, Min(0.1f)] private float collisionRadius = 4f;
        [SerializeField, Min(0)] private float moveSpeed = 16f;
        [SerializeField, Min(0.1f)] private float acceleration = 32f;
        [SerializeField, Min(0)] private float turnSpeed = 360f;
        private Vector3 velocity;
        private Vector3 wind;
        [SerializeField, Min(1)] private float maximumHealth = 100;
        [SerializeField, Min(0)] private float departureProtection = 30;
        private float health;
        private float protectionUntil;
        private float lastDamageTime = -100;
        private BoatEquipment equipment;
        public bool OperationStopped { get; private set; }
        public bool IsSunk { get; private set; }
        public float CollisionRadius => collisionRadius;
        public float Health => health;
        public float MaximumHealth => maximumHealth;
        public Vector3 Heading => visual ? visual.rotation * Quaternion.Euler(0, -modelForwardYaw, 0) * Vector3.forward : transform.forward;
        public float CruisingSpeed => moveSpeed;
        public float CurrentSpeed => velocity.magnitude;
        public float EffectiveMoveSpeed => moveSpeed * (equipment != null ? equipment.SpeedMultiplier : 1);
        public float ProtectionRemaining => Mathf.Max(0, protectionUntil - Time.time);
        public bool CanBeAttacked => !IsSunk && !OperationStopped && Time.time >= protectionUntil && (Operation == null || (!Operation.InSafePort && !Operation.Finished));
        public FishingOperation Operation { get; set; }
        public string SinkingReason { get; private set; } = "선체가 파괴되었습니다.";
        public int Salvage { get; private set; }

        private void Awake()
        {
            MarineVisualCatalog.ReplaceHull(transform.Find("Boat Visual/Hull Motion"), "boat_lv1_light");
            health = maximumHealth;
            protectionUntil = Time.time + departureProtection;
            equipment = GetComponent<BoatEquipment>();
        }

        internal void RestoreSalvage(int amount) => Salvage = Mathf.Max(0, amount);
        public void AddSalvage(int amount) => Salvage += Mathf.Max(0, amount);
        public bool TrySpendSalvage(int amount)
        {
            if (amount < 0 || Salvage < amount) return false;
            Salvage -= amount; return true;
        }
        public void SetOperationStopped(bool stopped) { OperationStopped = stopped; velocity = Vector3.zero; }
        public void RepairHull(float amount) { if (!IsSunk) health = Mathf.Min(maximumHealth, health + Mathf.Max(0, amount)); }
        public void RestoreHull()
        {
            if (IsSunk)
            {
                IsSunk = false;
                foreach (var renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = true;
            }
            health = maximumHealth;
            protectionUntil = Time.time;
        }

        public bool TakeDamage(float amount, string sinkingReason = "불법어선의 공격으로 침몰했습니다.")
        {
            if (!CanBeAttacked || amount <= 0 || Time.time - lastDamageTime < 0.4f) return false;
            lastDamageTime = Time.time;
            health = Mathf.Max(0, health - amount);
            if (equipment != null) equipment.ReactToHit();
            if (health <= 0) Sink(sinkingReason);
            else Operation?.Sound?.Damaged();
            return true;
        }

        public void Initialize(Transform model, KoreaSailingArea area, float radius)
        {
            visual = model;
            sailingArea = area;
            collisionRadius = radius;
        }

        public void ConfigureControls(Camera camera)
        {
            movementCamera = camera;
            moveSpeed = 16f;
            acceleration = 32f;
            modelForwardYaw = -90f;
            if (visual != null) visual.rotation = Facing(DirectionFromInput(Vector2.up));
        }

        public Vector3 DirectionFromInput(Vector2 input)
        {
            var camera = movementCamera != null ? movementCamera : Camera.main;
            if (camera == null) return new Vector3(input.x, 0, input.y).normalized;
            var forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            return (right * input.x + forward * input.y).normalized;
        }

        private Quaternion Facing(Vector3 direction) => Quaternion.LookRotation(direction) * Quaternion.Euler(0, modelForwardYaw, 0);

        public void SetWind(Vector3 drift) => wind = drift;

        public void Sink(string reason = "북한 해역에 진입해 피격되었습니다.")
        {
            if (IsSunk) return;
            SinkingReason = reason;
            IsSunk = true;
            Operation?.Sound?.PlayerSunk();
            health = 0;
            velocity = Vector3.zero;
            foreach (var renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        }

        private void Update()
            => TickMovement(ReadInput(), Time.deltaTime);

        public void TickMovement(Vector2 input, float deltaTime)
        {
            if (Operation?.OverlayOpen == true) return;
            if (IsSunk || OperationStopped || deltaTime <= 0) return;
            Vector3 direction = DirectionFromInput(input);
            velocity = Vector3.MoveTowards(velocity, direction * EffectiveMoveSpeed, acceleration * deltaTime);
            var position = transform.position;
            Vector3 drift = wind;
            if (stageWeather != null && stageWeather.isActiveAndEnabled &&
                stageWeather.TrySampleWorld(new Vector2(position.x, position.z), out var sample))
                drift += new Vector3(sample.WindEastNorth.x, 0f, sample.WindEastNorth.y) * windDriftScale;
            drift *= equipment != null ? equipment.WindMultiplier : 1;
            Move((velocity + drift) * deltaTime);
            if (visual != null && direction.sqrMagnitude > 0)
                visual.rotation = Quaternion.RotateTowards(visual.rotation,
                    Facing(direction), turnSpeed * deltaTime);
        }

        public void Move(Vector3 displacement)
        {
            if (IsSunk || OperationStopped) return;
            displacement.y = 0;
            transform.position = sailingArea != null
                ? sailingArea.Move(transform.position, displacement, collisionRadius)
                : transform.position + displacement;
        }

        private static Vector2 ReadInput()
        {
#if ENABLE_INPUT_SYSTEM
            var keys = Keyboard.current;
            if (keys == null) return Vector2.zero;
            return new Vector2(
                ((keys.dKey.isPressed || keys.rightArrowKey.isPressed) ? 1 : 0) -
                ((keys.aKey.isPressed || keys.leftArrowKey.isPressed) ? 1 : 0),
                ((keys.wKey.isPressed || keys.upArrowKey.isPressed) ? 1 : 0) -
                ((keys.sKey.isPressed || keys.downArrowKey.isPressed) ? 1 : 0));
#elif ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(
                ((Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) ? 1 : 0) -
                ((Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) ? 1 : 0),
                ((Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) ? 1 : 0) -
                ((Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) ? 1 : 0));
#else
            return Vector2.zero;
#endif
        }
    }
}
