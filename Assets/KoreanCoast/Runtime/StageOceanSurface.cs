using LoveNPeace.Weather;
using UnityEngine;
using UnityEngine.Rendering;

namespace KoreanCoast
{
    [RequireComponent(typeof(StageWeatherPlayer)), DefaultExecutionOrder(200)]
    public sealed class StageOceanSurface : MonoBehaviour
    {
        [SerializeField] private Camera voyageCamera;
        [SerializeField] private Shader oceanShader;

        private const int Cells = 96;
        private const int Samples = 5; // Matches the vertex shader's 5 by 5 field.
        private const float RefreshSeconds = 0.25f;
        private const float Tau = 2f * Mathf.PI;
        private readonly Vector4[] heights = new Vector4[Samples * Samples];
        // Long swells, crossing seas and short chop. Each train keeps its wave vector until it fades out.
        private static readonly float[] Spreads = { -14, 19, -42, 57, -73, 96 };
        private static readonly float[] LengthRatios = { 1.18f, 0.91f, 0.72f, 0.52f, 0.36f, 0.24f };
        private readonly Vector4[] waves = new Vector4[Spreads.Length]; // kx, kz, phase, weight
        private readonly Vector4[] groups = new Vector4[Spreads.Length]; // kx, kz, phase, bend
        private readonly float[] ages = new float[Spreads.Length];
        private readonly float[] lifetimes = new float[Spreads.Length];
        private readonly float[] frequencies = new float[Spreads.Length];
        private readonly System.Random variation = new System.Random(7351);
        private Mesh mesh;
        private Material material;
        private Transform surface;
        private StageWeatherPlayer weather;
        private StageWeatherStream stream;
        private Vector4 fieldLayout;
        private float targetBearing, targetPeriod = 5f;
        private float refreshTime;
        private bool hasField;

        private void OnEnable()
        {
            weather = GetComponent<StageWeatherPlayer>();
            if (voyageCamera == null || oceanShader == null) return;
            mesh = CreateGrid();
            material = new Material(oceanShader) { name = "Stage Ocean (Runtime)" };
            var node = new GameObject("Stage Ocean", typeof(MeshFilter), typeof(MeshRenderer));
            surface = node.transform;
            surface.SetParent(transform, false);
            node.layer = gameObject.layer;
            node.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            hasField = false;
        }

        private void OnDisable()
        {
            if (surface != null) Destroy(surface.gameObject);
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }

        private void LateUpdate()
        {
            if (material == null || !voyageCamera.isActiveAndEnabled) return;
            GetFootprint(out Vector2 focus, out Vector2 size);
            bool newStage = stream != weather.ActiveStream;
            stream = weather.ActiveStream;

            if (newStage || !hasField || Time.time >= refreshTime)
            {
                RefreshWeather(focus, size, newStage || !hasField);
                refreshTime = Time.time + RefreshSeconds;
                hasField = true;
            }
            material.SetFloat("_FieldBlend", Mathf.Clamp01(1f - (refreshTime - Time.time) / RefreshSeconds));
            AdvanceWaves();
            material.SetColor("_SeaColor", voyageCamera.backgroundColor.linear);

            // Recenter by whole cells so moving the camera preserves vertices in the overlapping area.
            float cellSize = Mathf.Max(0.25f, Mathf.Ceil(Mathf.Max(size.x, size.y) * 4f / Cells) * 0.25f);
            surface.position = new Vector3(Mathf.Round(focus.x / cellSize) * cellSize, 0,
                Mathf.Round(focus.y / cellSize) * cellSize);
            surface.localScale = new Vector3(Cells * cellSize, 1f, Cells * cellSize);
        }

        private void GetFootprint(out Vector2 focus, out Vector2 size)
        {
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = -min;
            for (int i = 0; i < 4; i++)
            {
                var ray = voyageCamera.ViewportPointToRay(new Vector3(i & 1, i >> 1, 0));
                float distance = ray.direction.y < -0.001f
                    ? Mathf.Clamp(-ray.origin.y / ray.direction.y, 0f, voyageCamera.farClipPlane)
                    : voyageCamera.farClipPlane;
                var p = ray.GetPoint(distance);
                var xz = new Vector2(p.x, p.z);
                min = Vector2.Min(min, xz);
                max = Vector2.Max(max, xz);
            }
            focus = (min + max) * 0.5f;
            // A border covers displaced crests and keeps the patch edges outside the camera.
            size = (max - min) * 1.15f + Vector2.one * 12f;
        }

        private void RefreshWeather(Vector2 focus, Vector2 size, bool reset)
        {
            if (!reset)
            {
                material.SetVectorArray("_PreviousHeights", heights);
                material.SetVector("_PreviousLayout", fieldLayout);
            }
            // Snap the observation lattice to world coordinates as the camera moves.
            float step = Mathf.Max(1f, Mathf.NextPowerOfTwo(Mathf.CeilToInt(Mathf.Max(size.x, size.y) / (Samples - 2))));
            Vector2 origin = new Vector2(Mathf.Round(focus.x / step) - 2, Mathf.Round(focus.y / step) - 2) * step;
            fieldLayout = new Vector4(origin.x, origin.y, 1f / step, 0);
            WeatherGridSample fallback = default;
            if (stream != null) weather.TrySample(stream.Latitude, stream.Longitude, out fallback);
            WeatherGridSample Sample(Vector2 point) =>
                weather.TrySampleWorld(point, out var sample) ? sample : fallback;

            for (int z = 0; z < Samples; z++)
                for (int x = 0; x < Samples; x++)
                {
                    var sample = Sample(origin + new Vector2(x, z) * step);
                    heights[z * Samples + x] = new Vector4(sample.AverageWaveHeight,
                        sample.SignificantWaveHeight, sample.MaximumWaveHeight, 0);
                }
            var local = Sample(focus);
            // Treat the buoy bearing as the incoming wave direction.
            if (local.WaveDirection.HasValue) targetBearing = local.WaveDirection.Value + 180f;
            targetPeriod = local.WavePeriod > 0f ? Mathf.Clamp(local.WavePeriod, 1f, 30f) : 5f;
            material.SetVectorArray("_Heights", heights);
            material.SetVector("_Layout", fieldLayout);
            if (reset)
            {
                material.SetVectorArray("_PreviousHeights", heights);
                material.SetVector("_PreviousLayout", fieldLayout);
                for (int i = 0; i < waves.Length; i++)
                {
                    LaunchTrain(i);
                    ages[i] = lifetimes[i] * (i + 0.5f) / waves.Length;
                }
            }
        }

        private void LaunchTrain(int i)
        {
            float Jitter() => (float)variation.NextDouble();
            float angle = (targetBearing + Spreads[i] + (Jitter() - 0.5f) * 24f) * Mathf.Deg2Rad;
            float lengthRatio = LengthRatios[i] * Mathf.Lerp(0.85f, 1.15f, Jitter());
            float k = Tau / Mathf.Clamp(0.65f * targetPeriod * targetPeriod * lengthRatio, 8f, 80f);
            waves[i] = new Vector4(Mathf.Sin(angle) * k, Mathf.Cos(angle) * k, Jitter() * Tau, 0);
            float groupAngle = angle + (i % 2 == 0 ? 1.1f : -1.3f);
            float groupK = k * Mathf.Lerp(0.22f, 0.46f, Jitter());
            groups[i] = new Vector4(Mathf.Sin(groupAngle) * groupK, Mathf.Cos(groupAngle) * groupK,
                Jitter() * Tau, Mathf.Lerp(0.65f, 1.55f, Jitter()));
            frequencies[i] = Tau / Mathf.Clamp(targetPeriod * Mathf.Sqrt(lengthRatio), 1.8f, 30f);
            lifetimes[i] = Mathf.Lerp(8f, 15f, Jitter());
        }

        private void AdvanceWaves()
        {
            float energy = 0f;
            for (int i = 0; i < waves.Length; i++)
            {
                ages[i] += Time.deltaTime;
                if (ages[i] >= lifetimes[i])
                {
                    ages[i] -= lifetimes[i];
                    LaunchTrain(i);
                }
                float advance = frequencies[i] * Time.deltaTime;
                waves[i].z = Mathf.Repeat(waves[i].z - advance, Tau);
                groups[i].z = Mathf.Repeat(groups[i].z - advance * (0.19f + 0.035f * i), Tau);
                float window = Mathf.Sin(Mathf.PI * ages[i] / lifetimes[i]);
                float weight = window * window * (1f - 0.085f * i);
                waves[i].w = weight;
                energy += weight * weight;
            }
            float gain = 0.85f / Mathf.Sqrt(Mathf.Max(energy, 0.15f));
            for (int i = 0; i < waves.Length; i++) waves[i].w *= gain;
            material.SetVectorArray("_Waves", waves);
            material.SetVectorArray("_Groups", groups);
        }

        private static Mesh CreateGrid()
        {
            int stride = Cells + 1;
            var vertices = new Vector3[stride * stride];
            var indices = new int[6 * Cells * Cells];
            for (int z = 0; z <= Cells; z++)
                for (int x = 0; x <= Cells; x++)
                {
                    int i = z * stride + x;
                    vertices[i] = new Vector3((float)x / Cells - 0.5f, 0, (float)z / Cells - 0.5f);
                    if (z == Cells || x == Cells) continue;
                    int t = 6 * (z * Cells + x);
                    indices[t] = i;
                    indices[t + 1] = indices[t + 4] = i + stride;
                    indices[t + 2] = indices[t + 3] = i + 1;
                    indices[t + 5] = i + stride + 1;
                }
            var grid = new Mesh { name = "Stage Ocean Grid", vertices = vertices, triangles = indices,
                bounds = new Bounds(Vector3.zero, new Vector3(1, 32, 1)) };
            grid.UploadMeshData(true);
            return grid;
        }
    }
}
