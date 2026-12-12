using Godot;
using System;
using System.Collections.Generic;
using TimeKiller.Core;
using TimeKiller.Gameplay;
using TimeKiller.Data;

namespace TimeKiller.UI.Scenes
{
    public partial class SettingsMenu : Control
    {
        // UI 참조
        private TabContainer _tabContainer;
        private Button _btnClose;
        private Button _btnSave;
        private Button _btnReset;

        // 오디오 탭
        private HSlider _masterVolumeSlider;
        private HSlider _musicVolumeSlider;
        private HSlider _sfxVolumeSlider;
        private HSlider _uiVolumeSlider;
        private CheckButton _muteCheck;

        // 그래픽 탭
        private OptionButton _resolutionOption;
        private OptionButton _qualityOption;
        private CheckButton _fullscreenCheck;
        private CheckButton _vsyncCheck;
        private HSlider _fpsLimitSlider;
        private CheckButton _particlesCheck;
        private CheckButton _screenShakeCheck;
        private CheckButton _damageNumbersCheck;

        // 게임플레이 탭
        private CheckButton _autoBattleCheck;
        private CheckButton _autoSkipCheck;
        private CheckButton _confirmActionsCheck;
        private CheckButton _showTipsCheck;
        private OptionButton _languageOption;
        private CheckButton _cloudSaveCheck;

        // 계정 탭
        private Label _accountLabel;
        private Button _btnLinkGoogle;
        private Button _btnLinkApple;
        private Button _btnLinkSteam;
        private Button _btnLinkGameCenter;
        private Button _btnUnlink;
        private Label _cloudStatusLabel;

        // 데이터 탭
        private Button _btnExportSave;
        private Button _btnImportSave;
        private Button _btnClearCache;
        private Button _btnResetProgress;
        private Label _dataInfoLabel;

        // 상태
        private SettingsData _currentSettings;

        public override void _Ready()
        {
            CacheNodes();
            ConnectSignals();
            LoadSettings();
            ApplySettingsToUI();
        }

        public override void _ExitTree()
        {
            UnsubscribeFromEvents();
        }

        private void CacheNodes()
        {
            _tabContainer = GetNode<TabContainer>("TabContainer");
            _btnClose = GetNode<Button>("BottomBar/BtnClose");
            _btnSave = GetNode<Button>("BottomBar/BtnSave");
            _btnReset = GetNode<Button>("BottomBar/BtnReset");

            // 오디오
            _masterVolumeSlider = GetNode<HSlider>("TabContainer/AudioTab/MasterVolumeSlider");
            _musicVolumeSlider = GetNode<HSlider>("TabContainer/AudioTab/MusicVolumeSlider");
            _sfxVolumeSlider = GetNode<HSlider>("TabContainer/AudioTab/SFXVolumeSlider");
            _uiVolumeSlider = GetNode<HSlider>("TabContainer/AudioTab/UIVolumeSlider");
            _muteCheck = GetNode<CheckButton>("TabContainer/AudioTab/MuteCheck");

            // 그래픽
            _resolutionOption = GetNode<OptionButton>("TabContainer/GraphicsTab/ResolutionOption");
            _qualityOption = GetNode<OptionButton>("TabContainer/GraphicsTab/QualityOption");
            _fullscreenCheck = GetNode<CheckButton>("TabContainer/GraphicsTab/FullscreenCheck");
            _vsyncCheck = GetNode<CheckButton>("TabContainer/GraphicsTab/VSyncCheck");
            _fpsLimitSlider = GetNode<HSlider>("TabContainer/GraphicsTab/FPSLimitSlider");
            _particlesCheck = GetNode<CheckButton>("TabContainer/GraphicsTab/ParticlesCheck");
            _screenShakeCheck = GetNode<CheckButton>("TabContainer/GraphicsTab/ScreenShakeCheck");
            _damageNumbersCheck = GetNode<CheckButton>("TabContainer/GraphicsTab/DamageNumbersCheck");

            // 게임플레이
            _autoBattleCheck = GetNode<CheckButton>("TabContainer/GameplayTab/AutoBattleCheck");
            _autoSkipCheck = GetNode<CheckButton>("TabContainer/GameplayTab/AutoSkipCheck");
            _confirmActionsCheck = GetNode<CheckButton>("TabContainer/GameplayTab/ConfirmActionsCheck");
            _showTipsCheck = GetNode<CheckButton>("TabContainer/GameplayTab/ShowTipsCheck");
            _languageOption = GetNode<OptionButton>("TabContainer/GameplayTab/LanguageOption");
            _cloudSaveCheck = GetNode<CheckButton>("TabContainer/GameplayTab/CloudSaveCheck");

            // 계정
            _accountLabel = GetNode<Label>("TabContainer/AccountTab/AccountLabel");
            _btnLinkGoogle = GetNode<Button>("TabContainer/AccountTab/BtnLinkGoogle");
            _btnLinkApple = GetNode<Button>("TabContainer/AccountTab/BtnLinkApple");
            _btnLinkSteam = GetNode<Button>("TabContainer/AccountTab/BtnLinkSteam");
            _btnLinkGameCenter = GetNode<Button>("TabContainer/AccountTab/BtnLinkGameCenter");
            _btnUnlink = GetNode<Button>("TabContainer/AccountTab/BtnUnlink");
            _cloudStatusLabel = GetNode<Label>("TabContainer/AccountTab/CloudStatusLabel");

            // 데이터
            _btnExportSave = GetNode<Button>("TabContainer/DataTab/BtnExportSave");
            _btnImportSave = GetNode<Button>("TabContainer/DataTab/BtnImportSave");
            _btnClearCache = GetNode<Button>("TabContainer/DataTab/BtnClearCache");
            _btnResetProgress = GetNode<Button>("TabContainer/DataTab/BtnResetProgress");
            _dataInfoLabel = GetNode<Label>("TabContainer/DataTab/DataInfoLabel");

            // 언어 옵션 초기화
            InitializeLanguageOptions();
            InitializeResolutionOptions();
            InitializeQualityOptions();
        }

        private void InitializeLanguageOptions()
        {
            _languageOption.Clear();
            _languageOption.AddItem("한국어");
            _languageOption.AddItem("English");
            _languageOption.AddItem("日本語");
            _languageOption.AddItem("中文 (简体)");
            _languageOption.AddItem("中文 (繁體)");
        }

        private void InitializeResolutionOptions()
        {
            _resolutionOption.Clear();
            _resolutionOption.AddItem("1920x1080");
            _resolutionOption.AddItem("2560x1440");
            _resolutionOption.AddItem("3840x2160");
            _resolutionOption.AddItem("1280x720");
            _resolutionOption.AddItem("1366x768");
            _resolutionOption.AddItem("1600x900");
        }

        private void InitializeQualityOptions()
        {
            _qualityOption.Clear();
            _qualityOption.AddItem("낮음");
            _qualityOption.AddItem("중간");
            _qualityOption.AddItem("높음");
            _qualityOption.AddItem("최고");
        }

        private void ConnectSignals()
        {
            _btnClose.Pressed += OnClosePressed;
            _btnSave.Pressed += OnSavePressed;
            _btnReset.Pressed += OnResetPressed;

            // 오디오
            _masterVolumeSlider.ValueChanged += (v) => OnVolumeChanged();
            _musicVolumeSlider.ValueChanged += (v) => OnVolumeChanged();
            _sfxVolumeSlider.ValueChanged += (v) => OnVolumeChanged();
            _uiVolumeSlider.ValueChanged += (v) => OnVolumeChanged();
            _muteCheck.Toggled += (pressed) => OnMuteToggled(pressed);

            // 그래픽
            _resolutionOption.ItemSelected += (idx) => OnGraphicsChanged();
            _qualityOption.ItemSelected += (idx) => OnGraphicsChanged();
            _fullscreenCheck.Toggled += (pressed) => OnGraphicsChanged();
            _vsyncCheck.Toggled += (pressed) => OnGraphicsChanged();
            _fpsLimitSlider.ValueChanged += (v) => OnGraphicsChanged();
            _particlesCheck.Toggled += (pressed) => OnGraphicsChanged();
            _screenShakeCheck.Toggled += (pressed) => OnGraphicsChanged();
            _damageNumbersCheck.Toggled += (pressed) => OnGraphicsChanged();

            // 게임플레이
            _autoBattleCheck.Toggled += (pressed) => OnGameplayChanged();
            _autoSkipCheck.Toggled += (pressed) => OnGameplayChanged();
            _confirmActionsCheck.Toggled += (pressed) => OnGameplayChanged();
            _showTipsCheck.Toggled += (pressed) => OnGameplayChanged();
            _languageOption.ItemSelected += (idx) => OnGameplayChanged();
            _cloudSaveCheck.Toggled += (pressed) => OnGameplayChanged();

            // 계정
            _btnLinkGoogle.Pressed += () => OnLinkAccount(AccountProvider.Google);
            _btnLinkApple.Pressed += () => OnLinkAccount(AccountProvider.Apple);
            _btnLinkSteam.Pressed += () => OnLinkAccount(AccountProvider.Steam);
            _btnLinkGameCenter.Pressed += () => OnLinkAccount(AccountProvider.GameCenter);
            _btnUnlink.Pressed += OnUnlinkAccount;

            // 데이터
            _btnExportSave.Pressed += OnExportSave;
            _btnImportSave.Pressed += OnImportSave;
            _btnClearCache.Pressed += OnClearCache;
            _btnResetProgress.Pressed += OnResetProgress;
        }

        private void UnsubscribeFromEvents()
        {
            var saveManager = SaveManager.Instance;
            if (saveManager != null)
            {
                saveManager.OnCloudSyncComplete -= OnCloudSyncComplete;
            }
        }

        private void LoadSettings()
        {
            var saveManager = SaveManager.Instance;
            if (saveManager != null)
            {
                _currentSettings = saveManager.LoadSettings();
            }
            else
            {
                _currentSettings = new SettingsData();
            }

            // 계정 정보 업데이트
            UpdateAccountInfo();
        }

        private void ApplySettingsToUI()
        {
            if (_currentSettings == null) return;

            // 오디오
            _masterVolumeSlider.Value = _currentSettings.MasterVolume;
            _musicVolumeSlider.Value = _currentSettings.MusicVolume;
            _sfxVolumeSlider.Value = _currentSettings.SFXVolume;
            _uiVolumeSlider.Value = _currentSettings.UIVolume;
            _muteCheck.ButtonPressed = _currentSettings.Mute;

            // 그래픽
            _resolutionOption.Select(_currentSettings.ResolutionIndex);
            _qualityOption.Select(_currentSettings.QualityIndex);
            _fullscreenCheck.ButtonPressed = _currentSettings.Fullscreen;
            _vsyncCheck.ButtonPressed = _currentSettings.VSync;
            _fpsLimitSlider.Value = _currentSettings.FPSLimit;
            _particlesCheck.ButtonPressed = _currentSettings.ShowParticles;
            _screenShakeCheck.ButtonPressed = _currentSettings.ScreenShake;
            _damageNumbersCheck.ButtonPressed = _currentSettings.ShowDamageNumbers;

            // 게임플레이
            _autoBattleCheck.ButtonPressed = _currentSettings.AutoBattle;
            _autoSkipCheck.ButtonPressed = _currentSettings.AutoSkip;
            _confirmActionsCheck.ButtonPressed = _currentSettings.ConfirmActions;
            _showTipsCheck.ButtonPressed = _currentSettings.ShowTips;
            _languageOption.Select(_currentSettings.LanguageIndex);
            _cloudSaveCheck.ButtonPressed = _currentSettings.CloudSaveEnabled;
        }

        private void UpdateAccountInfo()
        {
            var saveManager = SaveManager.Instance;
            if (saveManager != null)
            {
                var accountInfo = saveManager.GetLinkedAccounts();
                _accountLabel.Text = $"연동된 계정: {string.Join(", ", accountInfo)}";

                bool hasLinked = accountInfo.Count > 0;
                _btnUnlink.Visible = hasLinked;
                _btnLinkGoogle.Visible = !accountInfo.Contains("Google");
                _btnLinkApple.Visible = !accountInfo.Contains("Apple");
                _btnLinkSteam.Visible = !accountInfo.Contains("Steam");
                _btnLinkGameCenter.Visible = !accountInfo.Contains("GameCenter");

                _cloudStatusLabel.Text = saveManager.IsCloudSyncEnabled()
                    ? "클라우드 동기화: 활성화됨"
                    : "클라우드 동기화: 비활성화됨";
                _cloudStatusLabel.AddThemeColorOverride("font_color",
                    saveManager.IsCloudSyncEnabled() ? new Color(0.3f, 1f, 0.5f) : Colors.Gray);
            }
        }

        private void OnVolumeChanged()
        {
            if (_currentSettings == null) return;

            _currentSettings.MasterVolume = (float)_masterVolumeSlider.Value;
            _currentSettings.MusicVolume = (float)_musicVolumeSlider.Value;
            _currentSettings.SFXVolume = (float)_sfxVolumeSlider.Value;
            _currentSettings.UIVolume = (float)_uiVolumeSlider.Value;

            // 실시간 적용
            AudioManager.Instance?.SetMasterVolume(_currentSettings.MasterVolume);
            AudioManager.Instance?.SetMusicVolume(_currentSettings.MusicVolume);
            AudioManager.Instance?.SetSFXVolume(_currentSettings.SFXVolume);
            AudioManager.Instance?.SetUIVolume(_currentSettings.UIVolume);
        }

        private void OnMuteToggled(bool muted)
        {
            if (_currentSettings == null) return;

            _currentSettings.Mute = muted;
            AudioManager.Instance?.SetMute(muted);
        }

        private void OnGraphicsChanged()
        {
            if (_currentSettings == null) return;

            _currentSettings.ResolutionIndex = _resolutionOption.Selected;
            _currentSettings.QualityIndex = _qualityOption.Selected;
            _currentSettings.Fullscreen = _fullscreenCheck.ButtonPressed;
            _currentSettings.VSync = _vsyncCheck.ButtonPressed;
            _currentSettings.FPSLimit = (int)_fpsLimitSlider.Value;
            _currentSettings.ShowParticles = _particlesCheck.ButtonPressed;
            _currentSettings.ScreenShake = _screenShakeCheck.ButtonPressed;
            _currentSettings.ShowDamageNumbers = _damageNumbersCheck.ButtonPressed;
        }

        private void OnGameplayChanged()
        {
            if (_currentSettings == null) return;

            _currentSettings.AutoBattle = _autoBattleCheck.ButtonPressed;
            _currentSettings.AutoSkip = _autoSkipCheck.ButtonPressed;
            _currentSettings.ConfirmActions = _confirmActionsCheck.ButtonPressed;
            _currentSettings.ShowTips = _showTipsCheck.ButtonPressed;
            _currentSettings.LanguageIndex = _languageOption.Selected;
            _currentSettings.CloudSaveEnabled = _cloudSaveCheck.ButtonPressed;

            // 언어 변경 시 즉시 적용
            if (TranslationServer.GetLocale() != _languageOption.GetItemText(_languageOption.Selected))
            {
                TranslationServer.SetLocale(_languageOption.GetItemText(_languageOption.Selected));
            }
        }

        private void OnLinkAccount(AccountProvider provider)
        {
            AudioManager.Instance?.PlayUISound("button_click");

            var saveManager = SaveManager.Instance;
            if (saveManager != null)
            {
                saveManager.LinkAccount(provider, (success, message) =>
                {
                    if (success)
                    {
                        AudioManager.Instance?.PlayUISound("success");
                        GameEvents.Instance?.EmitShowToast(message);
                        UpdateAccountInfo();
                    }
                    else
                    {
                        AudioManager.Instance?.PlayUISound("error");
                        GameEvents.Instance?.EmitShowToast($"연동 실패: {message}");
                    }
                });
            }
        }

        private void OnUnlinkAccount()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            var saveManager = SaveManager.Instance;
            if (saveManager != null)
            {
                // 확인 다이얼로그 표시 후 실행
                GameEvents.Instance?.EmitShowConfirmation("정말 계정 연동을 해제하시겠습니까? 클라우드 저장이 비활성화됩니다.", () =>
                {
                    saveManager.UnlinkAllAccounts();
                    UpdateAccountInfo();
                    GameEvents.Instance?.EmitShowToast("계정 연동이 해제되었습니다.");
                });
            }
        }

        private void OnExportSave()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            var saveManager = SaveManager.Instance;
            if (saveManager != null)
            {
                string json = saveManager.ExportSaveData();
                OS.SetClipboard(json);
                GameEvents.Instance?.EmitShowToast("세이브 데이터가 클립보드에 복사되었습니다.");
            }
        }

        private void OnImportSave()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            GameEvents.Instance?.EmitShowTextInput("세이브 데이터(JSON)를 붙여넣으세요:", (text) =>
            {
                if (!string.IsNullOrEmpty(text))
                {
                    var saveManager = SaveManager.Instance;
                    if (saveManager != null)
                    {
                        bool success = saveManager.ImportSaveData(text);
                        if (success)
                        {
                            AudioManager.Instance?.PlayUISound("success");
                            GameEvents.Instance?.EmitShowToast("세이브 데이터 가져오기 완료!");
                            LoadSettings();
                            ApplySettingsToUI();
                        }
                        else
                        {
                            AudioManager.Instance?.PlayUISound("error");
                            GameEvents.Instance?.EmitShowToast("가져오기 실패: 잘못된 데이터입니다.");
                        }
                    }
                }
            });
        }

        private void OnClearCache()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            GameEvents.Instance?.EmitShowConfirmation("캐시를 지우시겠습니까? 임시 파일만 삭제되며 진행도는 유지됩니다.", () =>
            {
                var saveManager = SaveManager.Instance;
                if (saveManager != null)
                {
                    saveManager.ClearCache();
                    GameEvents.Instance?.EmitShowToast("캐시가 삭제되었습니다.");
                }
            });
        }

        private void OnResetProgress()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            GameEvents.Instance?.EmitShowConfirmation("정말 모든 진행도를 초기화하시겠습니까? 이 작업은 되돌릴 수 없습니다.", () =>
            {
                GameEvents.Instance?.EmitShowConfirmation("한 번 더 확인합니다. 모든 데이터가 영구적으로 삭제됩니다.", () =>
                {
                    var saveManager = SaveManager.Instance;
                    if (saveManager != null)
                    {
                        saveManager.ResetAllData();
                        GameEvents.Instance?.EmitShowToast("모든 데이터가 초기화되었습니다.");
                        LoadSettings();
                        ApplySettingsToUI();
                        SceneManager.Instance?.ChangeScene(SceneManager.SCENE_MAIN_MENU);
                    }
                });
            });
        }

        private void OnSavePressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            var saveManager = SaveManager.Instance;
            if (saveManager != null)
            {
                saveManager.SaveSettings(_currentSettings);
                GameEvents.Instance?.EmitShowToast("설정이 저장되었습니다.");
            }
        }

        private void OnResetPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            GameEvents.Instance?.EmitShowConfirmation("설정을 기본값으로 초기화하시겠습니까?", () =>
            {
                _currentSettings = new SettingsData();
                ApplySettingsToUI();
                GameEvents.Instance?.EmitShowToast("설정이 기본값으로 초기화되었습니다.");
            });
        }

        private void OnClosePressed()
        {
            // 자동 저장
            OnSavePressed();

            AudioManager.Instance?.PlayUISound("button_click");
            SceneManager.Instance?.ChangeScene(SceneManager.SCENE_MAIN_MENU);
        }

        private void OnCloudSyncComplete(bool success, string message)
        {
            UpdateAccountInfo();
            if (success)
            {
                GameEvents.Instance?.EmitShowToast("클라우드 동기화 완료");
            }
            else
            {
                GameEvents.Instance?.EmitShowToast($"동기화 실패: {message}");
            }
        }
    }

    // 설정 데이터 클래스
    public class SettingsData
    {
        // 오디오
        public float MasterVolume { get; set; } = 1.0f;
        public float MusicVolume { get; set; } = 0.8f;
        public float SFXVolume { get; set; } = 1.0f;
        public float UIVolume { get; set; } = 1.0f;
        public bool Mute { get; set; } = false;

        // 그래픽
        public int ResolutionIndex { get; set; } = 0; // 1920x1080
        public int QualityIndex { get; set; } = 2; // 높음
        public bool Fullscreen { get; set; } = true;
        public bool VSync { get; set; } = true;
        public int FPSLimit { get; set; } = 60;
        public bool ShowParticles { get; set; } = true;
        public bool ScreenShake { get; set; } = true;
        public bool ShowDamageNumbers { get; set; } = true;

        // 게임플레이
        public bool AutoBattle { get; set; } = false;
        public bool AutoSkip { get; set; } = false;
        public bool ConfirmActions { get; set; } = true;
        public bool ShowTips { get; set; } = true;
        public int LanguageIndex { get; set; } = 0; // 한국어
        public bool CloudSaveEnabled { get; set; } = true;
    }

    public enum AccountProvider
    {
        Google,
        Apple,
        Steam,
        GameCenter
    }
}