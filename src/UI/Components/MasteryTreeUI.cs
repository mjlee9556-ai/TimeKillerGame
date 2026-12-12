using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Meta;
using TimeKiller.Data;

namespace TimeKiller.UI.Components
{
    public partial class MasteryTreeUI : Control
    {
        // UI 참조
        private HBoxContainer _categoryTabs;
        private ScrollContainer _treeScroll;
        private GridContainer _nodeGrid;
        private Panel _nodeDetailPanel;
        private Label _detailName;
        private Label _detailDesc;
        private Label _detailCurrentLevel;
        private Label _detailNextEffect;
        private Label _detailCost;
        private Button _btnUpgrade;
        private Button _btnMax;

        // 상태
        private MasteryCategory _currentCategory = MasteryCategory.Economy;
        private MasteryNodeData _selectedNode = null;
        private Dictionary<string, Button> _nodeButtons = new();

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
        }

        public void Initialize()
        {
            CreateCategoryTabs();
            Refresh();
        }

        private void CacheNodes()
        {
            _categoryTabs = GetNode<HBoxContainer>("CategoryTabs");
            _treeScroll = GetNode<ScrollContainer>("TreeScroll");
            _nodeGrid = GetNode<GridContainer>("TreeScroll/NodeGrid");
            _nodeDetailPanel = GetNode<Panel>("DetailPanel");
            _detailName = GetNode<Label>("DetailPanel/DetailName");
            _detailDesc = GetNode<Label>("DetailPanel/DetailDesc");
            _detailCurrentLevel = GetNode<Label>("DetailPanel/DetailCurrentLevel");
            _detailNextEffect = GetNode<Label>("DetailPanel/DetailNextEffect");
            _detailCost = GetNode<Label>("DetailPanel/DetailCost");
            _btnUpgrade = GetNode<Button>("DetailPanel/BtnUpgrade");
            _btnMax = GetNode<Button>("DetailPanel/BtnMax");
        }

        private void ConnectSignals()
        {
            _btnUpgrade.Pressed += OnUpgradePressed;
            _btnMax.Pressed += OnMaxPressed;
        }

        private void CreateCategoryTabs()
        {
            _categoryTabs.GetChildren().ToList().ForEach(c => c.QueueFree());

            var categories = Enum.GetValues<MasteryCategory>();

            foreach (var category in categories)
            {
                if (category == MasteryCategory.None) continue;

                var btn = new Button();
                btn.Text = GetCategoryName(category);
                btn.CustomMinimumSize = new Vector2(140, 40);
                btn.ToggleMode = true;
                btn.ButtonPressed = (category == _currentCategory);
                btn.Pressed += () => OnCategorySelected(category);
                btn.AddThemeFontSizeOverride("font_size", 16);

                _categoryTabs.AddChild(btn);
            }
        }

        private void OnCategorySelected(MasteryCategory category)
        {
            AudioManager.Instance?.PlayUISound("tab_switch");
            _currentCategory = category;
            Refresh();
        }

        public void Refresh()
        {
            BuildTree();
            UpdateDetailPanel();
        }

        private void BuildTree()
        {
            _nodeGrid.GetChildren().ToList().ForEach(c => c.QueueFree());
            _nodeButtons.Clear();

            var metaManager = MetaManager.Instance;
            var dataManager = DataManager.Instance;

            if (metaManager == null || dataManager == null) return;

            // 현재 카테고리의 마스터리 노드들 가져오기
            var nodes = dataManager.GetMasteryNodes(_currentCategory);

            // 그리드 설정 (5열)
            _nodeGrid.Columns = 5;

            foreach (var node in nodes)
            {
                var btn = CreateNodeButton(node);
                _nodeGrid.AddChild(btn);
                _nodeButtons[node.Id] = btn;
            }

            // 스크롤 위치 초기화
            CallDeferred(nameof(ResetScroll));
        }

        private void ResetScroll()
        {
            _treeScroll.ScrollHorizontal = 0;
            _treeScroll.ScrollVertical = 0;
        }

        private Button CreateNodeButton(MasteryNodeData node)
        {
            var metaManager = MetaManager.Instance;
            int currentLevel = metaManager?.GetMasteryLevel(node.Id) ?? 0;
            bool isUnlocked = currentLevel > 0 || IsNodeUnlocked(node);
            bool canUpgrade = isUnlocked && currentLevel < node.MaxLevel && CanAfford(node, currentLevel + 1);

            var btn = new Button();
            btn.CustomMinimumSize = new Vector2(100, 100);
            btn.Text = "";
            btn.Flat = true;

            // 아이콘
            var icon = new TextureRect();
            icon.CustomMinimumSize = new Vector2(64, 64);
            icon.ExpandMode = TextureRect.ExpandModeEnum.KeepSizeCentered;
            icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;

            if (!string.IsNullOrEmpty(node.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(node.IconPath);
                if (texture != null) icon.Texture = texture;
            }
            btn.AddChild(icon);

            // 레벨 라벨
            var levelLabel = new Label();
            levelLabel.Text = $"Lv.{currentLevel}/{node.MaxLevel}";
            levelLabel.HorizontalAlignment = HorizontalAlignment.Center;
            levelLabel.AddThemeFontSizeOverride("font_size", 12);
            levelLabel.AddThemeColorOverride("font_color", isUnlocked ? Colors.White : Colors.Gray);
            levelLabel.Position = new Vector2(0, 70);
            btn.AddChild(levelLabel);

            // 잠금 오버레이
            if (!isUnlocked)
            {
                var lockIcon = new TextureRect();
                lockIcon.CustomMinimumSize = new Vector2(32, 32);
                lockIcon.Position = new Vector2(34, 34);
                lockIcon.Texture = ResourceLoader.Load<Texture2D>("res://assets/ui/lock.png");
                btn.AddChild(lockIcon);

                var cover = new ColorRect();
                cover.Color = new Color(0, 0, 0, 0.7f);
                cover.CustomMinimumSize = new Vector2(100, 100);
                cover.MouseFilter = Control.MouseFilterEnum.Ignore;
                btn.AddChild(cover);
            }

            // 선택/업그레이드 가능 표시
            if (isUnlocked)
            {
                var border = new StyleBoxFlat();
                border.BorderWidthTop = 3;
                border.BorderWidthBottom = 3;
                border.BorderWidthLeft = 3;
                border.BorderWidthRight = 3;
                border.BorderColor = canUpgrade ? new Color(1f, 0.85f, 0.1f, 1f) :
                                           (currentLevel >= node.MaxLevel ? new Color(0.3f, 1f, 0.5f, 1f) : new Color(0.4f, 0.4f, 0.5f, 1f));
                border.CornerRadiusTopLeft = 8;
                border.CornerRadiusTopRight = 8;
                border.CornerRadiusBottomLeft = 8;
                border.CornerRadiusBottomRight = 8;
                btn.AddThemeStyleboxOverride("normal", border);
            }

            // 툴팁
            btn.TooltipText = $"{node.DisplayName}\n{node.Description}\n현재 레벨: {currentLevel}/{node.MaxLevel}";

            btn.GuiInput += (evt) =>
            {
                if (evt is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                {
                    if (isUnlocked)
                    {
                        SelectNode(node);
                    }
                    else
                    {
                        ShowLockReason(node);
                    }
                }
            };

            return btn;
        }

        private bool IsNodeUnlocked(MasteryNodeData node)
        {
            var metaManager = MetaManager.Instance;
            if (metaManager == null) return false;

            // 선행 노드 체크
            foreach (var prereq in node.Prerequisites)
            {
                int prereqLevel = metaManager.GetMasteryLevel(prereq);
                if (prereqLevel < 1) return false;
            }

            // 티어 체크 (이전 티어 노드 중 하나라도 찍혀 있어야)
            if (node.Tier > 1)
            {
                var dataManager = DataManager.Instance;
                var prevTierNodes = dataManager.GetMasteryNodes(_currentCategory)
                    .Where(n => n.Tier == node.Tier - 1)
                    .ToList();

                bool anyPrevUnlocked = prevTierNodes.Any(n => metaManager.GetMasteryLevel(n.Id) > 0);
                if (!anyPrevUnlocked) return false;
            }

            return true;
        }

        private bool CanAfford(MasteryNodeData node, int nextLevel)
        {
            var metaManager = MetaManager.Instance;
            if (metaManager == null) return false;

            var cost = node.GetCost(nextLevel);
            return metaManager.TotalEssence >= cost.Essence && metaManager.TotalGold >= cost.Gold;
        }

        private void SelectNode(MasteryNodeData node)
        {
            _selectedNode = node;
            UpdateDetailPanel();

            // 버튼 선택 상태 업데이트
            foreach (var kvp in _nodeButtons)
            {
                var btn = kvp.Value;
                if (kvp.Key == node.Id)
                {
                    var border = new StyleBoxFlat();
                    border.BorderWidthTop = 4;
                    border.BorderWidthBottom = 4;
                    border.BorderWidthLeft = 4;
                    border.BorderWidthRight = 4;
                    border.BorderColor = new Color(1f, 1f, 0.2f, 1f);
                    border.CornerRadiusTopLeft = 8;
                    border.CornerRadiusTopRight = 8;
                    border.CornerRadiusBottomLeft = 8;
                    border.CornerRadiusBottomRight = 8;
                    btn.AddThemeStyleboxOverride("normal", border);
                }
            }
        }

        private void UpdateDetailPanel()
        {
            if (_selectedNode == null)
            {
                _nodeDetailPanel.Visible = false;
                return;
            }

            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            int currentLevel = metaManager.GetMasteryLevel(_selectedNode.Id);
            bool isMax = currentLevel >= _selectedNode.MaxLevel;
            bool canUpgrade = !isMax && CanAfford(_selectedNode, currentLevel + 1);

            _nodeDetailPanel.Visible = true;
            _detailName.Text = _selectedNode.DisplayName;
            _detailDesc.Text = _selectedNode.Description;
            _detailCurrentLevel.Text = $"현재 레벨: {currentLevel} / {_selectedNode.MaxLevel}";

            if (isMax)
            {
                _detailNextEffect.Text = "[color=#00ff00]최대 레벨 달성![/color]";
                _detailCost.Text = "";
                _btnUpgrade.Disabled = true;
                _btnMax.Disabled = true;
            }
            else
            {
                var nextEffect = _selectedNode.GetEffectDescription(currentLevel + 1);
                _detailNextEffect.Text = $"다음 효과: {nextEffect}";

                var cost = _selectedNode.GetCost(currentLevel + 1);
                string costText = "";
                if (cost.Essence > 0) costText += $"{cost.Essence:N0} 정수 ";
                if (cost.Gold > 0) costText += $"{cost.Gold:N0} 골드 ";

                bool hasResources = metaManager.TotalEssence >= cost.Essence && metaManager.TotalGold >= cost.Gold;
                _detailCost.Text = hasResources ? $"비용: {costText}" : $"[color=#ff4444]비용: {costText} (부족)[/color]";

                _btnUpgrade.Disabled = !canUpgrade;
                _btnUpgrade.Text = "업그레이드";
                _btnMax.Disabled = !canUpgrade;
                _btnMax.Text = "최대까지";
            }
        }

        private void ShowLockReason(MasteryNodeData node)
        {
            var reasons = new List<string>();

            var metaManager = MetaManager.Instance;
            if (metaManager != null)
            {
                foreach (var prereq in node.Prerequisites)
                {
                    int level = metaManager.GetMasteryLevel(prereq);
                    if (level < 1)
                    {
                        var prereqData = DataManager.Instance?.GetMasteryNode(prereq);
                        reasons.Add($"선행 마스터리 필요: {prereqData?.DisplayName ?? prereq} (Lv.1+)");
                    }
                }

                if (node.Tier > 1)
                {
                    var dataManager = DataManager.Instance;
                    var prevTierNodes = dataManager?.GetMasteryNodes(_currentCategory)
                        .Where(n => n.Tier == node.Tier - 1)
                        .ToList();

                    bool anyPrevUnlocked = prevTierNodes?.Any(n => metaManager.GetMasteryLevel(n.Id) > 0) ?? false;
                    if (!anyPrevUnlocked)
                    {
                        reasons.Add($"이전 티어({node.Tier - 1}) 마스터리 중 하나를 먼저 해금해야 합니다.");
                    }
                }
            }

            string message = string.Join("\n", reasons);
            GameEvents.Instance?.EmitShowTooltip(message);
        }

        private void OnUpgradePressed()
        {
            if (_selectedNode == null) return;

            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            int currentLevel = metaManager.GetMasteryLevel(_selectedNode.Id);
            if (currentLevel >= _selectedNode.MaxLevel) return;

            if (metaManager.UnlockMastery(_selectedNode.Id))
            {
                AudioManager.Instance?.PlayUISound("upgrade_success");
                GameEvents.Instance?.EmitShowToast($"{_selectedNode.DisplayName} Lv.{currentLevel + 1} 달성!");
                Refresh();
            }
            else
            {
                AudioManager.Instance?.PlayUISound("error");
            }
        }

        private void OnMaxPressed()
        {
            if (_selectedNode == null) return;

            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            int currentLevel = metaManager.GetMasteryLevel(_selectedNode.Id);
            int maxPossible = currentLevel;

            // 최대 가능한 레벨 계산
            for (int lvl = currentLevel + 1; lvl <= _selectedNode.MaxLevel; lvl++)
            {
                var cost = _selectedNode.GetCost(lvl);
                if (metaManager.TotalEssence >= cost.Essence && metaManager.TotalGold >= cost.Gold)
                {
                    maxPossible = lvl;
                    // 시뮬레이션으로 자원 차감
                    metaManager.TotalEssence -= cost.Essence;
                    metaManager.TotalGold -= cost.Gold;
                }
                else break;
            }

            int levelsGained = maxPossible - currentLevel;
            if (levelsGained > 0)
            {
                for (int i = 0; i < levelsGained; i++)
                {
                    metaManager.UnlockMastery(_selectedNode.Id);
                }
                AudioManager.Instance?.PlayUISound("upgrade_success");
                GameEvents.Instance?.EmitShowToast($"{_selectedNode.DisplayName} {levelsGained}레벨 업그레이드!");
                Refresh();
            }
            else
            {
                AudioManager.Instance?.PlayUISound("error");
                GameEvents.Instance?.EmitShowTooltip("자원이 부족합니다.");
            }
        }

        private string GetCategoryName(MasteryCategory category)
        {
            return category switch
            {
                MasteryCategory.Economy => "경제",
                MasteryCategory.Combat => "전투",
                MasteryCategory.Magic => "마법",
                MasteryCategory.Utility => "편의",
                MasteryCategory.Synergy => "시너지",
                _ => "기타"
            };
        }
    }
}