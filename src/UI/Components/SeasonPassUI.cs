using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Meta;
using TimeKiller.Data;

namespace TimeKiller.UI.Components
{
    public partial class SeasonPassUI : Control
    {
        // UI 참조
        private Label _seasonNameLabel;
        private Label _seasonDescLabel;
        private Label _timeRemainingLabel;
        private ProgressBar _levelProgressBar;
        private Label _currentLevelLabel;
        private Label _xpLabel;
        private Button _btnBuyPremium;
        private Label _premiumPriceLabel;
        private HBoxContainer _rewardTrack;
        private ScrollContainer _trackScroll;
        private Panel _rewardDetailPanel;
        private Label _detailName;
        private Label _detailDesc;
        private Button _btnClaimFree;
        private Button _btnClaimPremium;
        private AnimationPlayer _animPlayer;

        // 상태
        private SeasonData _currentSeason = null;
        private int _currentLevel = 1;
        private int _currentXP = 0;
        private int _xpForNextLevel = 1000;
        private bool _hasPremium = false;
        private int _selectedLevel = 1;
        private bool _isFreeReward = true;

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
        }

        public void Initialize()
        {
            LoadCurrentSeason();
            Refresh();
        }

        private void CacheNodes()
        {
            _seasonNameLabel = GetNode<Label>("SeasonNameLabel");
            _seasonDescLabel = GetNode<Label>("SeasonDescLabel");
            _timeRemainingLabel = GetNode<Label>("TimeRemainingLabel");
            _levelProgressBar = GetNode<ProgressBar>("LevelProgressBar");
            _currentLevelLabel = GetNode<Label>("CurrentLevelLabel");
            _xpLabel = GetNode<Label>("XPLabel");
            _btnBuyPremium = GetNode<Button>("BtnBuyPremium");
            _premiumPriceLabel = GetNode<Label>("PremiumPriceLabel");
            _trackScroll = GetNode<ScrollContainer>("TrackScroll");
            _rewardTrack = GetNode<HBoxContainer>("TrackScroll/RewardTrack");
            _rewardDetailPanel = GetNode<Panel>("RewardDetailPanel");
            _detailName = GetNode<Label>("RewardDetailPanel/DetailName");
            _detailDesc = GetNode<Label>("RewardDetailPanel/DetailDesc");
            _btnClaimFree = GetNode<Button>("RewardDetailPanel/BtnClaimFree");
            _btnClaimPremium = GetNode<Button>("RewardDetailPanel/BtnClaimPremium");
            _animPlayer = GetNode<AnimationPlayer>("AnimationPlayer");
        }

        private void ConnectSignals()
        {
            _btnBuyPremium.Pressed += OnBuyPremiumPressed;
            _btnClaimFree.Pressed += OnClaimFreePressed;
            _btnClaimPremium.Pressed += OnClaimPremiumPressed;
        }

        private void LoadCurrentSeason()
        {
            var seasonManager = SeasonPassManager.Instance;
            var dataManager = DataManager.Instance;

            if (seasonManager == null || dataManager == null) return;

            _currentSeason = dataManager.GetCurrentSeason();
            if (_currentSeason == null)
            {
                // 첫 번째 시즌 사용
                var seasons = dataManager.GetAllSeasons();
                if (seasons.Count > 0) _currentSeason = seasons[0];
            }

            if (_currentSeason != null)
            {
                _currentLevel = seasonManager.CurrentSeasonLevel;
                _currentXP = seasonManager.CurrentSeasonXP;
                _hasPremium = seasonManager.HasPremiumPass;

                // 다음 레벨까지 필요 XP 계산
                _xpForNextLevel = CalculateXPForLevel(_currentLevel + 1);
            }
        }

        public void Refresh()
        {
            LoadCurrentSeason();
            UpdateSeasonInfo();
            UpdateProgress();
            BuildRewardTrack();
            UpdateDetailPanel();
        }

        private void UpdateSeasonInfo()
        {
            if (_currentSeason == null) return;

            _seasonNameLabel.Text = _currentSeason.DisplayName;
            _seasonDescLabel.Text = _currentSeason.Description;

            // 남은 시간 계산
            TimeSpan remaining = _currentSeason.EndDate - DateTime.UtcNow;
            if (remaining.TotalSeconds > 0)
            {
                _timeRemainingLabel.Text = $"남은 시간: {remaining.Days}일 {remaining.Hours}시간 {remaining.Minutes}분";
                _timeRemainingLabel.AddThemeColorOverride("font_color", remaining.TotalDays < 7 ? Colors.Red : Colors.White);
            }
            else
            {
                _timeRemainingLabel.Text = "[color=#ff4444]시즌 종료됨[/color]";
                _timeRemainingLabel.BbcodeEnabled = true;
            }

            // 프리미엄 패스 버튼
            if (_hasPremium)
            {
                _btnBuyPremium.Text = "프리미엄 패스 보유 중";
                _btnBuyPremium.Disabled = true;
                _premiumPriceLabel.Text = "";
            }
            else
            {
                _btnBuyPremium.Text = "프리미엄 패스 구매";
                _btnBuyPremium.Disabled = false;
                _premiumPriceLabel.Text = "₩ 12,000"; // 실제로는 IAP 연동
            }
        }

        private void UpdateProgress()
        {
            _currentLevelLabel.Text = $"Lv. {_currentLevel} / {_currentSeason?.MaxLevel ?? 50}";

            int xpForCurrent = CalculateXPForLevel(_currentLevel);
            int xpForNext = CalculateXPForLevel(_currentLevel + 1);
            int xpInLevel = _currentXP - xpForCurrent;
            int xpNeeded = xpForNext - xpForCurrent;

            float progress = xpNeeded > 0 ? (float)xpInLevel / xpNeeded : 1f;
            _levelProgressBar.Value = Mathf.Clamp(progress * 100f, 0f, 100f);

            _xpLabel.Text = $"{xpInLevel:N0} / {xpNeeded:N0} XP";
        }

        private void BuildRewardTrack()
        {
            _rewardTrack.GetChildren().ToList().ForEach(c => c.QueueFree());

            if (_currentSeason == null) return;

            var seasonManager = SeasonPassManager.Instance;
            if (seasonManager == null) return;

            int maxLevel = _currentSeason.MaxLevel;

            // 레벨별 보상 노드 생성 (스크롤 성능을 위해 보이는 것만 생성하는 방식도 고려)
            for (int level = 1; level <= maxLevel; level++)
            {
                var freeReward = _currentSeason.FreeTrackRewards.FirstOrDefault(r => r.Level == level);
                var premiumReward = _currentSeason.PremiumTrackRewards.FirstOrDefault(r => r.Level == level);

                if (freeReward != null || premiumReward != null)
                {
                    var trackNode = CreateLevelTrackNode(level, freeReward, premiumReward);
                    _rewardTrack.AddChild(trackNode);
                }
            }

            // 현재 레벨로 스크롤
            CallDeferred(nameof(ScrollToCurrentLevel));
        }

        private void ScrollToCurrentLevel()
        {
            // 현재 레벨 위치로 스크롤 (대략적 계산)
            float scrollPos = (_currentLevel - 1) * 140f; // 노드당 약 140픽셀
            _trackScroll.ScrollHorizontal = (int)scrollPos;
        }

        private Control CreateLevelTrackNode(int level, SeasonRewardData freeReward, SeasonRewardData premiumReward)
        {
            var seasonManager = SeasonPassManager.Instance;

            bool freeClaimed = seasonManager.IsRewardClaimed(level, false);
            bool premiumClaimed = seasonManager.IsRewardClaimed(level, true);
            bool freeAvailable = level <= _currentLevel && !freeClaimed;
            bool premiumAvailable = _hasPremium && level <= _currentLevel && !premiumClaimed;

            var container = new VBoxContainer();
            container.CustomMinimumSize = new Vector2(120, 280);
            container.ThemeOverrideConstants = new Godot.Collections.Dictionary { { "v_separation", 5 } };
            container.Alignment = BoxContainer.AlignmentMode.Center;

            // 레벨 번호
            var levelLabel = new Label();
            levelLabel.Text = level.ToString();
            levelLabel.AddThemeFontSizeOverride("font_size", 18);
            levelLabel.AddThemeColorOverride("font_color", level == _currentLevel ? new Color(1f, 0.85f, 0.1f, 1f) : Colors.White);
            levelLabel.HorizontalAlignment = HorizontalAlignment.Center;
            container.AddChild(levelLabel);

            // 무료 보상
            var freePanel = CreateRewardSlot(freeReward, freeClaimed, freeAvailable, false, level);
            container.AddChild(freePanel);

            // 구분선
            var separator = new HSeparator();
            separator.CustomMinimumSize = new Vector2(100, 4);
            container.AddChild(separator);

            // 프리미엄 보상
            var premiumPanel = CreateRewardSlot(premiumReward, premiumClaimed, premiumAvailable, true, level);
            container.AddChild(premiumPanel);

            // 잠금 오버레이 (프리미엄 미보유 시)
            if (!_hasPremium && premiumReward != null)
            {
                var lockOverlay = new ColorRect();
                lockOverlay.Color = new Color(0, 0, 0, 0.7f);
                lockOverlay.CustomMinimumSize = new Vector2(110, 120);
                lockOverlay.MouseFilter = Control.MouseFilterEnum.Ignore;
                premiumPanel.AddChild(lockOverlay);

                var lockIcon = new TextureRect();
                lockIcon.CustomMinimumSize = new Vector2(32, 32);
                lockIcon.Position = new Vector2(39, 44);
                lockIcon.Texture = ResourceLoader.Load<Texture2D>("res://assets/ui/lock_gold.png");
                premiumPanel.AddChild(lockIcon);
            }

            return container;
        }

        private Control CreateRewardSlot(SeasonRewardData reward, bool claimed, bool available, bool isPremium, int level)
        {
            var panel = new Panel();
            panel.CustomMinimumSize = new Vector2(110, 120);

            var style = new StyleBoxFlat();
            style.CornerRadiusTopLeft = 8;
            style.CornerRadiusTopRight = 8;
            style.CornerRadiusBottomLeft = 8;
            style.CornerRadiusBottomRight = 8;

            if (claimed)
            {
                style.BgColor = new Color(0.15f, 0.25f, 0.15f, 1f);
                style.BorderWidthTop = 2;
                style.BorderWidthBottom = 2;
                style.BorderWidthLeft = 2;
                style.BorderWidthRight = 2;
                style.BorderColor = new Color(0.3f, 0.7f, 0.3f, 1f);
            }
            else if (available)
            {
                style.BgColor = new Color(0.2f, 0.2f, 0.3f, 1f);
                style.BorderWidthTop = 3;
                style.BorderWidthBottom = 3;
                style.BorderWidthLeft = 3;
                style.BorderWidthRight = 3;
                style.BorderColor = isPremium ? new Color(1f, 0.85f, 0.1f, 1f) : new Color(0.3f, 1f, 0.5f, 1f);
            }
            else
            {
                style.BgColor = new Color(0.15f, 0.15f, 0.2f, 1f);
                style.BorderWidthTop = 1;
                style.BorderWidthBottom = 1;
                style.BorderWidthLeft = 1;
                style.BorderWidthRight = 1;
                style.BorderColor = new Color(0.3f, 0.3f, 0.4f, 1f);
            }
            panel.AddThemeStyleboxOverride("panel", style);

            var vbox = new VBoxContainer();
            vbox.ThemeOverrideConstants = new Godot.Collections.Dictionary { { "v_separation", 3 } };
            vbox.Alignment = BoxContainer.AlignmentMode.Center;
            panel.AddChild(vbox);

            // 희귀도 표시
            if (reward != null && reward.Rewards.Count > 0)
            {
                var firstReward = reward.Rewards[0];
                var rarityColor = GetRewardRarityColor(firstReward.Type, firstReward.Id);

                var rarityBar = new ColorRect();
                rarityBar.CustomMinimumSize = new Vector2(80, 4);
                rarityBar.Color = rarityColor;
                vbox.AddChild(rarityBar);
            }

            // 아이콘
            var icon = new TextureRect();
            icon.CustomMinimumSize = new Vector2(50, 50);
            icon.ExpandMode = TextureRect.ExpandModeEnum.KeepSizeCentered;
            icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;

            if (reward != null && reward.Rewards.Count > 0)
            {
                var firstReward = reward.Rewards[0];
                icon.Texture = LoadRewardIcon(firstReward.Type, firstReward.Id);
                icon.TooltipText = GetRewardTooltip(reward);
            }
            else
            {
                icon.Texture = ResourceLoader.Load<Texture2D>("res://assets/ui/empty_slot.png");
            }
            vbox.AddChild(icon);

            // 수량
            if (reward != null && reward.Rewards.Count > 0)
            {
                var firstReward = reward.Rewards[0];
                if (firstReward.Amount > 1)
                {
                    var amountLabel = new Label();
                    amountLabel.Text = $"x{firstReward.Amount}";
                    amountLabel.AddThemeFontSizeOverride("font_size", 12);
                    amountLabel.AddThemeColorOverride("font_color", Colors.White);
                    amountLabel.AddThemeColorOverride("outline_color", Colors.Black);
                    amountLabel.ThemeOverrideConstants = new Godot.Collections.Dictionary { { "outline_size", 2 } };
                    vbox.AddChild(amountLabel);
                }
            }

            // 획득/클리어 표시
            if (claimed)
            {
                var checkIcon = new TextureRect();
                checkIcon.CustomMinimumSize = new Vector2(24, 24);
                checkIcon.Texture = ResourceLoader.Load<Texture2D>("res://assets/ui/checkmark.png");
                checkIcon.Modulate = new Color(0.3f, 1f, 0.3f, 1f);
                vbox.AddChild(checkIcon);
            }
            else if (available)
            {
                var claimLabel = new Label();
                claimLabel.Text = isPremium ? "[color=#ffdd00]수령 가능[/color]" : "[color=#00ff88]수령 가능[/color]";
                claimLabel.BbcodeEnabled = true;
                claimLabel.AddThemeFontSizeOverride("font_size", 10);
                claimLabel.HorizontalAlignment = HorizontalAlignment.Center;
                vbox.AddChild(claimLabel);
            }

            // 클릭 이벤트
            panel.GuiInput += (evt) =>
            {
                if (evt is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                {
                    SelectReward(level, isPremium, reward);
                }
            };

            return panel;
        }

        private Texture2D LoadRewardIcon(RewardType type, string id)
        {
            var dataManager = DataManager.Instance;

            return type switch
            {
                RewardType.Unit => dataManager?.GetUnit(id)?.IconPath != null ?
                    ResourceLoader.Load<Texture2D>(dataManager.GetUnit(id).IconPath) : null,
                RewardType.Item => dataManager?.GetItem(id)?.IconPath != null ?
                    ResourceLoader.Load<Texture2D>(dataManager.GetItem(id).IconPath) : null,
                RewardType.Gold => ResourceLoader.Load<Texture2D>("res://assets/ui/gold_icon.png"),
                RewardType.Essence => ResourceLoader.Load<Texture2D>("res://assets/ui/essence_icon.png"),
                RewardType.Skill => dataManager?.GetSkill(id)?.IconPath != null ?
                    ResourceLoader.Load<Texture2D>(dataManager.GetSkill(id).IconPath) : null,
                RewardType.Cosmetic => ResourceLoader.Load<Texture2D>("res://assets/ui/cosmetic_icon.png"),
                _ => ResourceLoader.Load<Texture2D>("res://assets/ui/default_icon.png")
            };
        }

        private string GetRewardTooltip(SeasonRewardData reward)
        {
            if (reward == null || reward.Rewards.Count == 0) return "";

            var texts = reward.Rewards.Select(r =>
            {
                string name = r.Type switch
                {
                    RewardType.Unit => DataManager.Instance?.GetUnit(r.Id)?.DisplayName ?? r.Id,
                    RewardType.Item => DataManager.Instance?.GetItem(r.Id)?.DisplayName ?? r.Id,
                    RewardType.Skill => DataManager.Instance?.GetSkill(r.Id)?.DisplayName ?? r.Id,
                    _ => r.Type.ToString()
                };
                return $"{name} x{r.Amount}";
            });

            return string.Join("\n", texts);
        }

        private Color GetRewardRarityColor(RewardType type, string id)
        {
            var dataManager = DataManager.Instance;

            return type switch
            {
                RewardType.Unit => GetUnitRarityColor(dataManager?.GetUnit(id)?.Rarity ?? UnitRarity.Common),
                RewardType.Item => GetItemRarityColor(dataManager?.GetItem(id)?.Rarity ?? ItemRarity.Common),
                RewardType.Skill => new Color(0.2f, 0.8f, 1f, 1f),
                RewardType.Cosmetic => new Color(1f, 0.85f, 0.1f, 1f),
                RewardType.Gold => new Color(1f, 0.85f, 0.1f, 1f),
                RewardType.Essence => new Color(0.5f, 0.3f, 1f, 1f),
                _ => new Color(0.7f, 0.7f, 0.7f, 1f)
            };
        }

        private Color GetUnitRarityColor(UnitRarity rarity)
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

        private Color GetItemRarityColor(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Common => new Color(0.7f, 0.7f, 0.7f, 1f),
                ItemRarity.Uncommon => new Color(0.2f, 1f, 0.2f, 1f),
                ItemRarity.Rare => new Color(0.2f, 0.5f, 1f, 1f),
                ItemRarity.Epic => new Color(0.7f, 0.2f, 1f, 1f),
                ItemRarity.Legendary => new Color(1f, 0.5f, 0.1f, 1f),
                ItemRarity.Mythic => new Color(1f, 0f, 1f, 1f),
                _ => new Color(0.7f, 0.7f, 0.7f, 1f)
            };
        }

        private void SelectReward(int level, bool isPremium, SeasonRewardData reward)
        {
            _selectedLevel = level;
            _isFreeReward = !isPremium;
            UpdateDetailPanel();
        }

        private void UpdateDetailPanel()
        {
            if (_currentSeason == null) return;

            var rewardData = _isFreeReward
                ? _currentSeason.FreeTrackRewards.FirstOrDefault(r => r.Level == _selectedLevel)
                : _currentSeason.PremiumTrackRewards.FirstOrDefault(r => r.Level == _selectedLevel);

            if (rewardData == null || rewardData.Rewards.Count == 0)
            {
                _rewardDetailPanel.Visible = false;
                return;
            }

            var seasonManager = SeasonPassManager.Instance;
            bool claimed = seasonManager?.IsRewardClaimed(_selectedLevel, !_isFreeReward) ?? true;
            bool available = _selectedLevel <= _currentLevel && !claimed;
            bool isPremiumTrack = !_isFreeReward;

            _rewardDetailPanel.Visible = true;

            var firstReward = rewardData.Rewards[0];
            string name = firstReward.Type switch
            {
                RewardType.Unit => DataManager.Instance?.GetUnit(firstReward.Id)?.DisplayName ?? firstReward.Id,
                RewardType.Item => DataManager.Instance?.GetItem(firstReward.Id)?.DisplayName ?? firstReward.Id,
                RewardType.Skill => DataManager.Instance?.GetSkill(firstReward.Id)?.DisplayName ?? firstReward.Id,
                _ => firstReward.Type.ToString()
            };

            _detailName.Text = $"{(_isFreeReward ? "무료" : "프리미엄")} 보상 - Lv.{_selectedLevel}: {name}";
            _detailDesc.Text = GetRewardTooltip(rewardData);

            // 버튼 상태
            _btnClaimFree.Visible = _isFreeReward;
            _btnClaimPremium.Visible = !_isFreeReward;

            Button claimBtn = _isFreeReward ? _btnClaimFree : _btnClaimPremium;
            claimBtn.Disabled = !available || claimed;
            claimBtn.Text = claimed ? "이미 수령함" : (available ? "수령하기" : "레벨 부족");

            if (isPremiumTrack && !_hasPremium)
            {
                claimBtn.Disabled = true;
                claimBtn.Text = "프리미엄 필요";
            }
        }

        private void OnClaimFreePressed()
        {
            ClaimReward(true);
        }

        private void OnClaimPremiumPressed()
        {
            ClaimReward(false);
        }

        private void ClaimReward(bool isFree)
        {
            var seasonManager = SeasonPassManager.Instance;
            if (seasonManager == null) return;

            if (seasonManager.ClaimReward(_selectedLevel, !isFree))
            {
                AudioManager.Instance?.PlayUISound("reward_claim");
                GameEvents.Instance?.EmitShowToast("보상을 수령했습니다!");
                Refresh();
            }
        }

        private void OnBuyPremiumPressed()
        {
            // TODO: IAP 연동
            AudioManager.Instance?.PlayUISound("button_click");
            GameEvents.Instance?.EmitShowTooltip("구매 기능은 추후 구현 예정입니다.");
        }

        private int CalculateXPForLevel(int level)
        {
            if (_currentSeason == null) return 0;
            if (level <= 1) return 0;

            double baseXP = _currentSeason.XpPerLevel;
            double growth = _currentSeason.XpGrowth;
            double total = 0;

            for (int i = 1; i < level; i++)
            {
                total += baseXP * Math.Pow(growth, i - 1);
            }

            return (long)total;
        }
    }
}