using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Gameplay;
using TimeKiller.Data;

namespace TimeKiller.UI.Components
{
    public partial class ItemCollectionUI : Control
    {
        // UI 참조
        private HBoxContainer _filterTabs;
        private LineEdit _searchBox;
        private ScrollContainer _gridScroll;
        private GridContainer _itemGrid;
        private Panel _detailPanel;
        private TextureRect _detailIcon;
        private Label _detailName;
        private Label _detailType;
        private Label _detailRarity;
        private Label _detailStats;
        private Label _detailSetBonus;
        private Label _detailDescription;
        private Label _ownedCountLabel;

        // 상태
        private ItemType _currentTypeFilter = ItemType.None;
        private ItemRarity _currentRarityFilter = ItemRarity.Common;
        private string _searchText = "";
        private ItemData _selectedItem = null;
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
            _itemGrid = GetNode<GridContainer>("GridScroll/ItemGrid");
            _detailPanel = GetNode<Panel>("DetailPanel");
            _detailIcon = GetNode<TextureRect>("DetailPanel/DetailIcon");
            _detailName = GetNode<Label>("DetailPanel/DetailName");
            _detailType = GetNode<Label>("DetailPanel/DetailType");
            _detailRarity = GetNode<Label>("DetailPanel/DetailRarity");
            _detailStats = GetNode<Label>("DetailPanel/DetailStats");
            _detailSetBonus = GetNode<Label>("DetailPanel/DetailSetBonus");
            _detailDescription = GetNode<Label>("DetailPanel/DetailDescription");
            _ownedCountLabel = GetNode<Label>("DetailPanel/OwnedCountLabel");
        }

        private void ConnectSignals()
        {
            _searchBox.TextChanged += OnSearchTextChanged;
        }

        private void CreateFilterTabs()
        {
            _filterTabs.GetChildren().ToList().ForEach(c => c.QueueFree());

            // 타입 필터
            var typeLabel = new Label();
            typeLabel.Text = "타입: ";
            typeLabel.AddThemeFontSizeOverride("font_size", 14);
            typeLabel.VerticalAlignment = VerticalAlignment.Center;
            _filterTabs.AddChild(typeLabel);

            var allTypeBtn = CreateTypeFilterButton("전체", ItemType.None, true);
            _filterTabs.AddChild(allTypeBtn);

            var types = new[] { ItemType.Weapon, ItemType.Armor, ItemType.Accessory, ItemType.Consumable, ItemType.Material };
            foreach (var type in types)
            {
                var btn = CreateTypeFilterButton(GetTypeName(type), type, false);
                _filterTabs.AddChild(btn);
            }

            // 구분자
            var sep = new VSeparator();
            _filterTabs.AddChild(sep);

            // 희귀도 필터
            var rarityLabel = new Label();
            rarityLabel.Text = "희귀도: ";
            rarityLabel.AddThemeFontSizeOverride("font_size", 14);
            rarityLabel.VerticalAlignment = VerticalAlignment.Center;
            _filterTabs.AddChild(rarityLabel);

            var allRarityBtn = CreateRarityFilterButton("전체", ItemRarity.Common, true);
            _filterTabs.AddChild(allRarityBtn);

            var rarities = new[] { ItemRarity.Common, ItemRarity.Uncommon, ItemRarity.Rare, ItemRarity.Epic, ItemRarity.Legendary, ItemRarity.Mythic };
            foreach (var rarity in rarities)
            {
                var btn = CreateRarityFilterButton(GetRarityName(rarity), rarity, false);
                _filterTabs.AddChild(btn);
            }

            // 보유만 보기
            var ownedBtn = new Button();
            ownedBtn.Text = "보유만";
            ownedBtn.ToggleMode = true;
            ownedBtn.CustomMinimumSize = new Vector2(80, 35);
            ownedBtn.Toggled += (pressed) => { _showOnlyOwned = pressed; Refresh(); };
            _filterTabs.AddChild(ownedBtn);
        }

        private Button CreateTypeFilterButton(string text, ItemType type, bool isAll)
        {
            var btn = new Button();
            btn.Text = text;
            btn.ToggleMode = true;
            btn.ButtonPressed = isAll;
            btn.CustomMinimumSize = new Vector2(80, 35);
            btn.AddThemeFontSizeOverride("font_size", 14);

            btn.Pressed += () =>
            {
                _currentTypeFilter = type;
                Refresh();
            };

            return btn;
        }

        private Button CreateRarityFilterButton(string text, ItemRarity rarity, bool isAll)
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
                _currentRarityFilter = rarity;
                Refresh();
            };

            return btn;
        }

        public void Refresh()
        {
            BuildItemGrid();
            UpdateDetailPanel();
        }

        private void BuildItemGrid()
        {
            _itemGrid.GetChildren().ToList().ForEach(c => c.QueueFree());
            _itemGrid.Columns = 7;

            var dataManager = DataManager.Instance;
            var metaManager = MetaManager.Instance;

            if (dataManager == null || metaManager == null) return;

            var allItems = dataManager.GetAllItems()
                .OrderBy(i => i.Type)
                .ThenBy(i => i.Rarity)
                .ThenBy(i => i.DisplayName)
                .ToList();

            // 필터링
            var filteredItems = allItems.Where(i =>
            {
                bool typeMatch = _currentTypeFilter == ItemType.None || i.Type == _currentTypeFilter;
                bool rarityMatch = _currentRarityFilter == ItemRarity.Common || i.Rarity == _currentRarityFilter;
                bool searchMatch = string.IsNullOrEmpty(_searchText) ||
                    i.DisplayName.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
                    i.Description.Contains(_searchText, StringComparison.OrdinalIgnoreCase);
                bool ownedMatch = !_showOnlyOwned || metaManager.IsItemOwned(i.Id);

                return typeMatch && rarityMatch && searchMatch && ownedMatch;
            }).ToList();

            foreach (var item in filteredItems)
            {
                var btn = CreateItemGridItem(item);
                _itemGrid.AddChild(btn);
            }
        }

        private Control CreateItemGridItem(ItemData item)
        {
            var metaManager = MetaManager.Instance;
            bool isOwned = metaManager?.IsItemOwned(item.Id) ?? false;
            int ownedCount = metaManager?.GetItemOwnedCount(item.Id) ?? 0;

            var btn = new Button();
            btn.CustomMinimumSize = new Vector2(90, 120);
            btn.Flat = true;
            btn.TooltipText = $"{item.DisplayName}\n{item.Description}";

            var vbox = new VBoxContainer();
            vbox.ThemeOverrideConstants = new Godot.Collections.Dictionary { { "v_separation", 3 } };
            vbox.Alignment = BoxContainer.AlignmentMode.Center;
            btn.AddChild(vbox);

            // 아이콘
            var icon = new TextureRect();
            icon.CustomMinimumSize = new Vector2(56, 56);
            icon.ExpandMode = TextureRect.ExpandModeEnum.KeepSizeCentered;
            icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            if (!string.IsNullOrEmpty(item.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(item.IconPath);
                if (texture != null) icon.Texture = texture;
            }
            vbox.AddChild(icon);

            // 희귀도 바
            var rarityBar = new ColorRect();
            rarityBar.CustomMinimumSize = new Vector2(70, 3);
            rarityBar.Color = GetRarityColor(item.Rarity);
            vbox.AddChild(rarityBar);

            // 타입 아이콘/텍스트
            var typeLabel = new Label();
            typeLabel.Text = GetTypeShortName(item.Type);
            typeLabel.AddThemeFontSizeOverride("font_size", 10);
            typeLabel.AddThemeColorOverride("font_color", new Color(0.7f, 0.8f, 1f, 1f));
            typeLabel.HorizontalAlignment = HorizontalAlignment.Center;
            vbox.AddChild(typeLabel);

            // 이름
            var nameLabel = new Label();
            nameLabel.Text = item.DisplayName;
            nameLabel.AddThemeFontSizeOverride("font_size", 11);
            nameLabel.AddThemeColorOverride("font_color", isOwned ? Colors.White : Colors.Gray);
            nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
            nameLabel.AutowrapMode = TextServer.AutowrapMode.Word;
            nameLabel.CustomMinimumSize = new Vector2(80, 25);
            vbox.AddChild(nameLabel);

            // 개수
            var countLabel = new Label();
            if (isOwned)
            {
                countLabel.Text = $"x{ownedCount}";
                countLabel.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.1f, 1f));
            }
            else
            {
                countLabel.Text = item.SellPrice > 0 ? $"{item.SellPrice}G" : "미보유";
                countLabel.AddThemeColorOverride("font_color", Colors.Gray);
            }
            countLabel.AddThemeFontSizeOverride("font_size", 10);
            countLabel.HorizontalAlignment = HorizontalAlignment.Center;
            vbox.AddChild(countLabel);

            // 스타일
            var style = new StyleBoxFlat();
            style.CornerRadiusTopLeft = 8;
            style.CornerRadiusTopRight = 8;
            style.CornerRadiusBottomLeft = 8;
            style.CornerRadiusBottomRight = 8;

            if (_selectedItem == item)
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
                style.BorderColor = GetRarityColor(item.Rarity);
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
                    SelectItem(item);
                }
            };

            return btn;
        }

        private void SelectItem(ItemData item)
        {
            _selectedItem = item;
            UpdateDetailPanel();

            foreach (var child in _itemGrid.GetChildren())
            {
                if (child is Button btn)
                {
                    var vbox = btn.GetNodeOrNull<VBoxContainer>();
                    var nameLabel = vbox?.GetNodeOrNull<Label>();
                    if (nameLabel?.Text == item.DisplayName)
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
            if (_selectedItem == null)
            {
                _detailPanel.Visible = false;
                return;
            }

            var metaManager = MetaManager.Instance;
            bool isOwned = metaManager?.IsItemOwned(_selectedItem.Id) ?? false;
            int ownedCount = metaManager?.GetItemOwnedCount(_selectedItem.Id) ?? 0;

            _detailPanel.Visible = true;

            // 아이콘
            if (!string.IsNullOrEmpty(_selectedItem.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(_selectedItem.IconPath);
                if (texture != null) _detailIcon.Texture = texture;
            }

            // 이름
            _detailName.Text = _selectedItem.DisplayName;
            _detailName.AddThemeColorOverride("font_color", GetRarityColor(_selectedItem.Rarity));

            // 타입
            _detailType.Text = GetTypeName(_selectedItem.Type);

            // 희귀도
            _detailRarity.Text = GetRarityName(_selectedItem.Rarity);
            _detailRarity.AddThemeColorOverride("font_color", GetRarityColor(_selectedItem.Rarity));

            // 스탯
            var statsText = new List<string>();
            if (_selectedItem.Stats.MaxHP > 0) statsText.Add($"HP +{_selectedItem.Stats.MaxHP}");
            if (_selectedItem.Stats.ATK > 0) statsText.Add($"공격력 +{_selectedItem.Stats.ATK}");
            if (_selectedItem.Stats.DEF > 0) statsText.Add($"방어력 +{_selectedItem.Stats.DEF}");
            if (_selectedItem.Stats.SPD > 0) statsText.Add($"속도 +{_selectedItem.Stats.SPD}");
            if (_selectedItem.Stats.CritChance > 0) statsText.Add($"치명타 +{_selectedItem.Stats.CritChance:P0}");
            if (_selectedItem.Stats.CritDamage > 0) statsText.Add($"치명타 피해 +{_selectedItem.Stats.CritDamage:P0}");
            if (_selectedItem.Stats.DodgeChance > 0) statsText.Add($"회피 +{_selectedItem.Stats.DodgeChance:P0}");
            if (_selectedItem.Stats.LifeSteal > 0) statsText.Add($"흡혈 +{_selectedItem.Stats.LifeSteal:P0}");

            if (_selectedItem.Type == ItemType.Consumable)
            {
                statsText.Add($"효과: {_selectedItem.ConsumableEffect} x{_selectedItem.ConsumableValue}");
                statsText.Add($"쿨타임: {_selectedItem.Cooldown}초");
            }

            _detailStats.Text = statsText.Count > 0 ? string.Join("\n", statsText) : "스탯 없음";

            // 세트 보너스
            if (!string.IsNullOrEmpty(_selectedItem.SetId))
            {
                var setItems = DataManager.Instance?.GetAllItems()
                    .Where(i => i.SetId == _selectedItem.SetId)
                    .ToList();
                if (setItems != null && setItems.Count > 1)
                {
                    _detailSetBonus.Text = $"세트: {_selectedItem.SetId} ({setItems.Count}종)";
                    _detailSetBonus.AddThemeColorOverride("font_color", new Color(0.5f, 1f, 0.5f, 1f));
                }
                else
                {
                    _detailSetBonus.Text = "";
                }
            }
            else
            {
                _detailSetBonus.Text = "";
            }

            // 설명
            _detailDescription.Text = _selectedItem.Description;

            // 보유 현황
            if (isOwned)
            {
                _ownedCountLabel.Text = $"보유: {ownedCount}개  판매가: {_selectedItem.SellPrice}G";
                _ownedCountLabel.AddThemeColorOverride("font_color", new Color(0.3f, 1f, 0.5f, 1f));
            }
            else
            {
                _ownedCountLabel.Text = "미보유";
                _ownedCountLabel.AddThemeColorOverride("font_color", Colors.Gray);
            }
        }

        private void OnSearchTextChanged(string text)
        {
            _searchText = text;
            Refresh();
        }

        private string GetTypeName(ItemType type)
        {
            return type switch
            {
                ItemType.Weapon => "무기",
                ItemType.Armor => "방어구",
                ItemType.Accessory => "장신구",
                ItemType.Consumable => "소비",
                ItemType.Material => "재료",
                _ => "기타"
            };
        }

        private string GetTypeShortName(ItemType type)
        {
            return type switch
            {
                ItemType.Weapon => "무기",
                ItemType.Armor => "방어",
                ItemType.Accessory => "장신",
                ItemType.Consumable => "소비",
                ItemType.Material => "재료",
                _ => "기타"
            };
        }

        private string GetRarityName(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Common => "일반",
                ItemRarity.Uncommon => "고급",
                ItemRarity.Rare => "희귀",
                ItemRarity.Epic => "영웅",
                ItemRarity.Legendary => "전설",
                ItemRarity.Mythic => "신화",
                _ => "전체"
            };
        }

        private Color GetRarityColor(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Common => new Color(0.7f, 0.7f, 0.7f, 1f),
                ItemRarity.Uncommon => new Color(0.2f, 1f, 0.2f, 1f),
                ItemRarity.Rare => new Color(0.2f, 0.5f, 1f, 1f),
                ItemRarity.Epic => new Color(0.7f, 0.2f, 1f, 1f),
                ItemRarity.Legendary => new Color(1f, 0.5f, 0.1f, 1f),
                ItemRarity.Mythic => new Color(1f, 0f, 1f, 1f),
                _ => new Color(1f, 0.95f, 0.3f, 1f)
            };
        }
    }
}