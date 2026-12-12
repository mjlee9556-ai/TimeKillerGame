using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TimeKiller.Meta
{
    /// <summary>
    /// 메타 진행 매니저 - 마스터리 트리, 프레스티지, 시즌 패스, 해금 시스템
    /// </summary>
    [GlobalClass]
    public partial class MetaManager : Node
    {
        private static MetaManager _instance;
        public static MetaManager Instance => _instance;

        // === 마스터리 ===
        public Dictionary<string, int> MasteryRanks { get; private set; } = new(); // masteryId -> rank (0-5)
        public Dictionary<string, float> ActiveMasteryBonuses { get; private set; } = new(); // 누적 보너스

        // === 프레스티지 ===
        public int PrestigeLevel { get; private set; } = 0;
        public long CurrentEssence { get; private set; } = 0;
        public long TotalEssenceEarned { get; private set; } = 0;
        public List<string> PrestigePerks { get; private set; } = new();

        // === 시즌 패스 ===
        public int CurrentSeason { get; private set; } = 1;
        public int SeasonTier { get; private set; } = 0;
        public int SeasonExp { get; private set; } = 0;
        public bool HasPremiumPass { get; private set; } = false;
        public List<int> ClaimedFreeTiers { get; private set; } = new();
        public List<int> ClaimedPremiumTiers { get; private set; } = new();

        // === 해금 콘텐츠 ===
        public HashSet<string> UnlockedUnits { get; private set; } = new();
        public HashSet<string> UnlockedClasses { get; private set; } = new();
        public HashSet<string> UnlockedStages { get; private set; } = new();
        public HashSet<string> UnlockedGameModes { get; private set; } = new();

        // === 방치형 건물 ===
        public Dictionary<string, int> BuildingLevels { get; private set; } = new();
        public DateTime LastOfflineCalculation { get; private set; } = DateTime.UtcNow;

        // === 이벤트 ===
        public event Action<string, int> OnMasteryUnlocked; // masteryId, newRank
        public event Action<int> OnPrestigeLevelChanged;
        public event Action<long> OnEssenceChanged;
        public event Action<int, bool> OnSeasonTierClaimed; // tier, isPremium
        public event Action<int> OnSeasonExpChanged;
        public event Action<string> OnContentUnlocked; // contentId
        public event Action<string, int> OnBuildingUpgraded; // buildingId, newLevel
        public event Action<OfflineProgressResult> OnOfflineProgressCalculated;

        public override void _EnterTree()
        {
            _instance = this;
            ProcessMode = ProcessModeEnum.Always;
            LoadMetaData();
        }

        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
        }

        private void LoadMetaData()
        {
            var saveData = SaveManager.Instance?.LoadGame()?.MetaData;
            if (saveData == null) return;

            MasteryRanks = new Dictionary<string, int>(saveData.UnlockedMasteries);
            PrestigeLevel = saveData.PrestigeLevel;
            CurrentEssence = saveData.CurrentEssence;
            TotalEssenceEarned = saveData.TotalEssenceEarned;
            PrestigePerks = new List<string>(saveData.PrestigePerks);

            CurrentSeason = saveData.CurrentSeason;
            SeasonTier = saveData.SeasonPassTier;
            SeasonExp = saveData.SeasonPassExp;
            HasPremiumPass = saveData.HasPremiumPass;
            ClaimedFreeTiers = new List<int>(saveData.ClaimedFreeTiers);
            ClaimedPremiumTiers = new List<int>(saveData.ClaimedPremiumTiers);

            UnlockedUnits = new HashSet<string>(saveData.UnlockedUnits);
            UnlockedClasses = new HashSet<string>(saveData.UnlockedClasses);
            UnlockedStages = new HashSet<string>(saveData.UnlockedStages);
            UnlockedGameModes = new HashSet<string>(saveData.UnlockedGameModes);

            BuildingLevels = new Dictionary<string, int>(saveData.BuildingLevels);
            LastOfflineCalculation = saveData.LastOfflineCalculation;

            // 마스터리 보너스 재계산
            RecalculateAllMasteryBonuses();

            GD.Print($"[MetaManager] Loaded: Prestige {PrestigeLevel}, Essence {CurrentEssence}, Season {CurrentSeason}");
        }

        /// <summary>
        /// 런 완료시 메타 진행 업데이트
        /// </summary>
        public void OnRunCompleted(bool victory, RunManager runManager)
        {
            if (victory)
            {
                // 에센스 획득 (웨이브 기반)
                int essenceGain = runManager.CurrentWaveIndex * 10;
                if (runManager.CurrentWaveIndex >= GameConfig.MAX_WAVES_PER_STAGE)
                    essenceGain += 500; // 스테이지 클리어 보너스

                // 프레스티지 보너스
                float essenceMult = 1f + PrestigeLevel * 0.1f; // 프레스티지당 10% 증가
                essenceGain = Mathf.RoundToInt(essenceGain * essenceMult);

                AddEssence(essenceGain);
            }

            // 시즌 패스 경험치
            int seasonExpGain = victory ? 100 : 30;
            GainSeasonExp(seasonExpGain);

            // 통계 업적 진행도 업데이트
            UpdateAchievementProgress(victory, runManager);

            // 세이브
            SaveManager.Instance?.SaveGame(SaveManager.Instance.LoadGame());
        }

        /// <summary>
        /// 에센스 추가
        /// </summary>
        public void AddEssence(long amount)
        {
            if (amount <= 0) return;

            CurrentEssence += amount;
            TotalEssenceEarned += amount;
            OnEssenceChanged?.Invoke(CurrentEssence);
            GameEvents.Instance?.EmitEssenceChanged((int)CurrentEssence);
        }

        /// <summary>
        /// 에센스 소모
        /// </summary>
        public bool SpendEssence(long amount)
        {
            if (CurrentEssence < amount) return false;
            CurrentEssence -= amount;
            OnEssenceChanged?.Invoke(CurrentEssence);
            GameEvents.Instance?.EmitEssenceChanged((int)CurrentEssence);
            return true;
        }

        // === 마스터리 시스템 ===

        /// <summary>
        /// 마스터리 해금/업그레이드 시도
        /// </summary>
        public bool TryUnlockMastery(string masteryId)
        {
            var masteryData = DataManager.Instance.GetMastery(masteryId);
            if (masteryData == null) return false;

            int currentRank = MasteryRanks.GetValueOrDefault(masteryId, 0);
            if (currentRank >= 5) return false; // 최대 5랭크

            // 선행 조건 체크
            foreach (var prereq in masteryData.Prerequisites)
            {
                if (MasteryRanks.GetValueOrDefault(prereq, 0) == 0)
                {
                    GameEvents.Instance?.EmitShowTooltip("mastery_prereq_missing", masteryData.DisplayName);
                    return false;
                }
            }

            // 비용 체크 (에센스)
            int cost = masteryData.Cost * (currentRank + 1); // 랭크당 비용 증가
            if (!SpendEssence(cost)) return false;

            // 해금
            MasteryRanks[masteryId] = currentRank + 1;
            ApplyMasteryBonus(masteryData, currentRank + 1);

            OnMasteryUnlocked?.Invoke(masteryId, currentRank + 1);
            GameEvents.Instance?.EmitMasteryUnlocked(new GameEvents.MasteryNode
            {
                Id = masteryId,
                BranchId = masteryData.BranchId,
                Tier = masteryData.Tier,
                Cost = cost,
                Bonuses = masteryData.Bonuses,
                Prerequisites = masteryData.Prerequisites
            });

            GameEvents.Instance?.EmitPlaySFX("mastery_unlock");
            return true;
        }

        private void ApplyMasteryBonus(MasteryData mastery, int rank)
        {
            foreach (var kvp in mastery.Bonuses)
            {
                string key = $"{mastery.Id}_{kvp.Key}";
                float value = kvp.Value * rank; // 랭크에 비례
                ActiveMasteryBonuses[key] = ActiveMasteryBonuses.GetValueOrDefault(key, 0) + value;
            }
        }

        private void RecalculateAllMasteryBonuses()
        {
            ActiveMasteryBonuses.Clear();

            foreach (var kvp in MasteryRanks)
            {
                var masteryData = DataManager.Instance.GetMastery(kvp.Key);
                if (masteryData != null && kvp.Value > 0)
                {
                    ApplyMasteryBonus(masteryData, kvp.Value);
                }
            }
        }

        /// <summary>
        /// 특정 보너스 총합 조회
        /// </summary>
        public float GetTotalBonus(string bonusKey, float defaultValue = 0)
        {
            return ActiveMasteryBonuses.GetValueOrDefault(bonusKey, defaultValue);
        }

        /// <summary>
        /// 마스터리 랭크 조회
        /// </summary>
        public int GetMasteryRank(string masteryId)
        {
            return MasteryRanks.GetValueOrDefault(masteryId, 0);
        }

        /// <summary>
        /// 마스터리 분과별 총 랭크 조회
        /// </summary>
        public int GetBranchTotalRank(string branchId)
        {
            return MasteryRanks
                .Where(kvp => DataManager.Instance.GetMastery(kvp.Key)?.BranchId == branchId)
                .Sum(kvp => kvp.Value);
        }

        // === 프레스티지 시스템 ===

        /// <summary>
        /// 프레스티지 가능 여부 체크
        /// </summary>
        public bool CanPrestige()
        {
            long required = GameConfig.GetPrestigeRequirement(PrestigeLevel);
            return CurrentEssence >= required;
        }

        /// <summary>
        /// 프레스티지 수행
        /// </summary>
        public bool DoPrestige()
        {
            if (!CanPrestige()) return false;

            long required = GameConfig.GetPrestigeRequirement(PrestigeLevel);
            SpendEssence(required);

            PrestigeLevel++;
            OnPrestigeLevelChanged?.Invoke(PrestigeLevel);
            GameEvents.Instance?.EmitPrestigeLevelChanged(PrestigeLevel);

            // 프레스티지 특전 선택 (향후 구현)
            GrantPrestigePerk();

            // 런 데이터 리셋 (마스터리/해금/건물 유지)
            ResetRunProgress();

            GameEvents.Instance?.EmitPlaySFX("prestige");
            GameEvents.Instance?.EmitShowTooltip("prestige_complete", PrestigeLevel);

            return true;
        }

        private void GrantPrestigePerk()
        {
            // 프레스티지 레벨별 특전
            string perkId = $"prestige_perk_{PrestigeLevel}";
            PrestigePerks.Add(perkId);

            // 특전 효과 적용
            switch (PrestigeLevel)
            {
                case 1:
                    // 시작 골드 +50
                    break;
                case 2:
                    // 상점 슬롯 +1
                    break;
                case 3:
                    // 벤치 슬롯 +1
                    break;
                case 5:
                    // 전설 유닛 출현률 +100%
                    break;
                case 10:
                    // 신규 클래스 해금
                    break;
            }
        }

        private void ResetRunProgress()
        {
            // 런 관련만 리셋, 메타는 유지
            // 실제로는 RunManager에서 새 런 시작시 초기화됨
        }

        /// <summary>
        /// 프레스티지 필요 에센스 조회
        /// </summary>
        public long GetPrestigeRequirement()
        {
            return GameConfig.GetPrestigeRequirement(PrestigeLevel);
        }

        // === 시즌 패스 ===

        /// <summary>
        /// 시즌 패스 경험치 획득
        /// </summary>
        public void GainSeasonExp(int amount)
        {
            SeasonExp += amount;
            OnSeasonExpChanged?.Invoke(SeasonExp);

            // 티어 체크
            CheckSeasonTierUp();
        }

        private void CheckSeasonTierUp()
        {
            int expPerTier = 1000; // 티어당 필요 경험치
            int newTier = SeasonExp / expPerTier;

            if (newTier > SeasonTier)
            {
                SeasonTier = newTier;
                GameEvents.Instance?.EmitShowTooltip("season_tier_up", SeasonTier);
            }
        }

        /// <summary>
        /// 시즌 보상 수령
        /// </summary>
        public bool ClaimSeasonReward(int tier, bool isPremium)
        {
            if (tier > SeasonTier) return false;

            if (isPremium)
            {
                if (!HasPremiumPass) return false;
                if (ClaimedPremiumTiers.Contains(tier)) return false;
                ClaimedPremiumTiers.Add(tier);
            }
            else
            {
                if (ClaimedFreeTiers.Contains(tier)) return false;
                ClaimedFreeTiers.Add(tier);
            }

            // 보상 지급
            var seasonData = DataManager.Instance.GetSeasonPassData(CurrentSeason);
            if (seasonData != null)
            {
                var reward = isPremium ? seasonData.PremiumRewards[tier] : seasonData.FreeRewards[tier];
                GrantReward(reward);
            }

            OnSeasonTierClaimed?.Invoke(tier, isPremium);
            GameEvents.Instance?.EmitSeasonPassTierClaimed(new GameEvents.SeasonPassTier
            {
                Tier = tier,
                IsPremium = isPremium,
                ClaimedFree = !isPremium,
                ClaimedPremium = isPremium
            });

            return true;
        }

        private void GrantReward(RewardData reward)
        {
            switch (reward.Type)
            {
                case RewardType.Gold:
                    RunManager.Instance?.GainExp(0); // 골드는 런 중에만 의미, 메타에서는 에센스로 변환?
                    break;
                case RewardType.Essence:
                    AddEssence(reward.Amount);
                    break;
                case RewardType.Unit:
                    UnlockUnit(reward.Unit.Data.Id);
                    break;
                case RewardType.Item:
                    // 코스메틱 등
                    break;
            }
        }

        // === 해금 시스템 ===

        public bool UnlockUnit(string unitId)
        {
            if (UnlockedUnits.Contains(unitId)) return false;
            UnlockedUnits.Add(unitId);
            OnContentUnlocked?.Invoke(unitId);
            GameEvents.Instance?.EmitShowTooltip("unit_unlocked", DataManager.Instance.GetUnit(unitId)?.DisplayName ?? unitId);
            return true;
        }

        public bool UnlockClass(string classId)
        {
            if (UnlockedClasses.Contains(classId)) return false;
            UnlockedClasses.Add(classId);
            OnContentUnlocked?.Invoke(classId);
            return true;
        }

        public bool UnlockStage(string stageId)
        {
            if (UnlockedStages.Contains(stageId)) return false;
            UnlockedStages.Add(stageId);
            OnContentUnlocked?.Invoke(stageId);
            return true;
        }

        public bool IsUnitUnlocked(string unitId) => UnlockedUnits.Contains(unitId);
        public bool IsClassUnlocked(string classId) => UnlockedClasses.Contains(classId);
        public bool IsStageUnlocked(string stageId) => UnlockedStages.Contains(stageId);

        // === 방치형 건물 ===

        /// <summary>
        /// 건물 업그레이드
        /// </summary>
        public bool UpgradeBuilding(string buildingId)
        {
            var buildingData = DataManager.Instance.GetBuilding(buildingId);
            if (buildingData == null) return false;

            int currentLevel = BuildingLevels.GetValueOrDefault(buildingId, 0);
            if (currentLevel >= buildingData.MaxLevel) return false;

            long cost = buildingData.GetUpgradeCost(currentLevel);
            if (!SpendEssence(cost)) return false;

            BuildingLevels[buildingId] = currentLevel + 1;
            OnBuildingUpgraded?.Invoke(buildingId, currentLevel + 1);
            GameEvents.Instance?.EmitPlaySFX("building_upgrade");

            return true;
        }

        /// <summary>
        /// 건물 레벨 조회
        /// </summary>
        public int GetBuildingLevel(string buildingId)
        {
            return BuildingLevels.GetValueOrDefault(buildingId, 0);
        }

        /// <summary>
        /// 건물 생산량 계산 (레벨 기반)
        /// </summary>
        public float GetBuildingProduction(string buildingId)
        {
            var buildingData = DataManager.Instance.GetBuilding(buildingId);
            if (buildingData == null) return 0;

            int level = GetBuildingLevel(buildingId);
            if (level == 0) return 0;

            return buildingData.BaseProduction * level * buildingData.LevelMultiplier;
        }

        // === 오프라인 진행 ===

        /// <summary>
        /// 오프라인 진행도 계산 및 보상 지급
        /// </summary>
        public OfflineProgressResult CalculateOfflineProgress()
        {
            var now = DateTime.UtcNow;
            var offlineDuration = now - LastOfflineCalculation;

            // 최대 12시간까지만 인정
            double hours = Math.Min(offlineDuration.TotalHours, GameConfig.MAX_OFFLINE_HOURS);
            if (hours < 0.01) // 36초 미만은 무시
                return new OfflineProgressResult { Gold = 0, Essence = 0, Exp = 0, Hours = 0 };

            // 건물 생산량 기반 계산
            float goldPerHour = 0;
            float essencePerHour = 0;
            float expPerHour = 0;

            foreach (var kvp in BuildingLevels)
            {
                var buildingData = DataManager.Instance.GetBuilding(kvp.Key);
                if (buildingData == null) continue;

                float production = GetBuildingProduction(kvp.Key);
                switch (buildingData.ProductionType)
                {
                    case BuildingProductionType.Gold:
                        goldPerHour += production; break;
                    case BuildingProductionType.Essence:
                        essencePerHour += production; break;
                    case BuildingProductionType.Experience:
                        expPerHour += production; break;
                }
            }

            // 효율 적용
            long goldGain = Mathf.RoundToInt(goldPerHour * (float)hours * GameConfig.OFFLINE_GOLD_EFFICIENCY);
            long essenceGain = Mathf.RoundToInt(essencePerHour * (float)hours * GameConfig.OFFLINE_GOLD_EFFICIENCY);
            long expGain = Mathf.RoundToInt(expPerHour * (float)hours * GameConfig.OFFLINE_EXP_EFFICIENCY);

            // 런 중이었다면 현재 스테이지 골드/분 기반 추가
            var runManager = RunManager.Instance;
            if (runManager != null && runManager.IsRunActive)
            {
                int stageGoldPerMin = runManager.CurrentStage?.GoldPerMinute ?? 100;
                goldGain += Mathf.RoundToInt(stageGoldPerMin * 60 * (float)hours * GameConfig.OFFLINE_GOLD_EFFICIENCY);
            }

            // 보상 지급
            if (goldGain > 0) AddEssence(0); // 골드는 런 중에만, 메타에서는 에센스로?
            if (essenceGain > 0) AddEssence(essenceGain);

            LastOfflineCalculation = now;

            var result = new OfflineProgressResult
            {
                Gold = goldGain,
                Essence = essenceGain,
                Exp = expGain,
                Hours = (float)hours
            };

            OnOfflineProgressCalculated?.Invoke(result);
            GameEvents.Instance?.EmitOfflineProgressCalculated(goldGain);

            return result;
        }

        // === 업적 진행도 ===

        private void UpdateAchievementProgress(bool victory, RunManager runManager)
        {
            var saveData = SaveManager.Instance?.LoadGame()?.StatisticsData;
            if (saveData == null) return;

            // 런 횟수
            UpdateAchievementProgress(saveData, "ach_run_count", 1);

            // 웨이브 도달
            UpdateAchievementProgress(saveData, "ach_wave_5", runManager.CurrentWaveIndex >= 5 ? 1 : 0);
            UpdateAchievementProgress(saveData, "ach_wave_10", runManager.CurrentWaveIndex >= 10 ? 1 : 0);

            // 승리
            if (victory)
                UpdateAchievementProgress(saveData, "ach_victory", 1);

            // 골드 획득
            UpdateAchievementProgress(saveData, "ach_gold_10000", (int)Math.Min(runManager.GoldEarnedThisRun, 10000));

            // 업적 체크 및 보상 지급
            CheckAndGrantAchievements(saveData);
        }

        private void UpdateAchievementProgress(StatisticsSaveData stats, string achievementId, int increment)
        {
            if (!stats.AchievementProgress.ContainsKey(achievementId))
            {
                stats.AchievementProgress[achievementId] = new StatisticsSaveData.AchievementProgress
                {
                    AchievementId = achievementId,
                    CurrentProgress = 0
                };
            }

            var progress = stats.AchievementProgress[achievementId];
            if (progress.IsUnlocked) return;

            progress.CurrentProgress += increment;

            var achData = DataManager.Instance.GetAchievement(achievementId);
            if (achData != null && progress.CurrentProgress >= achData.Target)
            {
                progress.IsUnlocked = true;
                progress.UnlockedAt = DateTime.UtcNow;
                GrantAchievementReward(achData);
            }
        }

        private void CheckAndGrantAchievements(StatisticsSaveData stats)
        {
            foreach (var kvp in stats.AchievementProgress)
            {
                if (kvp.Value.IsUnlocked && kvp.Value.UnlockedAt == default)
                {
                    // 새로 해금된 업적
                    var achData = DataManager.Instance.GetAchievement(kvp.Key);
                    if (achData != null)
                    {
                        GrantAchievementReward(achData);
                        kvp.Value.UnlockedAt = DateTime.UtcNow;
                    }
                }
            }
        }

        private void GrantAchievementReward(AchievementData achData)
        {
            GameEvents.Instance?.EmitAchievementUnlocked(new GameEvents.AchievementData
            {
                Id = achData.Id,
                Name = achData.DisplayName,
                Description = achData.Description,
                IconPath = achData.IconPath,
                Type = achData.Type,
                Progress = achData.Target,
                Target = achData.Target,
                Reward = achData.Reward
            });

            if (achData.Reward.Type == RewardType.Essence)
                AddEssence(achData.Reward.Amount);
        }

        // === 세이브 데이터 생성 ===

        public MetaSaveData CreateSaveData()
        {
            return new MetaSaveData
            {
                UnlockedMasteries = new Dictionary<string, int>(MasteryRanks),
                MasteryBonuses = new Dictionary<string, float>(ActiveMasteryBonuses),
                PrestigeLevel = PrestigeLevel,
                TotalEssenceEarned = TotalEssenceEarned,
                CurrentEssence = CurrentEssence,
                PrestigePerks = new List<string>(PrestigePerks),
                CurrentSeason = CurrentSeason,
                SeasonPassTier = SeasonTier,
                SeasonPassExp = SeasonExp,
                HasPremiumPass = HasPremiumPass,
                ClaimedFreeTiers = new List<int>(ClaimedFreeTiers),
                ClaimedPremiumTiers = new List<int>(ClaimedPremiumTiers),
                UnlockedUnits = new List<string>(UnlockedUnits),
                UnlockedClasses = new List<string>(UnlockedClasses),
                UnlockedStages = new List<string>(UnlockedStages),
                UnlockedGameModes = new List<string>(UnlockedGameModes),
                BuildingLevels = new Dictionary<string, int>(BuildingLevels),
                LastOfflineCalculation = LastOfflineCalculation
            };
        }
    }

    // === 보조 데이터 클래스 ===

    public class OfflineProgressResult
    {
        public long Gold { get; set; }
        public long Essence { get; set; }
        public long Exp { get; set; }
        public float Hours { get; set; }
    }

    public enum BuildingProductionType
    {
        Gold,
        Essence,
        Experience
    }

    public class BuildingData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public BuildingProductionType ProductionType { get; set; }
        public float BaseProduction { get; set; }
        public float LevelMultiplier { get; set; } = 1.5f;
        public int MaxLevel { get; set; } = 20;
        public long BaseCost { get; set; } = 100;
        public float CostMultiplier { get; set; } = 2.0f;

        public long GetUpgradeCost(int currentLevel)
        {
            return Mathf.RoundToInt(BaseCost * Mathf.Pow(CostMultiplier, currentLevel));
        }
    }

    public class SeasonPassData
    {
        public int SeasonId { get; set; }
        public RewardData[] FreeRewards { get; set; }
        public RewardData[] PremiumRewards { get; set; }
    }

    public class AchievementData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public string IconPath { get; set; }
        public GameEvents.AchievementType Type { get; set; }
        public int Target { get; set; }
        public RewardData Reward { get; set; }
    }
}