using Godot;
using System;
using System.Collections.Generic;

namespace TimeKiller.Idle
{
    /// <summary>
    /// 방치형 시스템 매니저 - 오프라인 진행, 자동 전투, 건물 생산
    /// </summary>
    [GlobalClass]
    public partial class IdleManager : Node
    {
        private static IdleManager _instance;
        public static IdleManager Instance => _instance;

        // === 자동 전투 ===
        public bool AutoBattleEnabled { get; set; } = false;
        public int AutoBattleTicketCount { get; private set; } = 1; // 일일 1회 무료
        public DateTime LastAutoBattleReset { get; private set; } = DateTime.UtcNow.Date;

        // === 오프라인 보상 ===
        public bool OfflineRewardPending { get; private set; } = false;
        public OfflineProgressResult PendingOfflineResult { get; private set; }

        // === 이벤트 ===
        public event Action<OfflineProgressResult> OnOfflineProgressReady;
        public event Action OnAutoBattleCompleted;
        public event Action<int> OnAutoBattleTicketsChanged;

        public override void _EnterTree()
        {
            _instance = this;
            ProcessMode = ProcessModeEnum.Always;
            CheckDailyReset();
        }

        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>
        /// 게임 시작시 오프라인 진행도 체크
        /// </summary>
        public void CheckOfflineProgress()
        {
            var result = MetaManager.Instance?.CalculateOfflineProgress();
            if (result != null && (result.Gold > 0 || result.Essence > 0 || result.Exp > 0))
            {
                OfflineRewardPending = true;
                PendingOfflineResult = result;
                OnOfflineProgressReady?.Invoke(result);
                GameEvents.Instance?.EmitShowTooltip("offline_progress", result.Gold, result.Essence, result.Hours);
            }
        }

        /// <summary>
        /// 오프라인 보상 수령
        /// </summary>
        public void ClaimOfflineReward()
        {
            if (!OfflineRewardPending) return;

            // 보상은 이미 MetaManager에서 지급됨 (에센스)
            // 여기서는 골드/경험치만 런에 적용하거나 UI 표시용
            OfflineRewardPending = false;
            PendingOfflineResult = null;
        }

        /// <summary>
        /// 자동 전투 티켓 사용
        /// </summary>
        public bool UseAutoBattleTicket()
        {
            CheckDailyReset();

            if (AutoBattleTicketCount <= 0) return false;

            AutoBattleTicketCount--;
            OnAutoBattleTicketsChanged?.Invoke(AutoBattleTicketCount);

            // 자동 전투 실행 (시뮬레이션)
            RunAutoBattleSimulation();

            return true;
        }

        /// <summary>
        /// 자동 전투 시뮬레이션 (백그라운드에서 런 실행)
        /// </summary>
        private async void RunAutoBattleSimulation()
        {
            GD.Print("[IdleManager] Starting auto battle simulation...");

            // 현재 런이 없으면 새 런 시작
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            bool hadActiveRun = runManager.IsRunActive;
            string originalStage = runManager.CurrentStageId;

            if (!hadActiveRun)
            {
                // 가장 높은 클리어 스테이지에서 시작
                var meta = MetaManager.Instance;
                string bestStage = "stage_01";
                if (meta != null && meta.UnlockedStages.Count > 0)
                {
                    bestStage = meta.UnlockedStages.OrderByDescending(s => s).First();
                }
                runManager.StartNewRun(bestStage);
            }

            // 시뮬레이션: 웨이브 자동 진행
            int maxWaves = GameConfig.MAX_WAVES_PER_STAGE;
            int currentWave = runManager.CurrentWaveIndex;

            for (int wave = currentWave + 1; wave <= maxWaves; wave++)
            {
                // 웨이브 시뮬레이션 (간단한 계산식)
                bool victory = SimulateWave(runManager, wave);

                if (!victory)
                {
                    // 패배시 런 종료
                    runManager.EndRun(false);
                    break;
                }

                // 웨이브 완료 처리
                var dummyResult = new CombatResult
                {
                    Victory = true,
                    WaveIndex = wave,
                    Duration = 5f,
                    PlayerUnitsRemaining = runManager.DeployedUnits.Count,
                    EnemiesKilled = 5,
                    PlayerUnitsLost = 0
                };
                runManager.OnWaveCompleted(true, dummyResult);

                await ToSignal(GetTree().CreateTimer(0.1), "timeout"); // 프레임 양보
            }

            // 런 종료 보상
            if (runManager.IsRunActive)
            {
                runManager.EndRun(true);
            }

            OnAutoBattleCompleted?.Invoke();
            GameEvents.Instance?.EmitShowTooltip("auto_battle_complete");
            GameEvents.Instance?.EmitPlaySFX("auto_battle_done");

            GD.Print("[IdleManager] Auto battle simulation completed");
        }

        /// <summary>
        /// 웨이브 시뮬레이션 (간단한 파워 비교)
        /// </summary>
        private bool SimulateWave(RunManager runManager, int waveIndex)
        {
            // 플레이어 총 전력 계산
            float playerPower = 0;
            foreach (var unit in runManager.DeployedUnits)
            {
                var stats = unit.GetComputedStats();
                playerPower += stats.MaxHP + stats.ATK * 10 + stats.Armor * 5;
            }

            // 적 전력 계산 (웨이브 인덱스 기반)
            float enemyPower = 100f * waveIndex * waveIndex * 1.5f;

            // 메타 보너스 적용
            float metaBonus = 1f + MetaManager.Instance?.GetTotalBonus("GlobalATK%", 0) / 100f ?? 0;
            playerPower *= metaBonus;

            // 승률 계산 (로그스틱 함수)
            float winRate = 1f / (1f + Mathf.Exp((enemyPower - playerPower) / 500f));

            // 약간의 랜덤성
            float roll = (float)GD.Randi() / uint.MaxValue;
            return roll < winRate;
        }

        /// <summary>
        /// 일일 리셋 체크 (자동 전투 티켓 충전)
        /// </summary>
        private void CheckDailyReset()
        {
            var today = DateTime.UtcNow.Date;
            if (LastAutoBattleReset < today)
            {
                LastAutoBattleReset = today;
                AutoBattleTicketCount = 1; // 일일 1회 무료
                OnAutoBattleTicketsChanged?.Invoke(AutoBattleTicketCount);
            }
        }

        /// <summary>
        /// 자동 전투 티켓 구매 (상점용)
        /// </summary>
        public bool BuyAutoBattleTicket(int cost = 100)
        {
            var runManager = RunManager.Instance;
            if (runManager == null || runManager.Gold < cost) return false;

            runManager.SpendGold(cost);
            AutoBattleTicketCount++;
            OnAutoBattleTicketsChanged?.Invoke(AutoBattleTicketCount);
            return true;
        }

        /// <summary>
        /// 오프라인 진행도 결과 구조체
        /// </summary>
        public class OfflineProgressResult
        {
            public long Gold { get; set; }
            public long Essence { get; set; }
            public long Exp { get; set; }
            public float Hours { get; set; }
        }

        /// <summary>
        /// 전투 결과 구조체 (CombatSystem에서 가져옴)
        /// </summary>
        private class CombatResult
        {
            public bool Victory { get; set; }
            public int WaveIndex { get; set; }
            public float Duration { get; set; }
            public int PlayerUnitsRemaining { get; set; }
            public int EnemiesKilled { get; set; }
            public int PlayerUnitsLost { get; set; }
        }
    }
}