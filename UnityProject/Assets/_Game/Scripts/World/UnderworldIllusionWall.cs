using UnityEngine;

namespace Zaomeng
{
    public sealed class UnderworldIllusionWall : MonoBehaviour
    {
        public int rewardFlag;
        public GameObject stone;
        public GameObject essence;
        UnderworldPreview world;
        void Awake() { world=FindObjectOfType<UnderworldPreview>(); }
        void Update()
        {
            bool revealed=(world.Flags & UnderworldKarmaMirror.Flag)!=0;
            bool available=revealed && (world.Flags & rewardFlag)==0;
            if(stone.activeSelf==revealed) stone.SetActive(!revealed);
            if(essence.activeSelf!=available) essence.SetActive(available);
            if(available && world.NearMechanism(transform.position,1.75f) && world.CompleteMechanism(rewardFlag,12))
            {
                essence.SetActive(false);
                Sfx.Unlock(); Toast.Show("虚妄散尽 · 灵蕴 +12");
            }
        }
    }
}
