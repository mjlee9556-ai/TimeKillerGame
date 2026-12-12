using Godot;
using System;
using System.Collections.Generic;

namespace TimeKiller.Core
{
    /// <summary>
    /// 전역 이벤트 버스 - 시스템 간 느슨한 결합을 위한 시그널 허브
    /// Godot의 Signal 시스템을 C# 이벤트로 래핑하여 타입 안전성 제공
    /// </summary>
    [GlobalClass]
    public partial class GameEvents : Node
    {
        // === 게임 상태 이벤트 ===
        public event Action<GameState> OnGameStateChanged;
        public event Action OnGamePaused;
        public event Action OnGameResumed;
        public event Action OnGameSpeedChanged;

        // === 런/전투 이벤트 ===
        public event Action<int> OnWaveStarted;
        public event Action<int, WaveResult> OnWaveCompleted;
        public event Action<RunEndReason> OnRunEnded;
        public event Action<UnitInstance> OnUnitSpawned;
        public event Action<UnitInstance> OnUnitDied;
        public event Action<UnitInstance, UnitInstance, DamageInfo> OnDamageDealt;
        public event Action<UnitInstance, HealInfo> OnUnitHealed;
        public event Action<SynergyTriggerInfo> OnSynergyActivated;

        // === 보상/진행 이벤트 ===
        public event Action<RewardData> OnRewardGranted;
        public event Action<UnitInstance> OnUnitAcquired;
        public event Action<ItemInstance> OnItemAcquired;
        public event Action<int> OnGoldChanged;
        public event Action<int> OnEssenceChanged;
        public event Action<long> OnOfflineProgressCalculated;

        // === 메타 진행 이벤트 ===
        public event Action<MasteryNode> OnMasteryUnlocked;
        public event Action<int> OnPrestigeLevelChanged;
        public event Action<SeasonPassTier> OnSeasonPassTierClaimed;
        public event Action<AchievementData> OnAchievementUnlocked;

        // === UI 이벤트 ===
        public event Action<string, object[]> OnShowTooltip;
        public event Action OnHideTooltip;
        public event Action<string, Dictionary<string, object>> OnOpenScreen;
        public event Action<string> OnCloseScreen;
        public event Action<string, string> OnPlaySFX;
        public event Action<string, float> OnPlayBGM;
        public event Action OnVibrationRequested;

        // === 시스템 이벤트 ===
        public event Action OnSaveRequested;
        public event Action<SaveResult> OnSaveCompleted;
        public event Action<string> OnErrorOccurred;
        public event Action<string> OnDebugLog;

        private static GameEvents _instance;
        public static GameEvents Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new GameEvents();
                    _instance.Name = "GameEvents";
                }
                return _instance;
            }
        }

        public override void _EnterTree()
        {
            _instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }

        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
        }

        // === 발송 메서드 (타입 안전 래퍼) ===

        public void EmitGameStateChanged(GameState newState) => OnGameStateChanged?.Invoke(newState);
        public void EmitGamePaused() => OnGamePaused?.Invoke();
        public void EmitGameResumed() => OnGameResumed?.Invoke();
        public void EmitGameSpeedChanged() => OnGameSpeedChanged?.Invoke();

        public void EmitWaveStarted(int waveIndex) => OnWaveStarted?.Invoke(waveIndex);
        public void EmitWaveCompleted(int waveIndex, WaveResult result) => OnWaveCompleted?.Invoke(waveIndex, result);
        public void EmitRunEnded(RunEndReason reason) => OnRunEnded?.Invoke(reason);
        public void EmitUnitSpawned(UnitInstance unit) => OnUnitSpawned?.Invoke(unit);
        public void EmitUnitDied(UnitInstance unit) => OnUnitDied?.Invoke(unit);
        public void EmitDamageDealt(UnitInstance attacker, UnitInstance target, DamageInfo info) => OnDamageDealt?.Invoke(attacker, target, info);
        public void EmitUnitHealed(UnitInstance unit, HealInfo info) => OnUnitHealed?.Invoke(unit, info);
        public void EmitSynergyActivated(SynergyTriggerInfo info) => OnSynergyActivated?.Invoke(info);

        public void EmitRewardGranted(RewardData reward) => OnRewardGranted?.Invoke(reward);
        public void EmitUnitAcquired(UnitInstance unit) => OnUnitAcquired?.Invoke(unit);
        public void EmitItemAcquired(ItemInstance item) => OnItemAcquired?.Invoke(item);
        public void EmitGoldChanged(int newAmount) => OnGoldChanged?.Invoke(newAmount);
        public void EmitEssenceChanged(int newAmount) => OnEssenceChanged?.Invoke(newAmount);
        public void EmitOfflineProgressCalculated(long gold) => OnOfflineProgressCalculated?.Invoke(gold);

        public void EmitMasteryUnlocked(MasteryNode node) => OnMasteryUnlocked?.Invoke(node);
        public void EmitPrestigeLevelChanged(int newLevel) => OnPrestigeLevelChanged?.Invoke(newLevel);
        public void EmitSeasonPassTierClaimed(SeasonPassTier tier) => OnSeasonPassTierClaimed?.Invoke(tier);
        public void EmitAchievementUnlocked(AchievementData achievement) => OnAchievementUnlocked?.Invoke(achievement);

        public void EmitShowTooltip(string key, params object[] args) => OnShowTooltip?.Invoke(key, args);
        public void EmitHideTooltip() => OnHideTooltip?.Invoke();
        public void EmitOpenScreen(string screenId, Dictionary<string, object> data = null) => OnOpenScreen?.Invoke(screenId, data ?? new());
        public void EmitCloseScreen(string screenId) => OnCloseScreen?.Invoke(screenId);
        public void EmitPlaySFX(string sfxId, string variation = "default") => OnPlaySFX?.Invoke(sfxId, variation);
        public void EmitPlayBGM(string bgmId, float fadeTime = 1.0f) => OnPlayBGM?.Invoke(bgmId, fadeTime);
        public void EmitVibrationRequested() => OnVibrationRequested?.Invoke();

        public void EmitSaveRequested() => OnSaveRequested?.Invoke();
        public void EmitSaveCompleted(SaveResult result) => OnSaveCompleted?.Invoke(result);
        public void EmitErrorOccurred(string message) => OnErrorOccurred?.Invoke(message);
        public void EmitDebugLog(string message) => OnDebugLog?.Invoke(message);
    }

    // === 열거형 및 데이터 구조체 ===

    public enum GameState
    {
        MainMenu,
        RunPreparation,
        InCombat,
        WaveTransition,
        RewardSelection,
        RunEnded,
        MetaProgression,
        Settings,
        Paused
    }

    public enum WaveResult
    {
        Victory,
        Defeat,
        PerfectVictory // 피해 없이 클리어
    }

    public enum RunEndReason
    {
        PlayerDefeated,
        BossDefeated,
        PlayerQuit,
        WaveLimitReached,
        Error
    }

    public enum DamageType
    {
        Physical,
        Magical,
        True, // 방어 무시
        Pure // 실드 무시
    }

    public enum HealType
    {
        Direct,
        OverTime,
        Shield,
        Revive
    }

    public struct DamageInfo
    {
        public float Amount;
        public DamageType Type;
        public bool IsCritical;
        public bool IsDot;
        public UnitInstance Source;
        public string AbilityId;
    }

    public struct HealInfo
    {
        public float Amount;
        public HealType Type;
        public bool IsOverheal;
        public UnitInstance Source;
        public string AbilityId;
    }

    public struct SynergyTriggerInfo
    {
        public string SynergyId;
        public SynergyType Type;
        public int Tier; // 1, 2, 3 (2/4/6 pieces)
        public List<UnitInstance> Units;
        public Dictionary<string, float> BonusStats;
    }

    public enum SynergyType
    {
        Race,
        Class,
        Element,
        EquipmentSet,
        Unique
    }

    public struct RewardData
    {
        public RewardType Type;
        public int Amount;
        public string ItemId;
        public UnitInstance Unit;
        public ItemInstance Item;
        public UpgradeChoice[] Choices; // 3지선다용
    }

    public enum RewardType
    {
        Gold,
        Experience,
        Essence,
        Unit,
        Item,
        UpgradeChoice,
        PrestigeCurrency
    }

    public struct UpgradeChoice
    {
        public string Id;
        public string DisplayName;
        public string Description;
        public string IconPath;
        public UpgradeEffect Effect;
        public Rarity Rarity;
    }

    public struct UpgradeEffect
    {
        public EffectType Type;
        public string TargetId; // 유닛ID, 클래스명, 전체 등
        public Dictionary<string, float> StatModifiers;
        public string TriggerCondition;
    }

    public enum EffectType
    {
        StatBonus,
        NewAbility,
        PassiveTrigger,
        GlobalRuleChange
    }

    public enum Rarity
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary,
        Mythic
    }

    public struct WaveResultData
    {
        public int WaveIndex;
        public WaveResult Result;
        public float TimeTaken;
        public int EnemiesKilled;
        public int UnitsLost;
        public RewardData Reward;
    }

    public struct MasteryNode
    {
        public string Id;
        public string BranchId; // Combat, Economy, Unit, Exploration, Prestige
        public int Tier; // 1-5
        public int Cost;
        public Dictionary<string, float> Bonuses;
        public string[] Prerequisites;
    }

    public struct SeasonPassTier
    {
        public int Tier;
        public bool IsPremium;
        public RewardData FreeReward;
        public RewardData PremiumReward;
        public bool ClaimedFree;
        public bool ClaimedPremium;
    }

    public struct AchievementData
    {
        public string Id;
        public string Name;
        public string Description;
        public string IconPath;
        public AchievementType Type;
        public int Progress;
        public int Target;
        public RewardData Reward;
    }

    public enum AchievementType
    {
        RunCount,
        WaveReached,
        UnitsCollected,
        SynergiesActivated,
        GoldEarned,
        BossesDefeated,
        PrestigeCount,
        SpeedRun,
        NoDamageRun
    }

    public struct SaveResult
    {
        public bool Success;
        public string ErrorMessage;
        public long Timestamp;
        public string SaveSlot;
    }
}