using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using TimeKiller.Core;
using TimeKiller.Meta;
using TimeKiller.Data;

namespace TimeKiller.UI.Components
{
    public partial class PrestigeUI : Control
    {
        // UI 참조
        private Label _currentPrestigeLabel;
        private Label _prestigePointsLabel;
        private Label _nextPrestigeReqLabel;
        private ProgressBar _progressBar;
        private Label _progressLabel;
        private VBoxContainer _bonusList;
        private VBoxContainer _perkList;
        private Button _btnPrestige;
        private Button _btnPrestigeConfirm;
        private Panel _confirmPanel;
        private Label _confirmWarningLabel;
        private AnimationPlayer _animPlayer;

        // 상태
        private int _currentPrestige = 0;
        private long _prestigePoints = 0;
        private long _nextPrestigeRequirement = 0;

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
        }

        public void Initialize()
        {
            Refresh();
        }

        private void CacheNodes()
        {
            _currentPrestigeLabel = GetNode<Label>("CurrentPrestigeLabel");
            _prestigePointsLabel = GetNode<Label>("PrestigePointsLabel");
            _nextPrestigeReqLabel = GetNode<Label>("NextPrestigeReqLabel");
            _progressBar = GetNode<ProgressBar>("ProgressBar");
            _progressLabel = GetNode<Label>("ProgressLabel");
            _bonusList = GetNode<VBoxContainer>("BonusList");
            _perkList = GetNode<VBoxContainer>("PerkList");
            _btnPrestige = GetNode<Button>("BtnPrestige");
            _confirmPanel = GetNode<Panel>("ConfirmPanel");
            _confirmWarningLabel = GetNode<Label>("ConfirmPanel/WarningLabel");
            _btnPrestigeConfirm = GetNode<Button>("ConfirmPanel/BtnConfirm");
            _animPlayer = GetNode<AnimationPlayer>("AnimationPlayer");
        }

        private void ConnectSignals()
        {
            _btnPrestige.Pressed += OnPrestigePressed;
            _btnPrestigeConfirm.Pressed += OnPrestigeConfirmPressed;

            var cancelBtn = _confirmPanel.GetNode<Button>("BtnCancel");
            cancelBtn.Pressed += OnPrestigeCancelPressed;
        }

        public void Refresh()
        {
            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            _currentPrestige = metaManager.PrestigeLevel;
            _prestigePoints = metaManager.PrestigePoints;

            // 다음 프레스티지 요구량 계산
            _nextPrestigeRequirement = CalculateNextPrestigeRequirement(_currentPrestige);

            UpdateMainInfo();
            UpdateProgress();
            UpdateBonuses();
            UpdatePerks();
        }

        private void UpdateMainInfo()
        {
            _currentPrestigeLabel.Text = $"프레스티지 {_currentPrestige}";
            _prestigePointsLabel.Text = $"프레스티지 포인트: {_prestigePoints:N0}";
            _nextPrestigeReqLabel.Text = $"다음 프레스티지 필요: {_nextPrestigeRequirement:N0} 에센스 (총 획득)";

            // 프레스티지 버튼 활성화 조건
            var metaManager = MetaManager.Instance;
            bool canPrestige = metaManager != null && metaManager.TotalEssenceLifetime >= _nextPrestigeRequirement && _currentPrestige < 100;
            _btnPrestige.Disabled = !canPrestige;
            _btnPrestige.Text = canPrestige ? "프레스티지 진행" : "조건 미달";
        }

        private void UpdateProgress()
        {
            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            long lifetimeEssence = metaManager.TotalEssenceLifetime;
            float progress = Mathf.Clamp((float)lifetimeEssence / _nextPrestigeRequirement, 0f, 1f);

            _progressBar.Value = progress * 100f;
            _progressLabel.Text = $"{lifetimeEssence:N0} / {_nextPrestigeRequirement:N0} ({progress * 100f:F1}%)";
        }

        private void UpdateBonuses()
        {
            _bonusList.GetChildren().ToList().ForEach(c => c.QueueFree());

            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            // 프레스티지 보너스 계산
            float globalMultiplier = 1f + _currentPrestige * 0.1f; // 프레스티지당 10% 증가
            float goldBonus = 1f + _currentPrestige * 0.05f; // 5% per prestige
            float essenceBonus = 1f + _currentPrestige * 0.08f; // 8% per prestige
            float expBonus = 1f + _currentPrestige * 0.1f; // 10% per prestige
            float dropRateBonus = 1f + _currentPrestige * 0.03f; // 3% per prestige
            float offlineBonus = 1f + _currentPrestige * 0.15f; // 15% per prestige

            var bonuses = new List<(string, string, Color)>
            {
                ("전체 생산량", $"+{(_currentPrestige * 10):N0}%", new Color(0.3f, 1f, 0.5f, 1f)),
                ("골드 획득량", $"+{(_currentPrestige * 5):N0}%", new Color(1f, 0.85f, 0.1f, 1f)),
                ("정수 획득량", $"+{(_currentPrestige * 8):N0}%", new Color(0.5f, 0.3f, 1f, 1f)),
                ("경험치 획득량", $"+{(_currentPrestige * 10):N0}%", new Color(0.3f, 0.7f, 1f, 1f)),
                ("아이템 드랍률", $"+{(_currentPrestige * 3):N0}%", new Color(1f, 0.5f, 0.2f, 1f)),
                ("오프라인 보상", $"+{(_currentPrestige * 15):N0}%", new Color(0.7f, 0.5f, 1f, 1f))
            };

            foreach (var (name, value, color) in bonuses)
            {
                var item = CreateBonusItem(name, value, color);
                _bonusList.AddChild(item);
            }

            // 다음 프레스티지 시 보너스 미리보기
            if (_currentPrestige < 100)
            {
                var nextLabel = new Label();
                nextLabel.Text = $"[color=#ffaa00]다음 프레스티지 시 추가 보너스: 전체 +10%, 골드 +5%, 정수 +8%...[/color]";
                nextLabel.BbcodeEnabled = true;
                nextLabel.AddThemeFontSizeOverride("font_size", 14);
                nextLabel.HorizontalAlignment = HorizontalAlignment.Center;
                nextLabel.CustomMinimumSize = new Vector2(0, 30);
                _bonusList.AddChild(nextLabel);
            }
        }

        private Control CreateBonusItem(string name, string value, Color color)
        {
            var container = new HBoxContainer();
            container.CustomMinimumSize = new Vector2(0, 35);

            var nameLabel = new Label();
            nameLabel.Text = name;
            nameLabel.AddThemeFontSizeOverride("font_size", 16);
            nameLabel.CustomMinimumSize = new Vector2(150, 0);
            container.AddChild(nameLabel);

            var valueLabel = new Label();
            valueLabel.Text = value;
            valueLabel.AddThemeFontSizeOverride("font_size", 16);
            valueLabel.AddThemeColorOverride("font_color", color);
            valueLabel.HorizontalAlignment = HorizontalAlignment.Right;
            valueLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            container.AddChild(valueLabel);

            return container;
        }

        private void UpdatePerks()
        {
            _perkList.GetChildren().ToList().ForEach(c => c.QueueFree());

            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            // 프레스티지 특전 (마일스톤)
            var perks = new List<(int level, string name, string desc, bool unlocked)>
            {
                (1, "첫 번째 프레스티지", "프레스티지 시스템 해금, 기본 보너스 적용", _currentPrestige >= 1),
                (3, "고급 건물 해금", "마법부여 탑, 고서 도서관 건설 가능", _currentPrestige >= 3),
                (5, "영웅의 유산", "시작 골드 +5000, 시작 정수 +100", _currentPrestige >= 5),
                (10, "고대의 축복", "희귀 유닛 등장률 +2%, 전설 유닛 등장률 +0.5%", _currentPrestige >= 10),
                (15, "마스터리 확장", "모든 마스터리 최대 레벨 +3", _currentPrestige >= 15),
                (20, "차원의 문", "소환진 건물 해금, 소환 유닛 강화", _currentPrestige >= 20),
                (25, "전설의 시작", "시작 시 전설 등급 유닛 1개 지급", _currentPrestige >= 25),
                (30, "신화의 영역", "신화 등급 유닛 등장 가능, 신화 시너지 해금", _currentPrestige >= 30),
                (40, "초월자", "모든 스탯 +20%, 최대 유닛 레벨 +10", _currentPrestige >= 40),
                (50, "시간의 지배자", "전투 속도 최대 16배, 오프라인 시간 무제한", _currentPrestige >= 50)
            };

            foreach (var (level, name, desc, unlocked) in perks)
            {
                var item = CreatePerkItem(level, name, desc, unlocked);
                _perkList.AddChild(item);
            }
        }

        private Control CreatePerkItem(int level, string name, string desc, bool unlocked)
        {
            var container = new Panel();
            container.CustomMinimumSize = new Vector2(0, 60);
            container.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = unlocked ? new Color(0.15f, 0.2f, 0.15f, 1f) : new Color(0.15f, 0.15f, 0.15f, 1f),
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderColor = unlocked ? new Color(0.3f, 0.6f, 0.3f, 1f) : new Color(0.3f, 0.3f, 0.3f, 1f),
                CornerRadiusTopLeft = 8,
                CornerRadiusTopRight = 8,
                CornerRadiusBottomLeft = 8,
                CornerRadiusBottomRight = 8
            });

            var hbox = new HBoxContainer();
            hbox.ThemeOverrideConstants = new Godot.Collections.Dictionary { { "h_separation", 15 } };
            container.AddChild(hbox);

            // 레벨 표시
            var levelLabel = new Label();
            levelLabel.Text = $"P{level}";
            levelLabel.AddThemeFontSizeOverride("font_size", 20);
            levelLabel.AddThemeColorOverride("font_color", unlocked ? new Color(1f, 0.85f, 0.1f, 1f) : Colors.Gray);
            levelLabel.CustomMinimumSize = new Vector2(60, 0);
            levelLabel.HorizontalAlignment = HorizontalAlignment.Center;
            hbox.AddChild(levelLabel);

            // 아이콘
            var icon = new TextureRect();
            icon.CustomMinimumSize = new Vector2(40, 40);
            icon.ExpandMode = TextureRect.ExpandModeEnum.KeepSizeCentered;
            icon.Texture = ResourceLoader.Load<Texture2D>(unlocked ? "res://assets/ui/perk_unlocked.png" : "res://assets/ui/perk_locked.png");
            hbox.AddChild(icon);

            // 정보
            var infoVBox = new VBoxContainer();
            infoVBox.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

            var nameLabel = new Label();
            nameLabel.Text = unlocked ? name : $"[color=#888888]{name} (P{level} 필요)[/color]";
            nameLabel.BbcodeEnabled = true;
            nameLabel.AddThemeFontSizeOverride("font_size", 16);
            nameLabel.AddThemeColorOverride("font_color", unlocked ? Colors.White : Colors.Gray);
            infoVBox.AddChild(nameLabel);

            var descLabel = new Label();
            descLabel.Text = desc;
            descLabel.AddThemeFontSizeOverride("font_size", 12);
            descLabel.AddThemeColorOverride("font_color", unlocked ? new Color(0.8f, 0.9f, 0.8f, 1f) : Colors.Gray);
            infoVBox.AddChild(descLabel);

            hbox.AddChild(infoVBox);

            // 체크마크
            if (unlocked)
            {
                var checkIcon = new TextureRect();
                checkIcon.CustomMinimumSize = new Vector2(32, 32);
                checkIcon.Texture = ResourceLoader.Load<Texture2D>("res://assets/ui/checkmark.png");
                checkIcon.Modulate = new Color(0.3f, 1f, 0.3f, 1f);
                hbox.AddChild(checkIcon);
            }

            return container;
        }

        private long CalculateNextPrestigeRequirement(int currentPrestige)
        {
            // 기하급수적 증가: 기본 100,000 에센스, 프레스티지마다 2.5배
            double baseReq = 100000;
            double multiplier = Math.Pow(2.5, currentPrestige);
            return (long)(baseReq * multiplier);
        }

        private void OnPrestigePressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            long lifetimeEssence = metaManager.TotalEssenceLifetime;
            long req = _nextPrestigeRequirement;

            string warning = $"[color=#ffff00]프레스티지 {_currentPrestige + 1} 진행 확인[/color]\n\n" +
                $"[color=#ff6666]⚠ 다음이 초기화됩니다:[/color]\n" +
                $"• 모든 건물 레벨\n" +
                $"• 모든 마스터리 레벨\n" +
                $"• 현재 런 진행도\n" +
                $"• 골드, 정수 (평생 획득량은 유지)\n\n" +
                $"[color=#00ff00]✓ 획득:[/color]\n" +
                $"• 프레스티지 포인트 +1\n" +
                $"• 영구 보너스 강화 (전체 +10% 등)\n" +
                $"• 특전 해금 (P{_currentPrestige + 1} 마일스톤)\n\n" +
                $"평생 획득 정수: {lifetimeEssence:N0} / {req:N0}";

            _confirmWarningLabel.Text = warning;
            _confirmWarningLabel.BbcodeEnabled = true;
            _confirmPanel.Visible = true;
            _animPlayer.Play("confirm_popup_in");
        }

        private void OnPrestigeConfirmPressed()
        {
            AudioManager.Instance?.PlayUISound("prestige");

            var metaManager = MetaManager.Instance;
            if (metaManager == null) return;

            _confirmPanel.Visible = false;
            _animPlayer.Play("prestige_effect");

            // 프레스티지 실행
            if (metaManager.DoPrestige())
            {
                GameEvents.Instance?.EmitShowToast($"프레스티지 {_currentPrestige + 1} 달성!");
                Refresh();
            }
        }

        private void OnPrestigeCancelPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            _confirmPanel.Visible = false;
            _animPlayer.Play("confirm_popup_out");
        }
    }
}