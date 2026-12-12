using Godot;
using System;
using TimeKiller.Gameplay;

namespace TimeKiller.UI.Components
{
    /// <summary>
    /// 상점에 표시되는 유닛 슬롯 (구매 버튼 포함)
    /// </summary>
    [GlobalClass]
    public partial class ShopUnitSlot : Control
    {
        // 시그널
        [Signal] public delegate void OnBuyPressedEventHandler(int shopIndex);

        // UI 노드
        private TextureRect _unitIcon;
        private Label _unitName;
        private Label _unitLevel;
        private Label _unitCost;
        private Label _unitRarity;
        private Button _buyButton;
        private ColorRect _rarityGlow;
        private HBoxContainer _synergyTags;

        // 상태
        public int ShopIndex { get; set; } = -1;
        private UnitInstance _currentUnit = null;

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
        }

        private void CacheNodes()
        {
            _unitIcon = GetNode<TextureRect>("UnitIcon");
            _unitName = GetNode<Label>("UnitInfo/UnitName");
            _unitLevel = GetNode<Label>("UnitInfo/UnitLevel");
            _unitCost = GetNode<Label>("CostLabel");
            _unitRarity = GetNode<Label>("RarityLabel");
            _buyButton = GetNode<Button>("BuyButton");
            _rarityGlow = GetNode<ColorRect>("RarityGlow");
            _synergyTags = GetNode<HBoxContainer>("SynergyTags");
        }

        private void ConnectSignals()
        {
            _buyButton.Pressed += () => EmitSignal(SignalName.OnBuyPressed, ShopIndex);
        }

        /// <summary>
        /// 유닛 설정
        /// </summary>
        public void SetUnit(UnitInstance unit)
        {
            _currentUnit = unit;
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            if (_currentUnit == null)
            {
                _unitIcon.Texture = null;
                _unitIcon.Visible = false;
                _unitName.Text = "";
                _unitLevel.Text = "";
                _unitCost.Text = "";
                _unitRarity.Text = "";
                _buyButton.Disabled = true;
                _rarityGlow.Visible = false;
                _synergyTags.GetChildren().ToList().ForEach(c => c.QueueFree());
                return;
            }

            var data = _currentUnit.Data;
            var stats = _currentUnit.GetComputedStats();

            // 아이콘
            if (!string.IsNullOrEmpty(data.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(data.IconPath);
                if (texture != null)
                {
                    _unitIcon.Texture = texture;
                    _unitIcon.Visible = true;
                }
            }
            else
            {
                _unitIcon.Visible = false;
            }

            // 이름 (희귀도 색상)
            _unitName.Text = data.DisplayName;
            _unitName.AddThemeColorOverride("font_color", GetRarityColor(data.Rarity));

            // 레벨/별
            _unitLevel.Text = $"Lv.{_currentUnit.Level} ★{_currentUnit.Stars}";
            _unitLevel.AddThemeColorOverride("font_color", GetStarColor(_currentUnit.Stars));

            // 비용
            int cost = CalculateUnitCost(_currentUnit);
            _unitCost.Text = $"{cost}G";
            _unitCost.AddThemeColorOverride("font_color", Colors.Gold);

            // 희귀도 표시
            _unitRarity.Text = data.Rarity.ToString();
            _unitRarity.AddThemeColorOverride("font_color", GetRarityColor(data.Rarity));

            // 희귀도 글로우
            _rarityGlow.Visible = true;
            _rarityGlow.Color = new Color(GetRarityColor(data.Rarity).R, GetRarityColor(data.Rarity).G, GetRarityColor(data.Rarity).B, 0.3f);

            // 구매 버튼 활성화 (골드 확인)
            var runManager = RunManager.Instance;
            if (runManager != null)
            {
                _buyButton.Disabled = runManager.Gold < cost;
            }

            // 시너지 태그 표시
            UpdateSynergyTags(data);
        }

        private int CalculateUnitCost(UnitInstance unit)
        {
            // 기본 비용 * 레벨 * 희귀도 배수
            float rarityMultiplier = unit.Data.Rarity switch
            {
                UnitRarity.Common => 1.0f,
                UnitRarity.Uncommon => 1.5f,
                UnitRarity.Rare => 2.5f,
                UnitRarity.Epic => 4.0f,
                UnitRarity.Legendary => 7.0f,
                UnitRarity.Mythic => 12.0f,
                _ => 1.0f
            };

            int baseCost = unit.Data.BaseCost;
            int levelMultiplier = unit.Level;
            int starMultiplier = unit.Stars == 1 ? 1 : (unit.Stars == 2 ? 3 : 9);

            return Mathf.RoundToInt(baseCost * rarityMultiplier * levelMultiplier * starMultiplier);
        }

        private void UpdateSynergyTags(UnitData data)
        {
            _synergyTags.GetChildren().ToList().ForEach(c => c.QueueFree());

            foreach (var synergyId in data.SynergyIds)
            {
                var synergyData = DataManager.Instance?.GetSynergy(synergyId);
                if (synergyData != null)
                {
                    var tag = new Label();
                    tag.Text = synergyData.DisplayName;
                    tag.AddThemeColorOverride("font_color", Colors.LightYellow);
                    tag.AddThemeFontSizeOverride("font_size", 12);
                    tag.CustomMinimumSize = new Vector2(0, 20);
                    tag.HorizontalAlignment = HorizontalAlignment.Center;

                    // 배경 패널
                    var panel = new PanelContainer();
                    panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
                    {
                        BgColor = new Color(0.2f, 0.15f, 0.05f, 0.8f),
                        BorderWidthBottom = 1,
                        BorderWidthTop = 1,
                        BorderWidthLeft = 1,
                        BorderWidthRight = 1,
                        BorderColor = new Color(0.5f, 0.4f, 0.1f, 1),
                        CornerRadiusBottomLeft = 4,
                        CornerRadiusBottomRight = 4,
                        CornerRadiusTopLeft = 4,
                        CornerRadiusTopRight = 4
                    });
                    panel.AddChild(tag);
                    panel.CustomMinimumSize = new Vector2(80, 24);

                    _synergyTags.AddChild(panel);
                }
            }
        }

        private Color GetRarityColor(UnitRarity rarity)
        {
            return rarity switch
            {
                UnitRarity.Common => Colors.White,
                UnitRarity.Uncommon => new Color(0.3f, 1f, 0.3f),
                UnitRarity.Rare => new Color(0.3f, 0.6f, 1f),
                UnitRarity.Epic => new Color(0.8f, 0.3f, 1f),
                UnitRarity.Legendary => new Color(1f, 0.8f, 0.2f),
                UnitRarity.Mythic => new Color(1f, 0.3f, 0.3f),
                _ => Colors.White
            };
        }

        private Color GetStarColor(int stars)
        {
            return stars switch
            {
                1 => Colors.White,
                2 => new Color(0.3f, 1f, 0.3f),
                3 => new Color(0.3f, 0.6f, 1f),
                _ => Colors.White
            };
        }
    }
}