using UnityEngine;

namespace KoreanCoast
{
    // Visual flight/opening only. FishingOperation owns timing, radius, and catches.
    public sealed class DeployedNetVisual : MonoBehaviour
    {
        private GameObject ball, net;
        private Vector3 start, destination;
        private float radius, age;
        private VoyageAudio landingSound;
        public void Initialize(Vector3 from, Vector3 to, float captureRadius, VoyageAudio sound)
        {
            landingSound = sound;
            start = from + Vector3.up; destination = to + Vector3.up * .4f; radius = captureRadius;
            ball = MarineVisualCatalog.Create("proj_net_ball", transform);
            net = MarineVisualCatalog.Create("proj_net", transform);
            if (net != null) net.SetActive(false);
            transform.position = start;
        }
        private void Update()
        {
            age += Time.deltaTime;
            float flight = Mathf.Clamp01(age / .45f);
            transform.position = Vector3.Lerp(start, destination, flight) + Vector3.up * (Mathf.Sin(flight * Mathf.PI) * 4);
            if (ball != null) { ball.SetActive(flight < 1); ball.transform.Rotate(0, 180 * Time.deltaTime, 140 * Time.deltaTime); }
            if (net != null && flight >= 1)
            {
                if (!net.activeSelf)
                {
                    net.SetActive(true);
                    landingSound?.Splash();
                }
                float open = Mathf.SmoothStep(.08f, 1, Mathf.Clamp01((age - .45f) / .55f));
                net.transform.localScale = new Vector3(radius * open, 1, radius * open);
            }
        }
    }
}
