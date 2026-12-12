using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Gameplay;
using TimeKiller.Meta;

namespace TimeKiller.UI.Scenes
{
    public partial class CombatScene : Control
    {
        // UI 참조
        private Label _waveLabel;
        private Label _timerLabel;
        private Label _speedDisplay;
        private ProgressBar _playerHPBar;
        private Label _playerHPLabel;
        private ProgressBar _enemyHPBar;
        private Label _enemyHPLabel;
        private Button[] _speedButtons;
        private Button _btnAuto;
        private Button _btnSkip;
        private RichTextLabel _combatLog;
        private Panel _resultPopup;
        private Label _resultTitle;
        private HBoxContainer _resultRewardsList;
        private Button _btnContinue;

        // 전투 상태
        private Node2D _playerField;
        private Node2D _enemyField;
        private List<CombatUnit> _playerUnits = new();
        private List<CombatUnit> _enemyUnits = new();
        private float _combatTimer = 0f;
        private bool _isCombatActive = false;
        private bool _isAutoBattle = false;
        private int _currentSpeedIndex = 0;
        private CombatResult _lastResult = null;

        // 이벤트
        [Signal] public delegate void OnCombatEndedEventHandler(CombatResult result);

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
            InitializeSpeedButtons();

            // 전투 시작
            StartCombat();
        }

        public override void _ExitTree()
        {
            UnsubscribeFromEvents();
        }

        public override void _Process(double delta)
        {
            if (!_isCombatActive) return;

            float dt = (float)delta * GetCombatSpeed();

            // 타이머 업데이트
            _combatTimer += dt;
            UpdateTimerDisplay();

            // 전투 시스템 업데이트
            CombatSystem.Instance?.Update(dt);

            // 자동 전투 처리
            if (_isAutoBattle)
            {
                HandleAutoBattle(dt);
            }

            // 전투 종료 체크
            CheckCombatEnd();
        }

        private void CacheNodes()
        {
            _waveLabel = GetNode<Label>("UITop/WaveLabel");
            _timerLabel = GetNode<Label>("UITop/TimerLabel");
            _speedDisplay = GetNode<Label>("UITop/SpeedDisplay");

            _playerHPBar = GetNode<ProgressBar>("UITop/PlayerPortrait/PlayerHPBar");
            _playerHPLabel = GetNode<Label>("UITop/PlayerPortrait/PlayerHPLabel");
            _enemyHPBar = GetNode<ProgressBar>("UITop/EnemyPortrait/EnemyHPBar");
            _enemyHPLabel = GetNode<Label>("UITop/EnemyPortrait/EnemyHPLabel");

            _speedButtons = new Button[4]
            {
                GetNode<Button>("UIBottom/BtnSpeed1x"),
                GetNode<Button>("UIBottom/BtnSpeed2x"),
                GetNode<Button>("UIBottom/BtnSpeed4x"),
                GetNode<Button>("UIBottom/BtnSpeed8x")
            };

            _btnAuto = GetNode<Button>("UIBottom/BtnAuto");
            _btnSkip = GetNode<Button>("UIBottom/BtnSkip");
            _combatLog = GetNode<RichTextLabel>("CombatLog");
            _resultPopup = GetNode<Panel>("ResultPopup");
            _resultTitle = GetNode<Label>("ResultPopup/ResultTitle");
            _resultRewardsList = GetNode<HBoxContainer>("ResultPopup/ResultRewards/ResultRewardsList");
            _btnContinue = GetNode<Button>("ResultPopup/BtnContinue");

            _playerField = GetNode<Node2D>("Battlefield/PlayerField");
            _enemyField = GetNode<Node2D>("EnemyField");
        }

        private void ConnectSignals()
        {
            _btnContinue.Pressed += OnContinuePressed;
            _btnSkip.Pressed += OnSkipPressed;
            _btnAuto.Toggled += OnAutoToggled;

            for (int i = 0; i < _speedButtons.Length; i++)
            {
                int index = i;
                _speedButtons[i].Toggled += (pressed) => OnSpeedButtonToggled(index, pressed);
            }

            // 전투 시스템 이벤트
            var combatSystem = CombatSystem.Instance;
            if (combatSystem != null)
            {
                combatSystem.OnCombatLog += AddCombatLog;
                combatSystem.OnUnitDied += OnUnitDied;
                combatSystem.OnUnitSpawned += OnUnitSpawned;
                combatSystem.OnDamageDealt += OnDamageDealt;
                combatSystem.OnCombatEnded += OnCombatEnded;
            }

            // 런 매니저 이벤트
            var runManager = RunManager.Instance;
            if (runManager != null)
            {
                runManager.OnWaveChanged += OnWaveChanged;
            }
        }

        private void UnsubscribeFromEvents()
        {
            var combatSystem = CombatSystem.Instance;
            if (combatSystem != null)
            {
                combatSystem.OnCombatLog -= AddCombatLog;
                combatSystem.OnUnitDied -= OnUnitDied;
                combatSystem.OnUnitSpawned -= OnUnitSpawned;
                combatSystem.OnDamageDealt -= OnDamageDealt;
                combatSystem.OnCombatEnded -= OnCombatEnded;
            }

            var runManager = RunManager.Instance;
            if (runManager != null)
            {
                runManager.OnWaveChanged -= OnWaveChanged;
            }
        }

        private void InitializeSpeedButtons()
        {
            float currentSpeed = CombatSystem.Instance?.CombatSpeed ?? 1f;
            _currentSpeedIndex = currentSpeed switch
            {
                1f => 0,
                2f => 1,
                4f => 2,
                8f => 3,
                _ => 0
            };
            UpdateSpeedButtons();
        }

        private void StartCombat()
        {
            var runManager = RunManager.Instance;
            var combatSystem = CombatSystem.Instance;

            if (runManager == null || combatSystem == null) return;

            // 웨이브 라벨 업데이트
            _waveLabel.Text = $"Wave {runManager.CurrentWaveIndex + 1} / {GameConfig.MAX_WAVES_PER_STAGE}";

            // 플레이어 유닛 배치
            DeployPlayerUnits(runManager.DeployedUnits);

            // 적 유닛 생성
            SpawnEnemyUnits(runManager.CurrentStage, runManager.CurrentWaveIndex);

            // 전투 시스템 시작
            combatSystem.StartCombat(_playerUnits, _enemyUnits);

            _isCombatActive = true;
            _combatTimer = 0f;

            AddCombatLog("[color=#ffff00]전투 시작![/color]");
        }

        private void DeployPlayerUnits(List<UnitInstance> units)
        {
            _playerUnits.Clear();
            _playerField.GetChildren().ToList().ForEach(c => c.QueueFree());

            // 4x4 그리드 위치 계산 (최대 10슬롯)
            Vector2[] positions = CalculateGridPositions(4, 4, 10);

            for (int i = 0; i < units.Count && i < positions.Length; i++)
            {
                var unit = units[i];
                var combatUnit = CreateCombatUnit(unit, true, positions[i]);
                _playerUnits.Add(combatUnit);
                _playerField.AddChild(combatUnit);
            }
        }

        private void SpawnEnemyUnits(StageData stage, int waveIndex)
        {
            _enemyUnits.Clear();
            _enemyField.GetChildren().ToList().ForEach(c => c.QueueFree());

            if (stage == null) return;

            // 보스 웨이브 체크
            bool isBossWave = (waveIndex + 1) == stage.BossWave;

            List<UnitInstance> enemies = new();

            if (isBossWave && stage.BossPool.Count > 0)
            {
                // 보스 소환
                string bossId = stage.BossPool[GD.Randi() % stage.BossPool.Count];
                var bossData = DataManager.Instance.GetEnemy(bossId);
                if (bossData != null)
                {
                    var boss = CreateEnemyUnit(bossData, waveIndex + 1);
                    enemies.Add(boss);
                }
            }
            else
            {
                // 일반 몬스터 소환 (웨이브당 3~6마리)
                int enemyCount = 3 + (waveIndex / 3) + GD.Randi() % 2;
                enemyCount = Mathf.Min(enemyCount, 6);

                for (int i = 0; i < enemyCount; i++)
                {
                    string enemyId = stage.EnemyPool[GD.Randi() % stage.EnemyPool.Count];
                    var enemyData = DataManager.Instance.GetEnemy(enemyId);
                    if (enemyData != null)
                    {
                        var enemy = CreateEnemyUnit(enemyData, waveIndex + 1);
                        enemies.Add(enemy);
                    }
                }
            }

            // 적 배치 (우측 그리드)
            Vector2[] positions = CalculateGridPositions(4, 4, enemies.Count);

            for (int i = 0; i < enemies.Count && i < positions.Length; i++)
            {
                var combatUnit = CreateCombatUnit(enemies[i], false, positions[i]);
                _enemyUnits.Add(combatUnit);
                _enemyField.AddChild(combatUnit);
            }
        }

        private UnitInstance CreateEnemyUnit(EnemyData data, int waveLevel)
        {
            var unit = new UnitInstance
            {
                Data = new UnitData
                {
                    Id = data.Id,
                    DisplayName = data.DisplayName,
                    Description = data.Description,
                    Rarity = UnitRarity.Common,
                    ClassType = UnitClass.Warrior,
                    RaceType = UnitRace.Beast,
                    BaseCost = 0,
                    IconPath = data.IconPath,
                    BaseStats = data.BaseStats,
                    GrowthStats = new UnitStats(),
                    SynergyIds = data.SynergyIds,
                    Skills = data.Skills,
                    MaxLevel = 9,
                    MaxStars = 1,
                    StarUpgradeCost = 3
                },
                Level = waveLevel,
                Stars = 1,
                Position = -1
            };

            // 웨이브 레벨에 따른 스탯 스케일링
            float scale = 1f + (waveLevel - 1) * 0.15f;
            unit.CurrentHP = unit.GetComputedStats().MaxHP;

            return unit;
        }

        private CombatUnit CreateCombatUnit(UnitInstance unit, bool isPlayer, Vector2 position)
        {
            var scene = ResourceLoader.Load<PackedScene>("res://src/UI/Components/CombatUnit.tscn");
            var combatUnit = scene.Instantiate<CombatUnit>();

            combatUnit.UnitInstance = unit;
            combatUnit.IsPlayerUnit = isPlayer;
            combatUnit.Position = position;
            combatUnit.OnUnitClicked += OnCombatUnitClicked;

            return combatUnit;
        }

        private Vector2[] CalculateGridPositions(int cols, int rows, int count)
        {
            var positions = new List<Vector2>();
            float cellWidth = 120f;
            float cellHeight = 120f;
            float startX = -(cols - 1) * cellWidth * 0.5f;
            float startY = -(rows - 1) * cellHeight * 0.5f;

            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    if (positions.Count >= count) break;
                    positions.Add(new Vector2(startX + col * cellWidth, startY + row * cellHeight));
                }
                if (positions.Count >= count) break;
            }

            return positions.ToArray();
        }

        private float GetCombatSpeed()
        {
            return _currentSpeedIndex switch
            {
                0 => 1f,
                1 => 2f,
                2 => 4f,
                3 => 8f,
                _ => 1f
            };
        }

        private void UpdateTimerDisplay()
        {
            int minutes = Mathf.FloorToInt(_combatTimer / 60f);
            int seconds = Mathf.FloorToInt(_combatTimer % 60f);
            _timerLabel.Text = $"{minutes:D2}:{seconds:D2}";
        }

        private void UpdateHPBars()
        {
            // 플레이어 전체 HP
            float playerMaxHP = 0, playerCurrentHP = 0;
            foreach (var unit in _playerUnits)
            {
                if (unit != null && unit.UnitInstance != null)
                {
                    playerMaxHP += unit.UnitInstance.GetComputedStats().MaxHP;
                    playerCurrentHP += unit.UnitInstance.CurrentHP;
                }
            }

            if (playerMaxHP > 0)
            {
                _playerHPBar.MaxValue = playerMaxHP;
                _playerHPBar.Value = playerCurrentHP;
                _playerHPLabel.Text = $"{playerCurrentHP:N0} / {playerMaxHP:N0}";
            }

            // 적 전체 HP
            float enemyMaxHP = 0, enemyCurrentHP = 0;
            foreach (var unit in _enemyUnits)
            {
                if (unit != null && unit.UnitInstance != null)
                {
                    enemyMaxHP += unit.UnitInstance.GetComputedStats().MaxHP;
                    enemyCurrentHP += unit.UnitInstance.CurrentHP;
                }
            }

            if (enemyMaxHP > 0)
            {
                _enemyHPBar.MaxValue = enemyMaxHP;
                _enemyHPBar.Value = enemyCurrentHP;
                _enemyHPLabel.Text = $"{enemyCurrentHP:N0} / {enemyMaxHP:N0}";
            }
        }

        private void CheckCombatEnd()
        {
            bool playerAlive = _playerUnits.Any(u => u != null && u.UnitInstance != null && u.UnitInstance.CurrentHP > 0);
            bool enemyAlive = _enemyUnits.Any(u => u != null && u.UnitInstance != null && u.UnitInstance.CurrentHP > 0);

            if (!playerAlive || !enemyAlive)
            {
                EndCombat(!enemyAlive); // 적이 모두 죽으면 승리
            }
        }

        private void EndCombat(bool playerWon)
        {
            _isCombatActive = false;

            var runManager = RunManager.Instance;
            var combatSystem = CombatSystem.Instance;

            if (runManager != null && combatSystem != null)
            {
                _lastResult = new CombatResult
                {
                    PlayerWon = playerWon,
                    WaveIndex = runManager.CurrentWaveIndex,
                    CombatTime = _combatTimer,
                    PlayerUnitsRemaining = _playerUnits.Count(u => u.UnitInstance.CurrentHP > 0),
                    EnemyUnitsKilled = _enemyUnits.Count(u => u.UnitInstance.CurrentHP <= 0),
                    DamageDealt = combatSystem.TotalDamageDealt,
                    DamageTaken = combatSystem.TotalDamageTaken
                };

                runManager.OnCombatEnded(_lastResult);
                EmitSignal(SignalName.OnCombatEnded, _lastResult);
            }

            ShowResultPopup(playerWon);
        }

        private void ShowResultPopup(bool playerWon)
        {
            _resultPopup.Visible = true;
            _resultRewardsList.GetChildren().ToList().ForEach(c => c.QueueFree());

            if (playerWon)
            {
                _resultTitle.Text = "승리!";
                _resultTitle.AddThemeColorOverride("font_color", new Color(0.3f, 1f, 0.5f, 1f));

                if (_lastResult != null)
                {
                    // 보상 표시
                    var rewards = new List<(string, int)>
                    {
                        ("Gold", _lastResult.GoldReward),
                        ("Exp", _lastResult.ExpReward),
                        ("Essence", _lastResult.EssenceReward)
                    };

                    foreach (var (type, amount) in rewards)
                    {
                        if (amount > 0)
                        {
                            var label = new Label();
                            label.Text = $"+{amount:N0} {type}";
                            label.AddThemeColorOverride("font_color", GetRewardColor(type));
                            label.HorizontalAlignment = HorizontalAlignment.Center;
                            label.CustomMinimumSize = new Vector2(120, 40);
                            label.AddThemeFontSizeOverride("font_size", 20);
                            _resultRewardsList.AddChild(label);
                        }
                    }

                    // 아이템 드랍 표시
                    if (_lastResult.DroppedItems.Count > 0)
                    {
                        var label = new Label();
                        label.Text = $"아이템 {_lastResult.DroppedItems.Count}개 획득";
                        label.AddThemeColorOverride("font_color", Colors.LightBlue);
                        label.HorizontalAlignment = HorizontalAlignment.Center;
                        label.CustomMinimumSize = new Vector2(200, 40);
                        label.AddThemeFontSizeOverride("font_size", 18);
                        _resultRewardsList.AddChild(label);
                    }
                }
            }
            else
            {
                _resultTitle.Text = "패배...";
                _resultTitle.AddThemeColorOverride("font_color", new Color(1f, 0.3f, 0.3f, 1f));

                var label = new Label();
                label.Text = "다음 웨이브에서 다시 도전하세요.";
                label.HorizontalAlignment = HorizontalAlignment.Center;
                label.CustomMinimumSize = new Vector2(300, 40);
                label.AddThemeFontSizeOverride("font_size", 18);
                _resultRewardsList.AddChild(label);
            }
        }

        private Color GetRewardColor(string type)
        {
            return type switch
            {
                "Gold" => new Color(1f, 0.85f, 0.1f, 1f),
                "Exp" => new Color(0.3f, 1f, 0.5f, 1f),
                "Essence" => new Color(0.5f, 0.3f, 1f, 1f),
                _ => Colors.White
            };
        }

        private void HandleAutoBattle(float dt)
        {
            // 자동 전투 로직 (CombatSystem이 처리)
        }

        private void OnContinuePressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            _resultPopup.Visible = false;

            var runManager = RunManager.Instance;
            if (runManager != null)
            {
                if (_lastResult?.PlayerWon == true)
                {
                    runManager.NextWave();
                    // 런 준비 씬으로 돌아가기
                    SceneManager.Instance.ChangeScene(SceneManager.SCENE_RUN_PREP);
                }
                else
                {
                    // 패배 시 런 종료 또는 재도전
                    SceneManager.Instance.ChangeScene(SceneManager.SCENE_RUN_PREP);
                }
            }
        }

        private void OnSkipPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            if (IdleManager.Instance?.UseAutoBattleTicket() == true)
            {
                // 즉시 전투 결과 계산
                var combatSystem = CombatSystem.Instance;
                if (combatSystem != null)
                {
                    combatSystem.SkipCombat();
                }
            }
            else
            {
                GameEvents.Instance?.EmitShowTooltip("no_auto_battle_tickets");
            }
        }

        private void OnAutoToggled(bool toggled)
        {
            _isAutoBattle = toggled;
            AudioManager.Instance?.PlayUISound("button_click");
        }

        private void OnSpeedButtonToggled(int index, bool pressed)
        {
            if (pressed)
            {
                _currentSpeedIndex = index;
                UpdateSpeedButtons();

                float speed = index switch
                {
                    0 => 1f,
                    1 => 2f,
                    2 => 4f,
                    3 => 8f,
                    _ => 1f
                };

                CombatSystem.Instance?.SetCombatSpeed(speed);
                _speedDisplay.Text = $"{speed}x";
            }
            else
            {
                _speedButtons[index].ButtonPressed = true;
            }
        }

        private void UpdateSpeedButtons()
        {
            for (int i = 0; i < _speedButtons.Length; i++)
            {
                _speedButtons[i].ButtonPressed = (i == _currentSpeedIndex);
            }
        }

        private void OnWaveChanged(int wave)
        {
            _waveLabel.Text = $"Wave {wave + 1} / {GameConfig.MAX_WAVES_PER_STAGE}";
        }

        private void OnCombatUnitClicked(CombatUnit unit)
        {
            // 유닛 클릭 시 상세 정보 표시
            if (unit?.UnitInstance != null)
            {
                var stats = unit.UnitInstance.GetComputedStats();
                AddCombatLog($"[color=#ffff00]{unit.UnitInstance.Data.DisplayName}[/color] HP: {unit.UnitInstance.CurrentHP}/{stats.MaxHP} ATK: {stats.ATK}");
            }
        }

        private void AddCombatLog(string message)
        {
            string time = DateTime.Now.ToString("HH:mm:ss");
            _combatLog.AppendText($"[color=#888888][{time}][/color] {message}\n");
            _combatLog.ScrollToEnd();
        }

        private void OnUnitDied(UnitInstance unit, UnitInstance killer)
        {
            string side = _playerUnits.Any(u => u.UnitInstance == unit) ? "아군" : "적군";
            AddCombatLog($"[color=#ff6666]{side} {unit.Data.DisplayName} 전사[/color]");
            UpdateHPBars();
        }

        private void OnUnitSpawned(UnitInstance unit, bool isPlayer)
        {
            string side = isPlayer ? "아군" : "적군";
            AddCombatLog($"[color=#66ff66]{side} {unit.Data.DisplayName} 소환[/color]");

            var combatUnit = CreateCombatUnit(unit, isPlayer, Vector2.Zero);
            if (isPlayer)
            {
                _playerUnits.Add(combatUnit);
                _playerField.AddChild(combatUnit);
            }
            else
            {
                _enemyUnits.Add(combatUnit);
                _enemyField.AddChild(combatUnit);
            }
        }

        private void OnDamageDealt(UnitInstance attacker, UnitInstance defender, float damage, bool isCrit)
        {
            string color = isCrit ? "#ffff00" : "#ffffff";
            AddCombatLog($"[color={color}]{attacker.Data.DisplayName} → {defender.Data.DisplayName} {damage:N0}{(isCrit ? " 치명타!" : "")}[/color]");
            UpdateHPBars();
        }

        private void OnCombatEnded(CombatResult result)
        {
            // 전투 시스템에서 이벤트 발생 시
        }
    }

    /// <summary>
    /// 전투 결과 데이터
    /// </summary>
    public class CombatResult
    {
        public bool PlayerWon { get; set; }
        public int WaveIndex { get; set; }
        public float CombatTime { get; set; }
        public int PlayerUnitsRemaining { get; set; }
        public int EnemyUnitsKilled { get; set; }
        public float DamageDealt { get; set; }
        public float DamageTaken { get; set; }
        public int GoldReward { get; set; }
        public int ExpReward { get; set; }
        public int EssenceReward { get; set; }
        public List<string> DroppedItems { get; set; } = new();
    }
}