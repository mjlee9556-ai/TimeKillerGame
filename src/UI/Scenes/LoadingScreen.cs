using Godot;
using System;

namespace TimeKiller.UI.Scenes
{
    /// <summary>
    /// 로딩 화면 - 씬 전환 시 진행도 표시
    /// </summary>
    public partial class LoadingScreen : Control
    {
        private ProgressBar _progressBar;
        private Label _progressLabel;
        private Label _tipLabel;
        private AnimationPlayer _animationPlayer;

        private string[] _tips = new[]
        {
            "팁: 같은 유닛 3개를 합치면 레벨이 올라갑니다!",
            "팁: 시너지를 활성화하면 강력한 보너스를 얻습니다.",
            "팁: 벤치의 유닛을 필드로 드래그해 배치하세요.",
            "팁: 상점에서 새로고침으로 원하는 유닛을 찾으세요.",
            "팁: 에센스로 마스터리 트리를 해금하세요.",
            "팁: 프레스티지로 더 강한 시작 보너스를 얻으세요.",
            "팁: 건물은 오프라인 중에도 자원을 생산합니다.",
            "팁: 시즌 패스 보상을 놓치지 마세요!"
        };

        public override void _Ready()
        {
            _progressBar = GetNode<ProgressBar>("ProgressBar");
            _progressLabel = GetNode<Label>("ProgressLabel");
            _tipLabel = GetNode<Label>("TipLabel");
            _animationPlayer = GetNode<AnimationPlayer>("AnimationPlayer");

            // 랜덤 팁 표시
            _tipLabel.Text = _tips[GD.Randi() % _tips.Length];

            // 애니메이션 시작
            _animationPlayer?.Play("pulse");
        }

        /// <summary>
        /// 진행도 업데이트 (0.0 ~ 1.0)
        /// </summary>
        public void SetProgress(float progress)
        {
            _progressBar.Value = progress * 100;
            _progressLabel.Text = $"로딩 중... {progress:P0}";
        }

        /// <summary>
        /// 상태 메시지 설정
        /// </summary>
        public void SetStatus(string message)
        {
            _progressLabel.Text = message;
        }
    }
}