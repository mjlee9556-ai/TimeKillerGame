using Godot;
using System;

namespace TimeKiller.Core
{
    /// <summary>
    /// 입력 매니저 - 터치/마우스/게임패드/키보드 통합 처리
    /// 모바일/PC 크로스플랫폼 입력 추상화
    /// </summary>
    [GlobalClass]
    public partial class InputManager : Node
    {
        private static InputManager _instance;
        public static InputManager Instance => _instance;

        // 입력 상태
        public Vector2 MousePosition { get; private set; }
        public Vector2 TouchPosition { get; private set; }
        public bool IsTouching { get; private set; }
        public bool IsDragging { get; private set; }
        public Vector2 DragStartPosition { get; private set; }
        public float DragDistance { get; private set; }

        // 입력 모드
        public enum InputMode
        {
            Mouse,
            Touch,
            Gamepad,
            Keyboard
        }
        public InputMode CurrentMode { get; private set; } = InputMode.Mouse;

        // 이벤트
        public event Action<Vector2> OnClick;           // 클릭/탭 (월드 좌표)
        public event Action<Vector2> OnRightClick;      // 우클릭/롱프레스
        public event Action<Vector2, Vector2> OnDrag;   // 드래그 (시작, 현재)
        public event Action OnDragStart;
        public event Action OnDragEnd;
        public event Action<float> OnScroll;            // 스크롤/핀치 줌
        public event Action<string> OnActionPressed;    // 액션 버튼 (확인, 취소, 메뉴 등)
        public event Action<string> OnActionReleased;
        public event Action<Vector2> OnMoveInput;       // 이동 입력 (WASD/좌스틱)

        public override void _EnterTree()
        {
            _instance = this;
            ProcessMode = ProcessModeEnum.Always;
        }

        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            // 마우스/터치 통합 처리
            if (@event is InputEventMouseButton mouseButton)
            {
                HandleMouseButton(mouseButton);
            }
            else if (@event is InputEventMouseMotion mouseMotion)
            {
                HandleMouseMotion(mouseMotion);
            }
            else if (@event is InputEventScreenTouch screenTouch)
            {
                HandleScreenTouch(screenTouch);
            }
            else if (@event is InputEventScreenDrag screenDrag)
            {
                HandleScreenDrag(screenDrag);
            }
            else if (@event is InputEventKey key)
            {
                HandleKey(key);
            }
            else if (@event is InputEventJoypadButton joyButton)
            {
                HandleJoypadButton(joyButton);
            }
            else if (@event is InputEventJoypadMotion joyMotion)
            {
                HandleJoypadMotion(joyMotion);
            }
        }

        private void HandleMouseButton(InputEventMouseButton @event)
        {
            CurrentMode = InputMode.Mouse;
            MousePosition = @event.Position;

            if (@event.Pressed)
            {
                if (@event.ButtonIndex == MouseButton.Left)
                {
                    IsTouching = true;
                    DragStartPosition = @event.Position;
                    OnDragStart?.Invoke();
                }
                else if (@event.ButtonIndex == MouseButton.Right)
                {
                    OnRightClick?.Invoke(GetWorldPosition(@event.Position));
                }
                else if (@event.ButtonIndex == MouseButton.WheelUp)
                {
                    OnScroll?.Invoke(1f);
                }
                else if (@event.ButtonIndex == MouseButton.WheelDown)
                {
                    OnScroll?.Invoke(-1f);
                }
            }
            else // Released
            {
                if (@event.ButtonIndex == MouseButton.Left)
                {
                    if (IsDragging)
                    {
                        OnDragEnd?.Invoke();
                        IsDragging = false;
                    }
                    else
                    {
                        // 클릭으로 간주 (드래그 거리 임계값 이하)
                        if (DragDistance < 10f)
                        {
                            OnClick?.Invoke(GetWorldPosition(@event.Position));
                        }
                    }
                    IsTouching = false;
                }
            }
        }

        private void HandleMouseMotion(InputEventMouseMotion @event)
        {
            MousePosition = @event.Position;

            if (IsTouching)
            {
                float distance = DragStartPosition.DistanceTo(@event.Position);
                if (distance > 10f && !IsDragging)
                {
                    IsDragging = true;
                }

                if (IsDragging)
                {
                    DragDistance = distance;
                    OnDrag?.Invoke(GetWorldPosition(DragStartPosition), GetWorldPosition(@event.Position));
                }
            }
        }

        private void HandleScreenTouch(InputEventScreenTouch @event)
        {
            CurrentMode = InputMode.Touch;
            TouchPosition = @event.Position;

            if (@event.Pressed)
            {
                IsTouching = true;
                DragStartPosition = @event.Position;
                OnDragStart?.Invoke();
            }
            else
            {
                if (IsDragging)
                {
                    OnDragEnd?.Invoke();
                    IsDragging = false;
                }
                else
                {
                    if (DragDistance < 20f) // 터치는 더 관대하게
                    {
                        OnClick?.Invoke(GetWorldPosition(@event.Position));
                    }
                }
                IsTouching = false;
            }
        }

        private void HandleScreenDrag(InputEventScreenDrag @event)
        {
            TouchPosition = @event.Position;

            if (IsTouching)
            {
                float distance = DragStartPosition.DistanceTo(@event.Position);
                if (distance > 20f && !IsDragging)
                {
                    IsDragging = true;
                }

                if (IsDragging)
                {
                    DragDistance = distance;
                    OnDrag?.Invoke(GetWorldPosition(DragStartPosition), GetWorldPosition(@event.Position));
                }
            }
        }

        private void HandleKey(InputEventKey @event)
        {
            CurrentMode = InputMode.Keyboard;

            if (@event.Pressed && !@event.Echo)
            {
                // 액션 매핑
                string action = GetActionFromKey(@event.Keycode);
                if (!string.IsNullOrEmpty(action))
                {
                    OnActionPressed?.Invoke(action);
                }

                // 이동 입력
                Vector2 move = GetMoveVectorFromKey(@event.Keycode);
                if (move != Vector2.Zero)
                {
                    OnMoveInput?.Invoke(move);
                }
            }
            else if (!@event.Pressed)
            {
                string action = GetActionFromKey(@event.Keycode);
                if (!string.IsNullOrEmpty(action))
                {
                    OnActionReleased?.Invoke(action);
                }
            }
        }

        private void HandleJoypadButton(InputEventJoypadButton @event)
        {
            CurrentMode = InputMode.Gamepad;

            if (@event.Pressed)
            {
                string action = GetActionFromJoypadButton(@event.ButtonIndex);
                if (!string.IsNullOrEmpty(action))
                {
                    OnActionPressed?.Invoke(action);
                }
            }
            else
            {
                string action = GetActionFromJoypadButton(@event.ButtonIndex);
                if (!string.IsNullOrEmpty(action))
                {
                    OnActionReleased?.Invoke(action);
                }
            }
        }

        private void HandleJoypadMotion(InputEventJoypadMotion @event)
        {
            CurrentMode = InputMode.Gamepad;

            // 좌스틱: 이동
            if (@event.Axis == JoyAxis.LeftX || @event.Axis == JoyAxis.LeftY)
            {
                float deadzone = 0.2f;
                float x = Math.Abs(Input.GetJoyAxis(0, JoyAxis.LeftX)) > deadzone ? Input.GetJoyAxis(0, JoyAxis.LeftX) : 0;
                float y = Math.Abs(Input.GetJoyAxis(0, JoyAxis.LeftY)) > deadzone ? Input.GetJoyAxis(0, JoyAxis.LeftY) : 0;

                if (x != 0 || y != 0)
                {
                    OnMoveInput?.Invoke(new Vector2(x, y));
                }
            }

            // 우스틱: 카메라/커서
            if (@event.Axis == JoyAxis.RightX || @event.Axis == JoyAxis.RightY)
            {
                // 카메라 제어 등
            }

            // 트리거: 줌/스크롤
            if (@event.Axis == JoyAxis.TriggerLeft || @event.Axis == JoyAxis.TriggerRight)
            {
                float val = Input.GetJoyAxis(0, @event.Axis);
                if (val > 0.5f)
                {
                    OnScroll?.Invoke(@event.Axis == JoyAxis.TriggerRight ? 1f : -1f);
                }
            }
        }

        private Vector2 GetWorldPosition(Vector2 screenPos)
        {
            // 화면 좌표를 월드 좌표로 변환
            var camera = GetViewport().GetCamera2D();
            if (camera != null)
            {
                return canvas_transform.AffineInverse() * screenPos;
            }
            return screenPos;
        }

        private string GetActionFromKey(Key keycode)
        {
            return keycode switch
            {
                Key.Enter or Key.NumpadEnter or Key.Space => "confirm",
                Key.Escape or Key.Backspace => "cancel",
                Key.Tab => "menu",
                Key.F1 => "help",
                Key.F5 => "reload",
                Key.F12 => "debug",
                _ => null
            };
        }

        private Vector2 GetMoveVectorFromKey(Key keycode)
        {
            return keycode switch
            {
                Key.W or Key.Up => Vector2.Up,
                Key.S or Key.Down => Vector2.Down,
                Key.A or Key.Left => Vector2.Left,
                Key.D or Key.Right => Vector2.Right,
                _ => Vector2.Zero
            };
        }

        private string GetActionFromJoypadButton(JoyButton button)
        {
            return button switch
            {
                JoyButton.A => "confirm",
                JoyButton.B => "cancel",
                JoyButton.Start => "menu",
                JoyButton.Back => "menu",
                JoyButton.X => "skill_1",
                JoyButton.Y => "skill_2",
                JoyButton.DpadUp => "up",
                JoyButton.DpadDown => "down",
                JoyButton.DpadLeft => "left",
                JoyButton.DpadRight => "right",
                _ => null
            };
        }

        /// <summary>
        /// 진동 트리거 (모바일/게임패드)
        /// </summary>
        public void TriggerVibration(float duration = 0.1f, float intensity = 1.0f)
        {
            if (!GameConfig.Instance.EnableVibration) return;

            if (OS.HasFeature("Vibration"))
            {
                OS.VibrateHandheld((long)(duration * 1000));
            }

            // 게임패드 진동
            for (int i = 0; i < Input.GetConnectedJoypads().Length; i++)
            {
                Input.StartJoyVibration(i, intensity, intensity, duration);
            }
        }

        /// <summary>
        /// 마우스 커서 잠금/해제 (PC 전용)
        /// </summary>
        public void SetMouseCaptured(bool captured)
        {
            if (GameConfig.Instance.IsDesktop)
            {
                Input.MouseMode = captured ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
            }
        }

        public bool IsActionPressed(string action)
        {
            return Input.IsActionPressed(action);
        }

        public float GetActionStrength(string action)
        {
            return Input.GetActionStrength(action);
        }
    }
}