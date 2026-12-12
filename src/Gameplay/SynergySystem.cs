using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TimeKiller.Gameplay
{
    /// <summary>
    /// 시너지 시스템 - 종족/클래스/원소/장비 세트 시너지 계산 및 관리
    /// </summary>
    public static class SynergySystem
    {
        /// <summary>
        /// 활성화된 시너지 계산
        /// </summary>
        public static List<SynergyTriggerInfo> CalculateActiveSynergies(List<UnitInstance> units)
        {
            var results = new List<SynergyTriggerInfo>();
            var allSynergies = DataManager.Instance.GetAllSynergies().Values;

            foreach (var synergyData in allSynergies)
            {
                var triggered = CheckSynergy(synergyData, units);
                if (triggered != null)
                    results.Add(triggered);
            }

            return results;
        }

        /// <summary>
        /// 특정 시너지 체크
        /// </summary>
        private static SynergyTriggerInfo CheckSynergy(SynergyData synergy, List<UnitInstance> units)
        {
            // 조건에 맞는 유닛 필터링
            var matchingUnits = new List<UnitInstance>();

            foreach (var unit in units)
            {
                if (unit.IsDead) continue;

                bool matches = synergy.Type switch
                {
                    SynergyType.Race => unit.Data.Race == synergy.Key,
                    SynergyType.Class => unit.Data.Class.ToString() == synergy.Key,
                    SynergyType.Element => unit.Data.Element == synergy.Key, // TODO: 원소 시스템 추가시
                    SynergyType.EquipmentSet => unit.EquippedItems.Any(i => i.Data.SetId == synergy.Key),
                    SynergyType.Unique => synergy.RequiredUnitIds.Contains(unit.Data.Id),
                    _ => false
                };

                if (matches)
                    matchingUnits.Add(unit);
            }

            // 티어별 활성화 체크
            int count = matchingUnits.Count;
            int activeTier = 0;

            for (int i = 0; i < synergy.Tiers.Length; i++)
            {
                if (count >= synergy.Tiers[i])
                    activeTier = i + 1;
                else
                    break;
            }

            if (activeTier == 0) return null;

            // 보너스 스탯 계산
            var bonusStats = new Dictionary<string, float>();
            foreach (var bonus in synergy.Bonuses)
            {
                if (activeTier - 1 < bonus.Values.Length)
                {
                    bonusStats[bonus.Stat] = bonus.Values[activeTier - 1];
                }
            }

            return new SynergyTriggerInfo
            {
                SynergyId = synergy.Id,
                Type = synergy.Type,
                Tier = activeTier,
                Units = matchingUnits,
                BonusStats = bonusStats
            };
        }

        /// <summary>
        /// 시너지 설명 텍스트 생성 (UI용)
        /// </summary>
        public static string GetSynergyDescription(SynergyData synergy, int currentCount, int maxTier = -1)
        {
            var lines = new List<string>();
            lines.Add($"[color=#ffff00]{synergy.DisplayName}[/color]");

            // 현재 카운트 표시
            string countColor = currentCount > 0 ? "#88ff88" : "#ff8888";
            lines.Add($"[color={countColor}]{currentCount} / {synergy.Tiers.Last()}[/color] 유닛");

            lines.Add("");

            for (int i = 0; i < synergy.Tiers.Length; i++)
            {
                int tier = synergy.Tiers[i];
                bool active = currentCount >= tier;
                bool isMaxTier = maxTier > 0 && i + 1 == maxTier;

                string tierText = $"({tier}) ";
                string color = active ? "#88ff88" : "#aaaaaa";
                if (isMaxTier) color = "#ffaa00";

                tierText += string.Join(", ", synergy.Bonuses.Select(b =>
                    $"+{b.Values[i]}% {b.Stat}"));

                lines.Add($"[color={color}]{tierText}[/color]");
            }

            return string.Join("\n", lines);
        }

        /// <summary>
        /// 유닛 리스트에서 종족별/클래스별 카운트 계산
        /// </summary>
        public static Dictionary<string, int> GetRaceCounts(List<UnitInstance> units)
        {
            return units.Where(u => !u.IsDead)
                .GroupBy(u => u.Data.Race)
                .ToDictionary(g => g.Key, g => g.Count());
        }

        public static Dictionary<string, int> GetClassCounts(List<UnitInstance> units)
        {
            return units.Where(u => !u.IsDead)
                .GroupBy(u => u.Data.Class.ToString())
                .ToDictionary(g => g.Key, g => g.Count());
        }

        public static Dictionary<string, int> GetElementCounts(List<UnitInstance> units)
        {
            return units.Where(u => !u.IsDead && !string.IsNullOrEmpty(u.Data.Element))
                .GroupBy(u => u.Data.Element)
                .ToDictionary(g => g.Key, g => g.Count());
        }

        public static Dictionary<string, int> GetEquipmentSetCounts(List<UnitInstance> units)
        {
            var counts = new Dictionary<string, int>();
            foreach (var unit in units.Where(u => !u.IsDead))
            {
                foreach (var item in unit.EquippedItems)
                {
                    if (!string.IsNullOrEmpty(item.Data.SetId))
                    {
                        counts[item.Data.SetId] = counts.GetValueOrDefault(item.Data.SetId, 0) + 1;
                    }
                }
            }
            return counts;
        }

        /// <summary>
        /// 시너지 미리보기 - 특정 유닛 추가시 활성화될 시너지
        /// </summary>
        public static List<SynergyPreview> PreviewSynergies(List<UnitInstance> currentUnits, UnitData candidateUnit)
        {
            var previews = new List<SynergyPreview>();
            var allSynergies = DataManager.Instance.GetAllSynergies().Values;

            // 현재 카운트
            var raceCounts = GetRaceCounts(currentUnits);
            var classCounts = GetClassCounts(currentUnits);
            var elementCounts = GetElementCounts(currentUnits);
            var equipCounts = GetEquipmentSetCounts(currentUnits);

            foreach (var synergy in allSynergies)
            {
                int currentCount = 0;
                int newCount = 0;

                switch (synergy.Type)
                {
                    case SynergyType.Race:
                        raceCounts.TryGetValue(synergy.Key, out currentCount);
                        newCount = currentCount + (candidateUnit.Race == synergy.Key ? 1 : 0);
                        break;
                    case SynergyType.Class:
                        classCounts.TryGetValue(synergy.Key, out currentCount);
                        newCount = currentCount + (candidateUnit.Class.ToString() == synergy.Key ? 1 : 0);
                        break;
                    case SynergyType.Element:
                        elementCounts.TryGetValue(synergy.Key, out currentCount);
                        newCount = currentCount + (candidateUnit.Element == synergy.Key ? 1 : 0);
                        break;
                    case SynergyType.EquipmentSet:
                        // 장비 시너지는 유닛 추가만으로는 체크 불가
                        continue;
                    case SynergyType.Unique:
                        currentCount = currentUnits.Count(u => synergy.RequiredUnitIds.Contains(u.Data.Id));
                        newCount = currentCount + (synergy.RequiredUnitIds.Contains(candidateUnit.Id) ? 1 : 0);
                        break;
                }

                if (newCount == 0) continue;

                // 티어 변화 체크
                int oldTier = 0, newTier = 0;
                for (int i = 0; i < synergy.Tiers.Length; i++)
                {
                    if (currentCount >= synergy.Tiers[i]) oldTier = i + 1;
                    if (newCount >= synergy.Tiers[i]) newTier = i + 1;
                }

                if (newTier > oldTier)
                {
                    previews.Add(new SynergyPreview
                    {
                        Synergy = synergy,
                        OldTier = oldTier,
                        NewTier = newTier,
                        CurrentCount = currentCount,
                        NewCount = newCount
                    });
                }
            }

            return previews.OrderByDescending(p => p.NewTier - p.OldTier).ToList();
        }

        /// <summary>
        /// 모든 활성 시너지 보너스를 하나의 딕셔너리로 병합 (최종 스탯 계산용)
        /// </summary>
        public static Dictionary<string, float> GetMergedSynergyBonuses(List<SynergyTriggerInfo> synergies)
        {
            var merged = new Dictionary<string, float>();

            foreach (var synergy in synergies)
            {
                foreach (var kvp in synergy.BonusStats)
                {
                    // 동일 스탯은 가장 높은 값 적용 (또는 가산 - 게임 디자인에 따라)
                    if (merged.ContainsKey(kvp.Key))
                    {
                        merged[kvp.Key] = Math.Max(merged[kvp.Key], kvp.Value); // 최대값 적용
                        // merged[kvp.Key] += kvp.Value; // 가산 적용시 주석 해제
                    }
                    else
                    {
                        merged[kvp.Key] = kvp.Value;
                    }
                }
            }

            return merged;
        }
    }

    /// <summary>
    /// 시너지 미리보기 데이터
    /// </summary>
    public class SynergyPreview
    {
        public SynergyData Synergy { get; set; }
        public int OldTier { get; set; }
        public int NewTier { get; set; }
        public int CurrentCount { get; set; }
        public int NewCount { get; set; }

        public string GetDescription()
        {
            string tierText = OldTier > 0 ? $"{OldTier} → {NewTier}" : $"신규 {NewTier}티어";
            return $"{Synergy.DisplayName}: {tierText} ({CurrentCount} → {NewCount})";
        }
    }
}