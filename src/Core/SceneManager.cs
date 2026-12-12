using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TimeKiller.Core
{
    /// <summary>
    /// 씬 매니저 - 씬 전환, 로딩 화면, 씬 스택 관리
    /// </summary>
    [GlobalClass]
    public partial class SceneManager : Node
    {
        private static SceneManager _instance;
        public static SceneManager Instance => _instance;

        // 씬 경로 상수
        public const string SCENE_MAIN_MENU = "res://src/UI/Scenes/MainMenu.tscn";
        public const string SCENE_RUN_PREP = "res://src/UI/Scenes/RunPreparation.tscn";
        public const string SCENE_COMBAT = "res://src/UI/Scenes/CombatScene.tscn";
        public const string SCENE_REWARD = "res://src/UI/Scenes/RewardSelection.tscn";
        public const string SCENE_RUN_END = "res://src/UI/Scenes/RunEndScreen.tscn";
        public const string SCENE_META = "res://src/UI/Scenes/MetaProgression.tscn";
        public const string SCENE_SETTINGS = "res://src/UI/Scenes/SettingsMenu.tscn";
        public const string SCENE_COLLECTION = "res://src/UI/Scenes/Collection.tscn";
        public const string SCENE_SHOP = "res://src/UI/Scenes/ShopScene.tscn";

        // 상태
        public string CurrentScenePath { get; private set; }
        public string PreviousScenePath { get; private set; }
        public bool IsTransitioning { get; private set; }

        // 씬 스택 (오버레이용)
        private Stack<string> _sceneStack = new();

        // 이벤트
        public event Action<string> OnSceneChanged;
        public event Action<float> OnLoadingProgress;
        public event Action OnLoadingStarted;
        public event Action OnLoadingCompleted;

        public override void _EnterTree()
        {
            _instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }

        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>
        /// 씬 변경 (즉시)
        /// </summary>
        public void ChangeScene(string scenePath)
        {
            if (IsTransitioning) return;

            PreviousScenePath = CurrentScenePath;
            CurrentScenePath = scenePath;

            GetTree().ChangeSceneToFile(scenePath);
            OnSceneChanged?.Invoke(scenePath);
        }

        /// <summary>
        /// 씬 변경 (로딩 화면 포함, 비동기)
        /// </summary>
        public async Task ChangeSceneAsync(string scenePath, bool showLoading = true)
        {
            if (IsTransitioning) return;

            IsTransitioning = true;
            PreviousScenePath = CurrentScenePath;
            CurrentScenePath = scenePath;

            OnLoadingStarted?.Invoke();

            if (showLoading)
            {
                // 로딩 화면 표시
                ShowLoadingScreen();
            }

            try
            {
                // 비동기 씬 로드
                var loader = ResourceLoader.LoadThreadedRequest(scenePath);
                while (ResourceLoader.LoadThreadedGetStatus(scenePath) != ResourceLoader.ThreadLoadStatus.Loaded)
                {
                    float progress = ResourceLoader.LoadThreadedGetProgress(scenePath);
                    OnLoadingProgress?.Invoke(progress);
                    await ToSignal(GetTree(), "process_frame");
                }

                var packedScene = ResourceLoader.LoadThreadedGet(scenePath) as PackedScene;
                if (packedScene == null)
                {
                    throw new Exception($"Failed to load scene: {scenePath}");
                }

                // 씬 인스턴스화 및 전환
                var newScene = packedScene.Instantiate();
                GetTree().Root.CallDeferred("add_child", newScene);
                GetTree().CurrentScene.CallDeferred("queue_free");
                GetTree().CurrentScene = newScene;

                OnSceneChanged?.Invoke(scenePath);
            }
            catch (Exception e)
            {
                GD.PrintErr($"[SceneManager] Scene change failed: {e.Message}");
                GameEvents.Instance?.EmitErrorOccurred($"Scene load failed: {e.Message}");

                // 이전 씬으로 복구 시도
                if (!string.IsNullOrEmpty(PreviousScenePath))
                {
                    ChangeScene(PreviousScenePath);
                }
            }
            finally
            {
                IsTransitioning = false;
                HideLoadingScreen();
                OnLoadingCompleted?.Invoke();
            }
        }

        /// <summary>
        /// 오버레이 씬 푸시 (팝업, 메뉴 등)
        /// </summary>
        public void PushOverlay(string scenePath)
        {
            _sceneStack.Push(CurrentScenePath);

            var packedScene = ResourceLoader.Load<PackedScene>(scenePath);
            if (packedScene != null)
            {
                var overlay = packedScene.Instantiate();
                GetTree().Root.AddChild(overlay);
                // 오버레이는 CanvasLayer나 최상위 레이어에 배치 권장
            }
        }

        /// <summary>
        /// 오버레이 씬 팝
        /// </summary>
        public void PopOverlay()
        {
            if (_sceneStack.Count > 0)
            {
                var previous = _sceneStack.Pop();
                // 현재 오버레이 제거 후 이전 씬 복원
                // 구현 필요: 오버레이 참조 관리
            }
        }

        /// <summary>
        /// 메인 메뉴로 돌아가기
        /// </summary>
        public void ReturnToMainMenu()
        {
            // 런 정리
            if (RunManager.Instance != null && RunManager.Instance.IsRunActive)
            {
                RunManager.Instance.EndRun(false);
            }

            ChangeScene(SCENE_MAIN_MENU);
        }

        /// <summary>
        /// 게임 종료
        /// </summary>
        public void QuitGame()
        {
            // 세이브
            SaveManager.Instance?.SaveGame(SaveManager.Instance.LoadGame());

            GetTree().Quit();
        }

        private void ShowLoadingScreen()
        {
            // 로딩 화면 씬 인스턴스화 및 표시
            var loadingScene = ResourceLoader.Load<PackedScene>("res://src/UI/Scenes/LoadingScreen.tscn");
            if (loadingScene != null)
            {
                var loading = loadingScene.Instantiate();
                loading.Name = "LoadingScreen";
                GetTree().Root.AddChild(loading);
            }
        }

        private void HideLoadingScreen()
        {
            var loading = GetTree().Root.GetNodeOrNull("LoadingScreen");
            loading?.QueueFree();
        }

        /// <summary>
        /// 씬 리로드 (개발용)
        /// </summary>
        public void ReloadCurrentScene()
        {
            if (!string.IsNullOrEmpty(CurrentScenePath))
            {
                ChangeScene(CurrentScenePath);
            }
        }
    }
}