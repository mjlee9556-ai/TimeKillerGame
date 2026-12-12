using Godot;
using System;
using TimeKiller.Data;

namespace TimeKiller.UI.Components
{
    /// <summary>
    /// 상점 아이템 슬롯 - 아이템 구매, 잠금 기능
    /// </summary>
    [GlobalClass]
    public partial class ShopItemSlot : Control
    {
        // UI 노드
        private TextureRect _icon;
        private Label _nameLabel;
        private Label _typeLabel;
        private Label _rarityLabel;
        private ProgressBar _hpBar;
        private Label _costLabel;
        private Button _buyButton;
        private CheckButton _lockButton;
        private TextureRect _rarityGlow;
        private Label _descriptionLabel;
        private HBoxContainer _tagsContainer;

        // 데이터
        public ItemData ItemData { get; private set; }
        public int Cost { get; private set; }
        public int SlotIndex { get; private set; }
        public bool IsLocked { get; private set; } = false;

        // 이벤트
        public event Action OnBuyRequested;
        public event Action<bool> OnLockToggled;

        public override void _Ready()
        {
            // 노드 캐싱
            _icon = GetNode<TextureRect>("Icon");
            _nameLabel = GetNode<Label>("Info/NameLabel");
            _typeLabel = GetNode<Label>("Info/TypeLabel");
            _rarityLabel = GetNode<Label>("Info/RarityLabel");
            _costLabel = GetNode<Label>("CostContainer/CostLabel");
            _buyButton = GetNode<Button>("CostContainer/BuyButton");
            _lockButton = GetNode<CheckButton>("LockButton");
            _rarityGlow = GetNode<TextureRect>("RarityGlow");
            _descriptionLabel = GetNode<Label>("DescriptionLabel");
            _tagsContainer = GetNode<HBoxContainer>("TagsContainer");

            // 시그널 연결
            _buyButton.Pressed += () => OnBuyRequested?.Invoke();
            _lockButton.Toggled += (pressed) =>
            {
                IsLocked = pressed;
                OnLockToggled?.Invoke(pressed);
            };
        }

        public void Setup(ItemData itemData, int cost, int slotIndex)
        {
            ItemData = itemData;
            Cost = cost;
            SlotIndex = slotIndex;

            // 아이콘 설정 (플레이스홀더)
            _icon.Texture = null; // 추후 리소스 로드

            // 이름 및 희귀도
            _nameLabel.Text = itemData.DisplayName;
            SetRarityColor(itemData.Rarity);

            // 타입
            _typeLabel.Text = GetItemTypeString(itemData.Type);
            _typeLabel.AddThemeColorOverride("font_color", GetTypeColor(itemData.Type));

            // 희귀도 라벨
            _rarityLabel.Text = GetRarityString(itemData.Rarity);

            // 비용
            _costLabel.Text = cost.ToString("N0");

            // 설명
            _descriptionLabel.Text = itemData.Description;

            // 태그 (세트 보너스 등)
            SetupTags(itemData);

            // 잠금 버튼 초기화
            _lockButton.ButtonPressed = IsLocked;
        }

        private void SetRarityColor(Rarity rarity)
        {
            Color color = rarity switch
            {
                Rarity.Common => new Color(0.7f, 0.7f, 0.7f),
                Rarity.Uncommon => new Color(0.2f, 1f, 0.2f),
                Rarity.Rare => new Color(0.2f, 0.5f, 1f),
                Rarity.Epic => new Color(0.7f, 0.2f, 1f),
                Rarity.Legendary => new Color(1f, 0.5f, 0.1f),
                Rarity.Mythic => new Color(1f, 0f, 1f),
                _ => Colors.White
            };

            _nameLabel.AddThemeColorOverride("font_color", color);
            _rarityLabel.AddThemeColorOverride("font_color", color);

            // 글로우 효과
            if (_rarityGlow != null)
            {
                _rarityGlow.Modulate = color;
                _rarityGlow.Visible = rarity >= Rarity.Rare;
            }
        }

        private string GetRarityString(Rarity rarity)
        {
            return rarity switch
            {
                Rarity.Common => "일반",
                Rarity.Uncommon => "고급",
                Rarity.Rare => "희귀",
                Rarity.Epic => "영웅",
                Rarity.Legendary => "전설",
                Rarity.Mythic => "신화",
                _ => ""
            };
        }

        private string GetItemTypeString(ItemType type)
        {
            return type switch
            {
                ItemType.Weapon => "무기",
                ItemType.Armor => "방어구",
                ItemType.Accessory => "장신구",
                ItemType.Consumable => "소모품",
                ItemType.Material => "재료",
                _ => "기타"
            };
        }

        private Color GetTypeColor(ItemType type)
        {
            return type switch
            {
                ItemType.Weapon => new Color(1f, 0.4f, 0.4f),
                ItemType.Armor => new Color(0.4f, 0.7f, 1f),
                ItemType.Accessory => new Color(1f, 0.7f, 0.3f),
                ItemType.Consumable => new Color(0.5f, 1f, 0.5f),
                ItemType.Material => new Color(0.8f, 0.8f, 0.8f),
                _ => Colors.White
            };
        }

        private void SetupTags(ItemData itemData)
        {
            _tagsContainer.ClearChildren();

            // 세트 아이템 태그
            if (!string.IsNullOrEmpty(itemData.SetId))
            {
                var setTag = CreateTag($"세트: {itemData.SetId}", new Color(0.5f, 1f, 0.5f));
                _tagsContainer.AddChild(setTag);
            }

            // 스탯 태그
            if (itemData.BaseStats != null)
            {
                foreach (var stat in itemData.BaseStats)
                {
                    if (stat.Value > 0)
                    {
                        var statTag = CreateTag($"+{stat.Value} {stat.Key}", new Color(0.7f, 0.9f, 1f));
                        _tagsContainer.AddChild(statTag);
                    }
                }
            }
        }

        private Label CreateTag(string text, Color color)
        {
            var tag = new Label();
            tag.Text = text;
            tag.AddThemeFontSizeOverride("font", 11);
            tag.AddThemeColorOverride("font_color", color);
            tag.HorizontalAlignment = HorizontalAlignment.Center;
            tag.VerticalAlignment = VerticalAlignment.Center;
            tag.CustomMinimumSize = new Vector2(0, 20);

            // 태그 배경
            var styleBox = new StyleBoxFlat();
            styleBox.BgColor = new Color(color.R, color.G, color.B, 0.2f);
            styleBox.BorderWidthTop = 1;
            styleBox.BorderWidthBottom = 1;
            styleBox.BorderWidthLeft = 1;
            styleBox.BorderWidthRight = 1;
            styleBox.BorderColor = color;
            styleBox.CornerRadiusTopLeft = 4;
            styleBox.CornerRadiusTopRight = 4;
            styleBox.CornerRadiusBottomLeft = 4;
            styleBox.CornerRadiusBottomRight = 4;
            tag.AddThemeStyleboxOverride("normal", styleBox);

            return tag;
        }

        public void SetLocked(bool locked)
        {
            IsLocked = locked;
            _lockButton.ButtonPressed = locked;
            _buyButton.Disabled = locked;
        }

        public void Clear()
        {
            ItemData = null;
            Cost = 0;
            IsLocked = false;
            _lockButton.ButtonPressed = false;
            _buyButton.Disabled = false;
            Visible = false;
        }
    }
}