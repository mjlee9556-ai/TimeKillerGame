using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Gameplay;
using TimeKiller.Meta;

namespace TimeKiller.UI.Scenes
{
    public partial class RunPreparation : Control
    {
        // UI 참조
        private Label _stageInfoLabel;
        private Label _goldLabel;
        private Label _essenceLabel;
        private Label _levelLabel;
        private ProgressBar _expBar;
        private Button[] _speedButtons;
        private Button _btnMenu;
        private GridContainer _fieldGrid;
        private VBoxContainer _synergyList;
        private Button _tabShop, _tabBench, _tabItems, _tabUpgrades;
        private GridContainer _shopGrid;
        private GridContainer _benchGrid;
        private GridContainer _itemsGrid;
        private VBoxContainer _upgradesList;
        private Button _shopRefreshBtn;
        private Button _shopLockBtn;
        private Label _waveLabel;
        private Label _winStreakLabel;
        private Button _btnStartCombat;
        private Button _btnAutoBattle;
        private Label _totalPowerLabel;
        private Label _unitCountLabel;

        // 상태
        private int _currentSpeedIndex = 0;
        private string _activeTab = "Shop";
        private List<UnitSlot> _fieldSlots = new();
        private List<UnitSlot> _benchSlots = new();
        private List<ShopUnitSlot> _shopSlots = new();
        private bool _shopLocked = false;

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
            InitializeFieldSlots();
            InitializeBenchSlots();
            InitializeSpeedButtons();
            InitializeTabs();

            // 런 매니저 이벤트 구독
            SubscribeToEvents();

            // 초기 UI 업데이트
            RefreshAllUI();

            // BGM
            AudioManager.Instance?.PlayBGM("run_prep");
        }

        public override void _ExitTree()
        {
            UnsubscribeFromEvents();
        }

        private void CacheNodes()
        {
            _stageInfoLabel = GetNode<Label>("TopBar/StageInfo");
            _goldLabel = GetNode<Label>("TopBar/ResourceDisplay/GoldDisplay/GoldLabel");
            _essenceLabel = GetNode<Label>("TopBar/ResourceDisplay/EssenceDisplay/EssenceLabel");
            _levelLabel = GetNode<Label>("TopBar/ResourceDisplay/LevelDisplay/LevelLabel");
            _expBar = GetNode<ProgressBar>("TopBar/ResourceDisplay/LevelDisplay/ExpBar");

            _speedButtons = new Button[4]
            {
                GetNode<Button>("TopBar/SpeedControls/BtnSpeed1x"),
                GetNode<Button>("TopBar/SpeedControls/BtnSpeed2x"),
                GetNode<Button>("TopBar/SpeedControls/BtnSpeed4x"),
                GetNode<Button>("TopBar/SpeedControls/BtnSpeed8x")
            };

            _btnMenu = GetNode<Button>("TopBar/BtnMenu");
            _fieldGrid = GetNode<GridContainer>("MainContent/LeftPanel/FieldArea/FieldGrid");
            _synergyList = GetNode<VBoxContainer>("MainContent/LeftPanel/SynergyDisplay/SynergyList");

            _tabShop = GetNode<Button>("MainContent/RightPanel/TabBar/TabShop");
            _tabBench = GetNode<Button>("MainContent/RightPanel/TabBar/TabBench");
            _tabItems = GetNode<Button>("MainContent/RightPanel/TabBar/TabItems");
            _tabUpgrades = GetNode<Button>("MainContent/RightPanel/TabBar/TabUpgrades");

            _shopGrid = GetNode<GridContainer>("MainContent/RightPanel/TabContent/ShopContainer/ShopGrid");
            _shopRefreshBtn = GetNode<Button>("MainContent/RightPanel/TabContent/ShopContainer/ShopHeader/ShopRefreshBtn");
            _shopLockBtn = GetNode<Button>("MainContent/RightPanel/TabContent/ShopContainer/ShopHeader/ShopLockBtn");

            _benchGrid = GetNode<GridContainer>("MainContent/RightPanel/TabContent/BenchContainer/BenchGrid");

            _itemsGrid = GetNode<GridContainer>("MainContent/RightPanel/TabContent/ItemsContainer/ItemsGrid");

            _upgradesList = GetNode<VBoxContainer>("MainContent/RightPanel/TabContent/UpgradesContainer/UpgradesList");

            _waveLabel = GetNode<Label>("BottomBar/WaveInfo/WaveLabel");
            _winStreakLabel = GetNode<Label>("BottomBar/WaveInfo/WinStreakLabel");
            _btnStartCombat = GetNode<Button>("BottomBar/BtnStartCombat");
            _btnAutoBattle = GetNode<Button>("BottomBar/BtnAutoBattle");
            _totalPowerLabel = GetNode<Label>("BottomBar/StatSummary/TotalPowerLabel");
            _unitCountLabel = GetNode<Label>("BottomBar/StatSummary/UnitCountLabel");
        }

        private void ConnectSignals()
        {
            _btnMenu.Pressed += OnMenuPressed;
            _btnStartCombat.Pressed += OnStartCombatPressed;
            _btnAutoBattle.Pressed += OnAutoBattlePressed;
            _shopRefreshBtn.Pressed += OnShopRefreshPressed;
            _shopLockBtn.Toggled += OnShopLockToggled;

            _tabShop.Pressed += () => SwitchTab("Shop");
            _tabBench.Pressed += () => SwitchTab("Bench");
            _tabItems.Pressed += () => SwitchTab("Items");
            _tabUpgrades.Pressed += () => SwitchTab("Upgrades");

            for (int i = 0; i < _speedButtons.Length; i++)
            {
                int index = i;
                _speedButtons[i].Toggled += (pressed) => OnSpeedButtonToggled(index, pressed);
            }

            // 런 매니저 시그널
            var runManager = RunManager.Instance;
            if (runManager != null)
            {
                runManager.OnGoldChanged += OnGoldChanged;
                runManager.OnExpChanged += OnExpChanged;
                runManager.OnLevelUp += OnLevelUp;
                runManager.OnShopRefreshed += OnShopRefreshed;
                runManager.OnUnitPurchased += OnUnitPurchased;
                runManager.OnUnitSold += OnUnitSold;
                runManager.OnUnitDeployed += OnUnitDeployed;
                runManager.OnUnitReturnedToBench += OnUnitReturnedToBench;
                runManager.OnWaveChanged += OnWaveChanged;
            }
        }

        private void SubscribeToEvents()
        {
            GameEvents.Instance.OnGameStateChanged += OnGameStateChanged;
        }

        private void UnsubscribeFromEvents()
        {
            GameEvents.Instance.OnGameStateChanged -= OnGameStateChanged;

            var runManager = RunManager.Instance;
            if (runManager != null)
            {
                runManager.OnGoldChanged -= OnGoldChanged;
                runManager.OnExpChanged -= OnExpChanged;
                runManager.OnLevelUp -= OnLevelUp;
                runManager.OnShopRefreshed -= OnShopRefreshed;
                runManager.OnUnitPurchased -= OnUnitPurchased;
                runManager.OnUnitSold -= OnUnitSold;
                runManager.OnUnitDeployed -= OnUnitDeployed;
                runManager.OnUnitReturnedToBench -= OnUnitReturnedToBench;
                runManager.OnWaveChanged -= OnWaveChanged;
            }
        }

        private void InitializeFieldSlots()
        {
            _fieldSlots.Clear();
            for (int i = 0; i < _fieldGrid.GetChildCount(); i++)
            {
                if (_fieldGrid.GetChild(i) is UnitSlot slot)
                {
                    slot.SlotIndex = i;
                    slot.OnUnitDropped += OnUnitDroppedToField;
                    slot.OnUnitRemoved += OnUnitRemovedFromField;
                    slot.OnUnitRightClicked += OnUnitRightClicked;
                    _fieldSlots.Add(slot);
                }
            }
        }

        private void InitializeBenchSlots()
        {
            _benchSlots.Clear();
            var runManager = RunManager.Instance;
            int benchSize = runManager?.MaxBenchSlots ?? 6;

            for (int i = 0; i < benchSize; i++)
            {
                var slot = new UnitSlot();
                slot.SlotIndex = i;
                slot.Name = $"BenchSlot_{i}";
                slot.OnUnitDropped += OnUnitDroppedToBench;
                slot.OnUnitRemoved += OnUnitRemovedFromBench;
                slot.OnUnitRightClicked += OnUnitRightClicked;
                _benchSlots.Add(slot);
                _benchGrid.AddChild(slot);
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

        private void InitializeTabs()
        {
            SwitchTab("Shop");
        }

        private void RefreshAllUI()
        {
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            // 스테이지 정보
            _stageInfoLabel.Text = $"{runManager.CurrentStage?.Chapter ?? 1}-{runManager.CurrentWaveIndex + 1} {runManager.CurrentStage?.DisplayName ?? "Unknown"}";

            // 리소스
            OnGoldChanged(runManager.Gold);
            OnEssenceChanged((int)MetaManager.Instance?.CurrentEssence ?? 0);
            OnExpChanged(runManager.CurrentExp);
            OnLevelUp(runManager.PlayerLevel);

            // 웨이브
            OnWaveChanged(runManager.CurrentWaveIndex);

            // 필드/벤치
            RefreshFieldSlots();
            RefreshBenchSlots();
            RefreshShop();
            RefreshSynergies();
            RefreshStats();
        }

        private void OnGoldChanged(int gold)
        {
            _goldLabel.Text = gold.ToString("N0");
        }

        private void OnEssenceChanged(int essence)
        {
            _essenceLabel.Text = essence.ToString("N0");
        }

        private void OnExpChanged(int exp)
        {
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            int expForNext = GameConfig.GetExpForLevel(runManager.PlayerLevel + 1);
            _expBar.MaxValue = expForNext;
            _expBar.Value = exp;
        }

        private void OnLevelUp(int level)
        {
            _levelLabel.Text = $"Lv.{level}";
        }

        private void OnWaveChanged(int wave)
        {
            _waveLabel.Text = $"Wave {wave} / {GameConfig.MAX_WAVES_PER_STAGE}";
            var runManager = RunManager.Instance;
            if (runManager != null)
            {
                _winStreakLabel.Text = $"연승: {runManager.WinStreak}" + (runManager.LoseStreak > 0 ? $" | 연패: {runManager.LoseStreak}" : "");
            }
        }

        private void OnShopRefreshed()
        {
            RefreshShop();
            _shopRefreshBtn.Text = $"새로고침 ({RunManager.Instance?.ShopRefreshCost ?? 2})";
        }

        private void RefreshShop()
        {
            // 기존 슬롯 정리
            foreach (var slot in _shopSlots)
            {
                slot.QueueFree();
            }
            _shopSlots.Clear();

            var runManager = RunManager.Instance;
            if (runManager == null) return;

            for (int i = 0; i < runManager.ShopUnits.Count; i++)
            {
                var unit = runManager.ShopUnits[i];
                var slot = new ShopUnitSlot();
                slot.ShopIndex = i;
                slot.SetUnit(unit);
                slot.OnBuyPressed += OnShopUnitBuyPressed;
                _shopSlots.Add(slot);
                _shopGrid.AddChild(slot);
            }
        }

        private void RefreshFieldSlots()
        {
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            for (int i = 0; i < _fieldSlots.Count; i++)
            {
                var slot = _fieldSlots[i];
                var unit = runManager.DeployedUnits.FirstOrDefault(u => u.Position == i);
                slot.SetUnit(unit);
            }
        }

        private void RefreshBenchSlots()
        {
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            for (int i = 0; i < _benchSlots.Count; i++)
            {
                var slot = _benchSlots[i];
                var unit = i < runManager.BenchUnits.Count ? runManager.BenchUnits[i] : null;
                slot.SetUnit(unit);
            }
        }

        private void RefreshSynergies()
        {
            _synergyList.GetChildren().ToList().ForEach(c => c.QueueFree());

            var runManager = RunManager.Instance;
            if (runManager == null) return;

            var synergies = SynergySystem.CalculateActiveSynergies(runManager.DeployedUnits);
            foreach (var synergy in synergies)
            {
                var label = new Label();
                label.Text = SynergySystem.GetSynergyDescription(
                    DataManager.Instance.GetSynergy(synergy.SynergyId),
                    synergy.Units.Count,
                    synergy.Tier);
                label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                label.CustomMinimumSize = new Vector2(0, 60);
                label.AddThemeColorOverride("font_color", synergy.Tier > 0 ? Colors.LightGreen : Colors.Gray);
                _synergyList.AddChild(label);
            }

            if (synergies.Count == 0)
            {
                var label = new Label();
                label.Text = "활성화된 시너지가 없습니다.";
                label.HorizontalAlignment = HorizontalAlignment.Center;
                label.AddThemeColorOverride("font_color", Colors.Gray);
                _synergyList.AddChild(label);
            }
        }

        private void RefreshStats()
        {
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            // 총 전력 계산
            float totalPower = 0;
            foreach (var unit in runManager.DeployedUnits)
            {
                var stats = unit.GetComputedStats();
                totalPower += stats.MaxHP + stats.ATK * 10 + stats.Armor * 5;
            }

            _totalPowerLabel.Text = $"전력: {totalPower:N0}";
            _unitCountLabel.Text = $"유닛: {runManager.DeployedUnits.Count}/{runManager.MaxUnitSlots}";
        }

        // === 이벤트 핸들러 ===

        private void OnGameStateChanged(GameEvents.GameState state)
        {
            if (state == GameEvents.GameState.InCombat)
            {
                SceneManager.Instance.ChangeScene(SceneManager.SCENE_COMBAT);
            }
        }

        private void OnMenuPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            SceneManager.Instance.ChangeScene(SceneManager.SCENE_MAIN_MENU);
        }

        private void OnStartCombatPressed()
        {
            var runManager = RunManager.Instance;
            if (runManager == null || runManager.DeployedUnits.Count == 0)
            {
                GameEvents.Instance?.EmitShowTooltip("no_units_deployed");
                return;
            }

            AudioManager.Instance?.PlayUISound("combat_start");

            // 전투 씬으로 전환하며 전투 시작
            SceneManager.Instance.ChangeScene(SceneManager.SCENE_COMBAT);
        }

        private void OnAutoBattlePressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            if (IdleManager.Instance?.UseAutoBattleTicket() == true)
            {
                GameEvents.Instance?.EmitShowTooltip("auto_battle_started");
            }
            else
            {
                GameEvents.Instance?.EmitShowTooltip("no_auto_battle_tickets");
            }
        }

        private void OnShopRefreshPressed()
        {
            if (_shopLocked)
            {
                GameEvents.Instance?.EmitShowTooltip("shop_locked");
                return;
            }

            var runManager = RunManager.Instance;
            if (runManager != null && runManager.Gold >= runManager.ShopRefreshCost)
            {
                runManager.RefreshShop();
                AudioManager.Instance?.PlayUISound("shop_refresh");
            }
            else
            {
                GameEvents.Instance?.EmitShowTooltip("not_enough_gold");
            }
        }

        private void OnShopLockToggled(bool locked)
        {
            _shopLocked = locked;
            _shopLockBtn.Text = locked ? "고정됨" : "고정";
        }

        private void OnShopUnitBuyPressed(int shopIndex)
        {
            var runManager = RunManager.Instance;
            if (runManager?.BuyUnit(shopIndex) == true)
            {
                AudioManager.Instance?.PlayUISound("unit_buy");
                RefreshBenchSlots();
                RefreshShop();
                RefreshStats();
            }
        }

        private void OnUnitDroppedToField(int slotIndex, UnitInstance unit)
        {
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            // 벤치에서 필드로 이동
            if (runManager.BenchUnits.Contains(unit))
            {
                runManager.DeployUnit(unit, slotIndex);
            }
            // 필드 내 위치 변경
            else if (runManager.DeployedUnits.Contains(unit))
            {
                // 기존 위치 비우기
                var oldSlot = runManager.DeployedUnits.FirstOrDefault(u => u.Position == slotIndex);
                if (oldSlot != null && oldSlot != unit)
                {
                    oldSlot.Position = unit.Position; // 스왑
                }
                unit.Position = slotIndex;
            }

            RefreshFieldSlots();
            RefreshBenchSlots();
            RefreshSynergies();
            RefreshStats();
        }

        private void OnUnitRemovedFromField(int slotIndex)
        {
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            var unit = runManager.DeployedUnits.FirstOrDefault(u => u.Position == slotIndex);
            if (unit != null)
            {
                runManager.ReturnToBench(unit);
                RefreshFieldSlots();
                RefreshBenchSlots();
                RefreshSynergies();
                RefreshStats();
            }
        }

        private void OnUnitDroppedToBench(int slotIndex, UnitInstance unit)
        {
            // 필드에서 벤치로 이동은 OnUnitRemovedFromField에서 처리
            // 벤치 내 순서 변경
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            if (runManager.BenchUnits.Contains(unit))
            {
                int oldIndex = runManager.BenchUnits.IndexOf(unit);
                if (oldIndex != slotIndex && slotIndex < runManager.BenchUnits.Count)
                {
                    // 스왑
                    var other = runManager.BenchUnits[slotIndex];
                    runManager.BenchUnits[oldIndex] = other;
                    runManager.BenchUnits[slotIndex] = unit;
                    RefreshBenchSlots();
                }
            }
        }

        private void OnUnitRemovedFromBench(int slotIndex)
        {
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            if (slotIndex < runManager.BenchUnits.Count)
            {
                var unit = runManager.BenchUnits[slotIndex];
                runManager.SellUnit(unit);
                RefreshBenchSlots();
                RefreshShop();
                RefreshStats();
            }
        }

        private void OnUnitRightClicked(UnitInstance unit)
        {
            // 우클릭: 상세 정보 툴팁 표시
            if (unit != null)
            {
                GameEvents.Instance?.EmitShowTooltip("unit_detail", unit.Data.DisplayName, unit.Level, unit.GetComputedStats().MaxHP, unit.GetComputedStats().ATK);
            }
        }

        private void OnUnitPurchased(UnitInstance unit)
        {
            RefreshBenchSlots();
            RefreshStats();
        }

        private void OnUnitSold(UnitInstance unit)
        {
            RefreshBenchSlots();
            RefreshStats();
        }

        private void OnUnitDeployed(UnitInstance unit)
        {
            RefreshFieldSlots();
            RefreshSynergies();
            RefreshStats();
        }

        private void OnUnitReturnedToBench(UnitInstance unit)
        {
            RefreshFieldSlots();
            RefreshBenchSlots();
            RefreshSynergies();
            RefreshStats();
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
                GameConfig.Instance.CombatSpeed = speed;
            }
            else
            {
                // 토글 그룹처럼 동작하도록 다른 버튼 강제 해제 방지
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

        private void SwitchTab(string tabName)
        {
            _activeTab = tabName;

            // 탭 버튼 상태
            _tabShop.ButtonPressed = tabName == "Shop";
            _tabBench.ButtonPressed = tabName == "Bench";
            _tabItems.ButtonPressed = tabName == "Items";
            _tabUpgrades.ButtonPressed = tabName == "Upgrades";

            // 컨테이너 표시/숨김
            GetNode<Control>("MainContent/RightPanel/TabContent/ShopContainer").Visible = tabName == "Shop";
            GetNode<Control>("MainContent/RightPanel/TabContent/BenchContainer").Visible = tabName == "Bench";
            GetNode<Control>("MainContent/RightPanel/TabContent/ItemsContainer").Visible = tabName == "Items";
            GetNode<Control>("MainContent/RightPanel/TabContent/UpgradesContainer").Visible = tabName == "Upgrades";

            // 탭 전환시 새로고침
            if (tabName == "Bench") RefreshBenchSlots();
            else if (tabName == "Items") RefreshItems();
            else if (tabName == "Upgrades") RefreshUpgrades();
        }

        private void RefreshItems()
        {
            // TODO: 인벤토리 아이템 표시
        }

        private void RefreshUpgrades()
        {
            // TODO: 런타임 업그레이드 표시
        }
    }
}