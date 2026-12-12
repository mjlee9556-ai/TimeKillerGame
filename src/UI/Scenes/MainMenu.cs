using Godot;
using TimeKiller.Core;
using TimeKiller.Gameplay;
using TimeKiller.Meta;

namespace TimeKiller.UI.Scenes
{
    public partial class MainMenu : Control
    {
        // UI 노드 참조
        private Button _btnNewRun;
        private Button _btnContinue;
        private Button _btnMeta;
        private Button _btnCollection;
        private Button _btnSettings;

        public override void _Ready()
        {
            // 노드 캐싱
            _btnNewRun = GetNode<Button>("UIContainer/ButtonContainer/BtnNewRun");
            _btnContinue = GetNode<Button>("UIContainer/ButtonContainer/BtnContinue");
            _btnMeta = GetNode<Button>("UIContainer/ButtonContainer/BtnMeta");
            _btnCollection = GetNode<Button>("UIContainer/ButtonContainer/BtnCollection");
            _btnSettings = GetNode<Button>("UIContainer/ButtonContainer/BtnSettings");

            // 시그널 연결
            _btnNewRun.Pressed += OnNewRunPressed;
            _btnContinue.Pressed += OnContinuePressed;
            _btnMeta.Pressed += OnMetaPressed;
            _btnCollection.Pressed += OnCollectionPressed;
            _btnSettings.Pressed += OnSettingsPressed;

            // 세이브 데이터 체크 (이어하기 버튼 활성화)
            CheckSaveData();

            // 버전 라벨 업데이트
            var versionLabel = GetNode<Label>("UIContainer/VersionLabel");
            versionLabel.Text = $"v{GameConfig.GAME_VERSION}";

            // BGM 재생
            AudioManager.Instance?.PlayBGM("main_menu");

            // 오프라인 진행도 체크
            IdleManager.Instance?.CheckOfflineProgress();
        }

        public override void _ExitTree()
        {
            _btnNewRun.Pressed -= OnNewRunPressed;
            _btnContinue.Pressed -= OnContinuePressed;
            _btnMeta.Pressed -= OnMetaPressed;
            _btnCollection.Pressed -= OnCollectionPressed;
            _btnSettings.Pressed -= OnSettingsPressed;
        }

        private void CheckSaveData()
        {
            var saveManager = SaveManager.Instance;
            if (saveManager != null && saveManager.HasSave())
            {
                _btnContinue.Disabled = false;

                // 마지막 플레이 시간 표시
                var meta = saveManager.LoadMetadata();
                if (meta != null)
                {
                    _btnContinue.Text = $"이어하기 (마지막: {meta.LastSaved:MM/dd HH:mm})";
                }
            }
        }

        private void OnNewRunPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            // 새 런 시작
            RunManager.Instance?.StartNewRun("stage_01");

            // 런 준비 씬으로 전환
            SceneManager.Instance.ChangeScene(SceneManager.SCENE_RUN_PREP);
        }

        private void OnContinuePressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");

            var saveData = SaveManager.Instance?.LoadGame();
            if (saveData != null && saveData.RunData.HasActiveRun)
            {
                RunManager.Instance?.LoadRun(saveData.RunData);
                SceneManager.Instance.ChangeScene(SceneManager.SCENE_RUN_PREP);
            }
            else
            {
                // 런이 없으면 메타 진행 화면으로
                SceneManager.Instance.ChangeScene(SceneManager.SCENE_META);
            }
        }

        private void OnMetaPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            SceneManager.Instance.ChangeScene(SceneManager.SCENE_META);
        }

        private void OnCollectionPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            SceneManager.Instance.ChangeScene(SceneManager.SCENE_COLLECTION);
        }

        private void OnSettingsPressed()
        {
            AudioManager.Instance?.PlayUISound("button_click");
            SceneManager.Instance.ChangeScene(SceneManager.SCENE_SETTINGS);
        }

        // 키보드 단축키
        public override void _UnhandledInput(InputEvent @event)
        {
            if (@event is InputEventKey key && key.Pressed && !key.Echo)
            {
                switch (key.Keycode)
                {
                    case Key.Escape:
                        GetTree().Quit();
                        break;
                    case Key.F1:
                        SceneManager.Instance.ChangeScene(SceneManager.SCENE_SETTINGS);
                        break;
                    case Key.F2:
                        SceneManager.Instance.ChangeScene(SceneManager.SCENE_META);
                        break;
                    case Key.F3:
                        SceneManager.Instance.ChangeScene(SceneManager.SCENE_COLLECTION);
                        break;
                }
            }
        }
    }
}