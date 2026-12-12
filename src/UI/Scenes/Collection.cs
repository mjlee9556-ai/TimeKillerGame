using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Gameplay;
using TimeKiller.Data;

namespace TimeKiller.UI.Scenes
{
    public partial class Collection : Control
    {
        // UI 참조
        private TabContainer _tabContainer;
        private Label _completionLabel;
        private Button _btnClose;

        private UnitCollectionUI _unitCollectionUI;
        private ItemCollectionUI _itemCollectionUI;
        private SkillCollectionUI _skillCollectionUI;
        private CosmeticCollectionUI _cosmeticCollectionUI;

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
            InitializeTabs();
            UpdateCompletionRate();
        }

        public override void _ExitTree()
        {
            UnsubscribeFromEvents();
        }

        private void CacheNodes()
        {
            _tabContainer = GetNode<TabContainer>("TopBar/TabContainer");
            _completionLabel = GetNode<Label>("BottomBar/CompletionLabel");
            _btnClose = GetNode<Button>("BottomBar/BtnClose");
        }

        private void ConnectSignals()
        {
            _btnClose.Pressed += OnClosePressed;
            _tabContainer.TabChanged += OnTabChanged;

            var metaManager = MetaManager.Instance;
            if (metaManager != null)
            {
                metaManager.OnCollectionUpdated += OnCollectionUpdated;
            }
        }

        private void UnsubscribeFromEvents()
        {
            var metaManager = MetaManager.Instance;
            if (metaManager != null)
            {
                metaManager.OnCollectionUpdated -= OnCollectionUpdated;
            }
        }

        private void InitializeTabs()
        {
            // 유닛 도감
            var unitContainer = GetNode<SubViewportContainer>("ContentArea/UnitCollection");
            var unitViewport = unitContainer.GetNode<SubViewport>("UnitCollectionView");
            _unitCollectionUI = unitViewport.GetNodeOrNull<UnitCollectionUI>("UnitCollectionUI");
            if (_unitCollectionUI == null)
            {
                var scene = ResourceLoader.Load<PackedScene>("res://src/UI/Components/UnitCollectionUI.tscn");
                _unitCollectionUI = scene.Instantiate<UnitCollectionUI>();
                _unitCollectionUI.Name = "UnitCollectionUI";
                unitViewport.AddChild(_unitCollectionUI);
            }
            _unitCollectionUI.Initialize();

            // 아이템 도감
            var itemContainer = GetNode<SubViewportContainer>("ContentArea/ItemCollection");
            var itemViewport = itemContainer.GetNode<SubViewport>("ItemCollectionView");
            _itemCollectionUI = itemViewport.GetNodeOrNull<ItemCollectionUI>("ItemCollectionUI");
            if (_itemCollectionUI == null)
            {
                var scene = ResourceLoader.Load<PackedScene>("res://src/UI/Components/ItemCollectionUI.tscn");
                _itemCollectionUI = scene.Instantiate<ItemCollectionUI>();
                _itemCollectionUI.Name = "ItemCollectionUI";
                itemViewport.AddChild(_itemCollectionUI);
            }
            _itemCollectionUI.Initialize();

            // 스킬 도감
            var skillContainer = GetNode<SubViewportContainer>("ContentArea/SkillCollection");
            var skillViewport = skillContainer.GetNode<SubViewport>("SkillCollectionView");
            _skillCollectionUI = skillViewport.GetNodeOrNull<SkillCollectionUI>("SkillCollectionUI");
            if (_skillCollectionUI == null)
            {
                var scene = ResourceLoader.Load<PackedScene>("res://src/UI/Components/SkillCollectionUI.tscn");
                _skillCollectionUI = scene.Instantiate<SkillCollectionUI>();
                _skillCollectionUI.Name = "SkillCollectionUI";
                skillViewport.AddChild(_skillCollectionUI);
            }
            _skillCollectionUI.Initialize();

            // 꾸미기 도감
            var cosmeticContainer = GetNode<SubViewportContainer>("ContentArea/CosmeticCollection");
            var cosmeticViewport = cosmeticContainer.GetNode<SubViewport>("CosmeticCollectionView");
            _cosmeticCollectionUI = cosmeticViewport.GetNodeOrNull<CosmeticCollectionUI>("CosmeticCollectionUI");
            if (_cosmeticCollectionUI == null)
            {
                var scene = ResourceLoader.Load<PackedScene>("res://src/UI/Components/CosmeticCollectionUI.tscn");
                _cosmeticCollectionUI = scene.Instantiate<CosmeticCollectionUI>();
                _cosmeticCollectionUI.Name = "CosmeticCollectionUI";
                cosmeticViewport.AddChild(_cosmeticCollectionUI);
            }
            _cosmeticCollectionUI.Initialize();
        }

        private void OnTabChanged(long tabIndex)
        {
            AudioManager.Instance?.PlayUISound("tab_switch");

            // 탭에 따라 콘텐츠 영역 보이기/숨기기
            var unitContainer = GetNode<SubViewportContainer>("ContentArea/UnitCollection");
            var itemContainer = GetNode<SubViewportContainer>("ContentArea/ItemCollection");
            var skillContainer = GetNode<SubViewportContainer>("ContentArea/SkillCollection");
            var cosmeticContainer = GetNode<SubViewportContainer>("ContentArea/CosmeticCollection");

            unitContainer.Visible = tabIndex == 0;
            itemContainer.Visible = tabIndex == 1;
            skillContainer.Visible = tabIndex == 2;
            cosmeticContainer.Visible = tabIndex == 3;

            // 현재 탭 새로고침
            switch (tabIndex)
            {
                case 0: _unitCollectionUI?.Refresh(); break;
                case 1: _itemCollectionUI?.Refresh(); break;
                case 2: _skillCollectionUI?.Refresh(); break;
                case 3: _cosmeticCollectionUI?.Refresh(); break;
            }

            UpdateCompletionRate();
        }

        private void OnCollectionUpdated()
        {
            // 현재 탭 새로고침
            switch (_tabContainer.CurrentTab)
            {
                case 0: _unitCollectionUI?.Refresh(); break;
                case 1: _itemCollectionUI?.Refresh(); break;
                case 2: _skillCollectionUI?.Refresh(); break;
                case 3: _cosmeticCollectionUI?.Refresh(); break;
            }
            UpdateCompletionRate();
        }

        private void UpdateCompletionRate()
        {
            var metaManager = MetaManager.Instance;
            var dataManager = DataManager.Instance;

            if (metaManager == null || dataManager == null) return;

            int totalUnits = dataManager.GetAllUnits().Count(u => u.ClassType != UnitClass.None);
            int ownedUnits = metaManager.GetOwnedUnitCount();

            int totalItems = dataManager.GetAllItems().Count();
            int ownedItems = metaManager.GetOwnedItemCount();

            int totalSkills = dataManager.GetAllSkills().Count();
            int ownedSkills = metaManager.GetOwnedSkillCount();

            int totalCosmetics = dataManager.GetAllCosmetics().Count();
            int ownedCosmetics = metaManager.GetOwnedCosmeticCount();

            int total = totalUnits + totalItems + totalSkills + totalCosmetics;
            int owned = ownedUnits + ownedItems + ownedSkills + ownedCosmetics;

            float percentage = total > 0 ? (float)owned / total * 100f : 0f;

            _completionLabel.Text = $"수집률: {percentage:F1}% ({owned}/{total})";
        }

        private void OnClosePressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            SceneManager.Instance?.ChangeScene(SceneManager.SCENE_MAIN_MENU);
        }
    }
}