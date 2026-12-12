using Godot;
using System;
using TimeKiller.Gameplay;

namespace TimeKiller.UI.Components
{
    /// <summary>
    /// 필드/벤치에 배치되는 유닛 슬롯
    /// 드래그 앤 드롭 지원
    /// </summary>
    [GlobalClass]
    public partial class UnitSlot : Control
    {
        // 시그널
        [Signal] public delegate void OnUnitDroppedEventHandler(int slotIndex, UnitInstance unit);
        [Signal] public delegate void OnUnitRemovedEventHandler(int slotIndex);
        [Signal] public delegate void OnUnitRightClickedEventHandler(UnitInstance unit);

        // UI 노드
        private TextureRect _unitIcon;
        private Label _unitName;
        private Label _unitLevel;
        private ProgressBar _hpBar;
        private Control _starContainer;
        private ColorRect _highlightRect;
        private ColorRect _synergyGlow;

        // 상태
        public int SlotIndex { get; set; } = -1;
        private UnitInstance _currentUnit = null;
        private bool _isDragging = false;
        private Vector2 _dragStartPos;

        public override void _Ready()
        {
            CacheNodes();
            SetupDragDrop();
            UpdateVisuals();
        }

        private void CacheNodes()
        {
            _unitIcon = GetNode<TextureRect>("UnitIcon");
            _unitName = GetNode<Label>("UnitInfo/UnitName");
            _unitLevel = GetNode<Label>("UnitInfo/UnitLevel");
            _hpBar = GetNode<ProgressBar>("HPBar");
            _starContainer = GetNode<Control>("StarContainer");
            _highlightRect = GetNode<ColorRect>("HighlightRect");
            _synergyGlow = GetNode<ColorRect>("SynergyGlow");

            // 초기 상태
            _highlightRect.Visible = false;
            _synergyGlow.Visible = false;
        }

        private void SetupDragDrop()
        {
            // 마우스 이벤트 처리
            MouseEntered += () => _highlightRect.Visible = true;
            MouseExited += () => _highlightRect.Visible = false;

            // 우클릭 처리
            GuiInput += OnGuiInput;
        }

        private void OnGuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton mouseEvent && mouseEvent.Pressed && mouseEvent.ButtonIndex == MouseButton.Right)
            {
                EmitSignal(SignalName.OnUnitRightClicked, _currentUnit);
                GetViewport().SetInputAsHandled();
            }
        }

        /// <summary>
        /// 유닛 설정
        /// </summary>
        public void SetUnit(UnitInstance unit)
        {
            _currentUnit = unit;
            UpdateVisuals();
        }

        /// <summary>
        /// 현재 슬롯의 유닛 반환
        /// </summary>
        public UnitInstance GetUnit()
        {
            return _currentUnit;
        }

        /// <summary>
        /// 유닛 제거
        /// </summary>
        public void ClearUnit()
        {
            _currentUnit = null;
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            if (_currentUnit == null)
            {
                _unitIcon.Texture = null;
                _unitIcon.Visible = false;
                _unitName.Text = "";
                _unitLevel.Text = "";
                _hpBar.Visible = false;
                _starContainer.Visible = false;
                _synergyGlow.Visible = false;
                return;
            }

            var data = _currentUnit.Data;
            var stats = _currentUnit.GetComputedStats();

            // 아이콘
            if (!string.IsNullOrEmpty(data.IconPath))
            {
                var texture = ResourceLoader.Load<Texture2D>(data.IconPath);
                if (texture != null)
                {
                    _unitIcon.Texture = texture;
                    _unitIcon.Visible = true;
                }
            }
            else
            {
                _unitIcon.Visible = false;
            }

            // 이름 (희귀도 색상)
            _unitName.Text = data.DisplayName;
            _unitName.AddThemeColorOverride("font_color", GetRarityColor(data.Rarity));

            // 레벨
            _unitLevel.Text = $"Lv.{_currentUnit.Level} ★{_currentUnit.Stars}";
            _unitLevel.AddThemeColorOverride("font_color", GetStarColor(_currentUnit.Stars));

            // HP 바
            _hpBar.MaxValue = stats.MaxHP;
            _hpBar.Value = _currentUnit.CurrentHP;
            _hpBar.Visible = true;

            // 별 표시
            UpdateStars();

            // 시너지 글로우 (필드 슬롯인 경우만)
            CheckSynergyGlow();
        }

        private void UpdateStars()
        {
            _starContainer.GetChildren().ToList().ForEach(c => c.QueueFree());

            for (int i = 1; i <= _currentUnit.Stars; i++)
            {
                var star = new TextureRect();
                star.Texture = ResourceLoader.Load<Texture2D>("res://assets/ui/star.png");
                star.CustomMinimumSize = new Vector2(16, 16);
                star.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
                _starContainer.AddChild(star);
            }
        }

        private void CheckSynergyGlow()
        {
            // 필드 슬롯이고 시너지 활성화 시 글로우 표시
            var runManager = RunManager.Instance;
            if (runManager != null && runManager.DeployedUnits.Contains(_currentUnit))
            {
                var synergies = SynergySystem.CalculateActiveSynergies(runManager.DeployedUnits);
                bool hasSynergy = synergies.Any(s => s.Units.Contains(_currentUnit));
                _synergyGlow.Visible = hasSynergy;
                if (hasSynergy)
                {
                    _synergyGlow.Color = new Color(1, 0.9f, 0.3f, 0.5f);
                }
            }
            else
            {
                _synergyGlow.Visible = false;
            }
        }

        private Color GetRarityColor(UnitRarity rarity)
        {
            return rarity switch
            {
                UnitRarity.Common => Colors.White,
                UnitRarity.Uncommon => new Color(0.3f, 1f, 0.3f),
                UnitRarity.Rare => new Color(0.3f, 0.6f, 1f),
                UnitRarity.Epic => new Color(0.8f, 0.3f, 1f),
                UnitRarity.Legendary => new Color(1f, 0.8f, 0.2f),
                UnitRarity.Mythic => new Color(1f, 0.3f, 0.3f),
                _ => Colors.White
            };
        }

        private Color GetStarColor(int stars)
        {
            return stars switch
            {
                1 => Colors.White,
                2 => new Color(0.3f, 1f, 0.3f),
                3 => new Color(0.3f, 0.6f, 1f),
                _ => Colors.White
            };
        }

        // === 드래그 앤 드롭 ===

        public override void _GuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton mouseEvent)
            {
                if (mouseEvent.Pressed && mouseEvent.ButtonIndex == MouseButton.Left && _currentUnit != null)
                {
                    _isDragging = true;
                    _dragStartPos = mouseEvent.Position;
                }
                else if (!mouseEvent.Pressed && mouseEvent.ButtonIndex == MouseButton.Left && _isDragging)
                {
                    _isDragging = false;

                    // 드롭 타겟 확인
                    var dropTarget = GetDropTargetAtPosition(mouseEvent.GlobalPosition);
                    if (dropTarget != null && dropTarget != this)
                    {
                        EmitSignal(SignalName.OnUnitDropped, dropTarget.SlotIndex, _currentUnit);
                    }
                }
            }
            else if (@event is InputEventMouseMotion mouseMotion && _isDragging)
            {
                // 드래그 프리뷰 (선택사항: 커서에 유닛 아이콘 따라다니게)
            }
        }

        private UnitSlot GetDropTargetAtPosition(Vector2 globalPos)
        {
            var viewport = GetViewport();
            var control = viewport.GuiGetMouseOverControl();

            while (control != null)
            {
                if (control is UnitSlot slot)
                    return slot;
                control = control.GetParent<Control>();
            }
            return null;
        }

        public override void _Process(double delta)
        {
            if (_isDragging)
            {
                _highlightRect.Visible = true;
                _highlightRect.Color = new Color(1, 1, 0.3f, 0.5f);
            }
            else
            {
                _highlightRect.Visible = false;
            }
        }
    }
}