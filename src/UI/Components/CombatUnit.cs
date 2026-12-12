using Godot;
using System;
using TimeKiller.Gameplay;

namespace TimeKiller.UI.Components
{
    public partial class CombatUnit : CharacterBody2D
    {
        // 시그널
        [Signal] public delegate void OnUnitClickedEventHandler(CombatUnit unit);

        // 유닛 데이터
        public UnitInstance UnitInstance { get; set; }
        public bool IsPlayerUnit { get; set; } = true;

        // UI 노드
        private AnimatedSprite2D _sprite;
        private ProgressBar _hpBar;
        private Label _nameLabel;
        private Label _levelLabel;
        private Node2D _starContainer;
        private Node2D _effectContainer;

        // 상태
        private float _hitFlashTimer = 0f;
        private bool _isSelected = false;
        private Color _originalModulate;

        // 애니메이션 상태
        private string _currentAnimation = "idle";
        private float _animationTimer = 0f;

        public override void _Ready()
        {
            CacheNodes();
            SetupUnit();
        }

        public override void _Process(double delta)
        {
            if (_hitFlashTimer > 0)
            {
                _hitFlashTimer -= (float)delta;
                if (_hitFlashTimer <= 0)
                {
                    Modulate = _originalModulate;
                }
            }

            UpdateAnimation((float)delta);
        }

        private void CacheNodes()
        {
            _sprite = GetNode<AnimatedSprite2D>("Sprite");
            _hpBar = GetNode<ProgressBar>("HPBar");
            _nameLabel = GetNode<Label>("NameLabel");
            _levelLabel = GetNode<Label>("LevelLabel");
            _starContainer = GetNode<Node2D>("StarContainer");
            _effectContainer = GetNode<Node2D>("EffectContainer");

            _originalModulate = Modulate;
        }

        private void SetupUnit()
        {
            if (UnitInstance == null) return;

            // 스프라이트 설정 (데이터 기반)
            if (!string.IsNullOrEmpty(UnitInstance.Data.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(UnitInstance.Data.IconPath);
                if (texture != null)
                {
                    // 임시로 단일 프레임 사용, 추후 애니메이션 추가
                    _sprite.SpriteFrames = CreateSpriteFrames(texture);
                }
            }

            // 기본 색상 설정 (아군/적군 구분)
            if (IsPlayerUnit)
            {
                Modulate = new Color(1f, 1f, 1f, 1f);
                _hpBar.TintProgress = new Color(0.2f, 1f, 0.3f, 1f);
            }
            else
            {
                Modulate = new Color(1f, 0.7f, 0.7f, 1f);
                _hpBar.TintProgress = new Color(1f, 0.2f, 0.2f, 1f);
            }

            // 이름과 레벨
            _nameLabel.Text = UnitInstance.Data.DisplayName;
            _levelLabel.Text = $"Lv.{UnitInstance.Level}";

            // 별 표시
            UpdateStars();

            // HP바 초기화
            UpdateHPBar();

            // 크기 조정 (희귀도에 따라)
            float scale = GetScaleByRarity(UnitInstance.Data.Rarity);
            Scale = new Vector2(scale, scale);
        }

        private SpriteFrames CreateSpriteFrames(Texture2D texture)
        {
            var frames = new SpriteFrames();
            frames.AddAnimation("idle");
            frames.AddAnimation("attack");
            frames.AddAnimation("hit");
            frames.AddAnimation("die");
            frames.AddAnimation("skill");

            // 단일 텍스처를 모든 애니메이션의 첫 프레임으로 사용
            frames.SetAnimationFrameTexture("idle", 0, texture);
            frames.SetAnimationFrameTexture("attack", 0, texture);
            frames.SetAnimationFrameTexture("hit", 0, texture);
            frames.SetAnimationFrameTexture("die", 0, texture);
            frames.SetAnimationFrameTexture("skill", 0, texture);

            frames.SetAnimationLoop("idle", true);
            frames.SetAnimationLoop("attack", false);
            frames.SetAnimationLoop("hit", false);
            frames.SetAnimationLoop("die", false);
            frames.SetAnimationLoop("skill", false);

            frames.SetAnimationSpeed("idle", 4);
            frames.SetAnimationSpeed("attack", 12);
            frames.SetAnimationSpeed("hit", 15);
            frames.SetAnimationSpeed("die", 8);
            frames.SetAnimationSpeed("skill", 10);

            _sprite.SpriteFrames = frames;
            _sprite.Play("idle");

            return frames;
        }

        private float GetScaleByRarity(UnitRarity rarity)
        {
            return rarity switch
            {
                UnitRarity.Common => 0.8f,
                UnitRarity.Uncommon => 0.9f,
                UnitRarity.Rare => 1.0f,
                UnitRarity.Epic => 1.15f,
                UnitRarity.Legendary => 1.3f,
                UnitRarity.Mythic => 1.5f,
                _ => 1.0f
            };
        }

        private void UpdateStars()
        {
            _starContainer.GetChildren().ToList().ForEach(c => c.QueueFree());

            for (int i = 0; i < UnitInstance.Stars; i++)
            {
                var star = new Sprite2D();
                star.Texture = ResourceLoader.Load<Texture2D>("res://assets/ui/star.png");
                star.Scale = new Vector2(0.3f, 0.3f);
                star.Position = new Vector2(i * 18, 0);
                star.Modulate = new Color(1f, 0.9f, 0.2f, 1f);
                _starContainer.AddChild(star);
            }
        }

        public void UpdateHPBar()
        {
            if (UnitInstance == null) return;

            var stats = UnitInstance.GetComputedStats();
            _hpBar.MaxValue = stats.MaxHP;
            _hpBar.Value = UnitInstance.CurrentHP;
        }

        public void TakeDamage(float damage, bool isCrit = false)
        {
            if (UnitInstance == null) return;

            UnitInstance.CurrentHP = Mathf.Max(0, UnitInstance.CurrentHP - damage);
            UpdateHPBar();

            // 피격 효과
            _hitFlashTimer = 0.15f;
            Modulate = isCrit ? new Color(1f, 1f, 0.5f, 1f) : new Color(1f, 0.5f, 0.5f, 1f);

            // 피격 애니메이션
            PlayAnimation("hit");

            // 데미지 숫자 표시
            ShowDamageNumber(damage, isCrit);
        }

        public void Heal(float amount)
        {
            if (UnitInstance == null) return;

            var stats = UnitInstance.GetComputedStats();
            UnitInstance.CurrentHP = Mathf.Min(stats.MaxHP, UnitInstance.CurrentHP + amount);
            UpdateHPBar();

            // 치유 효과
            _hitFlashTimer = 0.2f;
            Modulate = new Color(0.5f, 1f, 0.5f, 1f);

            ShowHealNumber(amount);
        }

        public void PlayAttackAnimation()
        {
            PlayAnimation("attack");
        }

        public void PlaySkillAnimation()
        {
            PlayAnimation("skill");
        }

        public void PlayDeathAnimation()
        {
            PlayAnimation("die");

            // 페이드 아웃
            var tween = CreateTween();
            tween.TweenProperty(this, "modulate:a", 0f, 1.0f);
            tween.TweenCallback(Callable.From(() => QueueFree()));
        }

        private void PlayAnimation(string animName)
        {
            if (_sprite?.SpriteFrames?.HasAnimation(animName) == true)
            {
                _currentAnimation = animName;
                _animationTimer = 0f;
                _sprite.Play(animName);
            }
        }

        private void UpdateAnimation(float delta)
        {
            if (_sprite == null || _sprite.SpriteFrames == null) return;

            _animationTimer += delta;

            // 애니메이션 종료 후 idle로 복귀
            if (!_sprite.IsPlaying() && _currentAnimation != "idle" && _currentAnimation != "die")
            {
                PlayAnimation("idle");
            }
        }

        private void ShowDamageNumber(float damage, bool isCrit)
        {
            var label = new Label();
            label.Text = $"-{damage:N0}";
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.AddThemeFontSizeOverride("font_size", isCrit ? 24 : 18);
            label.AddThemeColorOverride("font_color", isCrit ? new Color(1f, 1f, 0.2f, 1f) : new Color(1f, 0.3f, 0.3f, 1f));
            label.AddThemeColorOverride("outline_color", new Color(0f, 0f, 0f, 1f));
            label.AddThemeConstantOverride("outline_size", 2);
            label.Position = new Vector2(0, -40);

            _effectContainer.AddChild(label);

            // 애니메이션: 위로 올라가면서 페이드 아웃
            var tween = label.CreateTween();
            tween.TweenProperty(label, "position:y", -80, 0.8f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(label, "modulate:a", 0f, 0.8f);
            tween.TweenCallback(Callable.From(() => label.QueueFree()));
        }

        private void ShowHealNumber(float amount)
        {
            var label = new Label();
            label.Text = $"+{amount:N0}";
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.AddThemeFontSizeOverride("font_size", 18);
            label.AddThemeColorOverride("font_color", new Color(0.3f, 1f, 0.3f, 1f));
            label.AddThemeColorOverride("outline_color", new Color(0f, 0f, 0f, 1f));
            label.AddThemeConstantOverride("outline_size", 2);
            label.Position = new Vector2(0, -40);

            _effectContainer.AddChild(label);

            var tween = label.CreateTween();
            tween.TweenProperty(label, "position:y", -80, 1.0f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(label, "modulate:a", 0f, 1.0f);
            tween.TweenCallback(Callable.From(() => label.QueueFree()));
        }

        public void SetSelected(bool selected)
        {
            _isSelected = selected;

            if (selected)
            {
                // 선택 효과: 외곽선 또는 글로우
                var shader = new ShaderMaterial();
                shader.Shader = GD.Load<Shader>("res://shaders/outline.shader");
                shader.SetShaderParameter("outline_color", IsPlayerUnit ? new Color(0.3f, 1f, 0.5f, 1f) : new Color(1f, 0.5f, 0.3f, 1f));
                shader.SetShaderParameter("outline_width", 3.0f);
                _sprite.Material = shader;
            }
            else
            {
                _sprite.Material = null;
            }
        }

        public void ApplyStatusEffect(string effectType, float duration)
        {
            // 상태이상 시각 효과 추가
            var effectNode = new Node2D();
            effectNode.Name = $"Effect_{effectType}";

            var particles = new GPUParticles2D();
            particles.Emitting = true;
            particles.Amount = 10;
            particles.Lifetime = duration;
            particles.OneShot = false;

            // 효과 타입별 파티클 설정
            switch (effectType)
            {
                case "burn":
                    particles.Modulate = new Color(1f, 0.3f, 0f, 1f);
                    break;
                case "freeze":
                    particles.Modulate = new Color(0.3f, 0.7f, 1f, 1f);
                    break;
                case "poison":
                    particles.Modulate = new Color(0.3f, 1f, 0.3f, 1f);
                    break;
                case "stun":
                    particles.Modulate = new Color(1f, 1f, 0f, 1f);
                    break;
                case "buff":
                    particles.Modulate = new Color(0.5f, 0.3f, 1f, 1f);
                    break;
            }

            effectNode.AddChild(particles);
            _effectContainer.AddChild(effectNode);

            // 지속시간 후 제거
            var tween = effectNode.CreateTween();
            tween.TweenCallback(Callable.From(() => effectNode.QueueFree()));
            tween.SetDelay(duration);
        }

        public void RemoveStatusEffect(string effectType)
        {
            var effect = _effectContainer.GetNodeOrNull<Node2D>($"Effect_{effectType}");
            effect?.QueueFree();
        }

        // 입력 처리
        public override void _InputEvent(Viewport viewport, InputEvent @event, long shapeIdx)
        {
            if (@event is InputEventMouseButton mouseEvent && mouseEvent.Pressed && mouseEvent.ButtonIndex == MouseButton.Left)
            {
                EmitSignal(SignalName.OnUnitClicked, this);
            }
        }

        public override string[] _GetConfigurationWarnings()
        {
            return Array.Empty<string>();
        }
    }
}