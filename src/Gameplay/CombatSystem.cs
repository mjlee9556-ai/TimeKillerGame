using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TimeKiller.Gameplay
{
    /// <summary>
    /// 자동 전투 시스템 - 유닛 배치, 타겟팅, 전투 시뮬레이션, 결과 처리
    /// </summary>
    [GlobalClass]
    public partial class CombatSystem : Node
    {
        private static CombatSystem _instance;
        public static CombatSystem Instance => _instance;

        // === 전투 상태 ===
        public bool IsCombatActive { get; private set; }
        public float CombatSpeed { get; set; } = 1.0f;
        public int CurrentWave { get; private set; }
        public float WaveTimer { get; private set; }
        public const float MAX_WAVE_DURATION = 120f; // 최대 웨이브 시간 (초)

        // === 참가자 ===
        public List<UnitInstance> PlayerUnits { get; private set; } = new();
        public List<UnitInstance> EnemyUnits { get; private set; } = new();
        public List<UnitInstance> AllUnits => new List<UnitInstance>(PlayerUnits).Concat(EnemyUnits).ToList();

        // === 전장 ===
        public const int GRID_WIDTH = 4;
        public const int GRID_HEIGHT = 2; // 플레이어 영역 (적은 상단 2행)
        public const int TOTAL_ROWS = 4;  // 전체 4x4 그리드

        // 그리드 위치: row 0-1 = 플레이어, row 2-3 = 적
        // col 0-3
        private UnitInstance[,] _grid = new UnitInstance[TOTAL_ROWS, GRID_WIDTH];

        // === 이벤트 ===
        public event Action OnCombatStarted;
        public event Action<CombatResult> OnCombatEnded;
        public event Action<int> OnWaveChanged;
        public event Action<UnitInstance, UnitInstance, DamageInfo> OnDamageEvent;
        public event Action<UnitInstance> OnUnitDeath;
        public event Action<SynergyTriggerInfo> OnSynergyActivated;

        public override void _EnterTree()
        {
            _instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }

        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
        }

        public override void _Process(double delta)
        {
            if (!IsCombatActive) return;

            float dt = (float)delta * CombatSpeed;
            WaveTimer += dt;

            // 유닛 업데이트
            UpdateUnits(dt);

            // 전투 로직
            ProcessCombatLogic(dt);

            // 종료 조건 체크
            CheckCombatEnd();
        }

        /// <summary>
        /// 전투 시작
        /// </summary>
        public void StartCombat(List<UnitInstance> playerUnits, List<EnemyData> enemyWave, int waveIndex)
        {
            GD.Print($"[CombatSystem] Starting wave {waveIndex}");

            IsCombatActive = true;
            CurrentWave = waveIndex;
            WaveTimer = 0f;

            // 플레이어 유닛 배치
            PlayerUnits.Clear();
            foreach (var unit in playerUnits)
            {
                if (!unit.IsDead)
                {
                    PlayerUnits.Add(unit);
                    PlaceUnitOnGrid(unit, unit.Position);
                }
            }

            // 적 유닛 생성 및 배치
            EnemyUnits.Clear();
            for (int i = 0; i < enemyWave.Count; i++)
            {
                var enemyData = enemyWave[i];
                var enemyUnit = CreateEnemyUnit(enemyData, i);
                EnemyUnits.Add(enemyUnit);
                PlaceUnitOnGrid(enemyUnit, GetEnemyPosition(i));
            }

            // 시너지 계산 및 적용
            CalculateAndApplySynergies();

            // 전투 시작 이벤트
            OnCombatStarted?.Invoke();
            GameEvents.Instance?.EmitWaveStarted(waveIndex);
        }

        private UnitInstance CreateEnemyUnit(EnemyData data, int index)
        {
            var unit = new UnitInstance
            {
                InstanceId = $"enemy_{data.Id}_{index}_{Guid.NewGuid():N}",
                Data = new UnitData
                {
                    Id = data.Id,
                    DisplayName = data.DisplayName,
                    Class = UnitClass.Warrior, // 적은 기본적으로 전사 클래스
                    Race = "Monster",
                    Rarity = Rarity.Common,
                    BaseHP = data.BaseHP,
                    BaseATK = data.BaseATK,
                    BaseArmor = data.BaseArmor,
                    BaseAttackSpeed = data.BaseAttackSpeed,
                    AttackRange = data.AttackRange,
                    AbilityIds = data.AbilityIds
                },
                Level = 1,
                CurrentHP = data.BaseHP,
                Position = GetEnemyPosition(index)
            };
            unit.RecalculateStats();
            return unit;
        }

        private int GetEnemyPosition(int index)
        {
            // 적 배치: 상단 2행 (row 2,3), 열 순서대로
            int row = 2 + index / GRID_WIDTH;
            int col = index % GRID_WIDTH;
            row = Math.Clamp(row, 2, 3);
            return row * GRID_WIDTH + col;
        }

        private void PlaceUnitOnGrid(UnitInstance unit, int position)
        {
            if (position < 0 || position >= TOTAL_ROWS * GRID_WIDTH) return;

            int row = position / GRID_WIDTH;
            int col = position % GRID_WIDTH;

            if (row >= 0 && row < TOTAL_ROWS && col >= 0 && col < GRID_WIDTH)
            {
                _grid[row, col] = unit;
                unit.Position = position;
            }
        }

        private void RemoveUnitFromGrid(UnitInstance unit)
        {
            if (unit.Position < 0) return;
            int row = unit.Position / GRID_WIDTH;
            int col = unit.Position % GRID_WIDTH;
            if (_grid[row, col] == unit)
                _grid[row, col] = null;
            unit.Position = -1;
        }

        /// <summary>
        /// 유닛 업데이트 (버프, 쿨다운, AI)
        /// </summary>
        private void UpdateUnits(float dt)
        {
            var allUnits = new List<UnitInstance>(PlayerUnits);
            allUnits.AddRange(EnemyUnits);

            foreach (var unit in allUnits)
            {
                if (unit.IsDead) continue;

                unit.Tick(dt);

                // 쿨다운 감소 등
                // TODO: 스킬 시스템 연동
            }
        }

        /// <summary>
        /// 전투 메인 로직 - 타겟팅, 공격, 이동
        /// </summary>
        private void ProcessCombatLogic(float dt)
        {
            // 플레이어 유닛 공격
            foreach (var unit in PlayerUnits.Where(u => !u.IsDead))
            {
                ProcessUnitAttack(unit, EnemyUnits);
            }

            // 적 유닛 공격
            foreach (var unit in EnemyUnits.Where(u => !u.IsDead))
            {
                ProcessUnitAttack(unit, PlayerUnits);
            }

            // 사망한 유닛 정리
            CleanupDeadUnits();
        }

        private void ProcessUnitAttack(UnitInstance attacker, List<UnitInstance> targets)
        {
            var validTargets = targets.Where(t => !t.IsDead && IsInRange(attacker, t)).ToList();
            if (validTargets.Count == 0) return;

            // 타겟 선택 로직
            var target = SelectTarget(attacker, validTargets);
            if (target == null) return;

            // 공격 수행
            var result = attacker.PerformAttack(target);
            if (result != null)
            {
                OnDamageEvent?.Invoke(attacker, target, new DamageInfo
                {
                    Amount = result.Damage,
                    Type = attacker.Data.Class == UnitClass.Mage ? DamageType.Magical : DamageType.Physical,
                    IsCritical = result.IsCritical,
                    Source = attacker
                });
            }
        }

        private bool IsInRange(UnitInstance attacker, UnitInstance target)
        {
            int attackerRow = attacker.Position / GRID_WIDTH;
            int attackerCol = attacker.Position % GRID_WIDTH;
            int targetRow = target.Position / GRID_WIDTH;
            int targetCol = target.Position % GRID_WIDTH;

            int distance = Math.Abs(attackerRow - targetRow) + Math.Abs(attackerCol - targetCol);
            return distance <= attacker.GetComputedStats().AttackRange;
        }

        private UnitInstance SelectTarget(UnitInstance attacker, List<UnitInstance> candidates)
        {
            // 1. 도발 대상 최우선
            var tauntTargets = candidates.Where(t => t.IsTaunting).ToList();
            if (tauntTargets.Count > 0)
                return tauntTargets[GD.Randi() % tauntTargets.Count];

            // 2. 클래스별 타겟 우선순위
            return attacker.Data.Class switch
            {
                UnitClass.Assassin => candidates.OrderBy(t => t.CurrentHP).FirstOrDefault(), // 최저 체력
                UnitClass.Archer => candidates.OrderByDescending(t => t.GetComputedStats().ATK).FirstOrDefault(), // 최고 공격력
                UnitClass.Mage => candidates.OrderBy(t => t.Position).FirstOrDefault(), // 가장 앞열 (범위 데미지용)
                UnitClass.Healer => PlayerUnits.Where(p => !p.IsDead && p.CurrentHP < p.MaxHP)
                    .OrderBy(p => (float)p.CurrentHP / p.MaxHP).FirstOrDefault() ?? candidates[0], // 아군 치유
                _ => candidates.OrderBy(t => t.Position).FirstOrDefault() // 기본: 가장 앞열
            };
        }

        private void CleanupDeadUnits()
        {
            var deadPlayers = PlayerUnits.Where(u => u.IsDead).ToList();
            foreach (var unit in deadPlayers)
            {
                RemoveUnitFromGrid(unit);
                OnUnitDeath?.Invoke(unit);
                GameEvents.Instance?.EmitUnitDied(unit);
            }
            PlayerUnits.RemoveAll(u => u.IsDead);

            var deadEnemies = EnemyUnits.Where(u => u.IsDead).ToList();
            foreach (var unit in deadEnemies)
            {
                RemoveUnitFromGrid(unit);
                OnUnitDeath?.Invoke(unit);
                GameEvents.Instance?.EmitUnitDied(unit);
            }
            EnemyUnits.RemoveAll(u => u.IsDead);
        }

        private void CheckCombatEnd()
        {
            bool playerAlive = PlayerUnits.Any(u => !u.IsDead);
            bool enemyAlive = EnemyUnits.Any(u => !u.IsDead);

            if (!enemyAlive)
            {
                // 플레이어 승리
                EndCombat(true);
            }
            else if (!playerAlive || WaveTimer >= MAX_WAVE_DURATION)
            {
                // 플레이어 패배 또는 시간 초과
                EndCombat(false);
            }
        }

        private void EndCombat(bool victory)
        {
            IsCombatActive = false;
            WaveTimer = 0f;

            var result = new CombatResult
            {
                Victory = victory,
                WaveIndex = CurrentWave,
                Duration = WaveTimer,
                PlayerUnitsRemaining = PlayerUnits.Count(u => !u.IsDead),
                EnemiesKilled = EnemyUnits.Count(u => u.IsDead),
                PlayerUnitsLost = PlayerUnits.Count(u => u.IsDead)
            };

            GD.Print($"[CombatSystem] Wave {CurrentWave} ended: {(victory ? "Victory" : "Defeat")} in {WaveTimer:F1}s");

            OnCombatEnded?.Invoke(result);
            GameEvents.Instance?.EmitWaveCompleted(CurrentWave, victory ? GameEvents.WaveResult.Victory : GameEvents.WaveResult.Defeat);

            // 그리드 정리
            ClearGrid();
        }

        private void ClearGrid()
        {
            for (int r = 0; r < TOTAL_ROWS; r++)
                for (int c = 0; c < GRID_WIDTH; c++)
                    _grid[r, c] = null;
        }

        /// <summary>
        /// 시너지 계산 및 적용
        /// </summary>
        public void CalculateAndApplySynergies()
        {
            // 플레이어 유닛만 시너지 적용
            var activeSynergies = SynergySystem.CalculateActiveSynergies(PlayerUnits);

            foreach (var synergy in activeSynergies)
            {
                ApplySynergy(synergy);
                OnSynergyActivated?.Invoke(synergy);
                GameEvents.Instance?.EmitSynergyActivated(synergy);
            }
        }

        private void ApplySynergy(SynergyTriggerInfo synergy)
        {
            foreach (var unit in synergy.Units)
            {
                foreach (var kvp in synergy.BonusStats)
                {
                    unit.AddPercentModifier(kvp.Key, kvp.Value);
                }
            }
        }

        /// <summary>
        /// 전투 속도 변경
        /// </summary>
        public void SetCombatSpeed(float speed)
        {
            CombatSpeed = Math.Clamp(speed, GameConfig.COMBAT_BASE_SPEED, GameConfig.COMBAT_MAX_SPEED);
            GameEvents.Instance?.EmitGameSpeedChanged();
        }

        /// <summary>
        /// 현재 그리드 상태 반환 (UI용)
        /// </summary>
        public UnitInstance[,] GetGridSnapshot()
        {
            var snapshot = new UnitInstance[TOTAL_ROWS, GRID_WIDTH];
            Array.Copy(_grid, snapshot, _grid.Length);
            return snapshot;
        }

        /// <summary>
        /// 특정 위치의 유닛 반환
        /// </summary>
        public UnitInstance GetUnitAt(int row, int col)
        {
            if (row >= 0 && row < TOTAL_ROWS && col >= 0 && col < GRID_WIDTH)
                return _grid[row, col];
            return null;
        }
    }

    // === 전투 결과 구조체 ===
    public class CombatResult
    {
        public bool Victory { get; set; }
        public int WaveIndex { get; set; }
        public float Duration { get; set; }
        public int PlayerUnitsRemaining { get; set; }
        public int EnemiesKilled { get; set; }
        public int PlayerUnitsLost { get; set; }
        public Dictionary<string, int> DamageDealtByUnit { get; set; } = new();
        public Dictionary<string, int> DamageTakenByUnit { get; set; } = new();
    }
}