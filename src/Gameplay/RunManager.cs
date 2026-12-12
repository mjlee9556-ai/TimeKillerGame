using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TimeKiller.Gameplay
{
    /// <summary>
    /// 런 매니저 - 런 진행, 상점, 보상, 웨이브 관리, 메타 진행 연동
    /// </summary>
    [GlobalClass]
    public partial class RunManager : Node
    {
        private static RunManager _instance;
        public static RunManager Instance => _instance;

        // === 런 상태 ===
        public bool IsRunActive { get; private set; }
        public string CurrentStageId { get; private set; }
        public StageData CurrentStage => DataManager.Instance.GetStage(CurrentStageId);
        public int CurrentWaveIndex { get; private set; } = 0;
        public int PlayerLevel { get; private set; } = 1;
        public int CurrentExp { get; private set; } = 0;
        public int Gold { get; private set; } = GameConfig.STARTING_GOLD;
        public int WinStreak { get; private set; } = 0;
        public int LoseStreak { get; private set; } = 0;
        public int ShopRefreshCount { get; private set; } = 0;

        // === 유닛 관리 ===
        public List<UnitInstance> DeployedUnits { get; private set; } = new();
        public List<UnitInstance> BenchUnits { get; private set; } = new();
        public int MaxUnitSlots => GameConfig.MAX_UNIT_SLOTS + GetMetaBonus("MaxUnitSlots", 0);
        public int MaxBenchSlots => GameConfig.BENCH_SLOTS;

        // === 상점 ===
        public List<UnitInstance> ShopUnits { get; private set; } = new();
        public string CurrentShopPoolId => CurrentStage?.ShopPoolId ?? "shop_pool_early";
        public int ShopRefreshCost => GameConfig.GetShopRefreshCost(ShopRefreshCount);

        // === 선택 보상 (3지선다) ===
        public List<UpgradeChoice> CurrentChoices { get; private set; } = new();

        // === 이벤트 ===
        public event Action OnRunStarted;
        public event Action OnRunEnded;
        public event Action<int> OnWaveChanged;
        public event Action<int> OnGoldChanged;
        public event Action<int> OnExpChanged;
        public event Action<int> OnLevelUp;
        public event Action OnShopRefreshed;
        public event Action<UnitInstance> OnUnitPurchased;
        public event Action<UnitInstance> OnUnitSold;
        public event Action<UnitInstance> OnUnitDeployed;
        public event Action<UnitInstance> OnUnitReturnedToBench;
        public event Action<List<UpgradeChoice>> OnChoicesPresented;
        public event Action<string> OnUpgradeChosen;
        public event Action<int> OnInterestApplied;

        // === 세션 통계 ===
        public int EnemiesKilledThisRun { get; private set; }
        public int UnitsLostThisRun { get; private set; }
        public long GoldEarnedThisRun { get; private set; }
        public long GoldSpentThisRun { get; private set; }
        public float RunStartTime { get; private set; }

        public override void _EnterTree()
        {
            _instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }

        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>
        /// 새 런 시작
        /// </summary>
        public void StartNewRun(string stageId = "stage_01")
        {
            GD.Print($"[RunManager] Starting new run: {stageId}");

            // 상태 초기화
            IsRunActive = true;
            CurrentStageId = stageId;
            CurrentWaveIndex = 0;
            PlayerLevel = 1;
            CurrentExp = 0;
            Gold = GameConfig.STARTING_GOLD;
            WinStreak = 0;
            LoseStreak = 0;
            ShopRefreshCount = 0;

            DeployedUnits.Clear();
            BenchUnits.Clear();
            ShopUnits.Clear();
            CurrentChoices.Clear();

            // 세션 통계 초기화
            EnemiesKilledThisRun = 0;
            UnitsLostThisRun = 0;
            GoldEarnedThisRun = 0;
            GoldSpentThisRun = 0;
            RunStartTime = Time.GetTicksMsec() / 1000f;

            // 메타 보너스 적용 (시작 골드 등)
            ApplyMetaStartBonuses();

            // 상점 초기 생성
            RefreshShop();

            // 첫 웨이브 준비
            PrepareNextWave();

            OnRunStarted?.Invoke();
            GameEvents.Instance?.EmitGameStateChanged(GameEvents.GameState.RunPreparation);
        }

        /// <summary>
        /// 세이브에서 런 복원
        /// </summary>
        public void LoadRun(RunSaveData saveData)
        {
            GD.Print("[RunManager] Loading run from save data");

            IsRunActive = true;
            CurrentStageId = saveData.CurrentStageId;
            CurrentWaveIndex = saveData.CurrentWave;
            Gold = saveData.Gold;
            CurrentExp = saveData.Experience;
            PlayerLevel = saveData.PlayerLevel;
            WinStreak = saveData.WinStreak;
            LoseStreak = saveData.LoseStreak;
            ShopRefreshCount = saveData.ShopRefreshCount;

            // 유닛 복원
            DeployedUnits.Clear();
            BenchUnits.Clear();

            foreach (var unitSave in saveData.DeployedUnits)
            {
                var unitData = DataManager.Instance.GetUnit(unitSave.UnitId);
                if (unitData != null)
                {
                    var unit = UnitInstance.FromSaveData(unitSave, unitData);
                    DeployedUnits.Add(unit);
                }
            }

            foreach (var unitSave in saveData.BenchUnits)
            {
                var unitData = DataManager.Instance.GetUnit(unitSave.UnitId);
                if (unitData != null)
                {
                    var unit = UnitInstance.FromSaveData(unitSave, unitData);
                    BenchUnits.Add(unit);
                }
            }

            // 아이템 복원
            foreach (var itemSave in saveData.InventoryItems)
            {
                var itemData = DataManager.Instance.GetItem(itemSave.ItemId);
                if (itemData != null)
                {
                    var item = ItemInstance.FromSaveData(itemSave, itemData);
                    // 장착된 유닛 찾기
                    var targetUnit = DeployedUnits.Concat(BenchUnits).FirstOrDefault(u => u.InstanceId == itemSave.InstanceId);
                    targetUnit?.EquipItem(item);
                }
            }

            // 상점 복원
            ShopUnits.Clear();
            // TODO: 상점 상태 복원

            // 선택 보상 복원
            CurrentChoices.Clear();
            // TODO: 선택지 복원

            // 통계 복원
            EnemiesKilledThisRun = 0; // 세이브에 저장 안됨
            UnitsLostThisRun = 0;
            GoldEarnedThisRun = 0;
            GoldSpentThisRun = 0;
            RunStartTime = Time.GetTicksMsec() / 1000f;

            // 시너지 재계산
            SynergySystem.CalculateActiveSynergies(DeployedUnits);

            // 다음 웨이브 준비 (또는 전투 재개)
            if (saveData.HasActiveRun)
            {
                PrepareNextWave();
            }

            OnRunStarted?.Invoke();
        }

        private void ApplyMetaStartBonuses()
        {
            var meta = MetaManager.Instance;
            if (meta == null) return;

            // 시작 골드 보너스
            int bonusGold = (int)meta.GetTotalBonus("StartingGold", 0);
            if (bonusGold > 0)
            {
                Gold += bonusGold;
                OnGoldChanged?.Invoke(Gold);
            }
        }

        /// <summary>
        /// 다음 웨이브 준비
        /// </summary>
        public void PrepareNextWave()
        {
            CurrentWaveIndex++;

            if (CurrentWaveIndex > GameConfig.MAX_WAVES_PER_STAGE)
            {
                // 스테이지 클리어
                CompleteStage();
                return;
            }

            GD.Print($"[RunManager] Preparing wave {CurrentWaveIndex}");

            // 이자 지급
            ApplyInterest();

            // 상점 리롤 카운트 리셋
            ShopRefreshCount = 0;

            // 상점 새로고침
            RefreshShop();

            OnWaveChanged?.Invoke(CurrentWaveIndex);
            GameEvents.Instance?.EmitWaveStarted(CurrentWaveIndex);
            GameEvents.Instance?.EmitGameStateChanged(GameEvents.GameState.RunPreparation);
        }

        private void ApplyInterest()
        {
            int interest = GameConfig.CalculateInterest(Gold);
            if (interest > 0)
            {
                Gold += interest;
                GoldEarnedThisRun += interest;
                OnGoldChanged?.Invoke(Gold);
                OnInterestApplied?.Invoke(interest);
                GameEvents.Instance?.EmitShowTooltip("interest_gained", interest);
            }
        }

        /// <summary>
        /// 상점 새로고침
        /// </summary>
        public void RefreshShop(bool free = false)
        {
            if (!free)
            {
                int cost = ShopRefreshCost;
                if (Gold < cost) return;
                SpendGold(cost);
                ShopRefreshCount++;
            }

            ShopUnits.Clear();

            var pool = DataManager.Instance.GetShopPool(CurrentShopPoolId);
            if (pool == null) return;

            int shopSlots = 5; // 기본 5슬롯
            // 메타 보너스로 슬롯 증가 가능

            var rng = new Random();
            for (int i = 0; i < shopSlots; i++)
            {
                string unitId = DataManager.Instance.GetRandomUnitFromPool(CurrentShopPoolId, PlayerLevel, rng);
                if (unitId != null)
                {
                    var unitData = DataManager.Instance.GetUnit(unitId);
                    if (unitData != null)
                    {
                        var unit = new UnitInstance(unitData);
                        unit.Position = -1; // 상점 상태
                        ShopUnits.Add(unit);
                    }
                }
            }

            OnShopRefreshed?.Invoke();
            GameEvents.Instance?.EmitPlaySFX("shop_refresh");
        }

        /// <summary>
        /// 유닛 구매
        /// </summary>
        public bool BuyUnit(int shopIndex)
        {
            if (shopIndex < 0 || shopIndex >= ShopUnits.Count) return false;

            var unit = ShopUnits[shopIndex];
            int cost = unit.Data.Cost;

            // 할인 적용
            float discount = MetaManager.Instance?.GetTotalBonus("ShopDiscount", 0) ?? 0;
            cost = Mathf.RoundToInt(cost * (1f - discount));

            if (Gold < cost) return false;

            SpendGold(cost);
            GoldSpentThisRun += cost;

            // 벤치에 추가
            var purchasedUnit = unit.Clone();
            purchasedUnit.Position = -1;

            if (BenchUnits.Count < MaxBenchSlots)
            {
                BenchUnits.Add(purchasedUnit);
            }
            else
            {
                // 벤치 꽉 참 - 바로 필드에 배치 시도
                if (DeployedUnits.Count < MaxUnitSlots)
                {
                    DeployUnit(purchasedUnit);
                }
                else
                {
                    // 둘 다 꽉 참 - 구매 취소 및 환불
                    Gold += cost;
                    GoldSpentThisRun -= cost;
                    OnGoldChanged?.Invoke(Gold);
                    return false;
                }
            }

            ShopUnits.RemoveAt(shopIndex);
            OnUnitPurchased?.Invoke(purchasedUnit);
            GameEvents.Instance?.EmitPlaySFX("unit_buy");
            GameEvents.Instance?.EmitUnitAcquired(purchasedUnit);

            return true;
        }

        /// <summary>
        /// 유닛 판매
        /// </summary>
        public bool SellUnit(UnitInstance unit)
        {
            // 배치된 유닛이면 벤치로 회수
            if (DeployedUnits.Contains(unit))
            {
                ReturnToBench(unit);
            }

            if (!BenchUnits.Contains(unit)) return false;

            int refund = unit.Data.Cost * GameConfig.SELL_UNIT_REFUND_PERCENT / 100;

            // 강화/레벨에 따른 추가 환불
            if (unit.Level > 1)
            {
                // 2레벨 = 3개 합성, 3레벨 = 9개 합성
                int baseUnits = (int)Math.Pow(3, unit.Level - 1);
                refund *= baseUnits;
            }

            // 장착 아이템도 판매 처리
            foreach (var item in unit.EquippedItems)
            {
                refund += item.Data.Cost / 2;
            }

            Gold += refund;
            GoldEarnedThisRun += refund;
            OnGoldChanged?.Invoke(Gold);

            BenchUnits.Remove(unit);
            OnUnitSold?.Invoke(unit);
            GameEvents.Instance?.EmitPlaySFX("unit_sell");
            GameEvents.Instance?.EmitGoldChanged(Gold);

            // 시너지 재계산
            SynergySystem.CalculateActiveSynergies(DeployedUnits);

            return true;
        }

        /// <summary>
        /// 유닛 필드 배치
        /// </summary>
        public bool DeployUnit(UnitInstance unit, int position = -1)
        {
            if (DeployedUnits.Count >= MaxUnitSlots) return false;

            // 벤치에서 제거
            if (BenchUnits.Contains(unit))
            {
                BenchUnits.Remove(unit);
            }

            // 위치 자동 할당
            if (position < 0)
            {
                position = FindEmptySlot();
            }

            if (position < 0 || position >= MaxUnitSlots) return false;

            unit.Position = position;
            DeployedUnits.Add(unit);

            // 동일 유닛 합성 체크
            TryCombineUnits(unit);

            OnUnitDeployed?.Invoke(unit);
            GameEvents.Instance?.EmitPlaySFX("unit_deploy");

            // 시너지 재계산
            SynergySystem.CalculateActiveSynergies(DeployedUnits);

            return true;
        }

        /// <summary>
        /// 유닛 벤치로 회수
        /// </summary>
        public bool ReturnToBench(UnitInstance unit)
        {
            if (!DeployedUnits.Contains(unit)) return false;
            if (BenchUnits.Count >= MaxBenchSlots) return false;

            DeployedUnits.Remove(unit);
            unit.Position = -1;
            BenchUnits.Add(unit);

            OnUnitReturnedToBench?.Invoke(unit);
            GameEvents.Instance?.EmitPlaySFX("unit_return");

            // 시너지 재계산
            SynergySystem.CalculateActiveSynergies(DeployedUnits);

            return true;
        }

        private int FindEmptySlot()
        {
            for (int i = 0; i < MaxUnitSlots; i++)
            {
                if (!DeployedUnits.Any(u => u.Position == i))
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// 동일 유닛 3개 합성 (레벨업)
        /// </summary>
        private void TryCombineUnits(UnitInstance newUnit)
        {
            var sameUnits = DeployedUnits
                .Where(u => u.Data.Id == newUnit.Data.Id && u.Level == newUnit.Level && u != newUnit)
                .ToList();

            if (sameUnits.Count >= 2) // 새 유닛 포함 3개
            {
                // 첫 번째 두 개 선택
                var unit1 = sameUnits[0];
                var unit2 = sameUnits[1];

                // 벤치에도 같은 레벨 유닛이 있는지 체크
                var benchSame = BenchUnits
                    .Where(u => u.Data.Id == newUnit.Data.Id && u.Level == newUnit.Level)
                    .ToList();

                if (benchSame.Count > 0 && sameUnits.Count < 2)
                {
                    // 벤치에서 가져와서 합성
                    unit2 = benchSame[0];
                    BenchUnits.Remove(unit2);
                }

                if (sameUnits.Count >= 2 || (sameUnits.Count == 1 && benchSame.Count >= 1))
                {
                    // 합성 수행
                    RemoveUnitFromDeployment(unit1);
                    RemoveUnitFromDeployment(unit2);

                    bool leveledUp = newUnit.TryLevelUp();
                    if (leveledUp)
                    {
                        GameEvents.Instance?.EmitShowTooltip("unit_combined", newUnit.Data.DisplayName, newUnit.Level);
                        GameEvents.Instance?.EmitPlaySFX("unit_combine");

                        // 재귀적으로 추가 합성 체크
                        TryCombineUnits(newUnit);
                    }
                }
            }
        }

        private void RemoveUnitFromDeployment(UnitInstance unit)
        {
            if (DeployedUnits.Contains(unit))
            {
                DeployedUnits.Remove(unit);
            }
            else if (BenchUnits.Contains(unit))
            {
                BenchUnits.Remove(unit);
            }
        }

        /// <summary>
        /// 웨이브 완료 처리
        /// </summary        public void OnWaveCompleted(bool victory, CombatResult result)
        {
            if (!IsRunActive) return;

            EnemiesKilledThisRun += result.EnemiesKilled;
            UnitsLostThisRun += result.PlayerUnitsLost;

            if (victory)
            {
                WinStreak++;
                LoseStreak = 0;

                // 웨이브 보상 지급
                GrantWaveRewards(result);

                // 보스 웨이브면 선택 보상 제공
                if (IsBossWave(CurrentWaveIndex))
                {
                    PresentUpgradeChoices();
                    GameEvents.Instance?.EmitGameStateChanged(GameEvents.GameState.RewardSelection);
                }
                else
                {
                    // 다음 웨이브 준비
                    PrepareNextWave();
                }
            }
            else
            {
                LoseStreak++;
                WinStreak = 0;

                // 패배 처리
                HandleDefeat();
            }
        }

        private void GrantWaveRewards(CombatResult result)
        {
            // 기본 골드
            int baseGold = GameConfig.BASE_GOLD_PER_WAVE;

            // 연승 보너스
            int winStreakBonus = Math.Min(WinStreak * GameConfig.WIN_STREAK_GOLD_BONUS, GameConfig.MAX_WIN_STREAK_BONUS);
            // 연패 보너스
            int loseStreakBonus = Math.Min(LoseStreak * GameConfig.LOSE_STREAK_GOLD_BONUS, GameConfig.MAX_LOSE_STREAK_BONUS);

            int totalGold = baseGold + winStreakBonus + loseStreakBonus;

            // 메타 보너스 적용
            float goldMult = 1f + (MetaManager.Instance?.GetTotalBonus("GoldGain%", 0) ?? 0) / 100f;
            totalGold = Mathf.RoundToInt(totalGold * goldMult);

            Gold += totalGold;
            GoldEarnedThisRun += totalGold;
            OnGoldChanged?.Invoke(Gold);
            GameEvents.Instance?.EmitGoldChanged(Gold);

            // 경험치 지급
            int expGain = 10 + CurrentWaveIndex * 2;
            float expMult = 1f + (MetaManager.Instance?.GetTotalBonus("ExpGain%", 0) ?? 0) / 100f;
            expGain = Mathf.RoundToInt(expGain * expMult);

            GainExp(expGain);

            // 보상 테이블에서 추가 드랍
            var rewards = DataManager.Instance.GenerateRewards(CurrentStage?.RewardTableId ?? "reward_stage_01", 1);
            foreach (var reward in rewards)
            {
                ProcessReward(reward);
            }
        }

        private bool IsBossWave(int waveIndex)
        {
            return waveIndex % GameConfig.BOSS_WAVE_INTERVAL == 0;
        }

        private void PresentUpgradeChoices()
        {
            CurrentChoices.Clear();

            var rng = new Random();
            int choiceCount = 3;

            // 업그레이드 풀에서 랜덤 선택
            var availableUpgrades = GetAvailableUpgrades();

            for (int i = 0; i < choiceCount && availableUpgrades.Count > 0; i++)
            {
                int idx = rng.Next(availableUpgrades.Count);
                var upgrade = availableUpgrades[idx];
                availableUpgrades.RemoveAt(idx);

                CurrentChoices.Add(new UpgradeChoice
                {
                    Id = upgrade.Id,
                    DisplayName = upgrade.DisplayName,
                    Description = upgrade.Description,
                    IconPath = upgrade.IconPath,
                    Effect = upgrade.Effect,
                    Rarity = upgrade.Rarity
                });
            }

            OnChoicesPresented?.Invoke(CurrentChoices);
            GameEvents.Instance?.EmitPlaySFX("choices_appear");
        }

        private List<UpgradeData> GetAvailableUpgrades()
        {
            // TODO: 실제 업그레이드 데이터베이스에서 필터링
            // 현재는 더미 데이터 반환
            return new List<UpgradeData>
            {
                new UpgradeData { Id = "upgrade_atk_1", DisplayName = "공격력 강화 I", Description = "모든 아군 공격력 +10%", Effect = new UpgradeEffect { Type = EffectType.StatBonus, StatModifiers = new Dictionary<string, float> { { "GlobalATK%", 10 } } }, Rarity = Rarity.Common },
                new UpgradeData { Id = "upgrade_hp_1", DisplayName = "체력 강화 I", Description = "모든 아군 최대 체력 +15%", Effect = new UpgradeEffect { Type = EffectType.StatBonus, StatModifiers = new Dictionary<string, float> { { "GlobalHP%", 15 } } }, Rarity = Rarity.Common },
                new UpgradeData { Id = "upgrade_crit_1", DisplayName = "치명타 확률", Description = "모든 아군 치명타 확률 +5%", Effect = new UpgradeEffect { Type = EffectType.StatBonus, StatModifiers = new Dictionary<string, float> { { "GlobalCritChance", 5 } } }, Rarity = Rarity.Uncommon },
                new UpgradeData { Id = "upgrade_gold_1", DisplayName = "부자의 축복", Description = "골드 획득량 +20%", Effect = new UpgradeEffect { Type = EffectType.StatBonus, StatModifiers = new Dictionary<string, float> { { "GoldGain%", 20 } } }, Rarity = Rarity.Uncommon },
                new UpgradeData { Id = "upgrade_summon_1", DisplayName = "소환사의 계약", Description = "소환수 체력/공격력 +25%", Effect = new UpgradeEffect { Type = EffectType.StatBonus, TargetId = "Summoner", StatModifiers = new Dictionary<string, float> { { "HP%", 25 }, { "ATK%", 25 } } }, Rarity = Rarity.Rare },
            };
        }

        /// <summary>
        /// 업그레이드 선택
        /// </summary>
        public void ChooseUpgrade(string upgradeId)
        {
            var choice = CurrentChoices.FirstOrDefault(c => c.Id == upgradeId);
            if (choice == null) return;

            ApplyUpgrade(choice);
            CurrentChoices.Clear();
            OnUpgradeChosen?.Invoke(upgradeId);
            GameEvents.Instance?.EmitPlaySFX("upgrade_chosen");

            // 다음 웨이브 준비
            PrepareNextWave();
        }

        private void ApplyUpgrade(UpgradeChoice choice)
        {
            // 런타임 버프 적용 (메타가 아닌 런 내 영구 버프)
            // TODO: RunBuff 시스템 구현
            GD.Print($"[RunManager] Applied upgrade: {choice.DisplayName}");
        }

        private void HandleDefeat()
        {
            GD.Print("[RunManager] Run ended in defeat");
            EndRun(false);
        }

        private void CompleteStage()
        {
            GD.Print($"[RunManager] Stage {CurrentStageId} completed!");
            EndRun(true);
        }

        /// <summary>
        /// 런 종료
        /// </summary>
        public void EndRun(bool victory)
        {
            IsRunActive = false;
            GameEvents.Instance?.EmitGameStateChanged(victory ? GameEvents.GameState.RunEnded : GameEvents.GameState.RunEnded);
            GameEvents.Instance?.EmitRunEnded(victory ? GameEvents.RunEndReason.BossDefeated : GameEvents.RunEndReason.PlayerDefeated);

            // 메타 진행 업데이트
            MetaManager.Instance?.OnRunCompleted(victory, this);

            // 통계 저장
            SaveRunStatistics(victory);

            OnRunEnded?.Invoke();
        }

        private void SaveRunStatistics(bool victory)
        {
            var stats = SaveManager.Instance?.LoadGame()?.StatisticsData;
            if (stats == null) return;

            stats.TotalRuns++;
            if (victory) stats.TotalWins++; else stats.TotalLosses++;
            stats.HighestWaveReached = Math.Max(stats.HighestWaveReached, CurrentWaveIndex);
            stats.TotalGoldEarned += GoldEarnedThisRun;
            stats.TotalGoldSpent += GoldSpentThisRun;
            stats.TotalPlaytimeHours += (Time.GetTicksMsec() / 1000f - RunStartTime) / 3600f;

            // 클래스별 통계
            foreach (var unit in DeployedUnits.Concat(BenchUnits))
            {
                string classKey = unit.Data.Class.ToString();
                if (!stats.ClassStatistics.ContainsKey(classKey))
                    stats.ClassStatistics[classKey] = new StatisticsSaveData.ClassStats();

                var classStat = stats.ClassStatistics[classKey];
                classStat.RunsPlayed++;
                if (victory) classStat.Wins++;
                classStat.UnitsDeployed++;
            }

            SaveManager.Instance?.SaveGame(SaveManager.Instance.LoadGame());
        }

        /// <summary>
        /// 경험치 획득
        /// </summary>
        public void GainExp(int amount)
        {
            CurrentExp += amount;
            OnExpChanged?.Invoke(CurrentExp);

            // 레벨업 체크
            while (CurrentExp >= GetExpForNextLevel())
            {
                CurrentExp -= GetExpForNextLevel();
                LevelUp();
            }
        }

        private int GetExpForNextLevel()
        {
            return GameConfig.GetExpForLevel(PlayerLevel + 1);
        }

        private void LevelUp()
        {
            PlayerLevel++;
            OnLevelUp?.Invoke(PlayerLevel);
            GameEvents.Instance?.EmitPlaySFX("level_up");
            GameEvents.Instance?.EmitShowTooltip("level_up", PlayerLevel);

            // 레벨업 보상 (상점 슬롯 증가 등)
            if (PlayerLevel % 5 == 0)
            {
                // 5레벨마다 상점 슬롯 +1 등
            }
        }

        /// <summary>
        /// 골드 지출
        /// </summary>
        public bool SpendGold(int amount)
        {
            if (Gold < amount) return false;
            Gold -= amount;
            OnGoldChanged?.Invoke(Gold);
            GameEvents.Instance?.EmitGoldChanged(Gold);
            return true;
        }

        /// <summary>
        /// 보상 처리
        /// </summary>
        private void ProcessReward(RewardData reward)
        {
            switch (reward.Type)
            {
                case RewardType.Gold:
                    Gold += reward.Amount;
                    GoldEarnedThisRun += reward.Amount;
                    OnGoldChanged?.Invoke(Gold);
                    break;
                case RewardType.Experience:
                    GainExp(reward.Amount);
                    break;
                case RewardType.Unit:
                    // 랜덤 유닛 지급
                    var unitId = DataManager.Instance.GetRandomUnitFromPool(CurrentShopPoolId, PlayerLevel);
                    if (unitId != null)
                    {
                        var unitData = DataManager.Instance.GetUnit(unitId);
                        var unit = new UnitInstance(unitData);
                        if (BenchUnits.Count < MaxBenchSlots)
                            BenchUnits.Add(unit);
                        else if (DeployedUnits.Count < MaxUnitSlots)
                            DeployUnit(unit);
                    }
                    break;
                case RewardType.Item:
                    // TODO: 아이템 지급
                    break;
                case RewardType.Essence:
                    MetaManager.Instance?.AddEssence(reward.Amount);
                    break;
            }
        }

        /// <summary>
        /// 메타 보너스 조회 헬퍼
        /// </summary>
        private float GetMetaBonus(string key, float defaultValue)
        {
            return MetaManager.Instance?.GetTotalBonus(key, defaultValue) ?? defaultValue;
        }

        /// <summary>
        /// 런 세이브 데이터 생성
        /// </summary>
        public RunSaveData CreateSaveData()
        {
            return new RunSaveData
            {
                HasActiveRun = IsRunActive,
                CurrentStageId = CurrentStageId,
                CurrentWave = CurrentWaveIndex,
                Gold = Gold,
                Experience = CurrentExp,
                PlayerLevel = PlayerLevel,
                WinStreak = WinStreak,
                LoseStreak = LoseStreak,
                ShopRefreshCount = ShopRefreshCount,
                DeployedUnits = DeployedUnits.Select(u => u.ToSaveData()).ToList(),
                BenchUnits = BenchUnits.Select(u => u.ToSaveData()).ToList(),
                InventoryItems = DeployedUnits.Concat(BenchUnits)
                    .SelectMany(u => u.EquippedItems)
                    .Select(i => i.ToSaveData())
                    .ToList(),
                ChosenUpgrades = new List<string>(), // TODO
                ActiveSynergies = new List<string>()  // TODO
            };
        }
    }

    // === 보조 데이터 클래스 ===
    public class UpgradeData
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public string IconPath { get; set; }
        public UpgradeEffect Effect { get; set; }
        public Rarity Rarity { get; set; }
    }

    public class UpgradeChoice
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public string IconPath { get; set; }
        public UpgradeEffect Effect { get; set; }
        public Rarity Rarity { get; set; }
    }

    public class UpgradeEffect
    {
        public EffectType Type { get; set; }
        public string TargetId { get; set; }
        public Dictionary<string, float> StatModifiers { get; set; } = new();
        public string TriggerCondition { get; set; }
    }

    public enum EffectType
    {
        StatBonus,
        NewAbility,
        PassiveTrigger,
        GlobalRuleChange
    }
}