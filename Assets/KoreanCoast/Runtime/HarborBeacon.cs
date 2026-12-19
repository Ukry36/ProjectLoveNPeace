using UnityEngine;

namespace KoreanCoast
{
    public sealed class HarborBeacon : MonoBehaviour
    {
        private FishingOperation operation;
        private Light lantern;
        private Light[] beams;
        private Transform sweep;
        private GameObject lens;
        private Material lensMaterial;
        public bool IsLit => lantern != null && lantern.enabled;
        public void Initialize(FishingOperation mission)
        {
            operation=mission;
            lantern=gameObject.AddComponent<Light>();lantern.type=LightType.Point;
            lantern.color=new Color(1,.82f,.48f);lantern.range=28;lantern.intensity=6;lantern.shadows=LightShadows.None;
            sweep=new GameObject("Rotating Lighthouse Beams").transform;sweep.SetParent(transform,false);
            beams=new Light[2];
            for(int i=0;i<beams.Length;i++)
            {
                var node=new GameObject("Lighthouse Beam "+i);node.transform.SetParent(sweep,false);
                node.transform.localRotation=Quaternion.LookRotation(i==0?new Vector3(1,-.08f,0):new Vector3(-1,-.08f,0));
                var beam=node.AddComponent<Light>();beam.type=LightType.Spot;beam.spotAngle=28;beam.range=90;beam.intensity=30;
                beam.color=lantern.color;beam.shadows=LightShadows.None;beams[i]=beam;
            }
            // A narrow glowing band sits just outside the asset's opaque lantern glass, below its roof.
            lens=GameObject.CreatePrimitive(PrimitiveType.Cylinder);lens.name="Lighthouse Glowing Lens";
            Destroy(lens.GetComponent<Collider>());lens.transform.SetParent(transform,false);lens.transform.localScale=new Vector3(.31f,.045f,.31f);
            lensMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));lensMaterial.SetColor("_BaseColor",new Color(3,2.3f,1));
            lens.GetComponent<Renderer>().sharedMaterial=lensMaterial;
            ApplyClock();
        }
        private void Update() => ApplyClock();
        private void ApplyClock()
        {
            bool night=operation!=null&&operation.IsNight;
            if(lantern!=null)lantern.enabled=night;
            if(beams!=null)foreach(var beam in beams)beam.enabled=night;
            if(lens!=null)lens.SetActive(night);
            if(sweep!=null&&operation!=null)sweep.localRotation=Quaternion.Euler(0,operation.Elapsed*25,0);
        }
        private void OnDisable()
        {
            if(lantern!=null)lantern.enabled=false;
            if(beams!=null)foreach(var beam in beams)if(beam!=null)beam.enabled=false;
            if(lens!=null)lens.SetActive(false);
        }
        private void OnDestroy() {if(lensMaterial!=null)Destroy(lensMaterial);}
    }
}
