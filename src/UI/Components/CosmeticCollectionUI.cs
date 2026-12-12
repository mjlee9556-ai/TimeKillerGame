using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Gameplay;
using TimeKiller.Data;

namespace TimeKiller.UI.Components
{
    public partial class CosmeticCollectionUI : Control
    {
        // UI 참조
        private HBoxContainer _filterTabs;
        private LineEdit _searchBox;
        private ScrollContainer _gridScroll;
        private GridContainer _cosmeticGrid;
        private Panel _detailPanel;
        private TextureRect _detailIcon;
        private Label _detailName;
        private Label _detailType;
        private Label _detailRarity;
        private Label _detailDescription;
        private Label _detailSource;
        private Label _ownedStatusLabel;
        private Button _btnEquip;
        private Button _btnPreview;

        // 상태
        private CosmeticType _currentTypeFilter = CosmeticType.None;
        private CosmeticRarity _currentRarityFilter = CosmeticRarity.Common;
        private string _searchText = "";
        private CosmeticData _selectedCosmetic = null;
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
            _cosmeticGrid = GetNode<GridContainer>("GridScroll/CosmeticGrid");
            _detailPanel = GetNode<Panel>("DetailPanel");
            _detailIcon = GetNode<TextureRect>("DetailPanel/DetailIcon");
            _detailName = GetNode<Label>("DetailPanel/DetailName");
            _detailType = GetNode<Label>("DetailPanel/DetailType");
            _detailRarity = GetNode<Label>("DetailPanel/DetailRarity");
            _detailDescription = GetNode<Label>("DetailPanel/DetailDescription");
            _detailSource = GetNode<Label>("DetailPanel/DetailSource");
            _ownedStatusLabel = GetNode<Label>("DetailPanel/OwnedStatusLabel");
            _btnEquip = GetNode<Button>("DetailPanel/BtnEquip");
            _btnPreview = GetNode<Button>("DetailPanel/BtnPreview");
        }

        private void ConnectSignals()
        {
            _searchBox.TextChanged += OnSearchTextChanged;
            _btnEquip.Pressed += OnEquipPressed;
            _btnPreview.Pressed += OnPreviewPressed;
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

            var allTypeBtn = CreateTypeFilterButton("전체", CosmeticType.None, true);
            _filterTabs.AddChild(allTypeBtn);

            var types = Enum.GetValues<CosmeticType>().Where(t => t != CosmeticType.None).ToArray();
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

            var allRarityBtn = CreateRarityFilterButton("전체", CosmeticRarity.Common, true);
            _filterTabs.AddChild(allRarityBtn);

            var rarities = new[] { CosmeticRarity.Common, CosmeticRarity.Uncommon, CosmeticRarity.Rare, CosmeticRarity.Epic, CosmeticRarity.Legendary, CosmeticRarity.Mythic };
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

        private Button CreateTypeFilterButton(string text, CosmeticType type, bool isAll)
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

        private Button CreateRarityFilterButton(string text, CosmeticRarity rarity, bool isAll)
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
            BuildCosmeticGrid();
            UpdateDetailPanel();
        }

        private void BuildCosmeticGrid()
        {
            _cosmeticGrid.GetChildren().ToList().ForEach(c => c.QueueFree());
            _cosmeticGrid.Columns = 6;

            var dataManager = DataManager.Instance;
            var metaManager = MetaManager.Instance;

            if (dataManager == null || metaManager == null) return;

            var allCosmetics = dataManager.GetAllCosmetics()
                .OrderBy(c => c.Type)
                .ThenBy(c => c.Rarity)
                .ThenBy(c => c.DisplayName)
                .ToList();

            var filteredCosmetics = allCosmetics.Where(c =>
            {
                bool typeMatch = _currentTypeFilter == CosmeticType.None || c.Type == _currentTypeFilter;
                bool rarityMatch = _currentRarityFilter == CosmeticRarity.Common || c.Rarity == _currentRarityFilter;
                bool searchMatch = string.IsNullOrEmpty(_searchText) ||
                    c.DisplayName.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
                    c.Description.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
                    c.Source.Contains(_searchText, StringComparison.OrdinalIgnoreCase);
                bool ownedMatch = !_showOnlyOwned || metaManager.IsCosmeticOwned(c.Id);

                return typeMatch && rarityMatch && searchMatch && ownedMatch;
            }).ToList();

            foreach (var cosmetic in filteredCosmetics)
            {
                var btn = CreateCosmeticGridItem(cosmetic);
                _cosmeticGrid.AddChild(btn);
            }
        }

        private Control CreateCosmeticGridItem(CosmeticData cosmetic)
        {
            var metaManager = MetaManager.Instance;
            bool isOwned = metaManager?.IsCosmeticOwned(cosmetic.Id) ?? false;
            bool isEquipped = metaManager?.IsCosmeticEquipped(cosmetic.Id) ?? false;

            var btn = new Button();
            btn.CustomMinimumSize = new Vector2(100, 130);
            btn.Flat = true;
            btn.TooltipText = $"{cosmetic.DisplayName}\n{cosmetic.Description}";

            var vbox = new VBoxContainer();
            vbox.ThemeOverrideConstants = new Godot.Collections.Dictionary { { "v_separation", 3 } };
            vbox.Alignment = BoxContainer.AlignmentMode.Center;
            btn.AddChild(vbox);

            // 아이콘
            var icon = new TextureRect();
            icon.CustomMinimumSize = new Vector2(64, 64);
            icon.ExpandMode = TextureRect.ExpandModeEnum.KeepSizeCentered;
            icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            if (!string.IsNullOrEmpty(cosmetic.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(cosmetic.IconPath);
                if (texture != null) icon.Texture = texture;
            }
            vbox.AddChild(icon);

            // 희귀도 바
            var rarityBar = new ColorRect();
            rarityBar.CustomMinimumSize = new Vector2(80, 4);
            rarityBar.Color = GetRarityColor(cosmetic.Rarity);
            vbox.AddChild(rarityBar);

            // 타입 표시
            var typeLabel = new Label();
            typeLabel.Text = GetTypeShortName(cosmetic.Type);
            typeLabel.AddThemeFontSizeOverride("font_size", 10);
            typeLabel.AddThemeColorOverride("font_color", GetTypeColor(cosmetic.Type));
            typeLabel.HorizontalAlignment = HorizontalAlignment.Center;
            vbox.AddChild(typeLabel);

            // 이름
            var nameLabel = new Label();
            nameLabel.Text = cosmetic.DisplayName;
            nameLabel.AddThemeFontSizeOverride("font_size", 12);
            nameLabel.AddThemeColorOverride("font_color", isOwned ? Colors.White : Colors.Gray);
            nameLabel.HorizontalAlignment = HorizontalAlignment.Center;
            nameLabel.AutowrapMode = TextServer.AutowrapMode.Word;
            nameLabel.CustomMinimumSize = new Vector2(90, 30);
            vbox.AddChild(nameLabel);

            // 상태
            var statusLabel = new Label();
            if (isEquipped)
            {
                statusLabel.Text = "착용 중";
                statusLabel.AddThemeColorOverride("font_color", new Color(0.3f, 1f, 0.5f, 1f));
            }
            else if (isOwned)
            {
                statusLabel.Text = "보유";
                statusLabel.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.1f, 1f));
            }
            else
            {
                statusLabel.Text = GetSourceName(cosmetic.Source);
                statusLabel.AddThemeColorOverride("font_color", Colors.Gray);
            }
            statusLabel.AddThemeFontSizeOverride("font_size", 10);
            statusLabel.HorizontalAlignment = HorizontalAlignment.Center;
            vbox.AddChild(statusLabel);

            // 스타일
            var style = new StyleBoxFlat();
            style.CornerRadiusTopLeft = 8;
            style.CornerRadiusTopRight = 8;
            style.CornerRadiusBottomLeft = 8;
            style.CornerRadiusBottomRight = 8;

            if (_selectedCosmetic == cosmetic)
            {
                style.BorderWidthTop = 3;
                style.BorderWidthBottom = 3;
                style.BorderWidthLeft = 3;
                style.BorderWidthRight = 3;
                style.BorderColor = new Color(1f, 1f, 0.2f, 1f);
                style.BgColor = new Color(0.2f, 0.2f, 0.3f, 1f);
            }
            else if (isEquipped)
            {
                style.BorderWidthTop = 2;
                style.BorderWidthBottom = 2;
                style.BorderWidthLeft = 2;
                style.BorderWidthRight = 2;
                style.BorderColor = new Color(0.3f, 1f, 0.5f, 1f);
                style.BgColor = new Color(0.1f, 0.2f, 0.15f, 1f);
            }
            else if (isOwned)
            {
                style.BorderWidthTop = 1;
                style.BorderWidthBottom = 1;
                style.BorderWidthLeft = 1;
                style.BorderWidthRight = 1;
                style.BorderColor = GetRarityColor(cosmetic.Rarity);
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
                    SelectCosmetic(cosmetic);
                }
            };

            return btn;
        }

        private void SelectCosmetic(CosmeticData cosmetic)
        {
            _selectedCosmetic = cosmetic;
            UpdateDetailPanel();

            foreach (var child in _cosmeticGrid.GetChildren())
            {
                if (child is Button btn)
                {
                    var vbox = btn.GetNodeOrNull<VBoxContainer>();
                    var nameLabel = vbox?.GetNodeOrNull<Label>();
                    if (nameLabel?.Text == cosmetic.DisplayName)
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
            if (_selectedCosmetic == null)
            {
                _detailPanel.Visible = false;
                return;
            }

            var metaManager = MetaManager.Instance;
            bool isOwned = metaManager?.IsCosmeticOwned(_selectedCosmetic.Id) ?? false;
            bool isEquipped = metaManager?.IsCosmeticEquipped(_selectedCosmetic.Id) ?? false;

            _detailPanel.Visible = true;

            // 아이콘
            if (!string.IsNullOrEmpty(_selectedCosmetic.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(_selectedCosmetic.IconPath);
                if (texture != null) _detailIcon.Texture = texture;
            }

            // 이름
            _detailName.Text = _selectedCosmetic.DisplayName;
            _detailName.AddThemeColorOverride("font_color", GetRarityColor(_selectedCosmetic.Rarity));

            // 타입
            _detailType.Text = GetTypeName(_selectedCosmetic.Type);

            // 희귀도
            _detailRarity.Text = GetRarityName(_selectedCosmetic.Rarity);
            _detailRarity.AddThemeColorOverride("font_color", GetRarityColor(_selectedCosmetic.Rarity));

            // 설명
            _detailDescription.Text = _selectedCosmetic.Description;

            // 획득처
            _detailSource.Text = $"획득처: {GetSourceName(_selectedCosmetic.Source)}";
            if (!string.IsNullOrEmpty(_selectedCosmetic.SeasonId))
            {
                _detailSource.Text += $" (시즌: {_selectedCosmetic.SeasonId})";
            }

            // 보유 상태
            if (isEquipped)
            {
                _ownedStatusLabel.Text = "착용 중";
                _ownedStatusLabel.AddThemeColorOverride("font_color", new Color(0.3f, 1f, 0.5f, 1f));
                _btnEquip.Text = "해제";
                _btnEquip.Visible = true;
                _btnPreview.Visible = false;
            }
            else if (isOwned)
            {
                _ownedStatusLabel.Text = "보유 중";
                _ownedStatusLabel.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.1f, 1f));
                _btnEquip.Text = "착용";
                _btnEquip.Visible = true;
                _btnPreview.Visible = true;
            }
            else
            {
                _ownedStatusLabel.Text = "미보유";
                _ownedStatusLabel.AddThemeColorOverride("font_color", Colors.Gray);
                _btnEquip.Visible = false;
                _btnPreview.Visible = false;
            }
        }

        private void OnSearchTextChanged(string text)
        {
            _searchText = text;
            Refresh();
        }

        private void OnEquipPressed()
        {
            if (_selectedCosmetic == null) return;

            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            bool isEquipped = metaManager.IsCosmeticEquipped(_selectedCosmetic.Id);

            if (isEquipped)
            {
                metaManager.UnequipCosmetic(_selectedCosmetic.Type);
                AudioManager.Instance?.PlayUISound("cosmetic_unequip");
                GameEvents.Instance?.EmitShowTooltip($"{_selectedCosmetic.DisplayName} 해제됨");
            }
            else
            {
                metaManager.EquipCosmetic(_selectedCosmetic.Id);
                AudioManager.Instance?.PlayUISound("cosmetic_equip");
                GameEvents.Instance?.EmitShowToast($"{_selectedCosmetic.DisplayName} 착용 완료!");
            }

            Refresh();
        }

        private void OnPreviewPressed()
        {
            if (_selectedCosmetic == null) return;

            AudioManager.Instance?.PlayUISound("button_click");
            // 프리뷰 씬 열기
            GameEvents.Instance?.EmitShowToast($"프리뷰: {_selectedCosmetic.DisplayName}");
            // TODO: 프리뷰 모달 열기
        }

        private string GetTypeName(CosmeticType type)
        {
            return type switch
            {
                CosmeticType.UnitSkin => "유닛 스킨",
                CosmeticType.BattlefieldSkin => "전장 스킨",
                CosmeticType.Emote => "이모트",
                CosmeticType.Pose => "포즈",
                CosmeticType.Avatar => "아바타",
                CosmeticType.ProfileBorder => "프로필 테두리",
                CosmeticType.ProfileBadge => "프로필 배지",
                CosmeticType.UnitTrail => "유닛 궤적",
                CosmeticType.KillEffect => "처치 이펙트",
                CosmeticType.VictoryPose => "승리 포즈",
                _ => "기타"
            };
        }

        private string GetTypeShortName(CosmeticType type)
        {
            return type switch
            {
                CosmeticType.UnitSkin => "유닛",
                CosmeticType.BattlefieldSkin => "전장",
                CosmeticType.Emote => "이모트",
                CosmeticType.Pose => "포즈",
                CosmeticType.Avatar => "아바타",
                CosmeticType.ProfileBorder => "테두리",
                CosmeticType.ProfileBadge => "배지",
                CosmeticType.UnitTrail => "궤적",
                CosmeticType.KillEffect => "처치",
                CosmeticType.VictoryPose => "승리",
                _ => "기타"
            };
        }

        private Color GetTypeColor(CosmeticType type)
        {
            return type switch
            {
                CosmeticType.UnitSkin => new Color(0.3f, 0.7f, 1f, 1f),
                CosmeticType.BattlefieldSkin => new Color(0.5f, 1f, 0.5f, 1f),
                CosmeticType.Emote => new Color(1f, 0.7f, 0.2f, 1f),
                CosmeticType.Pose => new Color(1f, 0.3f, 0.5f, 1f),
                CosmeticType.Avatar => new Color(0.7f, 0.5f, 1f, 1f),
                CosmeticType.ProfileBorder => new Color(0.5f, 0.8f, 1f, 1f),
                CosmeticType.ProfileBadge => new Color(1f, 0.5f, 1f, 1f),
                CosmeticType.UnitTrail => new Color(1f, 1f, 0.3f, 1f),
                CosmeticType.KillEffect => new Color(1f, 0.3f, 0.3f, 1f),
                CosmeticType.VictoryPose => new Color(0.3f, 1f, 1f, 1f),
                _ => new Color(0.7f, 0.7f, 0.7f, 1f)
            };
        }

        private string GetRarityName(CosmeticRarity rarity)
        {
            return rarity switch
            {
                CosmeticRarity.Common => "일반",
                CosmeticRarity.Uncommon => "고급",
                CosmeticRarity.Rare => "희귀",
                CosmeticRarity.Epic => "영웅",
                CosmeticRarity.Legendary => "전설",
                CosmeticRarity.Mythic => "신화",
                _ => "전체"
            };
        }

        private Color GetRarityColor(CosmeticRarity rarity)
        {
            return rarity switch
            {
                CosmeticRarity.Common => new Color(0.7f, 0.7f, 0.7f, 1f),
                CosmeticRarity.Uncommon => new Color(0.2f, 1f, 0.2f, 1f),
                CosmeticRarity.Rare => new Color(0.2f, 0.5f, 1f, 1f),
                CosmeticRarity.Epic => new Color(0.7f, 0.2f, 1f, 1f),
                CosmeticRarity.Legendary => new Color(1f, 0.5f, 0.1f, 1f),
                CosmeticRarity.Mythic => new Color(1f, 0f, 1f, 1f),
                _ => new Color(1f, 0.95f, 0.3f, 1f)
            };
        }

        private string GetSourceName(CosmeticSource source)
        {
            return source switch
            {
                CosmeticSource.SeasonPassFree => "시즌 패스 (무료)",
                CosmeticSource.SeasonPassPremium => "시즌 패스 (프리미엄)",
                CosmeticSource.Shop => "상점 구매",
                CosmeticSource.Achievement => "업적 보상",
                CosmeticSource.Event => "이벤트 보상",
                CosmeticSource.Prestige => "프레스티지 보상",
                CosmeticSource.Promotion => "프로모션",
                CosmeticSource.DailyLogin => "일일 접속",
                CosmeticSource.Collection => "도감 완성 보상",
                _ => "알 수 없음"
            };
        }
    }
}