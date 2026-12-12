using Godot;
using System;
using System.Collections.Generic;

namespace TimeKiller.Core
{
    /// <summary>
    /// 게임 전역 설정 상수 및 런타임 설정 관리
    /// 데이터 드리븐 설계를 위해 대부분의 밸런스 값은 외부 JSON에서 로드
    /// </summary>
    [GlobalClass]
    public partial class GameConfig : Resource
    {
        // === 싱글톤 인스턴스 ===
        private static GameConfig _instance;
        public static GameConfig Instance => _instance;

        // === 빌드/버전 정보 ===
        public const string GAME_VERSION = "0.1.0-prototype";
        public const string DATA_VERSION = "1";
        public const string SAVE_VERSION = "1";

        // === 게임플레이 상수 ===
        public const int MAX_UNIT_SLOTS = 10;          // 최대 배치 가능 유닛 수
        public const int BENCH_SLOTS = 6;              // 대기열(벤치) 슬롯 수
        public const int MAX_SYNERGY_TIER = 3;         // 시너지 최대 티어 (2/4/6피스)
        public const int SHOP_REFRESH_COST_BASE = 2;   // 상점 리롤 기본 비용
        public const int SHOP_REFRESH_COST_INCREMENT = 1; // 리롤 비용 증가량
        public const int MAX_SHOP_REFRESH_PER_WAVE = 10; // 웨이브당 최대 리롤

        public const float COMBAT_BASE_SPEED = 1.0f;   // 기본 전투 속도
        public const float COMBAT_MAX_SPEED = 8.0f;    // 최대 전투 속도
        public const int PREP_PHASE_DURATION = 10;     // 준비 단계 시간(초)
        public const int MAX_WAVES_PER_STAGE = 10;     // 스테이지당 최대 웨이브
        public const int BOSS_WAVE_INTERVAL = 5;       // 보스 웨이브 간격

        // === 경제 상수 ===
        public const int STARTING_GOLD = 10;
        public const int BASE_GOLD_PER_WAVE = 5;
        public const int WIN_STREAK_GOLD_BONUS = 1;    // 연승당 추가 골드
        public const int MAX_WIN_STREAK_BONUS = 5;     // 최대 연승 보너스
        public const int LOSE_STREAK_GOLD_BONUS = 1;   // 연패당 추가 골드
        public const int MAX_LOSE_STREAK_BONUS = 3;    // 최대 연패 보너스
        public const int INTEREST_GOLD_PER_10 = 1;     // 10골드당 이자 1
        public const int MAX_INTEREST_GOLD = 5;        // 최대 이자 골드
        public const int SELL_UNIT_REFUND_PERCENT = 100; // 유닛 판매 환불 % (100% = 원가 전액)

        // === 경험치/레벨 상수 ===
        public const int BASE_EXP_PER_LEVEL = 100;
        public const float EXP_GROWTH_FACTOR = 1.5f;
        public const int MAX_UNIT_LEVEL = 3;           // 유닛 최대 레벨 (합성으로 올림)
        public const int UNITS_FOR_LEVEL_UP = 3;       // 같은 유닛 3개로 레벨업

        // === 드랍률 상수 (퍼밀리아 - 1/1000 단위) ===
        public const int DROP_RATE_COMMON = 500;       // 50%
        public const int DROP_RATE_UNCOMMON = 300;     // 30%
        public const int DROP_RATE_RARE = 150;         // 15%
        public const int DROP_RATE_EPIC = 40;          // 4%
        public const int DROP_RATE_LEGENDARY = 10;     // 1%

        // === 방치형 상수 ===
        public const int MAX_OFFLINE_HOURS = 12;       // 최대 오프라인 보상 시간
        public const float OFFLINE_GOLD_EFFICIENCY = 0.5f; // 오프라인 골드 효율 (50%)
        public const float OFFLINE_EXP_EFFICIENCY = 0.3f;  // 오프라인 경험치 효율 (30%)

        // === 프레스티지 상수 ===
        public const int PRESTIGE_REQUIREMENT_BASE = 1000; // 첫 프레스티지 필요 에센스
        public const float PRESTIGE_REQUIREMENT_GROWTH = 2.5f; // 프레스티지 요구량 증가 배수

        // === 런타임 설정 (세이브에 저장됨) ===
        [Export] public bool EnableVibration { get; set; } = true;
        [Export] public bool EnableParticles { get; set; } = true;
        [Export] public bool EnableScreenShake { get; set; } = true;
        [Export] public float MasterVolume { get; set; } = 1.0f;
        [Export] public float BGMVolume { get; set; } = 0.7f;
        [Export] public float SFXVolume { get; set; } = 1.0f;
        [Export] public float CombatSpeed { get; set; } = 1.0f;
        [Export] public bool AutoCombatSpeed { get; set; } = false; // 전투 중 자동 2x
        [Export] public string Language { get; set; } = "ko";
        [Export] public bool HighContrastMode { get; set; } = false;
        [Export] public bool ReduceMotion { get; set; } = false;
        [Export] public int TargetFPS { get; set; } = 60;
        [Export] public bool VSyncEnabled { get; set; } = true;

        // === 플랫폼별 설정 ===
        public bool IsMobile => OS.GetName() == "Android" || OS.GetName() == "iOS";
        public bool IsWeb => OS.GetName() == "Web";
        public bool IsDesktop => !IsMobile && !IsWeb;

        public override void _EnterTree()
        {
            _instance = this;
            LoadRuntimeConfig();
        }

        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>
        /// 런타임 설정 로드 (User://config.json)
        /// </summary>
        public void LoadRuntimeConfig()
        {
            var filePath = "user://config.json";
            if (FileAccess.FileExists(filePath))
            {
                try
                {
                    using var file = FileAccess.Open(filePath, FileAccess.ModeFlags.Read);
                    var json = file.GetAsText();
                    var config = Json.ParseString(json).AsGodotDictionary();

                    ApplyConfig(config);
                    GD.Print("[GameConfig] Runtime config loaded");
                }
                catch (Exception e)
                {
                    GD.PrintErr($"[GameConfig] Failed to load config: {e.Message}");
                }
            }
        }

        /// <summary>
        /// 런타임 설정 저장
        /// </summary>
        public void SaveRuntimeConfig()
        {
            var config = new Godot.Collections.Dictionary
            {
                ["EnableVibration"] = EnableVibration,
                ["EnableParticles"] = EnableParticles,
                ["EnableScreenShake"] = EnableScreenShake,
                ["MasterVolume"] = MasterVolume,
                ["BGMVolume"] = BGMVolume,
                ["SFXVolume"] = SFXVolume,
                ["CombatSpeed"] = CombatSpeed,
                ["AutoCombatSpeed"] = AutoCombatSpeed,
                ["Language"] = Language,
                ["HighContrastMode"] = HighContrastMode,
                ["ReduceMotion"] = ReduceMotion,
                ["TargetFPS"] = TargetFPS,
                ["VSyncEnabled"] = VSyncEnabled
            };

            var json = Json.Stringify(config);
            using var file = FileAccess.Open("user://config.json", FileAccess.ModeFlags.Write);
            file.StoreString(json);
            GD.Print("[GameConfig] Runtime config saved");
        }

        private void ApplyConfig(Godot.Collections.Dictionary config)
        {
            if (config.ContainsKey("EnableVibration")) EnableVibration = (bool)config["EnableVibration"];
            if (config.ContainsKey("EnableParticles")) EnableParticles = (bool)config["EnableParticles"];
            if (config.ContainsKey("EnableScreenShake")) EnableScreenShake = (bool)config["EnableScreenShake"];
            if (config.ContainsKey("MasterVolume")) MasterVolume = (float)config["MasterVolume"];
            if (config.ContainsKey("BGMVolume")) BGMVolume = (float)config["BGMVolume"];
            if (config.ContainsKey("SFXVolume")) SFXVolume = (float)config["SFXVolume"];
            if (config.ContainsKey("CombatSpeed")) CombatSpeed = (float)config["CombatSpeed"];
            if (config.ContainsKey("AutoCombatSpeed")) AutoCombatSpeed = (bool)config["AutoCombatSpeed"];
            if (config.ContainsKey("Language")) Language = (string)config["Language"];
            if (config.ContainsKey("HighContrastMode")) HighContrastMode = (bool)config["HighContrastMode"];
            if (config.ContainsKey("ReduceMotion")) ReduceMotion = (bool)config["ReduceMotion"];
            if (config.ContainsKey("TargetFPS")) TargetFPS = (int)config["TargetFPS"];
            if (config.ContainsKey("VSyncEnabled")) VSyncEnabled = (bool)config["VSyncEnabled"];

            // 적용
            AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("Master"), Mathf.LinearToDb(MasterVolume));
            AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("BGM"), Mathf.LinearToDb(BGMVolume));
            AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("SFX"), Mathf.LinearToDb(SFXVolume));
            Engine.MaxFps = TargetFPS;
            DisplayServer.WindowSetVsyncMode(VSyncEnabled ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        }

        /// <summary>
        /// 레벨업 필요 경험치 계산
        /// </summary>
        public static int GetExpForLevel(int level)
        {
            if (level <= 1) return 0;
            return Mathf.RoundToInt(BASE_EXP_PER_LEVEL * Mathf.Pow(EXP_GROWTH_FACTOR, level - 2));
        }

        /// <summary>
        /// 누적 경험치로 레벨 계산
        /// </summary>
        public static int GetLevelFromExp(int totalExp)
        {
            int level = 1;
            int expNeeded = 0;
            while (true)
            {
                int nextExp = GetExpForLevel(level + 1);
                if (totalExp >= expNeeded + nextExp)
                {
                    expNeeded += nextExp;
                    level++;
                }
                else break;
            }
            return level;
        }

        /// <summary>
        /// 프레스티지 필요 에센스 계산
        /// </summary>
        public static long GetPrestigeRequirement(int prestigeLevel)
        {
            if (prestigeLevel <= 0) return PRESTIGE_REQUIREMENT_BASE;
            return Mathf.RoundToInt(PRESTIGE_REQUIREMENT_BASE * Mathf.Pow(PRESTIGE_REQUIREMENT_GROWTH, prestigeLevel));
        }

        /// <summary>
        /// 골드 이자 계산
        /// </summary>
        public static int CalculateInterest(int gold)
        {
            return Mathf.Min(gold / 10 * INTEREST_GOLD_PER_10, MAX_INTEREST_GOLD);
        }

        /// <summary>
        /// 상점 리롤 비용 계산
        /// </summary>
        public static int GetShopRefreshCost(int refreshCountThisWave)
        {
            return SHOP_REFRESH_COST_BASE + refreshCountThisWave * SHOP_REFRESH_COST_INCREMENT;
        }
    }
}