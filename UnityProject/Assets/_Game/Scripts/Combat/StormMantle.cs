using UnityEngine;

namespace Zaomeng
{
    public sealed class StormMantle : MonoBehaviour
    {
        Mesh mesh;
        Material fire;
        float radius, age;
        int beat;
        // The two banks of fire pass on opposite sides so the actor remains visible.
        public void Pulse(float size, int strike)
        {
            if (!mesh) Build();
            radius = size;
            beat = strike;
            age = 0;
            gameObject.SetActive(true);
            Pose();
        }

        void Build()
        {
            const int steps = 40;
            int strip = (steps+1)*2;
            var positions = new Vector3[strip*2];
            var uv = new Vector2[positions.Length];
            var triangles = new int[steps*12];
            for (int bank=0; bank<2; bank++)
            for (int i=0; i<=steps; i++)
            {
                float t=i/(float)steps;
                float a=bank*Mathf.PI + t*2.98f;
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                int k=bank*strip+i*2;
                float baseY=.08f+t*.65f;
                positions[k]=radial*(.65f+.22f*t)+Vector3.up*baseY;
                positions[k+1]=radial*(.82f+.23f*t)+Vector3.up*(baseY+1.65f);
                uv[k]=new Vector2(t,0); uv[k+1]=new Vector2(t,1);
                if(i==steps)continue;
                int tri=(bank*steps+i)*6;
                triangles[tri]=k;triangles[tri+1]=k+1;triangles[tri+2]=k+2;
                triangles[tri+3]=k+2;triangles[tri+4]=k+1;triangles[tri+5]=k+3;
            }
            mesh=new Mesh {name="Swept fire banks", vertices=positions, uv=uv, triangles=triangles};
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            fire=new Material(Shader.Find("Sprites/Default")) { mainTexture=Resources.Load<Texture2D>("SkillPaint/Vortex") };
            renderer.sharedMaterial=fire;
        }

        void Update()
        {
            age+=Time.deltaTime;
            if(age>=.28f){gameObject.SetActive(false);return;}
            Pose();
        }

        void Pose()
        {
            float t=age/.28f;
            float r=radius*Mathf.Lerp(.67f,1f,t);
            transform.localScale=new Vector3(r,1,r);
            transform.localRotation=Quaternion.Euler(0,beat*103+age*660,0);
            fire.color=new Color(1,1,1,1-Mathf.SmoothStep(0,1,t));
        }

        void OnDestroy(){if(mesh)Destroy(mesh);if(fire)Destroy(fire);}
    }
}
