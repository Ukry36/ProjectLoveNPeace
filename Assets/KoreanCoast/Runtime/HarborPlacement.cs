using UnityEngine;

namespace KoreanCoast
{
    public sealed class HarborPlacement : MonoBehaviour
    {
        public string PortName { get; private set; }
        public Vector3 Shore { get; private set; }
        public Vector3 Dock { get; private set; }

        public static Vector3 Place(string label, Vector3 marker, Vector3 water, KoreaSailingArea area, Transform parent)
        {
            var catalog = Resources.Load<HarborCatalog>("KoreanCoast/HarborCatalog");
            var prefab = catalog != null ? catalog.Find(label) : null;
            if (prefab == null) return water;
            marker.y = water.y = 0;
            Vector3 land = marker; bool found = !area.IsSeaPath(land, land, .05f);
            for (float radius = 2; radius <= 100 && !found; radius += 2)
                for (int i = 0; i < 32 && !found; i++)
                {
                    Vector3 p = water + new Vector3(Mathf.Cos(i * Mathf.PI / 16), 0, Mathf.Sin(i * Mathf.PI / 16)) * radius;
                    if (!area.IsDangerous(p) && !area.IsSeaPath(p, p, .05f)) { land = p; found = true; }
                }
            if (!found) return water;
            Vector3 inland = land, seaward = water;
            for (int i = 0; i < 16; i++)
            {
                Vector3 mid = (inland + seaward) * .5f;
                if (area.IsSeaPath(mid, mid, .05f)) seaward = mid; else inland = mid;
            }
            Vector3 shore = (inland + seaward) * .5f;
            Vector3 outward = (water - land).normalized;
            if (outward.sqrMagnitude < .01f) outward = Vector3.right;
            var rotation = Quaternion.Euler(0, Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg + 90, 0);
            var node = Instantiate(prefab, shore, rotation, parent);
            node.name = "Harbor Model - " + label;
            // Asset README: LV1 hull 1.08m; the playable hull is 8 map units long.
            node.transform.localScale = Vector3.one * (8f / 1.08f);
            var renderers = node.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float depth = Mathf.Abs(outward.x) * bounds.size.x + Mathf.Abs(outward.z) * bounds.size.z;
            node.transform.position = shore + outward * (depth * .12f);
            // A short quay foundation straddles the shore to prevent a floating gap.
            var bridge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bridge.name = "Shore Connection"; bridge.transform.SetParent(node.transform, true);
            bridge.transform.rotation = Quaternion.LookRotation(outward);
            float height = Mathf.Max(.8f, area.LandHeightAt(shore - outward * 1.5f));
            bridge.transform.position = shore + Vector3.up * (height * .5f);
            bridge.transform.localScale = Vector3.one;
            bridge.transform.SetParent(parent, true);
            bridge.transform.localScale = new Vector3(5, height, 4);
            bridge.transform.SetParent(node.transform, true);
            Destroy(bridge.GetComponent<Collider>());
            bridge.GetComponent<Renderer>().sharedMaterial = catalog.foundationMaterial != null ? catalog.foundationMaterial : renderers[0].sharedMaterial;
            Vector3 dock = water;
            for (float distance = depth * .5f + 5; distance < depth + 24; distance += 2)
            {
                Vector3 p = shore + outward * distance;
                if (!area.IsDangerous(p) && area.IsSeaPath(p, p, 7)) { dock = p; break; }
            }
            var placement = node.AddComponent<HarborPlacement>(); placement.PortName = label; placement.Shore = shore; placement.Dock = dock;
            var lightNode = new GameObject("Harbor Night Light", typeof(Light));
            lightNode.transform.SetParent(node.transform, false); lightNode.transform.localPosition = Vector3.up * .8f;
            var light = lightNode.GetComponent<Light>(); light.type = LightType.Point; light.color = new Color(1, .75f, .4f); light.range = 25; light.intensity = 3;
            return dock;
        }
    }
}
