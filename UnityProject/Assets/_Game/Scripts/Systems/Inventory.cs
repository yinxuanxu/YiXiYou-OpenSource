using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Save;

namespace Zaomeng
{
    [System.Serializable]
    public class InvSlot
    {
        public int id;      // 0 = 空
        public int count;
    }

    /// <summary>
    /// 背包：24 格 + 三个装备位（武器/护甲/护符）。
    /// 消耗品与材料可叠加，装备每件占一格。
    /// </summary>
    public static class Inventory
    {
        public const int SlotCount = 24;
        public const int MaxStack = 99;

        public static readonly InvSlot[] Slots = new InvSlot[SlotCount];
        public static int WeaponId, ArmorId, CharmId, HelmId, BracerId, BootsId;

        static bool loaded;

        public static System.Action Changed;
        public static System.Action<int, int> ItemAdded;

        static void EnsureInit()
        {
            if (loaded) return;
            for (int i = 0; i < SlotCount; i++) if (Slots[i] == null) Slots[i] = new InvSlot();
            loaded = true;
        }

        public static void Load()
        {
            EnsureInit();
            for (int i = 0; i < SlotCount; i++)
            {
                Slots[i].id = PlayerPrefs.GetInt("zm_inv_id_" + i, 0);
                Slots[i].count = PlayerPrefs.GetInt("zm_inv_ct_" + i, 0);
            }
            WeaponId = PlayerPrefs.GetInt("zm_eq_w", 0);
            ArmorId = PlayerPrefs.GetInt("zm_eq_a", 0);
            CharmId = PlayerPrefs.GetInt("zm_eq_c", 0);
            HelmId = PlayerPrefs.GetInt("zm_eq_h", 0);
            BracerId = PlayerPrefs.GetInt("zm_eq_b", 0);
            BootsId = PlayerPrefs.GetInt("zm_eq_f", 0);
        }

        public static void Save()
        {
            EnsureInit();
            for (int i = 0; i < SlotCount; i++)
            {
                PlayerPrefs.SetInt("zm_inv_id_" + i, Slots[i].id);
                PlayerPrefs.SetInt("zm_inv_ct_" + i, Slots[i].count);
            }
            PlayerPrefs.SetInt("zm_eq_w", WeaponId);
            PlayerPrefs.SetInt("zm_eq_a", ArmorId);
            PlayerPrefs.SetInt("zm_eq_c", CharmId);
            PlayerPrefs.SetInt("zm_eq_h", HelmId);
            PlayerPrefs.SetInt("zm_eq_b", BracerId);
            PlayerPrefs.SetInt("zm_eq_f", BootsId);
            PlayerPrefs.Save();
        }

        public static void EnsureLoaded()
        {
            if (!loaded) Load();
        }

        /// <summary>加入物品，返回是否全部装下。</summary>
        public static bool Add(int id, int count = 1)
        {
            EnsureLoaded();
            var def = ItemDb.Get(id);
            if (def == null || count <= 0) return false;

            int initialCount = count;
            if (def.stackable)
            {
                // 先叠到已有格
                for (int i = 0; i < SlotCount && count > 0; i++)
                {
                    if (Slots[i].id == id && Slots[i].count < MaxStack)
                    {
                        int add = Mathf.Min(MaxStack - Slots[i].count, count);
                        Slots[i].count += add;
                        count -= add;
                    }
                }
            }

            // 再找空格
            for (int i = 0; i < SlotCount && count > 0; i++)
            {
                if (Slots[i].id == 0)
                {
                    Slots[i].id = id;
                    Slots[i].count = def.stackable ? Mathf.Min(MaxStack, count) : 1;
                    count -= Slots[i].count;
                }
            }

            int addedCount = initialCount - count;
            Save();
            if (Changed != null) Changed();
            if (addedCount > 0)
            {
                if (id == 401) UnifiedSaveManager.AddSpiritLight(addedCount);
                ItemAdded?.Invoke(id, addedCount);
            }
            return count <= 0;
        }

        public static void RemoveAt(int index, int count = 1)
        {
            EnsureLoaded();
            if (index < 0 || index >= SlotCount || Slots[index].id == 0) return;
            Slots[index].count -= count;
            if (Slots[index].count <= 0) { Slots[index].id = 0; Slots[index].count = 0; }
            Save();
            if (Changed != null) Changed();
        }

        public static int CountOf(int id)
        {
            EnsureLoaded();
            int n = 0;
            for (int i = 0; i < SlotCount; i++) if (Slots[i].id == id) n += Slots[i].count;
            return n;
        }

        /// <summary>按物品标签（如 TAG_SKYBOOK_PAGE）统计行囊中的物品总数。</summary>
        public static int CountByTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return 0;
            EnsureLoaded();
            int n = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                if (Slots[i].id != 0 && Slots[i].count > 0 && ItemDb.HasTag(Slots[i].id, tag))
                    n += Slots[i].count;
            }
            return n;
        }

        public static int Luck
        {
            get
            {
                EnsureLoaded();
                return 2 * (ItemDb.Quality(WeaponId) + ItemDb.Quality(ArmorId) + ItemDb.Quality(CharmId)
                    + ItemDb.Quality(HelmId) + ItemDb.Quality(BracerId) + ItemDb.Quality(BootsId));
            }
        }

        /// <summary>由特殊遗珍（如【赤金凤翅长翎冠 · 幻焰瞬步】）赋予的短暂暴击率增益。</summary>
        public static float TemporaryCritBonus;

        public static float CriticalChance
        {
            get
            {
                EnsureLoaded();
                float bonus = TemporaryCritBonus;
                int[] eq = { HelmId, ArmorId, BootsId, WeaponId, BracerId, CharmId };
                for (int i = 0; i < eq.Length; i++)
                {
                    var d = ItemDb.Get(eq[i]);
                    if (d != null) bonus += d.critBonus;
                }
                for (int s = 0; s < ItemDb.Sets.Length; s++)
                {
                    var set = ItemDb.Sets[s];
                    int cnt = GetSetEquippedCount(set.id);
                    if (cnt >= 2) bonus += set.twoPieceCritBonus;
                    if (cnt >= 4) bonus += set.fourPieceCritBonus;
                }
                return Mathf.Clamp01(.05f + Luck * .0025f + bonus);
            }
        }
        public const float CriticalMultiplier = 1.5f;

        internal static bool TryForge(int id)
        {
            var item = ItemDb.Get(id);
            if (item == null || !ItemDb.IsEquipment(item.type) || ItemDb.Quality(id) >= ItemDb.MaxQuality)
                return false;
            EnsureLoaded();
            var inputs = new int[3];
            int found = 0;
            for (int i = 0; i < SlotCount && found < inputs.Length; i++)
                if (Slots[i].id == id && Slots[i].count == 1) inputs[found++] = i;
            if (found != inputs.Length) return false;

            foreach (int index in inputs)
            {
                Slots[index].id = 0;
                Slots[index].count = 0;
            }
            Slots[inputs[0]].id = ItemDb.Upgrade(id);
            Slots[inputs[0]].count = 1;
            Save();
            Changed?.Invoke();
            return true;
        }

        internal static bool TryRefinePill()
        {
            if (CountOf(Alchemy.Herb) < 2 || CountOf(Alchemy.Dew) < 1) return false;
            int herbs = 2;
            int dew = 1;
            var remaining = new int[SlotCount];
            int destination = -1;
            for (int i = 0; i < SlotCount; i++)
            {
                var slot = Slots[i];
                int consume = slot.id == Alchemy.Herb ? Mathf.Min(herbs, slot.count)
                    : slot.id == Alchemy.Dew ? Mathf.Min(dew, slot.count) : 0;
                if (slot.id == Alchemy.Herb) herbs -= consume;
                if (slot.id == Alchemy.Dew) dew -= consume;
                remaining[i] = slot.count - consume;
                if (slot.id == Alchemy.Pill && slot.count < MaxStack) destination = i;
                else if (destination < 0 && remaining[i] == 0) destination = i;
            }
            if (destination < 0) return false;

            for (int i = 0; i < SlotCount; i++)
            {
                Slots[i].count = remaining[i];
                if (remaining[i] == 0) Slots[i].id = 0;
            }
            Slots[destination].id = Alchemy.Pill;
            Slots[destination].count++;
            Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>按 balance_nine_heaven.json 的炼丹配方消耗材料并产出成品丹药。</summary>
        internal static bool TryCraftAlchemy(int outputId, int outputCount, int herbId, int herbCount, int catId, int catCount)
        {
            EnsureLoaded();
            if (outputId <= 0 || outputCount <= 0) return false;
            if (herbId > 0 && herbCount > 0 && CountOf(herbId) < herbCount) return false;
            if (catId > 0 && catCount > 0 && CountOf(catId) < catCount) return false;

            int needHerb = herbId > 0 ? Mathf.Max(0, herbCount) : 0;
            int needCat = catId > 0 ? Mathf.Max(0, catCount) : 0;
            var remaining = new int[SlotCount];
            int destination = -1;

            for (int i = 0; i < SlotCount; i++)
            {
                var slot = Slots[i];
                int consume = 0;
                if (herbId > 0 && slot.id == herbId && needHerb > 0)
                {
                    consume = Mathf.Min(needHerb, slot.count);
                    needHerb -= consume;
                }
                else if (catId > 0 && slot.id == catId && needCat > 0)
                {
                    consume = Mathf.Min(needCat, slot.count);
                    needCat -= consume;
                }
                remaining[i] = slot.count - consume;
                if (slot.id == outputId && remaining[i] + outputCount <= MaxStack) destination = i;
                else if (destination < 0 && remaining[i] == 0) destination = i;
            }
            if (destination < 0) return false;

            for (int i = 0; i < SlotCount; i++)
            {
                Slots[i].count = remaining[i];
                if (remaining[i] == 0) Slots[i].id = 0;
            }
            Slots[destination].id = outputId;
            Slots[destination].count += outputCount;
            Save();
            Changed?.Invoke();
            ItemAdded?.Invoke(outputId, outputCount);
            return true;
        }

        /// <summary>使用消耗品（对玩家生效）。</summary>
        public static bool UseAt(int index)
        {
            EnsureLoaded();
            if (index < 0 || index >= SlotCount) return false;
            var def = ItemDb.Get(Slots[index].id);
            if (def == null || def.type != ItemType.Consumable) return false;

            var player = GameObject.Find("Player");
            if (player == null) return false;

            bool applied = false;
            if (def.heal > 0)
            {
                var hp = player.GetComponent<Damageable>();
                if (hp != null) { hp.Heal(def.heal); applied = true; }
            }
            if (def.mana > 0)
            {
                var mp = player.GetComponent<ManaPool>();
                if (mp != null) { mp.Restore(def.mana); applied = true; }
            }

            if (applied)
            {
                RemoveAt(index, 1);
                Sfx.Hit(0.3f);
                Toast.Show("使用了 " + def.name, 1.4f);
            }
            return applied;
        }

        /// <summary>查询某装备部位当前穿戴的物品 ID（0 = 空位）。</summary>
        public static int GetEquippedId(ItemType slotType)
        {
            EnsureLoaded();
            switch (slotType)
            {
                case ItemType.Weapon: return WeaponId;
                case ItemType.Armor: return ArmorId;
                case ItemType.Charm: return CharmId;
                case ItemType.Helm: return HelmId;
                case ItemType.Bracer: return BracerId;
                case ItemType.Boots: return BootsId;
                default: return 0;
            }
        }

        static void SetEquippedId(ItemType slotType, int id)
        {
            switch (slotType)
            {
                case ItemType.Weapon: WeaponId = id; break;
                case ItemType.Armor: ArmorId = id; break;
                case ItemType.Charm: CharmId = id; break;
                case ItemType.Helm: HelmId = id; break;
                case ItemType.Bracer: BracerId = id; break;
                case ItemType.Boots: BootsId = id; break;
            }
        }

        /// <summary>将指定部位已穿戴的装备卸下放回行囊空位。</summary>
        public static bool Unequip(ItemType slotType)
        {
            EnsureLoaded();
            int cur = GetEquippedId(slotType);
            if (cur == 0) return false;

            int emptyIdx = -1;
            for (int i = 0; i < SlotCount; i++)
            {
                if (Slots[i].id == 0) { emptyIdx = i; break; }
            }
            if (emptyIdx < 0)
            {
                Toast.Show("行囊已满，无法卸下", 1.4f);
                return false;
            }

            Slots[emptyIdx].id = cur;
            Slots[emptyIdx].count = 1;
            SetEquippedId(slotType, 0);
            RefreshAfterEquipChange("卸下：" + ItemDb.NameOf(cur));
            return true;
        }

        /// <summary>装备/卸下（再点一次替换）。</summary>
        public static bool ToggleEquipAt(int index)
        {
            EnsureLoaded();
            if (index < 0 || index >= SlotCount) return false;
            var def = ItemDb.Get(Slots[index].id);
            if (def == null || !ItemDb.IsEquipment(def.type)) return false;

            int old = GetEquippedId(def.type);
            SetEquippedId(def.type, Slots[index].id);
            if (old != 0) { Slots[index].id = old; Slots[index].count = 1; }
            else { Slots[index].id = 0; Slots[index].count = 0; }

            RefreshAfterEquipChange("装备：" + def.name);
            return true;
        }

        static void RefreshAfterEquipChange(string toastMsg)
        {
            Save();
            if (Changed != null) Changed();

            var player = GameObject.Find("Player");
            if (player != null)
            {
                var ps = player.GetComponent<PlayerStats>();
                if (ps != null) ps.Refresh();
            }
            Sfx.Skill();
            Toast.Show(toastMsg, 1.4f);
        }

        /// <summary>清空行囊与全部装备位并持久化。</summary>
        public static void ResetAll()
        {
            EnsureInit();
            for (int i = 0; i < SlotCount; i++)
            {
                Slots[i].id = 0;
                Slots[i].count = 0;
            }
            WeaponId = ArmorId = CharmId = 0;
            HelmId = BracerId = BootsId = 0;
            Save();
            Changed?.Invoke();
        }

        /// <summary>导出行囊与装备快照到统一存档结构。</summary>
        public static void ExportTo(InventorySaveData target)
        {
            if (target == null) return;
            EnsureLoaded();
            target.EnsureIntegrity();
            target.hasInventorySnapshot = true;
            target.slots.Clear();
            for (int i = 0; i < SlotCount; i++)
                target.slots.Add(new InvSlot { id = Slots[i].id, count = Slots[i].count });
            target.weaponId = WeaponId;
            target.armorId = ArmorId;
            target.charmId = CharmId;
            target.helmId = HelmId;
            target.bracerId = BracerId;
            target.bootsId = BootsId;
        }

        /// <summary>从统一存档结构还原行囊与装备快照。</summary>
        public static void RestoreFrom(InventorySaveData source)
        {
            if (source == null || !source.hasInventorySnapshot) return;
            EnsureInit();
            for (int i = 0; i < SlotCount; i++)
            {
                if (source.slots != null && i < source.slots.Count && source.slots[i] != null)
                {
                    Slots[i].id = source.slots[i].id;
                    Slots[i].count = source.slots[i].count;
                }
                else
                {
                    Slots[i].id = 0;
                    Slots[i].count = 0;
                }
            }
            WeaponId = source.weaponId;
            ArmorId = source.armorId;
            CharmId = source.charmId;
            HelmId = source.helmId;
            BracerId = source.bracerId;
            BootsId = source.bootsId;
            Save();
            Changed?.Invoke();
        }

        /// <summary>当前所有已穿戴装备 + 激活套装提供的总加成。</summary>
        public static void GetBonuses(out float atkPct, out float hpFlat, out float mpFlat)
        {
            EnsureLoaded();
            ComputeBonusesForSet(HelmId, ArmorId, BootsId, WeaponId, BracerId, CharmId, out atkPct, out hpFlat, out mpFlat, out _);
        }

        /// <summary>模拟将指定部位换为 candidateItemId 后的总属性，用于人物界面实时红绿对比。</summary>
        public static void PreviewBonusesWith(ItemType slotType, int candidateItemId, out float atkPct, out float hpFlat, out float mpFlat, out float critChance)
        {
            EnsureLoaded();
            int h = slotType == ItemType.Helm ? candidateItemId : HelmId;
            int a = slotType == ItemType.Armor ? candidateItemId : ArmorId;
            int b = slotType == ItemType.Boots ? candidateItemId : BootsId;
            int w = slotType == ItemType.Weapon ? candidateItemId : WeaponId;
            int br = slotType == ItemType.Bracer ? candidateItemId : BracerId;
            int c = slotType == ItemType.Charm ? candidateItemId : CharmId;
            ComputeBonusesForSet(h, a, b, w, br, c, out atkPct, out hpFlat, out mpFlat, out critChance);
        }

        static void ComputeBonusesForSet(int h, int a, int b, int w, int br, int c,
            out float atkPct, out float hpFlat, out float mpFlat, out float critChance)
        {
            atkPct = 0f; hpFlat = 0f; mpFlat = 0f;
            float critBonus = 0f;
            int[] eq = { h, a, b, w, br, c };
            int luck = 0;
            for (int i = 0; i < eq.Length; i++)
            {
                luck += 2 * ItemDb.Quality(eq[i]);
                var def = ItemDb.Get(eq[i]);
                if (def == null) continue;
                atkPct += def.atkPct;
                hpFlat += def.hpFlat;
                mpFlat += def.mpFlat;
                critBonus += def.critBonus;
            }
            for (int s = 0; s < ItemDb.Sets.Length; s++)
            {
                var set = ItemDb.Sets[s];
                int cnt = 0;
                for (int i = 0; i < eq.Length; i++)
                {
                    var d = ItemDb.Get(eq[i]);
                    if (d != null && d.setId == set.id) cnt++;
                }
                if (cnt >= 2)
                {
                    atkPct += set.twoPieceAtkPct;
                    hpFlat += set.twoPieceHpFlat;
                    mpFlat += set.twoPieceMpFlat;
                    critBonus += set.twoPieceCritBonus;
                }
                if (cnt >= 4)
                {
                    atkPct += set.fourPieceAtkPct;
                    hpFlat += set.fourPieceHpFlat;
                    critBonus += set.fourPieceCritBonus;
                }
            }
            critChance = .05f + luck * .0025f + critBonus;
        }

        public static int GetSetEquippedCount(string setId)
        {
            if (string.IsNullOrEmpty(setId)) return 0;
            EnsureLoaded();
            int cnt = 0;
            int[] eq = { HelmId, ArmorId, BootsId, WeaponId, BracerId, CharmId };
            for (int i = 0; i < eq.Length; i++)
            {
                var d = ItemDb.Get(eq[i]);
                if (d != null && d.setId == setId) cnt++;
            }
            return cnt;
        }

        public static bool HasSpecialEffect(string effectId)
        {
            if (string.IsNullOrEmpty(effectId)) return false;
            EnsureLoaded();
            int[] eq = { HelmId, ArmorId, BootsId, WeaponId, BracerId, CharmId };
            for (int i = 0; i < eq.Length; i++)
            {
                var d = ItemDb.Get(eq[i]);
                if (d != null && d.specialEffectId == effectId) return true;
            }
            return false;
        }

        public static bool HasItemAnywhere(int id)
        {
            EnsureLoaded();
            int baseId = ItemDb.BaseId(id);
            int[] eq = { HelmId, ArmorId, BootsId, WeaponId, BracerId, CharmId };
            for (int i = 0; i < eq.Length; i++)
                if (eq[i] != 0 && ItemDb.BaseId(eq[i]) == baseId) return true;
            for (int i = 0; i < SlotCount; i++)
                if (Slots[i].id != 0 && ItemDb.BaseId(Slots[i].id) == baseId) return true;
            return false;
        }

        /// <summary>收集行囊中属于指定部位的全部候选装备槽位索引，按综合战力从高到低排序。</summary>
        public static List<int> GetCandidatesForSlot(ItemType slotType)
        {
            EnsureLoaded();
            var list = new List<int>();
            for (int i = 0; i < SlotCount; i++)
            {
                if (Slots[i].id == 0) continue;
                var d = ItemDb.Get(Slots[i].id);
                if (d != null && d.type == slotType)
                    list.Add(i);
            }
            list.Sort((a, b) => ItemDb.ComputePowerScore(Slots[b].id).CompareTo(ItemDb.ComputePowerScore(Slots[a].id)));
            return list;
        }

        /// <summary>获取玩家当前已勘明到达的最高九重天层数（1..9），用于控制装备逐阶进阶门槛，绝不允许开局跳阶。</summary>
        public static int GetHighestReachedNineHeavenTier()
        {
            int highest = 1;
            var cur = WorldMapRegistry.GetCurrentNineHeavenTier();
            if (cur != null && cur.activeOrder > highest) highest = cur.activeOrder;
            var tiers = MapDataCatalog.OrderedTiers;
            for (int i = 0; i < tiers.Count; i++)
            {
                if (WorldMapRegistry.IsZoneFogRevealed(tiers[i].zoneId) && tiers[i].activeOrder > highest)
                    highest = tiers[i].activeOrder;
            }
            return highest;
        }

        /// <summary>同阶打磨：将行囊中装备从「下品 → 中品 → 上品」逐步精炼提升成色。</summary>
        public static bool TryPolishBagItem(int bagIndex)
        {
            EnsureLoaded();
            if (bagIndex < 0 || bagIndex >= SlotCount || Slots[bagIndex].id == 0) return false;
            int oldId = Slots[bagIndex].id;
            if (!ItemDb.GetPolishRecipe(oldId, out int matId, out int matNeed, out int essNeed))
                return false;

            if (matId > 0 && CountOf(matId) < matNeed)
            {
                Toast.Show($"灵材不足：打磨需要 {ItemDb.NameOf(matId)} ×{matNeed}", 1.8f);
                return false;
            }
            if (essNeed > 0 && Progress.Essence < essNeed)
            {
                Toast.Show($"灵蕴不足：打磨需要 {essNeed} 灵蕴", 1.8f);
                return false;
            }

            if (essNeed > 0 && !Progress.TrySpendEssence(essNeed)) return false;
            if (matId > 0) ConsumeMaterial(matId, matNeed);

            int newId = ItemDb.Upgrade(oldId);
            Slots[bagIndex].id = newId;
            Slots[bagIndex].count = 1;
            Save();
            Changed?.Invoke();
            Sfx.Unlock();
            Toast.Show($"器物打磨精进！【{ItemDb.NameOf(newId)}】（{ItemDb.FullQualityLabel(newId)}）", 2.4f);
            return true;
        }

        /// <summary>消耗九重天灵材与灵蕴，严格按重位门槛将行囊中装备逐阶破境（若原装已打磨至上品，破境后直接继承为新阶中品！）。</summary>
        public static bool TryEvolveBagItem(int bagIndex)
        {
            EnsureLoaded();
            if (bagIndex < 0 || bagIndex >= SlotCount || Slots[bagIndex].id == 0) return false;
            int oldId = Slots[bagIndex].id;
            var def = ItemDb.Get(oldId);
            if (def == null || def.evolveToId <= 0) return false;

            int minTier = def.evolveMinTier;
            if (minTier >= 10)
            {
                Toast.Show("神珍重铸将于后续【天庭 · 三十三天 / 凌霄宝殿】主线篇章开启，九重天篇章最高至仙品", 2.6f);
                return false;
            }
            bool sandboxBypass = NineHeavenDevSandbox.Instance != null && NineHeavenDevSandbox.Instance.IsActive;
            if (minTier > 1 && !sandboxBypass && GetHighestReachedNineHeavenTier() < minTier)
            {
                Toast.Show($"境界未至：需先登临第{InkGoldUI.ToChineseNumeral(minTier, false)}重天阶，方可淬炼此阶披挂", 2.2f);
                return false;
            }

            int matId = def.evolveMatId;
            int matNeed = Mathf.Max(1, def.evolveMatCount);
            int essNeed = Mathf.Max(0, def.evolveEssenceCost);

            if (matId > 0 && CountOf(matId) < matNeed)
            {
                Toast.Show($"灵材不足：需要 {ItemDb.NameOf(matId)} ×{matNeed}", 1.8f);
                return false;
            }
            if (essNeed > 0 && Progress.Essence < essNeed)
            {
                Toast.Show($"灵蕴不足：需要 {essNeed} 灵蕴", 1.8f);
                return false;
            }

            if (essNeed > 0 && !Progress.TrySpendEssence(essNeed)) return false;
            if (matId > 0) ConsumeMaterial(matId, matNeed);

            // 若原装已打磨至「上品」，破境后馈赠为新大品阶的「中品」，绝不浪费前期打磨心血！
            int inheritGrade = ItemDb.SubGrade(oldId) >= ItemDb.MaxSubGrade ? 1 : 0;
            int targetId = ItemDb.MakeGradedId(def.evolveToId, inheritGrade);
            Slots[bagIndex].id = targetId;
            Slots[bagIndex].count = 1;
            Save();
            Changed?.Invoke();
            Sfx.Unlock();
            Toast.Show($"破境进阶成功！【{def.name}】→【{ItemDb.NameOf(targetId)}】（{ItemDb.FullQualityLabel(targetId)}）", 2.8f);
            return true;
        }

        static void ConsumeMaterial(int matId, int amount)
        {
            for (int i = 0; i < SlotCount && amount > 0; i++)
            {
                if (Slots[i].id != matId) continue;
                int take = Mathf.Min(amount, Slots[i].count);
                Slots[i].count -= take;
                amount -= take;
                if (Slots[i].count <= 0) { Slots[i].id = 0; Slots[i].count = 0; }
            }
        }

        /// <summary>一键最优配装：为全部 6 个部位自动换上行囊里综合评分更高的装备。</summary>
        public static int EquipBestAll()
        {
            EnsureLoaded();
            ItemType[] allSlots = { ItemType.Helm, ItemType.Armor, ItemType.Bracer, ItemType.Weapon, ItemType.Boots, ItemType.Charm };
            int upgraded = 0;
            for (int s = 0; s < allSlots.Length; s++)
            {
                ItemType slotType = allSlots[s];
                int curId = GetEquippedId(slotType);
                float curScore = curId != 0 ? ItemDb.ComputePowerScore(curId) : -1f;
                int bestIdx = -1;
                float bestScore = curScore;

                for (int i = 0; i < SlotCount; i++)
                {
                    if (Slots[i].id == 0) continue;
                    var d = ItemDb.Get(Slots[i].id);
                    if (d == null || d.type != slotType) continue;
                    float sc = ItemDb.ComputePowerScore(Slots[i].id);
                    if (sc > bestScore + 0.01f)
                    {
                        bestScore = sc;
                        bestIdx = i;
                    }
                }

                if (bestIdx >= 0)
                {
                    int newId = Slots[bestIdx].id;
                    SetEquippedId(slotType, newId);
                    if (curId != 0) { Slots[bestIdx].id = curId; Slots[bestIdx].count = 1; }
                    else { Slots[bestIdx].id = 0; Slots[bestIdx].count = 0; }
                    upgraded++;
                }
            }

            if (upgraded > 0)
                RefreshAfterEquipChange($"已一键换上 {upgraded} 件最优披挂");
            else
                Toast.Show("当前全身已是最佳配装", 1.5f);
            return upgraded;
        }
    }
}
