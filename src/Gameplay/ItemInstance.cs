using Godot;
using System;
using System.Collections.Generic;

namespace TimeKiller.Gameplay
{
    /// <summary>
    /// 런타임 아이템 인스턴스
    /// </summary>
    [GlobalClass]
    public partial class ItemInstance : RefCounted
    {
        public ItemData Data { get; private set; }
        public string InstanceId { get; private set; }
        public int StackCount { get; set; } = 1;

        // 랜덤 롤 스탯 (장비의 경우)
        public Dictionary<string, float> BonusStats { get; private set; } = new();

        // 강화 레벨 (장비의 경우)
        public int EnhancementLevel { get; set; } = 0;
        public const int MAX_ENHANCEMENT = 15;

        public ItemInstance() { }

        public ItemInstance(ItemData data, string instanceId = null)
        {
            Initialize(data, instanceId ?? Guid.NewGuid().ToString());
        }

        public void Initialize(ItemData data, string instanceId)
        {
            Data = data;
            InstanceId = instanceId;

            // 랜덤 스탯 생성 (장비만)
            if (IsEquipment() && Data.Rarity >= Rarity.Uncommon)
            {
                GenerateRandomStats();
            }
        }

        private bool IsEquipment() => Data.Type is ItemType.Weapon or ItemType.Armor or ItemType.Accessory;

        private void GenerateRandomStats()
        {
            var rng = new Random();
            int rollCount = Data.Rarity switch
            {
                Rarity.Uncommon => 1,
                Rarity.Rare => 2,
                Rarity.Epic => 3,
                Rarity.Legendary => 4,
                _ => 0
            };

            var possibleStats = GetPossibleRandomStats();
            for (int i = 0; i < rollCount && possibleStats.Count > 0; i++)
            {
                int idx = rng.Next(possibleStats.Count);
                string stat = possibleStats[idx];
                possibleStats.RemoveAt(idx);

                float value = GetRandomStatValue(stat, Data.Rarity, rng);
                BonusStats[stat] = value;
            }
        }

        private List<string> GetPossibleRandomStats()
        {
            return Data.Type switch
            {
                ItemType.Weapon => new List<string> { "ATK", "AttackSpeed", "CritChance", "CritDamage", "Penetration" },
                ItemType.Armor => new List<string> { "HP", "Armor", "MagicResist", "Dodge", "HealthRegen" },
                ItemType.Accessory => new List<string> { "HP", "ATK", "SpellPower", "ManaRegen", "CooldownReduction", "LifeSteal" },
                _ => new List<string>()
            };
        }

        private float GetRandomStatValue(string stat, Rarity rarity, Random rng)
        {
            float baseValue = stat switch
            {
                "ATK" => 5,
                "HP" => 20,
                "Armor" => 3,
                "MagicResist" => 3,
                "AttackSpeed" => 0.05f,
                "CritChance" => 2,
                "CritDamage" => 5,
                "Dodge" => 1,
                "HealthRegen" => 1,
                "SpellPower" => 5,
                "ManaRegen" => 1,
                "CooldownReduction" => 0.02f,
                "LifeSteal" => 1,
                "Penetration" => 3,
                _ => 1
            };

            float rarityMult = rarity switch
            {
                Rarity.Common => 1f,
                Rarity.Uncommon => 1.5f,
                Rarity.Rare => 2f,
                Rarity.Epic => 3f,
                Rarity.Legendary => 5f,
                _ => 1f
            };

            // ±20% 변동
            float variance = 0.8f + (float)rng.NextDouble() * 0.4f;
            return Mathf.RoundToInt(baseValue * rarityMult * variance * 10f) / 10f;
        }

        /// <summary>
        /// 아이템 강화
        /// </summary>
        public bool TryEnhance()
        {
            if (!IsEquipment() || EnhancementLevel >= MAX_ENHANCEMENT) return false;

            // 강화 비용 체크 (외부에서 골드 차감)
            // 성공 확률 계산
            float successRate = GetEnhancementSuccessRate();
            bool success = (float)GD.Randi() / uint.MaxValue < successRate;

            if (success)
            {
                EnhancementLevel++;
                ApplyEnhancementBonus();
                GameEvents.Instance?.EmitPlaySFX("item_enhance_success");
                return true;
            }
            else
            {
                // 강화 실패시 레벨 다운 또는 파괴 (고강화만)
                if (EnhancementLevel >= 10)
                {
                    EnhancementLevel = Math.Max(0, EnhancementLevel - 1);
                }
                GameEvents.Instance?.EmitPlaySFX("item_enhance_fail");
                return false;
            }
        }

        private float GetEnhancementSuccessRate()
        {
            return EnhancementLevel switch
            {
                <= 3 => 1.0f,
                4 => 0.9f,
                5 => 0.8f,
                6 => 0.7f,
                7 => 0.6f,
                8 => 0.5f,
                9 => 0.4f,
                10 => 0.3f,
                11 => 0.2f,
                12 => 0.15f,
                13 => 0.1f,
                14 => 0.05f,
                _ => 0.02f
            };
        }

        private void ApplyEnhancementBonus()
        {
            // 강화 레벨당 기본 스탯 증가
            float mult = 1f + EnhancementLevel * 0.1f; // 레벨당 10% 증가

            foreach (var kvp in Data.StatModifiers)
            {
                string key = kvp.Key + "_enhanced";
                BonusStats[key] = kvp.Value * (mult - 1f);
            }
        }

        /// <summary>
        /// 총 스탯 수정치 반환 (기본 + 랜덤 + 강화)
        /// </summary>
        public Dictionary<string, float> GetTotalStatModifiers()
        {
            var total = new Dictionary<string, float>();

            // 기본 스탯
            foreach (var kvp in Data.StatModifiers)
            {
                total[kvp.Key] = kvp.Value;
            }

            // 랜덤 스탯
            foreach (var kvp in BonusStats)
            {
                total[kvp.Key] = total.GetValueOrDefault(kvp.Key, 0) + kvp.Value;
            }

            return total;
        }

        /// <summary>
        /// 아이템 툴팁용 설명 생성
        /// </summary>
        public string GetDescription()
        {
            var lines = new List<string> { Data.DisplayName };

            // 희귀도 색상 태그
            string rarityColor = Data.Rarity switch
            {
                Rarity.Common => "[color=#aaaaaa]",
                Rarity.Uncommon => "[color=#44aa44]",
                Rarity.Rare => "[color=#4488ff]",
                Rarity.Epic => "[color=#aa44ff]",
                Rarity.Legendary => "[color=#ff8800]",
                _ => ""
            };
            lines[0] = $"{rarityColor}{Data.DisplayName}[/color] [{Data.Rarity}]";

            // 타입
            lines.Add($"[i]{Data.Type}[/i]");

            // 기본 스탯
            foreach (var kvp in Data.StatModifiers)
            {
                lines.Add($"+{kvp.Value} {kvp.Key}");
            }

            // 랜덤 스탯
            if (BonusStats.Count > 0)
            {
                lines.Add("---");
                lines.Add("[color=#88ff88]랜덤 옵션:[/color]");
                foreach (var kvp in BonusStats)
                {
                    if (!kvp.Key.EndsWith("_enhanced"))
                        lines.Add($"+{kvp.Value} {kvp.Key}");
                }
            }

            // 강화
            if (EnhancementLevel > 0)
            {
                lines.Add("---");
                lines.Add($"[color=#ffaa00]강화 +{EnhancementLevel}[/color]");
            }

            // 설명
            if (!string.IsNullOrEmpty(Data.Description))
            {
                lines.Add("---");
                lines.Add($"[color=#aaaaaa]{Data.Description}[/color]");
            }

            return string.Join("\n", lines);
        }

        // === 세이브/로드 ===

        public ItemSaveData ToSaveData()
        {
            return new ItemSaveData
            {
                ItemId = Data.Id,
                InstanceId = InstanceId,
                StackCount = StackCount,
                BonusStats = new Dictionary<string, float>(BonusStats),
                EnhancementLevel = EnhancementLevel
            };
        }

        public static ItemInstance FromSaveData(ItemSaveData saveData, ItemData data)
        {
            var instance = new ItemInstance(data, saveData.InstanceId);
            instance.StackCount = saveData.StackCount;
            instance.BonusStats = new Dictionary<string, float>(saveData.BonusStats);
            instance.EnhancementLevel = saveData.EnhancementLevel;
            return instance;
        }
    }

    // 세이브용 데이터 구조 (SaveManager.cs에 정의되어 있어야 함)
    // public struct ItemSaveData { ... }
}