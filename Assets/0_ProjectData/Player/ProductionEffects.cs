using UnityEngine;
namespace Bulldozer.Player
{
    // Cosmetic pool only. Transactions are committed before any flight or burst starts.
    public sealed class ProductionEffects : MonoBehaviour
    {
        public Transform hopper,mouth,tray;
        public ParticleSystem[] smoke;
        public ParticleSystem completionSparks;
        public Material itemMaterial;
        public MinerEquipment equipment;
        const int PoolSize=12;
        sealed class Flight {public Transform transform;public MeshFilter mesh;public Renderer renderer;public Vector3 from,to;public Transform destination;public float age,duration;public bool active,refined,aligned;public Quaternion endRotation;public float startScale,endScale,arc;public System.Action landed;public MaterialPropertyBlock properties=new MaterialPropertyBlock();}
        readonly Flight[] flights=new Flight[PoolSize];
        int cursor;
        public int ActiveFlights {get;private set;}
        void Awake()
        {
            if(!equipment)equipment=FindFirstObjectByType<MinerEquipment>();
            for(int i=0;i<PoolSize;i++)
            {
                var go=new GameObject("Pooled Transfer "+i,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(transform,false);var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=itemMaterial;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;go.SetActive(false);
                flights[i]=new Flight{transform=go.transform,mesh=go.GetComponent<MeshFilter>(),renderer=r};
            }
        }
        void OnEnable(){if(Application.isPlaying)foreach(var s in smoke)if(s)s.Play();}
        public void Fly(int id,Vector3 from,Vector3 to,Transform follow=null,float duration=.65f)=>Fly(id,from,to,follow,duration,null,null,1);
        // Landing variant: the block arcs higher over longer throws, turns to its slot rotation and size,
        // and reports when it touches down so the real slot item can appear exactly then.
        public void Fly(int id,Vector3 from,Vector3 to,Transform follow,float duration,Quaternion? endRotation,System.Action landed,float endScale)
        {
            if(flights[0]==null){landed?.Invoke();return;}var f=flights[cursor++%PoolSize];
            // A recycled flight that never landed still reveals its block.
            if(f.active&&f.landed!=null){var pending=f.landed;f.landed=null;pending();}
            f.from=from;f.to=to;f.destination=follow;f.age=0;f.duration=Mathf.Max(.1f,duration);f.active=true;
            f.landed=landed;f.aligned=endRotation.HasValue;f.endRotation=endRotation??Quaternion.identity;f.startScale=1.25f;f.endScale=endScale;
            f.arc=landed!=null?Mathf.Clamp(.45f+Vector3.Distance(from,to)*.18f,.55f,1.3f):.65f;
            f.mesh.sharedMesh=equipment.MeshForItem(id);f.refined=MiningResources.Refined(id);
            if(equipment.resourceMaterials!=null&&equipment.resourceMaterials.Length==12){f.renderer.sharedMaterial=equipment.resourceMaterials[id];f.renderer.SetPropertyBlock(null);}
            else{f.renderer.sharedMaterial=itemMaterial;f.properties.SetColor("_BaseColor",MiningResources.Color(id));f.renderer.SetPropertyBlock(f.properties);}
            f.transform.position=from;f.transform.rotation=Quaternion.identity;f.transform.localScale=Vector3.one*1.25f;f.transform.gameObject.SetActive(true);
        }
        public void Finished(int id){Fly(id,mouth.position,tray.position);if(completionSparks)completionSparks.Emit(6);}
        void Update()
        {
            bool processing=equipment&&equipment.RefineryInputCount>0&&equipment.RefineryOutputCount<100;
            foreach(var system in smoke)if(system){var emission=system.emission;emission.enabled=processing;}
            ActiveFlights=0;
            foreach(var f in flights)
            {
                if(f==null||!f.active)continue;f.age+=Time.deltaTime;float t=Mathf.Clamp01(f.age/f.duration);Vector3 end=f.destination?f.destination.position:f.to;
                float glide=f.landed!=null?t*t*(3-2*t):t;
                f.transform.position=Vector3.Lerp(f.from,end,glide)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*f.arc);
                if(f.aligned){f.transform.rotation=Quaternion.Slerp(Quaternion.Euler(0,-120,25)*f.endRotation,f.endRotation,t*t);f.transform.localScale=Vector3.one*Mathf.Lerp(f.startScale,f.endScale,t);}
                else
                f.transform.rotation=f.refined?Quaternion.Euler(0,0,Mathf.Sin(t*Mathf.PI)*12):Quaternion.Euler((1-t)*80,(1-t)*140,0);
                if(t>=1){f.active=false;f.transform.gameObject.SetActive(false);var landed=f.landed;f.landed=null;landed?.Invoke();}else ActiveFlights++;
            }
        }
        void OnDisable(){foreach(var f in flights)if(f!=null){f.active=false;f.transform.gameObject.SetActive(false);var landed=f.landed;f.landed=null;landed?.Invoke();}foreach(var s in smoke)if(s)s.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
    }
}

