using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Meta;
using TimeKiller.Data;

namespace TimeKiller.UI.Scenes
{
    public partial class MetaProgression : Control
    {
        // 탭 컨테이너
        private TabContainer _tabContainer;

        // 마스터리 트리 탭
        private Control _masteryTab;
        private MasteryTreeUI _masteryTreeUI;

        // 건물 탭
        private Control _buildingTab;
        private BuildingUI _buildingUI;

        // 프레스티지 탭
        private Control _prestigeTab;
        private PrestigeUI _prestigeUI;

        // 시즌 패스 탭
        private Control _seasonTab;
        private SeasonPassUI _seasonPassUI;

        // 공통 UI
        private Label _goldLabel;
        private Label _essenceLabel;
        private Label _prestigePointLabel;
        private Button _btnClose;

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
            InitializeTabs();
            RefreshResources();
        }

        public override void _ExitTree()
        {
            UnsubscribeFromEvents();
        }

        private void CacheNodes()
        {
            _tabContainer = GetNode<TabContainer>("TabContainer");

            _masteryTab = GetNode<Control>("TabContainer/MasteryTab");
            _buildingTab = GetNode<Control>("TabContainer/BuildingTab");
            _prestigeTab = GetNode<Control>("TabContainer/PrestigeTab");
            _seasonTab = GetNode<Control>("TabContainer/SeasonTab");

            _goldLabel = GetNode<Label>("TopBar/GoldLabel");
            _essenceLabel = GetNode<Label>("TopBar/EssenceLabel");
            _prestigePointLabel = GetNode<Label>("TopBar/PrestigePointLabel");

            _btnClose = GetNode<Button>("TopBar/BtnClose");
        }

        private void ConnectSignals()
        {
            _btnClose.Pressed += OnClosePressed;
            _tabContainer.TabChanged += OnTabChanged;

            var metaManager = MetaManager.Instance;
            if (metaManager != null)
            {
                metaManager.OnResourcesChanged += RefreshResources;
                metaManager.OnMasteryUnlocked += OnMasteryUnlocked;
                metaManager.OnBuildingUpgraded += OnBuildingUpgraded;
                metaManager.OnPrestigeCompleted += OnPrestigeCompleted;
            }

            var seasonManager = SeasonPassManager.Instance;
            if (seasonManager != null)
            {
                seasonManager.OnSeasonLevelUp += OnSeasonLevelUp;
                seasonManager.OnRewardClaimed += OnSeasonRewardClaimed;
            }
        }

        private void UnsubscribeFromEvents()
        {
            var metaManager = MetaManager.Instance;
            if (metaManager != null)
            {
                metaManager.OnResourcesChanged -= RefreshResources;
                metaManager.OnMasteryUnlocked -= OnMasteryUnlocked;
                metaManager.OnBuildingUpgraded -= OnBuildingUpgraded;
                metaManager.OnPrestigeCompleted -= OnPrestigeCompleted;
            }

            var seasonManager = SeasonPassManager.Instance;
            if (seasonManager != null)
            {
                seasonManager.OnSeasonLevelUp -= OnSeasonLevelUp;
                seasonManager.OnRewardClaimed -= OnSeasonRewardClaimed;
            }
        }

        private void InitializeTabs()
        {
            // 마스터리 트리 UI 초기화
            _masteryTreeUI = _masteryTab.GetNodeOrNull<MasteryTreeUI>("MasteryTreeUI");
            if (_masteryTreeUI == null)
            {
                var scene = ResourceLoader.Load<PackedScene>("res://src/UI/Components/MasteryTreeUI.tscn");
                _masteryTreeUI = scene.Instantiate<MasteryTreeUI>();
                _masteryTreeUI.Name = "MasteryTreeUI";
                _masteryTab.AddChild(_masteryTreeUI);
            }
            _masteryTreeUI.Initialize();

            // 건물 UI 초기화
            _buildingUI = _buildingTab.GetNodeOrNull<BuildingUI>("BuildingUI");
            if (_buildingUI == null)
            {
                var scene = ResourceLoader.Load<PackedScene>("res://src/UI/Components/BuildingUI.tscn");
                _buildingUI = scene.Instantiate<BuildingUI>();
                _buildingUI.Name = "BuildingUI";
                _buildingTab.AddChild(_buildingUI);
            }
            _buildingUI.Initialize();

            // 프레스티지 UI 초기화
            _prestigeUI = _prestigeTab.GetNodeOrNull<PrestigeUI>("PrestigeUI");
            if (_prestigeUI == null)
            {
                var scene = ResourceLoader.Load<PackedScene>("res://src/UI/Components/PrestigeUI.tscn");
                _prestigeUI = scene.Instantiate<PrestigeUI>();
                _prestigeUI.Name = "PrestigeUI";
                _prestigeTab.AddChild(_prestigeUI);
            }
            _prestigeUI.Initialize();

            // 시즌 패스 UI 초기화
            _seasonPassUI = _seasonTab.GetNodeOrNull<SeasonPassUI>("SeasonPassUI");
            if (_seasonPassUI == null)
            {
                var scene = ResourceLoader.Load<PackedScene>("res://src/UI/Components/SeasonPassUI.tscn");
                _seasonPassUI = scene.Instantiate<SeasonPassUI>();
                _seasonPassUI.Name = "SeasonPassUI";
                _seasonTab.AddChild(_seasonPassUI);
            }
            _seasonPassUI.Initialize();
        }

        private void OnTabChanged(long tabIndex)
        {
            AudioManager.Instance?.PlayUISound("tab_switch");

            // 탭별 새로고침
            switch (tabIndex)
            {
                case 0: // 마스터리
                    _masteryTreeUI?.Refresh();
                    break;
                case 1: // 건물
                    _buildingUI?.Refresh();
                    break;
                case 2: // 프레스티지
                    _prestigeUI?.Refresh();
                    break;
                case 3: // 시즌
                    _seasonPassUI?.Refresh();
                    break;
            }
        }

        private void RefreshResources()
        {
            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            _goldLabel.Text = metaManager.TotalGold.ToString("N0");
            _essenceLabel.Text = metaManager.TotalEssence.ToString("N0");
            _prestigePointLabel.Text = metaManager.PrestigePoints.ToString("N0");
        }

        private void OnClosePressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            SceneManager.Instance?.ChangeScene(SceneManager.SCENE_MAIN_MENU);
        }

        private void OnMasteryUnlocked(string masteryId, int level)
        {
            _masteryTreeUI?.Refresh();
            GameEvents.Instance?.EmitShowToast($"마스터리 해금: {masteryId} Lv.{level}");
        }

        private void OnBuildingUpgraded(string buildingId, int level)
        {
            _buildingUI?.Refresh();
            RefreshResources();
        }

        private void OnPrestigeCompleted(int newPrestigeLevel)
        {
            _prestigeUI?.Refresh();
            RefreshResources();
            _masteryTreeUI?.Refresh();
            _buildingUI?.Refresh();

            GameEvents.Instance?.EmitShowToast($"프레스티지 {newPrestigeLevel} 달성! 모든 진행도 초기화되고 보너스 획득!");
        }

        private void OnSeasonLevelUp(int newLevel)
        {
            _seasonPassUI?.Refresh();
            GameEvents.Instance?.EmitShowToast($"시즌 레벨 {newLevel} 달성!");
        }

        private void OnSeasonRewardClaimed(string rewardId, bool isPremium)
        {
            _seasonPassUI?.Refresh();
        }
    }
}