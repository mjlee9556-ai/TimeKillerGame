using Godot;
using System;
using TimeKiller.UI.Scenes;

namespace TimeKiller.UI.Components
{
    public partial class RewardCard : Control
    {
        // 시그널
        [Signal] public delegate void OnCardSelectedEventHandler(RewardOption reward, int index);

        // 데이터
        public RewardOption RewardData { get; private set; }
        public int RewardIndex { get; private set; }

        // UI 노드
        private TextureRect _icon;
        private Label _nameLabel;
        private Label _descLabel;
        private ColorRect _rarityGlow;
        private AnimationPlayer _animPlayer;

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
        }

        private void CacheNodes()
        {
            _icon = GetNode<TextureRect>("Icon");
            _nameLabel = GetNode<Label>("NameLabel");
            _descLabel = GetNode<Label>("DescLabel");
            _rarityGlow = GetNode<ColorRect>("RarityGlow");
            _animPlayer = GetNode<AnimationPlayer>("AnimationPlayer");
        }

        private void ConnectSignals()
        {
            GuiInput += OnGuiInput;
        }

        public void Initialize(RewardOption reward, int index)
        {
            RewardData = reward;
            RewardIndex = index;

            // 아이콘
            if (!string.IsNullOrEmpty(reward.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(reward.IconPath);
                if (texture != null)
                {
                    _icon.Texture = texture;
                }
            }

            // 이름
            _nameLabel.Text = reward.DisplayName;

            // 설명 (BBCode 지원)
            _descLabel.Text = reward.Description;

            // 희귀도 글로우
            Color glowColor = GetRarityGlowColor(reward.Rarity);
            _rarityGlow.Color = new Color(glowColor.R, glowColor.G, glowColor.B, 0.3f);

            // 테두리 색상
            AddThemeColorOverride("panel_color", GetRarityPanelColor(reward.Rarity));

            // 등장 애니메이션
            _animPlayer.Play("appear");
        }

        private void OnGuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton mouseEvent && mouseEvent.Pressed && mouseEvent.ButtonIndex == MouseButton.Left)
            {
                OnCardPressed();
            }
        }

        private void OnCardPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            // 선택 효과
            _animPlayer.Play("select");

            EmitSignal(SignalName.OnCardSelected, RewardData, RewardIndex);
        }

        private Color GetRarityGlowColor(UnitRarity rarity)
        {
            return rarity switch
            {
                UnitRarity.Common => new Color(0.7f, 0.7f, 0.7f, 1f),
                UnitRarity.Uncommon => new Color(0.2f, 1f, 0.2f, 1f),
                UnitRarity.Rare => new Color(0.2f, 0.5f, 1f, 1f),
                UnitRarity.Epic => new Color(0.7f, 0.2f, 1f, 1f),
                UnitRarity.Legendary => new Color(1f, 0.5f, 0.1f, 1f),
                UnitRarity.Mythic => new Color(1f, 0f, 1f, 1f),
                _ => new Color(0.7f, 0.7f, 0.7f, 1f)
            };
        }

        private Color GetRarityPanelColor(UnitRarity rarity)
        {
            return rarity switch
            {
                UnitRarity.Common => new Color(0.2f, 0.2f, 0.25f, 1f),
                UnitRarity.Uncommon => new Color(0.15f, 0.25f, 0.15f, 1f),
                UnitRarity.Rare => new Color(0.15f, 0.2f, 0.3f, 1f),
                UnitRarity.Epic => new Color(0.25f, 0.15f, 0.3f, 1f),
                UnitRarity.Legendary => new Color(0.3f, 0.2f, 0.1f, 1f),
                UnitRarity.Mythic => new Color(0.3f, 0.1f, 0.3f, 1f),
                _ => new Color(0.2f, 0.2f, 0.25f, 1f)
            };
        }
    }
}