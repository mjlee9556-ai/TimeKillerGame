using Godot;
using System;
using System.Collections.Generic;
using TimeKiller.Core;
using TimeKiller.Gameplay;
using TimeKiller.Meta;

namespace TimeKiller.UI.Scenes
{
    /// <summary>
    /// 런 종료 화면 - 승리/패배 결과 표시, 보상 정산, 메타 진행도 업데이트
    /// </summary>
    public partial class RunEndScreen : Control
    {
        // UI 노드 참조
        private Control _victoryContainer;
        private Control _defeatContainer;
        private Label _resultTitle;
        private Label _waveReachedLabel;
        private Label _timeElapsedLabel;
        private Label _enemiesKilledLabel;
        private Label _unitsLostLabel;
        private Label _goldEarnedLabel;
        private Label _essenceEarnedLabel;
        private Label _expEarnedLabel;
        private VBoxContainer _rewardsContainer;
        private ProgressBar _expProgressBar;
        private Label _levelUpLabel;
        private Button _btnContinue;
        private Button _btnMeta;
        private Button _btnMainMenu;

        // 런 데이터
        private RunSaveData _runData;
        private bool _isVictory;

        public override void _Ready()
        {
            // 노드 캐싱
            _victoryContainer = GetNode<Control>("ResultContainer/VictoryContainer");
            _defeatContainer = GetNode<Control>("ResultContainer/DefeatContainer");
            _resultTitle = GetNode<Label>("ResultContainer/ResultTitle");
            _waveReachedLabel = GetNode<Label>("ResultContainer/StatsPanel/WaveReached/Value");
            _timeElapsedLabel = GetNode<Label>("ResultContainer/StatsPanel/TimeElapsed/Value");
            _enemiesKilledLabel = GetNode<Label>("ResultContainer/StatsPanel/EnemiesKilled/Value");
            _unitsLostLabel = GetNode<Label>("ResultContainer/StatsPanel/UnitsLost/Value");
            _goldEarnedLabel = GetNode<Label>("ResultContainer/RewardsPanel/GoldEarned/Value");
            _essenceEarnedLabel = GetNode<Label>("ResultContainer/RewardsPanel/EssenceEarned/Value");
            _expEarnedLabel = GetNode<Label>("ResultContainer/RewardsPanel/ExpEarned/Value");
            _rewardsContainer = GetNode<VBoxContainer>("ResultContainer/RewardsPanel/AdditionalRewards");
            _expProgressBar = GetNode<ProgressBar>("ResultContainer/LevelUpPanel/ExpProgressBar");
            _levelUpLabel = GetNode<Label>("ResultContainer/LevelUpPanel/LevelUpLabel");
            _btnContinue = GetNode<Button>("ResultContainer/ButtonContainer/BtnContinue");
            _btnMeta = GetNode<Button>("ResultContainer/ButtonContainer/BtnMeta");
            _btnMainMenu = GetNode<Button>("ResultContainer/ButtonContainer/BtnMainMenu");

            // 시그널 연결
            _btnContinue.Pressed += OnContinuePressed;
            _btnMeta.Pressed += OnMetaPressed;
            _btnMainMenu.Pressed += OnMainMenuPressed;

            // 런 데이터 로드 및 표시
            LoadRunResults();
        }

        public override void _ExitTree()
        {
            _btnContinue.Pressed -= OnContinuePressed;
            _btnMeta.Pressed -= OnMetaPressed;
            _btnMainMenu.Pressed -= OnMainMenuPressed;
        }

        private void LoadRunResults()
        {
            var saveData = SaveManager.Instance?.LoadGame();
            if (saveData != null)
            {
                _runData = saveData.RunData;
                _isVictory = _runData.HighestWaveReached >= GameConfig.MAX_WAVES_PER_STAGE; // 승리 조건
            }

            // 결과 표시
            DisplayResults();
        }

        private void DisplayResults()
        {
            if (_isVictory)
            {
                _resultTitle.Text = "승리!";
                _resultTitle.AddThemeColorOverride("font_color", new Color(0.2f, 1f, 0.3f, 1f));
                _victoryContainer.Visible = true;
                _defeatContainer.Visible = false;
                AudioManager.Instance?.PlayBGM("victory", 0.5f);
            }
            else
            {
                _resultTitle.Text = "패배";
                _resultTitle.AddThemeColorOverride("font_color", new Color(1f, 0.3f, 0.3f, 1f));
                _victoryContainer.Visible = false;
                _defeatContainer.Visible = true;
                AudioManager.Instance?.PlayBGM("defeat", 0.5f);
            }

            // 통계 표시
            _waveReachedLabel.Text = $"웨이브 {_runData.CurrentWave}";
            _timeElapsedLabel.Text = FormatTime(Time.GetTicksMsec() - (long)(_runData.RunStartTime * 1000));
            _enemiesKilledLabel.Text = _runData.EnemiesKilled.ToString();
            _unitsLostLabel.Text = _runData.UnitsLost.ToString();

            // 보상 계산 및 표시
            int goldEarned = CalculateGoldReward();
            int essenceEarned = CalculateEssenceReward();
            int expEarned = CalculateExpReward();

            _goldEarnedLabel.Text = $"+{goldEarned:N0}";
            _essenceEarnedLabel.Text = $"+{essenceEarned:N0}";
            _expEarnedLabel.Text = $"+{expEarned:N0}";

            // 추가 보상 표시
            DisplayAdditionalRewards();

            // 경험치/레벨업 표시
            DisplayExpProgress(expEarned);

            // 메타 매니저에 런 완료 알림
            MetaManager.Instance?.OnRunCompleted(_isVictory, RunManager.Instance);
        }

        private int CalculateGoldReward()
        {
            int baseGold = _runData.CurrentWave * 50;
            if (_isVictory) baseGold += 500;
            // 골드 획득량 증가 마스터리 적용
            float goldMult = 1f + MetaManager.Instance?.GetTotalBonus("gold_gain", 0) ?? 0;
            return Mathf.RoundToInt(baseGold * goldMult);
        }

        private int CalculateEssenceReward()
        {
            if (!_isVictory) return 0;
            int baseEssence = _runData.CurrentWave * 10 + 500;
            float essenceMult = 1f + (MetaManager.Instance?.PrestigeLevel ?? 0) * 0.1f;
            return Mathf.RoundToInt(baseEssence * essenceMult);
        }

        private int CalculateExpReward()
        {
            int baseExp = _runData.CurrentWave * 20;
            if (_isVictory) baseExp += 200;
            return baseExp;
        }

        private void DisplayAdditionalRewards()
        {
            _rewardsContainer.ClearChildren();

            // 해금된 유닛/아이템 등 표시
            var newUnlocks = GetNewUnlocks();
            foreach (var unlock in newUnlocks)
            {
                var rewardItem = new HBoxContainer();
                var icon = new TextureRect();
                icon.CustomMinimumSize = new Vector2(40, 40);
                icon.ExpandMode = TextureRect.ExpandModeEnum.KeepSizeCentered;

                var label = new Label();
                label.Text = unlock;
                label.VerticalAlignment = VerticalAlignment.Center;
                label.AddThemeFontSizeOverride("font", 16);
                label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

                rewardItem.AddChild(icon);
                rewardItem.AddChild(label);
                _rewardsContainer.AddChild(rewardItem);
            }
        }

        private List<string> GetNewUnlocks()
        {
            var unlocks = new List<string>();

            // 첫 클리어시 해금 콘텐츠 체크
            var meta = MetaManager.Instance;
            if (meta != null && _isVictory)
            {
                var stageData = DataManager.Instance.GetStage(RunManager.Instance?.CurrentStageId ?? "stage_01");
                if (stageData != null && !meta.IsStageUnlocked(stageData.Id))
                {
                    unlocks.Add($"새 스테이지 해금: {stageData.DisplayName}");
                }

                // 특정 웨이브 도달시 해금
                if (_runData.CurrentWave >= 10 && !meta.IsClassUnlocked("assassin"))
                {
                    unlocks.Add("새 클래스 해금: 암살자");
                }
                if (_runData.CurrentWave >= 15 && !meta.IsClassUnlocked("druid"))
                {
                    unlocks.Add("새 클래스 해금: 드루이드");
                }
            }

            return unlocks;
        }

        private void DisplayExpProgress(int expGained)
        {
            var meta = MetaManager.Instance;
            if (meta == null) return;

            // 시즌 패스 경험치 진행도
            int expPerTier = 1000;
            int currentTierExp = meta.SeasonExp % expPerTier;
            float progress = (float)currentTierExp / expPerTier;

            _expProgressBar.Value = progress * 100;
            _expProgressBar.MaxValue = 100;

            if (progress >= 1.0f)
            {
                _levelUpLabel.Text = $"시즌 티어 {meta.SeasonTier} 달성!";
                _levelUpLabel.Visible = true;
            }
            else
            {
                _levelUpLabel.Text = $"시즌 티어 {meta.SeasonTier} 진행도: {progress:P0}";
                _levelUpLabel.Visible = true;
            }
        }

        private string FormatTime(long milliseconds)
        {
            var ts = TimeSpan.FromMilliseconds(milliseconds);
            if (ts.TotalHours >= 1)
                return $"{ts.Hours}시간 {ts.Minutes}분";
            else if (ts.TotalMinutes >= 1)
                return $"{ts.Minutes}분 {ts.Seconds}초";
            else
                return $"{ts.Seconds}초";
        }

        private void OnContinuePressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            if (_isVictory && RunManager.Instance?.CurrentStageId != null)
            {
                // 다음 스테이지로 진행
                var currentStage = DataManager.Instance.GetStage(RunManager.Instance.CurrentStageId);
                if (currentStage != null && !string.IsNullOrEmpty(currentStage.NextStageId))
                {
                    RunManager.Instance.StartNewRun(currentStage.NextStageId);
                    SceneManager.Instance.ChangeScene(SceneManager.SCENE_RUN_PREP);
                    return;
                }
            }

            // 메타 진행 화면으로
            SceneManager.Instance.ChangeScene(SceneManager.SCENE_META);
        }

        private void OnMetaPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            SceneManager.Instance.ChangeScene(SceneManager.SCENE_META);
        }

        private void OnMainMenuPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            SceneManager.Instance.ReturnToMainMenu();
        }
    }
}