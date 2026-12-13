using UnityEngine;

namespace Zaomeng
{
    public sealed class UnderworldKarmaMirror : MonoBehaviour
    {
        public const int Flag = 4;
        UnderworldPreview world;
        public Renderer face;
        public int materialSlot;
        MaterialPropertyBlock pulse;
        float remaining;
        void Awake()
        {
            world=FindObjectOfType<UnderworldPreview>();
            pulse=new MaterialPropertyBlock();
            world.MechanismsRestored+=Restore;
        }
        void OnDestroy() { if(world) world.MechanismsRestored-=Restore; }
        void Restore() { remaining=0; if(face) face.SetPropertyBlock(null,materialSlot); }
        void Update()
        {
            if(world.NearMechanism(transform.position,2.5f) && world.CompleteMechanism(Flag))
            {
                remaining=2;
                Sfx.Skill();
                Toast.Show("孽镜照魂 · 石壁后尚有一缕灵蕴",2.6f);
            }
            if(remaining<=0 || !face) return;
            remaining=Mathf.Max(0,remaining-Time.deltaTime);
            pulse.SetFloat("_SwirlStrength",.72f+.75f*Mathf.Sin(remaining*Mathf.PI*.5f));
            face.SetPropertyBlock(remaining>0?pulse:null,materialSlot);
        }
    }
}
