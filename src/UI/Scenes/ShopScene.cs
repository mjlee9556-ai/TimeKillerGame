using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Data;
using TimeKiller.Gameplay;

namespace TimeKiller.UI.Scenes
{
    /// <summary>
    /// 상점 씬 - 유닛 구매, 아이템 구매, 리롤, 잠금 기능
    /// </summary>
    public partial class ShopScene : Control
    {
        // UI 노드 참조
        private HBoxContainer _shopTabs;
        private ScrollContainer _unitShopScroll;
        private GridContainer _unitShopGrid;
        private ScrollContainer _itemShopScroll;
        private GridContainer _itemShopGrid;
        private Label _goldLabel;
        private Button _btnReroll;
        private Label _rerollCostLabel;
        private Button _btnLock;
        private Label _lockCostLabel;
        private Button _btnClose;

        // 상태
        private ShopType _currentTab = ShopType.Unit;
        private List<ShopUnitSlot> _unitSlots = new();
        private List<ShopItemSlot> _itemSlots = new();
        private const int SHOP_SLOTS = 5;
        private int _rerollCost = 2;
        private int _lockCost = 1;

        public enum ShopType
        {
            Unit,
            Item
        }

        public override void _Ready()
        {
            // 노드 캐싱
            _shopTabs = GetNode<HBoxContainer>("TopBar/ShopTabs");
            _unitShopScroll = GetNode<ScrollContainer>("ShopContainer/UnitShopScroll");
            _unitShopGrid = GetNode<GridContainer>("ShopContainer/UnitShopScroll/UnitShopGrid");
            _itemShopScroll = GetNode<ScrollContainer>("ShopContainer/ItemShopScroll");
            _itemShopGrid = GetNode<GridContainer>("ShopContainer/ItemShopScroll/ItemShopGrid");
            _goldLabel = GetNode<Label>("TopBar/GoldContainer/GoldLabel");
            _btnReroll = GetNode<Button>("BottomBar/BtnReroll");
            _rerollCostLabel = GetNode<Label>("BottomBar/BtnReroll/RerollCostLabel");
            _btnLock = GetNode<Button>("BottomBar/BtnLock");
            _lockCostLabel = GetNode<Label>("BottomBar/BtnLock/LockCostLabel");
            _btnClose = GetNode<Button>("BottomBar/BtnClose");

            // 시그널 연결
            _btnReroll.Pressed += OnRerollPressed;
            _btnLock.Pressed += OnLockPressed;
            _btnClose.Pressed += OnClosePressed;

            // 탭 버튼 설정
            SetupTabs();

            // 상점 초기화
            RefreshShop();
            UpdateGoldDisplay();

            // 이벤트 구독
            GameEvents.Instance.OnGoldChanged += UpdateGoldDisplay;
        }

        public override void _ExitTree()
        {
            _btnReroll.Pressed -= OnRerollPressed;
            _btnLock.Pressed -= OnLockPressed;
            _btnClose.Pressed -= OnClosePressed;
            GameEvents.Instance.OnGoldChanged -= UpdateGoldDisplay;
        }

        private void SetupTabs()
        {
            var unitTab = _shopTabs.GetChild<Button>(0);
            var itemTab = _shopTabs.GetChild<Button>(1);

            unitTab.Pressed += () => SwitchTab(ShopType.Unit);
            itemTab.Pressed += () => SwitchTab(ShopType.Item);

            unitTab.Text = "유닛 상점";
            itemTab.Text = "아이템 상점";
        }

        private void SwitchTab(ShopType tab)
        {
            _currentTab = tab;

            // 탭 버튼 상태 업데이트
            var unitTab = _shopTabs.GetChild<Button>(0);
            var itemTab = _shopTabs.GetChild<Button>(1);

            unitTab.ButtonPressed = tab == ShopType.Unit;
            itemTab.ButtonPressed = tab == ShopType.Item;

            // 컨테이너 표시 전환
            _unitShopScroll.Visible = tab == ShopType.Unit;
            _itemShopScroll.Visible = tab == ShopType.Item;

            AudioManager.Instance?.PlayUISound("tab_switch");
        }

        /// <summary>
        /// 상점 새로고침 (새 유닛/아이템 생성)
        /// </summary>
        public void RefreshShop()
        {
            if (_currentTab == ShopType.Unit)
            {
                RefreshUnitShop();
            }
            else
            {
                RefreshItemShop();
            }

            UpdateRerollCost();
            UpdateLockCost();
        }

        private void RefreshUnitShop()
        {
            _unitShopGrid.ClearChildren();
            _unitSlots.Clear();

            var runManager = RunManager.Instance;
            if (runManager == null) return;

            var availableUnits = DataManager.Instance.GetAllUnits()
                .Where(u => MetaManager.Instance?.IsUnitUnlocked(u.Id) ?? true)
                .ToList();

            // 플레이어 레벨에 따른 희귀도 가중치
            int playerLevel = runManager.PlayerLevel;

            for (int i = 0; i < SHOP_SLOTS; i++)
            {
                var slotScene = ResourceLoader.Load<PackedScene>("res://src/UI/Components/ShopUnitSlot.tscn");
                if (slotScene == null) continue;

                var slot = slotScene.Instantiate<ShopUnitSlot>();
                slot.Name = $"ShopUnitSlot_{i}";

                // 랜덤 유닛 선택 (레벨 기반 확률)
                var unitData = SelectRandomUnit(availableUnits, playerLevel);
                if (unitData != null)
                {
                    int cost = CalculateUnitCost(unitData, runManager);
                    slot.Setup(unitData, cost, i);
                    slot.OnBuyRequested += () => OnBuyUnit(slot);
                    slot.OnLockToggled += (locked) => OnUnitLockToggled(slot, locked);
                }

                _unitShopGrid.AddChild(slot);
                _unitSlots.Add(slot);
            }
        }

        private void RefreshItemShop()
        {
            _itemShopGrid.ClearChildren();
            _itemSlots.Clear();

            var allItems = DataManager.Instance.GetAllItems().ToList();

            for (int i = 0; i < SHOP_SLOTS; i++)
            {
                var slotScene = ResourceLoader.Load<PackedScene>("res://src/UI/Components/ShopItemSlot.tscn");
                if (slotScene == null) continue;

                var slot = slotScene.Instantiate<ShopItemSlot>();
                slot.Name = $"ShopItemSlot_{i}";

                var itemData = allItems[GD.Randi() % allItems.Count];
                int cost = CalculateItemCost(itemData);
                slot.Setup(itemData, cost, i);
                slot.OnBuyRequested += () => OnBuyItem(slot);
                slot.OnLockToggled += (locked) => OnItemLockToggled(slot, locked);

                _itemShopGrid.AddChild(slot);
                _itemSlots.Add(slot);
            }
        }

        private UnitData SelectRandomUnit(List<UnitData> units, int playerLevel)
        {
            if (units.Count == 0) return null;

            // 레벨 기반 희귀도 확률
            float[] rarityWeights = GetRarityWeights(playerLevel);

            var weightedUnits = new List<(UnitData, float)>();
            foreach (var unit in units)
            {
                int rarityIndex = (int)unit.Rarity;
                if (rarityIndex < rarityWeights.Length)
                {
                    weightedUnits.Add((unit, rarityWeights[rarityIndex]));
                }
            }

            // 가중 랜덤 선택
            float totalWeight = weightedUnits.Sum(w => w.Item2);
            float roll = (float)GD.RandRange(0, totalWeight);
            float accum = 0;

            foreach (var (unit, weight) in weightedUnits)
            {
                accum += weight;
                if (roll <= accum) return unit;
            }

            return weightedUnits[^1].Item1;
        }

        private float[] GetRarityWeights(int playerLevel)
        {
            // 레벨이 오를수록 높은 희귀도 확률 증가
            float levelFactor = Math.Min(playerLevel * 0.02f, 0.3f);

            return new float[]
            {
                0.50f - levelFactor * 2,  // Common
                0.25f - levelFactor,      // Uncommon
                0.15f,                    // Rare
                0.07f + levelFactor,      // Epic
                0.025f + levelFactor,     // Legendary
                0.005f + levelFactor * 0.5f // Mythic
            };
        }

        private int CalculateUnitCost(UnitData unitData, RunManager runManager)
        {
            int baseCost = unitData.BaseCost;
            int levelMult = runManager.PlayerLevel * 2;

            // 희귀도 배수
            float rarityMult = unitData.Rarity switch
            {
                Rarity.Common => 1.0f,
                Rarity.Uncommon => 1.5f,
                Rarity.Rare => 2.5f,
                Rarity.Epic => 4.0f,
                Rarity.Legendary => 7.0f,
                Rarity.Mythic => 12.0f,
                _ => 1.0f
            };

            // 골드 할인 마스터리 적용
            float discount = MetaManager.Instance?.GetTotalBonus("shop_discount", 0) ?? 0;
            rarityMult *= (1f - discount);

            return Mathf.RoundToInt((baseCost + levelMult) * rarityMult);
        }

        private int CalculateItemCost(ItemData itemData)
        {
            int baseCost = itemData.BasePrice;

            float rarityMult = itemData.Rarity switch
            {
                Rarity.Common => 1.0f,
                Rarity.Uncommon => 1.5f,
                Rarity.Rare => 2.5f,
                Rarity.Epic => 4.0f,
                Rarity.Legendary => 7.0f,
                Rarity.Mythic => 12.0f,
                _ => 1.0f
            };

            float discount = MetaManager.Instance?.GetTotalBonus("shop_discount", 0) ?? 0;
            rarityMult *= (1f - discount);

            return Mathf.RoundToInt(baseCost * rarityMult);
        }

        private void OnBuyUnit(ShopUnitSlot slot)
        {
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            if (runManager.Gold >= slot.Cost)
            {
                runManager.SpendGold(slot.Cost);

                // 유닛 인스턴스 생성 및 벤치에 추가
                var unitInstance = new UnitInstance
                {
                    Data = slot.UnitData,
                    InstanceId = Guid.NewGuid().ToString(),
                    Level = 1,
                    CurrentHP = slot.UnitData.BaseHP,
                    Position = -1 // 벤치
                };

                runManager.AddUnitToBench(unitInstance);

                // 슬롯 비우기 (잠금되지 않은 경우)
                if (!slot.IsLocked)
                {
                    slot.Clear();
                }

                GameEvents.Instance?.EmitPlaySFX("unit_buy");
                AudioManager.Instance?.PlayUISound("purchase");

                // 구매 후 상점 새로고침 (일부 슬롯만)
                // RefreshShop(); // 전체 새로고침 대신 개별 처리 권장
            }
            else
            {
                GameEvents.Instance?.EmitShowTooltip("not_enough_gold");
                AudioManager.Instance?.PlayUISound("error");
            }
        }

        private void OnBuyItem(ShopItemSlot slot)
        {
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            if (runManager.Gold >= slot.Cost)
            {
                runManager.SpendGold(slot.Cost);

                // 인벤토리에 아이템 추가
                var itemInstance = new ItemInstance
                {
                    Data = slot.ItemData,
                    InstanceId = Guid.NewGuid().ToString(),
                    StackCount = 1
                };

                runManager.AddItemToInventory(itemInstance);

                if (!slot.IsLocked)
                {
                    slot.Clear();
                }

                GameEvents.Instance?.EmitPlaySFX("item_buy");
                AudioManager.Instance?.PlayUISound("purchase");
            }
            else
            {
                GameEvents.Instance?.EmitShowTooltip("not_enough_gold");
                AudioManager.Instance?.PlayUISound("error");
            }
        }

        private void OnUnitLockToggled(ShopUnitSlot slot, bool locked)
        {
            if (locked)
            {
                var runManager = RunManager.Instance;
                if (runManager != null && runManager.Gold >= _lockCost)
                {
                    runManager.SpendGold(_lockCost);
                    slot.SetLocked(true);
                    GameEvents.Instance?.EmitPlaySFX("lock");
                }
                else
                {
                    slot.SetLocked(false); // 강제 해제
                    GameEvents.Instance?.EmitShowTooltip("not_enough_gold_for_lock");
                }
            }
            else
            {
                slot.SetLocked(false);
            }
        }

        private void OnItemLockToggled(ShopItemSlot slot, bool locked)
        {
            if (locked)
            {
                var runManager = RunManager.Instance;
                if (runManager != null && runManager.Gold >= _lockCost)
                {
                    runManager.SpendGold(_lockCost);
                    slot.SetLocked(true);
                    GameEvents.Instance?.EmitPlaySFX("lock");
                }
                else
                {
                    slot.SetLocked(false);
                    GameEvents.Instance?.EmitShowTooltip("not_enough_gold_for_lock");
                }
            }
            else
            {
                slot.SetLocked(false);
            }
        }

        private void OnRerollPressed()
        {
            var runManager = RunManager.Instance;
            if (runManager == null) return;

            if (runManager.Gold >= _rerollCost)
            {
                runManager.SpendGold(_rerollCost);
                runManager.ShopRefreshCount++;
                RefreshShop();
                GameEvents.Instance?.EmitPlaySFX("reroll");
            }
            else
            {
                GameEvents.Instance?.EmitShowTooltip("not_enough_gold");
                AudioManager.Instance?.PlayUISound("error");
            }
        }

        private void OnLockPressed()
        {
            // 전체 잠금/해제 토글 (구현 생략)
        }

        private void OnClosePressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            SceneManager.Instance.ChangeScene(SceneManager.SCENE_RUN_PREP);
        }

        private void UpdateGoldDisplay(int newGold = -1)
        {
            var runManager = RunManager.Instance;
            if (runManager != null)
            {
                _goldLabel.Text = runManager.Gold.ToString("N0");
            }
        }

        private void UpdateRerollCost()
        {
            var runManager = RunManager.Instance;
            if (runManager != null)
            {
                _rerollCost = GameConfig.BASE_REROLL_COST + runManager.ShopRefreshCount;
                _rerollCostLabel.Text = _rerollCost.ToString();
            }
        }

        private void UpdateLockCost()
        {
            _lockCostLabel.Text = _lockCost.ToString();
        }
    }
}