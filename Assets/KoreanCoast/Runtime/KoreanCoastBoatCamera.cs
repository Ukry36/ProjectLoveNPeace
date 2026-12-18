using UnityEngine;

namespace KoreanCoast
{
    public sealed class KoreanCoastBoatCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private KoreaSailingArea sailingArea;
        [SerializeField] private Vector3 offset = new Vector3(32, 38, -32);
        [SerializeField, Min(0.01f)] private float followTime = 0.15f;
        private Vector3 velocity;

        public void Initialize(Transform player, KoreaSailingArea area = null)
        {
            target = player;
            sailingArea = area;
            velocity = Vector3.zero;
            transform.rotation = Quaternion.LookRotation(-offset);
            transform.position = DesiredPosition();
        }

        public void ConfigureQuarterView(Transform player, KoreaSailingArea area)
        {
            offset = new Vector3(32, 38, -32);
            var camera = GetComponent<Camera>();
            camera.orthographic = false;
            camera.fieldOfView = 45;
            Initialize(player, area);
        }

        private Vector3 DesiredPosition()
        {
            Vector3 focus = target.position;
            var camera = GetComponent<Camera>();
            if (sailingArea != null && camera != null)
            {
                Bounds bounds = sailingArea.SailingBounds;
                var rotation = Quaternion.LookRotation(-offset);
                float halfHeight = camera.orthographic ? camera.orthographicSize
                    : Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
                Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                // Project all four viewport corners onto sea level, including perspective and yaw.
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                {
                    var corner = new Vector3(x * halfHeight * camera.aspect, y * halfHeight, 0);
                    var origin = camera.orthographic ? offset + rotation * corner : offset;
                    var direction = rotation * (camera.orthographic ? Vector3.forward : corner + Vector3.forward);
                    if (direction.y >= -0.001f) continue;
                    var hit = origin + direction * (-origin.y / direction.y);
                    var point = new Vector2(hit.x, hit.z);
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
                if (!float.IsInfinity(min.x))
                {
                    focus.x = bounds.size.x >= max.x - min.x
                        ? Mathf.Clamp(focus.x, bounds.min.x - min.x, bounds.max.x - max.x)
                        : bounds.center.x - (min.x + max.x) * 0.5f;
                    focus.z = bounds.size.z >= max.y - min.y
                        ? Mathf.Clamp(focus.z, bounds.min.z - min.y, bounds.max.z - max.y)
                        : bounds.center.z - (min.y + max.y) * 0.5f;
                }
            }
            return focus + offset;
        }

        private void LateUpdate()
        {
            if (target == null) return;
            transform.position = Vector3.SmoothDamp(transform.position, DesiredPosition(),
                ref velocity, followTime);
            // Keep the quarter-view angle fixed while the boat turns.
            transform.rotation = Quaternion.LookRotation(-offset);
        }
    }
}
