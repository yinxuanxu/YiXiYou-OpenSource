using System;
using UnityEngine;

namespace Zaomeng.Systems.Combat
{
    public enum WukongVisualSetTier
    {
        Set1_TravelerBaseline = 1,   // 凡品【初始云纹行装】（光头无冠）
        Set2_KunlunIron = 2,         // 精良前段【玄铁战衣】（短翎玄铁冠）
        Set3_ObsidianDragon = 3,     // 精良高段【玄金云龙甲】（中翎玄金冠）
        Set4_BlazeCrimson = 4,       // 仙品【炽焰赤金甲】（垂臂炽金双翎）
        Set5_ZhenyueBronze = 5,      // 仙品巅峰【镇岳玄铜重甲】（高大玄铜凤翅冠）
        Set6_FourSeasShenzhen = 6    // 神珍预留【四海大圣披挂】（东海/天庭）
    }

    public struct WukongLoadoutSnapshot : IEquatable<WukongLoadoutSnapshot>
    {
        public int WeaponId;
        public int HelmId;
        public int ArmorId;
        public int BracerId;
        public int BootsId;
        public int CharmId;
        public WukongVisualSetTier DominantSetTier;

        public bool Equals(WukongLoadoutSnapshot other)
        {
            return WeaponId == other.WeaponId
                && HelmId == other.HelmId
                && ArmorId == other.ArmorId
                && BracerId == other.BracerId
                && BootsId == other.BootsId
                && CharmId == other.CharmId
                && DominantSetTier == other.DominantSetTier;
        }
    }

    /// <summary>
    /// 《忆西游》V4 悟空实机换装架构预备桥接器（严禁修改旧 33 骨猴哥资产，纯事件驱动与挂点约定）：
    /// - 零 GC 监听六大部位（武器/头冠/甲胄/护腕/战靴/珍玩）变更并广播 LoadoutVisualChanged；
    /// - 当新版 V4 分体悟空模型落地并配置标准挂点名（Socket_WeaponR / Socket_Crown / Socket_Armor / Socket_Charm）时，
    ///   可自动切换套装网格节点或加载对应材质变体，旧基线猴哥保持完全无损只读。
    /// </summary>
    public sealed class WukongEquipmentVisualBridge : MonoBehaviour
    {
        public static WukongEquipmentVisualBridge Instance { get; private set; }
        public static event Action<WukongLoadoutSnapshot> LoadoutVisualChanged;

        public WukongLoadoutSnapshot CurrentSnapshot => lastSnapshot;
        public bool HasModularV4Rig => modularRoot != null;

        WukongLoadoutSnapshot lastSnapshot;
        bool initialized;
        float nextPollAt;
        Transform modularRoot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            LoadoutVisualChanged = null;
        }

        void Awake()
        {
            Instance = this;
            DetectModularRig();
        }

        void Start()
        {
            RefreshSnapshot(forceBroadcast: true);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void DetectModularRig()
        {
            // 仅识别未来 V4 分体换装悟空专属标识节点，绝不碰旧 33 骨猴哥网格
            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] != null && children[i].name == "WukongV4_ModularArmorRoot")
                {
                    modularRoot = children[i];
                    break;
                }
            }
        }

        void Update()
        {
            // 低频零 GC 差量检查（每 0.25s 一次，避免任何 Update 分配）
            if (Time.unscaledTime < nextPollAt) return;
            nextPollAt = Time.unscaledTime + 0.25f;
            RefreshSnapshot(forceBroadcast: false);
        }

        public void RefreshSnapshot(bool forceBroadcast)
        {
            Inventory.EnsureLoaded();
            var snap = new WukongLoadoutSnapshot
            {
                WeaponId = ItemDb.BaseId(Inventory.WeaponId),
                HelmId = ItemDb.BaseId(Inventory.HelmId),
                ArmorId = ItemDb.BaseId(Inventory.ArmorId),
                BracerId = ItemDb.BaseId(Inventory.BracerId),
                BootsId = ItemDb.BaseId(Inventory.BootsId),
                CharmId = ItemDb.BaseId(Inventory.CharmId)
            };
            snap.DominantSetTier = ResolveDominantTier(snap);

            if (!initialized || forceBroadcast || !snap.Equals(lastSnapshot))
            {
                initialized = true;
                lastSnapshot = snap;
                ApplyToModularRigIfPresent(snap);
                LoadoutVisualChanged?.Invoke(snap);
            }
        }

        public static WukongVisualSetTier ResolveDominantTier(WukongLoadoutSnapshot snap)
        {
            // 优先按当前穿戴甲胄/头冠 ID 映射 6 大视觉套装阶级
            int armor = snap.ArmorId;
            int helm = snap.HelmId;
            if (armor >= 530 || helm >= 530) return WukongVisualSetTier.Set6_FourSeasShenzhen;
            if ((armor >= 510 && armor <= 519) || (helm >= 510 && helm <= 519)) return WukongVisualSetTier.Set5_ZhenyueBronze;
            if ((armor >= 500 && armor <= 509) || (helm >= 500 && helm <= 509)) return WukongVisualSetTier.Set4_BlazeCrimson;
            if ((armor >= 520 && armor <= 529) || (helm >= 520 && helm <= 529)) return WukongVisualSetTier.Set3_ObsidianDragon;
            if (armor == 22 || helm == 41 || snap.WeaponId == 12) return WukongVisualSetTier.Set2_KunlunIron;
            return WukongVisualSetTier.Set1_TravelerBaseline;
        }

        void ApplyToModularRigIfPresent(WukongLoadoutSnapshot snap)
        {
            if (modularRoot == null) return;
            // 约定分体子节点命名：ArmorSet_1 .. ArmorSet_6 & Crown_Visible
            int activeTier = (int)snap.DominantSetTier;
            for (int i = 0; i < modularRoot.childCount; i++)
            {
                var child = modularRoot.GetChild(i);
                if (child == null) continue;
                if (child.name.StartsWith("ArmorSet_"))
                {
                    if (int.TryParse(child.name.Substring("ArmorSet_".Length), out int tierNum))
                        child.gameObject.SetActive(tierNum == activeTier);
                }
                else if (child.name == "Socket_Crown")
                {
                    child.gameObject.SetActive(snap.HelmId > 0);
                }
            }
        }
    }
}
