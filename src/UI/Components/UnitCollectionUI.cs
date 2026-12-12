using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Gameplay;
using TimeKiller.Data;

namespace TimeKiller.UI.Components
{
    public partial class UnitCollectionUI : Control
    {
        // UI 참조
        private HBoxContainer _filterTabs;
        private LineEdit _searchBox;
        private ScrollContainer _gridScroll;
        private GridContainer _unitGrid;
        private Panel _detailPanel;
        private TextureRect _detailIcon;
        private Label _detailName;
        private Label _detailRarity;
        private Label _detailClassRace;
        private Label _detailStats;
        private Label _detailSkills;
        private Label _detailSynergies;
        private Label _detailDescription;
        private Label _ownedCountLabel;
        private Button _btnViewInShop;

        // 상태
        private UnitRarity _currentFilter = UnitRarity.Common; // 전체를 의미하는 특수값
        private string _searchText = "";
        private UnitData _selectedUnit = null;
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
            _unitGrid = GetNode<GridContainer>("GridScroll/UnitGrid");
            _detailPanel = GetNode<Panel>("DetailPanel");
            _detailIcon = GetNode<TextureRect>("DetailPanel/DetailIcon");
            _detailName = GetNode<Label>("DetailPanel/DetailName");
            _detailRarity = GetNode<Label>("DetailPanel/DetailRarity");
            _detailClassRace = GetNode<Label>("DetailPanel/DetailClassRace");
            _detailStats = GetNode<Label>("DetailPanel/DetailStats");
            _detailSkills = GetNode<Label>("DetailPanel/DetailSkills");
            _detailSynergies = GetNode<Label>("DetailPanel/DetailSynergies");
            _detailDescription = GetNode<Label>("DetailPanel/DetailDescription");
            _ownedCountLabel = GetNode<Label>("DetailPanel/OwnedCountLabel");
            _btnViewInShop = GetNode<Button>("DetailPanel/BtnViewInShop");
        }

        private void ConnectSignals()
        {
            _searchBox.TextChanged += OnSearchTextChanged;
            _btnViewInShop.Pressed += OnViewInShopPressed;
        }

        private void CreateFilterTabs()
        {
            _filterTabs.GetChildren().ToList().ForEach(c => c.QueueFree());

            // 전체 탭
            var allBtn = CreateFilterButton("전체", UnitRarity.Common, true);
            _filterTabs.AddChild(allBtn);

            // 희귀도별 탭
            var rarities = new[] { UnitRarity.Common, UnitRarity.Uncommon, UnitRarity.Rare, UnitRarity.Epic, UnitRarity.Legendary, UnitRarity.Mythic };
            foreach (var rarity in rarities)
            {
                var btn = CreateFilterButton(GetRarityName(rarity), rarity, false);
                _filterTabs.AddChild(btn);
            }

            // 보유만 보기 토글
            var ownedBtn = new Button();
            ownedBtn.Text = "보유만";
            ownedBtn.ToggleMode = true;
            ownedBtn.CustomMinimumSize = new Vector2(80, 35);
            ownedBtn.Toggled += (pressed) => { _showOnlyOwned = pressed; Refresh(); };
            _filterTabs.AddChild(ownedBtn);
        }

        private Button CreateFilterButton(string text, UnitRarity rarity, bool isAll)
        {
            var btn = new Button();
            btn.Text = text;
            btn.ToggleMode = true;
            btn.ButtonPressed = isAll;
            btn.CustomMinimumSize = new Vector2(80, 35);
            btn.AddThemeFontSizeOverride("font_size", 14);
            btn.AddThemeColorOverride("font_color", GetRarityColor(rarity));

            btn.Pressed += () =>
            {
                _currentFilter = rarity;
                Refresh();
            };

            return btn;
        }

        public void Refresh()
        {
            BuildUnitGrid();
            UpdateDetailPanel();
        }

        private void BuildUnitGrid()
        {
            _unitGrid.GetChildren().ToList().ForEach(c => c.QueueFree());
            _unitGrid.Columns = 6;

            var dataManager = DataManager.Instance;
            var metaManager = MetaManager.Instance;

            if (dataManager == null || metaManager == null) return;

            var allUnits = dataManager.GetAllUnits()
                .Where(u => u.ClassType != UnitClass.None)
                .OrderBy(u => u.Rarity)
                .ThenBy(u => u.BaseCost)
                .ThenBy(u => u.DisplayName)
                .ToList();

            // 필터링
            var filteredUnits = allUnits.Where(u =>
            {
                bool rarityMatch = _currentFilter == UnitRarity.Common || u.Rarity == _currentFilter;
                bool searchMatch = string.IsNullOrEmpty(_searchText) ||
                    u.DisplayName.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
                    u.Description.Contains(_searchText, StringComparison.OrdinalIgnoreCase);
                bool ownedMatch = !_showOnlyOwned || metaManager.IsUnitOwned(u.Id);

                return rarityMatch && searchMatch && ownedMatch;
            }).ToList();

            foreach (var unit in filteredUnits)
            {
                var btn = CreateUnitGridItem(unit);
                _unitGrid.AddChild(btn);
            }
        }

        private Control CreateUnitGridItem(UnitData unit)
        {
            var metaManager = MetaManager.Instance;
            bool isOwned = metaManager?.IsUnitOwned(unit.Id) ?? false;
            int ownedCount = metaManager?.GetUnitOwnedCount(unit.Id) ?? 0;
            int maxStars = metaManager?.GetUnitMaxStars(unit.Id) ?? 1;

            var btn = new Button();
            btn.CustomMinimumSize = new Vector2(100, 130);
            btn.Flat = true;
            btn.TooltipText = $"{unit.DisplayName}\n{unit.Description}";

            var vbox = new VBoxContainer();
            vbox.ThemeOverrideConstants = new Godot.Collections.Dictionary { { "v_separation", 3 } };
            vbox.Alignment = BoxContainer.AlignmentMode.Center;
            btn.AddChild(vbox);

            // 아이콘
            var icon = new TextureRect();
            icon.CustomMinimumSize = new Vector2(64, 64);
            icon.ExpandMode = TextureRect.ExpandModeEnum.KeepSizeCentered;
            icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            if (!string.IsNullOrEmpty(unit.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(unit.IconPath);
                if (texture != null) icon.Texture = texture;
            }
            vbox.AddChild(icon);

            // 희귀도 바
            var rarityBar = new ColorRect();
            rarityBar.CustomMinimumSize = new Vector2(80, 4);
            rarityBar.Color = GetRarityColor(unit.Rarity);
            vbox.AddChild(rarityBar);

            // 이름
            var nameLabel = new Label();
            nameLabel.Text = unit.DisplayName;
            nameLabel.AddThemeFontSizeOverride("font_size", 12);
            nameLabel.AddThemeColorOverride("font_color", isOwned ? Colors.White : Colors.Gray);
            nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
            nameLabel.AutowrapMode = TextServer.AutowrapMode.Word;
            nameLabel.CustomMinimumSize = new Vector2(90, 30);
            vbox.AddChild(nameLabel);

            // 비용/소유 개수
            var infoLabel = new Label();
            if (isOwned)
            {
                infoLabel.Text = $"★{maxStars}  x{ownedCount}";
                infoLabel.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.1f, 1f));
            }
            else
            {
                infoLabel.Text = $"{unit.BaseCost}G";
                infoLabel.AddThemeColorOverride("font_color", Colors.Gray);
            }
            infoLabel.AddThemeFontSizeOverride("font_size", 11);
            infoLabel.HorizontalAlignment = HorizontalAlignment.Center;
            vbox.AddChild(infoLabel);

            // 테두리 스타일
            var style = new StyleBoxFlat();
            style.CornerRadiusTopLeft = 8;
            style.CornerRadiusTopRight = 8;
            style.CornerRadiusBottomLeft = 8;
            style.CornerRadiusBottomRight = 8;

            if (_selectedUnit == unit)
            {
                style.BorderWidthTop = 3;
                style.BorderWidthBottom = 3;
                style.BorderWidthLeft = 3;
                style.BorderWidthRight = 3;
                style.BorderColor = new Color(1f, 1f, 0.2f, 1f);
                style.BgColor = new Color(0.2f, 0.2f, 0.3f, 1f);
            }
            else if (isOwned)
            {
                style.BorderWidthTop = 1;
                style.BorderWidthBottom = 1;
                style.BorderWidthLeft = 1;
                style.BorderWidthRight = 1;
                style.BorderColor = GetRarityColor(unit.Rarity);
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

            // 클릭 이벤트
            btn.GuiInput += (evt) =>
            {
                if (evt is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                {
                    SelectUnit(unit);
                }
            };

            return btn;
        }

        private void SelectUnit(UnitData unit)
        {
            _selectedUnit = unit;
            UpdateDetailPanel();

            // 그리드 아이템 선택 상태 갱신
            foreach (var child in _unitGrid.GetChildren())
            {
                if (child is Button btn)
                {
                    var vbox = btn.GetNodeOrNull<VBoxContainer>();
                    var nameLabel = vbox?.GetNodeOrNull<Label>();
                    if (nameLabel?.Text == unit.DisplayName)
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
            if (_selectedUnit == null)
            {
                _detailPanel.Visible = false;
                return;
            }

            var metaManager = MetaManager.Instance;
            bool isOwned = metaManager?.IsUnitOwned(_selectedUnit.Id) ?? false;
            int ownedCount = metaManager?.GetUnitOwnedCount(_selectedUnit.Id) ?? 0;
            int maxStars = metaManager?.GetUnitMaxStars(_selectedUnit.Id) ?? 1;

            _detailPanel.Visible = true;

            // 아이콘
            if (!string.IsNullOrEmpty(_selectedUnit.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(_selectedUnit.IconPath);
                if (texture != null) _detailIcon.Texture = texture;
            }

            // 이름
            _detailName.Text = _selectedUnit.DisplayName;
            _detailName.AddThemeColorOverride("font_color", GetRarityColor(_selectedUnit.Rarity));

            // 희귀도
            _detailRarity.Text = GetRarityName(_selectedUnit.Rarity);
            _detailRarity.AddThemeColorOverride("font_color", GetRarityColor(_selectedUnit.Rarity));

            // 클래스/종족
            _detailClassRace.Text = $"{GetClassName(_selectedUnit.ClassType)} / {GetRaceName(_selectedUnit.RaceType)}";

            // 스탯 (기준)
            var stats = _selectedUnit.BaseStats;
            _detailStats.Text = $"HP: {stats.MaxHP}  ATK: {stats.ATK}  DEF: {stats.DEF}\n" +
                $"SPD: {stats.SPD}  CRIT: {stats.CritChance:P0}  CRIT DMG: {stats.CritDamage:P0}\n" +
                $"범위: {stats.Range}  마나: {stats.ManaCost}/{stats.MaxMana}";

            // 스킬
            var skillNames = _selectedUnit.Skills
                .Select(sid => DataManager.Instance?.GetSkill(sid)?.DisplayName ?? sid)
                .Where(s => !string.IsNullOrEmpty(s));
            _detailSkills.Text = $"스킬: {string.Join(", ", skillNames)}";

            // 시너지
            var synergyNames = _selectedUnit.SynergyIds
                .Select(sid => DataManager.Instance?.GetSynergy(sid)?.DisplayName ?? sid)
                .Where(s => !string.IsNullOrEmpty(s));
            _detailSynergies.Text = $"시너지: {string.Join(", ", synergyNames)}";

            // 설명
            _detailDescription.Text = _selectedUnit.Description;

            // 보유 현황
            if (isOwned)
            {
                _ownedCountLabel.Text = $"보유: {ownedCount}개  최대 별: ★{maxStars}";
                _ownedCountLabel.AddThemeColorOverride("font_color", new Color(0.3f, 1f, 0.5f, 1f));
            }
            else
            {
                _ownedCountLabel.Text = "미보유";
                _ownedCountLabel.AddThemeColorOverride("font_color", Colors.Gray);
            }

            // 상점 버튼
            _btnViewInShop.Visible = !isOwned;
            _btnViewInShop.Disabled = false;
        }

        private void OnSearchTextChanged(string text)
        {
            _searchText = text;
            Refresh();
        }

        private void OnViewInShopPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            // 상점 씬으로 이동하며 해당 유닛 강조
            GameEvents.Instance?.EmitShowToast($"{_selectedUnit.DisplayName} 검색 중...");
        }

        private string GetRarityName(UnitRarity rarity)
        {
            return rarity switch
            {
                UnitRarity.Common => "일반",
                UnitRarity.Uncommon => "고급",
                UnitRarity.Rare => "희귀",
                UnitRarity.Epic => "영웅",
                UnitRarity.Legendary => "전설",
                UnitRarity.Mythic => "신화",
                _ => "전체"
            };
        }

        private Color GetRarityColor(UnitRarity rarity)
        {
            return rarity switch
            {
                UnitRarity.Common => new Color(0.7f, 0.7f, 0.7f, 1f),
                UnitRarity.Uncommon => new Color(0.2f, 1f, 0.2f, 1f),
                UnitRarity.Rare => new Color(0.2f, 0.5f, 1f, 1f),
                UnitRarity.Epic => new Color(0.7f, 0.2f, 1f, 1f),
                UnitRarity.Legendary => new Color(1f, 0.5f, 0.1f, 1f),
                UnitRarity.Mythic => new Color(1f, 0f, 1f, 1f),
                _ => new Color(1f, 0.95f, 0.3f, 1f)
            };
        }

        private string GetClassName(UnitClass cls)
        {
            return cls switch
            {
                UnitClass.Warrior => "전사",
                UnitClass.Mage => "마법사",
                UnitClass.Archer => "궁수",
                UnitClass.Assassin => "암살자",
                UnitClass.Tank => "탱커",
                UnitClass.Support => "서포터",
                UnitClass.Summoner => "소환사",
                UnitClass.Bard => "음유시인",
                _ => "무직"
            };
        }

        private string GetRaceName(UnitRace race)
        {
            return race switch
            {
                UnitRace.Human => "인간",
                UnitRace.Elf => "엘프",
                UnitRace.Orc => "오크",
                UnitRace.Undead => "언데드",
                UnitRace.Demon => "악마",
                UnitRace.Beast => "야수",
                UnitRace.Dragon => "드래곤",
                UnitRace.Elemental => "정령",
                UnitRace.Mechanical => "기계",
                UnitRace.Celestial => "천상",
                UnitRace.Void => "공허",
                _ => "미상"
            };
        }
    }
}