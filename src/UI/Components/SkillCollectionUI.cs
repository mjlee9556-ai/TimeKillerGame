using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Gameplay;
using TimeKiller.Data;

namespace TimeKiller.UI.Components
{
    public partial class SkillCollectionUI : Control
    {
        // UI 참조
        private HBoxContainer _filterTabs;
        private LineEdit _searchBox;
        private ScrollContainer _gridScroll;
        private GridContainer _skillGrid;
        private Panel _detailPanel;
        private TextureRect _detailIcon;
        private Label _detailName;
        private Label _detailType;
        private Label _detailRarity;
        private Label _detailDescription;
        private Label _detailScaling;
        private Label _ownedLevelLabel;
        private Button _btnUpgrade;

        // 상태
        private SkillType _currentTypeFilter = SkillType.None;
        private string _searchText = "";
        private SkillData _selectedSkill = null;
        private bool _showOnlyOwned = false;

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
        }

        public void Initialize()
        {
            CreateFilterTabs();
            Refresh();
        }

        private void CacheNodes()
        {
            _filterTabs = GetNode<HBoxContainer>("FilterTabs");
            _searchBox = GetNode<LineEdit>("SearchBox");
            _gridScroll = GetNode<ScrollContainer>("GridScroll");
            _skillGrid = GetNode<GridContainer>("GridScroll/SkillGrid");
            _detailPanel = GetNode<Panel>("DetailPanel");
            _detailIcon = GetNode<TextureRect>("DetailPanel/DetailIcon");
            _detailName = GetNode<Label>("DetailPanel/DetailName");
            _detailType = GetNode<Label>("DetailPanel/DetailType");
            _detailRarity = GetNode<Label>("DetailPanel/DetailRarity");
            _detailDescription = GetNode<Label>("DetailPanel/DetailDescription");
            _detailScaling = GetNode<Label>("DetailPanel/DetailScaling");
            _ownedLevelLabel = GetNode<Label>("DetailPanel/OwnedLevelLabel");
            _btnUpgrade = GetNode<Button>("DetailPanel/BtnUpgrade");
        }

        private void ConnectSignals()
        {
            _searchBox.TextChanged += OnSearchTextChanged;
            _btnUpgrade.Pressed += OnUpgradePressed;
        }

        private void CreateFilterTabs()
        {
            _filterTabs.GetChildren().ToList().ForEach(c => c.QueueFree());

            var allBtn = CreateFilterButton("전체", SkillType.None, true);
            _filterTabs.AddChild(allBtn);

            var types = Enum.GetValues<SkillType>().Where(t => t != SkillType.None).ToArray();
            foreach (var type in types)
            {
                var btn = CreateFilterButton(GetTypeName(type), type, false);
                _filterTabs.AddChild(btn);
            }

            var ownedBtn = new Button();
            ownedBtn.Text = "습득만";
            ownedBtn.ToggleMode = true;
            ownedBtn.CustomMinimumSize = new Vector2(80, 35);
            ownedBtn.Toggled += (pressed) => { _showOnlyOwned = pressed; Refresh(); };
            _filterTabs.AddChild(ownedBtn);
        }

        private Button CreateFilterButton(string text, SkillType type, bool isAll)
        {
            var btn = new Button();
            btn.Text = text;
            btn.ToggleMode = true;
            btn.ButtonPressed = isAll;
            btn.CustomMinimumSize = new Vector2(100, 35);
            btn.AddThemeFontSizeOverride("font_size", 14);

            btn.Pressed += () =>
            {
                _currentTypeFilter = type;
                Refresh();
            };

            return btn;
        }

        public void Refresh()
        {
            BuildSkillGrid();
            UpdateDetailPanel();
        }

        private void BuildSkillGrid()
        {
            _skillGrid.GetChildren().ToList().ForEach(c => c.QueueFree());
            _skillGrid.Columns = 5;

            var dataManager = DataManager.Instance;
            var metaManager = MetaManager.Instance;
            var runManager = RunManager.Instance;

            if (dataManager == null || metaManager == null) return;

            var allSkills = dataManager.GetAllSkills()
                .OrderBy(s => s.Type)
                .ThenBy(s => s.DisplayName)
                .ToList();

            var filteredSkills = allSkills.Where(s =>
            {
                bool typeMatch = _currentTypeFilter == SkillType.None || s.Type == _currentTypeFilter;
                bool searchMatch = string.IsNullOrEmpty(_searchText) ||
                    s.DisplayName.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
                    s.Description.Contains(_searchText, StringComparison.OrdinalIgnoreCase);
                bool ownedMatch = !_showOnlyOwned || metaManager.IsSkillOwned(s.Id) ||
                    (runManager != null && runManager.HasSkill(s.Id));

                return typeMatch && searchMatch && ownedMatch;
            }).ToList();

            foreach (var skill in filteredSkills)
            {
                var btn = CreateSkillGridItem(skill);
                _skillGrid.AddChild(btn);
            }
        }

        private Control CreateSkillGridItem(SkillData skill)
        {
            var metaManager = MetaManager.Instance;
            var runManager = RunManager.Instance;

            bool isOwned = metaManager?.IsSkillOwned(skill.Id) ?? false;
            int ownedLevel = metaManager?.GetSkillLevel(skill.Id) ?? 0;
            int runLevel = runManager?.GetSkillLevel(skill.Id) ?? 0;
            int currentLevel = Math.Max(ownedLevel, runLevel);

            var btn = new Button();
            btn.CustomMinimumSize = new Vector2(120, 140);
            btn.Flat = true;
            btn.TooltipText = $"{skill.DisplayName}\n{skill.Description}";

            var vbox = new VBoxContainer();
            vbox.ThemeOverrideConstants = new Godot.Collections.Dictionary { { "v_separation", 3 } };
            vbox.Alignment = BoxContainer.AlignmentMode.Center;
            btn.AddChild(vbox);

            // 아이콘
            var icon = new TextureRect();
            icon.CustomMinimumSize = new Vector2(64, 64);
            icon.ExpandMode = TextureRect.ExpandModeEnum.KeepSizeCentered;
            icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            if (!string.IsNullOrEmpty(skill.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(skill.IconPath);
                if (texture != null) icon.Texture = texture;
            }
            vbox.AddChild(icon);

            // 타입 표시
            var typeLabel = new Label();
            typeLabel.Text = GetTypeName(skill.Type);
            typeLabel.AddThemeFontSizeOverride("font_size", 10);
            typeLabel.AddThemeColorOverride("font_color", GetTypeColor(skill.Type));
            typeLabel.HorizontalAlignment = HorizontalAlignment.Center;
            vbox.AddChild(typeLabel);

            // 이름
            var nameLabel = new Label();
            nameLabel.Text = skill.DisplayName;
            nameLabel.AddThemeFontSizeOverride("font_size", 12);
            nameLabel.AddThemeColorOverride("font_color", currentLevel > 0 ? Colors.White : Colors.Gray);
            nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
            nameLabel.AutowrapMode = TextServer.AutowrapMode.Word;
            nameLabel.CustomMinimumSize = new Vector2(110, 30);
            vbox.AddChild(nameLabel);

            // 레벨
            var levelLabel = new Label();
            if (currentLevel > 0)
            {
                levelLabel.Text = $"Lv.{currentLevel} / {skill.MaxLevel}";
                levelLabel.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.1f, 1f));
            }
            else
            {
                levelLabel.Text = "미습득";
                levelLabel.AddThemeColorOverride("font_color", Colors.Gray);
            }
            levelLabel.AddThemeFontSizeOverride("font_size", 11);
            levelLabel.HorizontalAlignment = HorizontalAlignment.Center;
            vbox.AddChild(levelLabel);

            // 스타일
            var style = new StyleBoxFlat();
            style.CornerRadiusTopLeft = 8;
            style.CornerRadiusTopRight = 8;
            style.CornerRadiusBottomLeft = 8;
            style.CornerRadiusBottomRight = 8;

            if (_selectedSkill == skill)
            {
                style.BorderWidthTop = 3;
                style.BorderWidthBottom = 3;
                style.BorderWidthLeft = 3;
                style.BorderWidthRight = 3;
                style.BorderColor = new Color(1f, 1f, 0.2f, 1f);
                style.BgColor = new Color(0.2f, 0.2f, 0.3f, 1f);
            }
            else if (currentLevel > 0)
            {
                style.BorderWidthTop = 1;
                style.BorderWidthBottom = 1;
                style.BorderWidthLeft = 1;
                style.BorderWidthRight = 1;
                style.BorderColor = GetTypeColor(skill.Type);
                style.BgColor = new Color(0.15f, 0.15f, 0.2f, 1f);
            }
            else
            {
                style.BorderWidthTop = 1;
                style.BorderWidthBottom = 1;
                style.BorderWidthLeft = 1;
                style.BorderWidthRight = 1;
                style.BorderColor = new Color(0.3f, 0.3f, 0.3f, 1f);
                style.BgColor = new Color(0.1f, 0.1f, 0.12f, 1f);
            }
            btn.AddThemeStyleboxOverride("normal", style);

            btn.GuiInput += (evt) =>
            {
                if (evt is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                {
                    SelectSkill(skill);
                }
            };

            return btn;
        }

        private void SelectSkill(SkillData skill)
        {
            _selectedSkill = skill;
            UpdateDetailPanel();

            foreach (var child in _skillGrid.GetChildren())
            {
                if (child is Button btn)
                {
                    var vbox = btn.GetNodeOrNull<VBoxContainer>();
                    var nameLabel = vbox?.GetNodeOrNull<Label>();
                    if (nameLabel?.Text == skill.DisplayName)
                    {
                        var style = new StyleBoxFlat();
                        style.CornerRadiusTopLeft = 8;
                        style.CornerRadiusTopRight = 8;
                        style.CornerRadiusBottomLeft = 8;
                        style.CornerRadiusBottomRight = 8;
                        style.BorderWidthTop = 3;
                        style.BorderWidthBottom = 3;
                        style.BorderWidthLeft = 3;
                        style.BorderWidthRight = 3;
                        style.BorderColor = new Color(1f, 1f, 0.2f, 1f);
                        style.BgColor = new Color(0.2f, 0.2f, 0.3f, 1f);
                        btn.AddThemeStyleboxOverride("normal", style);
                    }
                }
            }
        }

        private void UpdateDetailPanel()
        {
            if (_selectedSkill == null)
            {
                _detailPanel.Visible = false;
                return;
            }

            var metaManager = MetaManager.Instance;
            var runManager = RunManager.Instance;

            int ownedLevel = metaManager?.GetSkillLevel(_selectedSkill.Id) ?? 0;
            int runLevel = runManager?.GetSkillLevel(_selectedSkill.Id) ?? 0;
            int currentLevel = Math.Max(ownedLevel, runLevel);
            bool isOwned = currentLevel > 0;

            _detailPanel.Visible = true;

            // 아이콘
            if (!string.IsNullOrEmpty(_selectedSkill.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(_selectedSkill.IconPath);
                if (texture != null) _detailIcon.Texture = texture;
            }

            // 이름
            _detailName.Text = _selectedSkill.DisplayName;
            _detailName.AddThemeColorOverride("font_color", GetTypeColor(_selectedSkill.Type));

            // 타입
            _detailType.Text = GetTypeName(_selectedSkill.Type);

            // 희귀도 (타겟 타입 기반)
            _detailRarity.Text = _selectedSkill.TargetType.ToString();

            // 설명
            _detailDescription.Text = _selectedSkill.Description;

            // 스케일링 정보
            var scalingText = new List<string>();
            scalingText.Add($"최대 레벨: {_selectedSkill.MaxLevel}");
            scalingText.Add($"마나 비용: {_selectedSkill.ManaCost}");
            scalingText.Add($"쿨타임: {_selectedSkill.Cooldown}초");
            scalingText.Add($"대상: {_selectedSkill.TargetType}");
            scalingText.Add($"범위: {_selectedSkill.AoeRadius}");

            if (_selectedSkill.Scaling != null)
            {
                if (_selectedSkill.Scaling.BaseValue > 0)
                    scalingText.Add($"기본값: {_selectedSkill.Scaling.BaseValue}");
                if (_selectedSkill.Scaling.PerLevel > 0)
                    scalingText.Add($"레벨당 증가: {_selectedSkill.Scaling.PerLevel}");
                if (_selectedSkill.Scaling.StatScaling != StatType.None && _selectedSkill.Scaling.ScalingRatio > 0)
                    scalingText.Add($"스탯 계수: {_selectedSkill.Scaling.StatScaling} x{_selectedSkill.Scaling.ScalingRatio}");
            }

            _detailScaling.Text = string.Join("\n", scalingText);

            // 보유 레벨
            if (isOwned)
            {
                _ownedLevelLabel.Text = $"현재 레벨: {currentLevel} / {_selectedSkill.MaxLevel}";
                _ownedLevelLabel.AddThemeColorOverride("font_color", new Color(0.3f, 1f, 0.5f, 1f));
                _btnUpgrade.Visible = currentLevel < _selectedSkill.MaxLevel;
                _btnUpgrade.Disabled = currentLevel >= _selectedSkill.MaxLevel;
                _btnUpgrade.Text = $"업그레이드 ({_selectedSkill.GetUpgradeCost(currentLevel + 1)} 에센스)";
            }
            else
            {
                _ownedLevelLabel.Text = "미습득";
                _ownedLevelLabel.AddThemeColorOverride("font_color", Colors.Gray);
                _btnUpgrade.Visible = false;
            }
        }

        private void OnSearchTextChanged(string text)
        {
            _searchText = text;
            Refresh();
        }

        private void OnUpgradePressed()
        {
            if (_selectedSkill == null) return;

            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            int currentLevel = metaManager.GetSkillLevel(_selectedSkill.Id);
            int cost = _selectedSkill.GetUpgradeCost(currentLevel + 1);

            if (metaManager.TotalEssence >= cost)
            {
                if (metaManager.UpgradeSkill(_selectedSkill.Id))
                {
                    AudioManager.Instance?.PlayUISound("upgrade_success");
                    GameEvents.Instance?.EmitShowToast($"{_selectedSkill.DisplayName} Lv.{currentLevel + 1} 달성!");
                    Refresh();
                }
            }
            else
            {
                AudioManager.Instance?.PlayUISound("error");
                GameEvents.Instance?.EmitShowTooltip("에센스가 부족합니다.");
            }
        }

        private string GetTypeName(SkillType type)
        {
            return type switch
            {
                SkillType.Active => "액티브",
                SkillType.Passive => "패시브",
                SkillType.Trigger => "트리거",
                SkillType.Ultimate => "궁극기",
                SkillType.Aura => "오라",
                SkillType.Summon => "소환",
                SkillType.Transform => "변신",
                _ => "기타"
            };
        }

        private Color GetTypeColor(SkillType type)
        {
            return type switch
            {
                SkillType.Active => new Color(0.3f, 0.7f, 1f, 1f),
                SkillType.Passive => new Color(0.5f, 1f, 0.5f, 1f),
                SkillType.Trigger => new Color(1f, 0.7f, 0.2f, 1f),
                SkillType.Ultimate => new Color(1f, 0.3f, 0.5f, 1f),
                SkillType.Aura => new Color(0.7f, 0.5f, 1f, 1f),
                SkillType.Summon => new Color(0.5f, 0.8f, 1f, 1f),
                SkillType.Transform => new Color(1f, 0.5f, 1f, 1f),
                _ => new Color(0.7f, 0.7f, 0.7f, 1f)
            };
        }
    }
}