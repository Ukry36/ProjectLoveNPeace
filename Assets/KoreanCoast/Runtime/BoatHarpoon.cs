using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KoreanCoast
{
    public sealed class BoatHarpoon : MonoBehaviour
    {
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private KoreaSailingArea sailingArea;
        [SerializeField] private Camera aimCamera;
        [SerializeField, Min(.1f)] private float fireInterval = .65f;
        [SerializeField, Min(0)] private float damage = 35;
        [SerializeField, Min(.1f)] private float netChargeDuration = 1.25f;
        private KoreanCoastBoatPlayer player;
        private BoatEquipment equipment;
        private float nextFire, chargeSeconds;
        private bool blockedUntilRelease;
        private LineRenderer previewRing, previewPath;
        private Material previewMaterial;
        public bool IsAiming { get; private set; }
        public Vector3 AimPosition { get; private set; }
        public bool AimIsValid { get; private set; }
        public float Charge => Mathf.Clamp01(chargeSeconds / netChargeDuration);
        public float ChargedRange => player != null && player.Operation != null ? player.Operation.NetRange : 28;
        public float PreviewRadius => Mathf.Lerp(2.5f, player != null && player.Operation != null ? player.Operation.NetRadius : 9, Charge);
        public float Damage => damage * (equipment != null ? equipment.HarpoonDamageMultiplier : 1);

        public void Initialize(GameObject prefab, KoreaSailingArea area, Camera camera)
        { projectilePrefab = prefab; sailingArea = area; aimCamera = camera; }
        private void Awake() { player = GetComponent<KoreanCoastBoatPlayer>(); equipment = GetComponent<BoatEquipment>(); }

        private void Update()
        {
            if (player == null || player.IsSunk || player.OperationStopped || aimCamera == null)
            { CancelNetAim(); blockedUntilRelease = true; return; }
            Vector2 pointer;
            bool leftHeld, leftDown, leftUp, rightHeld, cancel;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse == null) { CancelNetAim(); return; }
            pointer = mouse.position.ReadValue();
            leftHeld = mouse.leftButton.isPressed; leftDown = mouse.leftButton.wasPressedThisFrame; leftUp = mouse.leftButton.wasReleasedThisFrame;
            rightHeld = mouse.rightButton.isPressed;
            cancel = mouse.rightButton.wasPressedThisFrame || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
            pointer = Input.mousePosition;
            leftHeld = Input.GetMouseButton(0); leftDown = Input.GetMouseButtonDown(0); leftUp = Input.GetMouseButtonUp(0);
            rightHeld = Input.GetMouseButton(1); cancel = Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape);
#else
            return;
#endif
#if ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            if (blockedUntilRelease) { if (!leftHeld && !rightHeld) blockedUntilRelease = false; return; }
            bool overUI = VoyageInterface.BlocksPointer(new Vector2(pointer.x, Screen.height - pointer.y));
            if (IsAiming && (cancel || overUI)) { CancelNetAim(); blockedUntilRelease = true; return; }
            if (overUI) { HidePreview(); return; }
            var plane = new Plane(Vector3.up, transform.position);
            var ray = aimCamera.ScreenPointToRay(pointer);
            if (!plane.Raycast(ray, out float distance)) { CancelNetAim(); return; }
            Vector3 point = ray.GetPoint(distance);
            if (leftDown && !rightHeld) BeginNetAim();
            if (IsAiming)
            {
                UpdateNetAim(point, leftHeld ? Time.deltaTime : 0);
                if (leftUp) ReleaseNet();
                else if (!leftHeld) CancelNetAim();
                return;
            }
            PreviewNet(point);
            if (rightHeld) FireTowards(point);
#endif
        }

        public bool BeginNetAim()
        {
            var op = player != null ? player.Operation : null;
            if (op == null || op.MenuOpen || op.Finished || op.NetActive || op.Nets <= 0) return false;
            IsAiming = true; chargeSeconds = 0; AimIsValid = false;
            return true;
        }
        public void UpdateNetAim(Vector3 pointerPoint, float deltaTime)
        {
            if (!IsAiming) return;
            chargeSeconds = Mathf.Min(netChargeDuration, chargeSeconds + Mathf.Max(0, deltaTime));
            ShowPreview(pointerPoint);
        }
        public void PreviewNet(Vector3 point)
        {
            if (player.Operation == null || player.Operation.NetActive || player.Operation.Nets <= 0 || player.Operation.MenuOpen)
            { HidePreview(); return; }
            chargeSeconds = 0; ShowPreview(point);
        }
        private void ShowPreview(Vector3 pointerPoint)
        {
            AimPosition = new Vector3(pointerPoint.x, 0, pointerPoint.z);
            AimIsValid = player.Operation.CanThrowNetAt(AimPosition, PreviewRadius);
            EnsurePreview();
            previewMaterial.color = AimIsValid ? new Color(1, .74f, .2f) : new Color(1, .2f, .18f);
            previewRing.gameObject.SetActive(true); previewPath.gameObject.SetActive(true);
            previewRing.transform.position = AimPosition + Vector3.up * .5f;
            previewRing.transform.localScale = Vector3.one * PreviewRadius;
            previewPath.SetPosition(0, transform.position + Vector3.up * .5f);
            previewPath.SetPosition(1, AimPosition + Vector3.up * .5f);
        }
        public bool ReleaseNet()
        {
            bool thrown = IsAiming && AimIsValid && player.Operation.TryThrowNet(AimPosition, PreviewRadius);
            CancelNetAim(); return thrown;
        }
        public void CancelNetAim()
        {
            IsAiming = AimIsValid = false; chargeSeconds = 0;
            HidePreview();
        }
        private void HidePreview()
        {
            if (previewRing != null) previewRing.gameObject.SetActive(false);
            if (previewPath != null) previewPath.gameObject.SetActive(false);
        }
        private void EnsurePreview()
        {
            if (previewMaterial != null) return;
            previewMaterial = new Material(Resources.Load<Shader>("KoreanCoast/NetOverlay"));
            previewRing = FishingOperation.CreateNet("Net Landing Preview", Vector3.zero, 1, previewMaterial);
            previewPath = new GameObject("Net Throw Direction").AddComponent<LineRenderer>();
            previewPath.positionCount = 2; previewPath.widthMultiplier = .12f; previewPath.sharedMaterial = previewMaterial;
        }
        private void OnApplicationFocus(bool focused) { if (!focused) { CancelNetAim(); blockedUntilRelease = true; } }
        private void OnDisable() => CancelNetAim();
        private void OnDestroy()
        {
            if (previewRing != null) Destroy(previewRing.gameObject);
            if (previewPath != null) Destroy(previewPath.gameObject);
            if (previewMaterial != null) Destroy(previewMaterial);
        }

        public bool FireTowards(Vector3 point)
        {
            if (player == null || player.IsSunk || player.OperationStopped || IsAiming || projectilePrefab == null || Time.time < nextFire) return false;
            var direction = point - transform.position; direction.y = 0;
            if (direction.sqrMagnitude < .01f) return false;
            direction.Normalize();
            var origin = transform.position + direction * (player.CollisionRadius + .6f) + Vector3.up * 1.5f;
            var node = Instantiate(projectilePrefab, origin, Quaternion.identity);
            float rangeScale = player.Operation != null && player.Operation.Specials != null ? player.Operation.Specials.HarpoonRangeMultiplier : 1;
            node.GetComponent<BoatHarpoonProjectile>().Launch(sailingArea, player, direction, Damage, true, 65, 50 * rangeScale);
            nextFire = Time.time + fireInterval;
            if (equipment != null) equipment.ReactToShot();
            return true;
        }
    }
}
