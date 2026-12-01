using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ProjectShift
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class BattleCameraZoom : MonoBehaviour
    {
        [Tooltip("Orthographic Size는 작을수록 확대됩니다.")]
        [SerializeField, Min(0.1f)] private float minimumSize = 6f;
        [SerializeField, Min(0.1f)] private float maximumSize = 40f;
        [SerializeField, Min(0.1f)] private float initialSize = 16f;
        [Tooltip("마우스 휠 한 칸당 변경할 Size입니다.")]
        [SerializeField, Min(0.01f)] private float zoomPerStep = 1.5f;
        [Tooltip("목표 줌에 부드럽게 접근하는 시간입니다. 작을수록 빠르게 반응합니다.")]
        [SerializeField, Min(0.01f)] private float smoothTime = 0.15f;

        [Header("Keyboard movement · WASD / Arrow keys")]
        [SerializeField, Min(0f)] private float moveSpeed = 12f;
        [Tooltip("이 Orthographic Size에서 Move Speed를 그대로 사용합니다.")]
        [SerializeField, Min(0.1f)] private float referenceZoomSize = 16f;
        [Tooltip("비워두면 BattlefieldGrid의 BoxCollider를 시작 시 한 번 찾습니다.")]
        [SerializeField] private BoxCollider battlefieldBounds;
        [SerializeField] private Vector2 fallbackFieldSize = new Vector2(60f, 50f);
        [SerializeField, Min(0f)] private float boundaryMargin = 2f;
        [Header("Modal UI input blocking")]
        [Tooltip("일시정지/증강 선택 패널의 루트. 하나라도 활성화되어 있으면 이동과 줌을 차단합니다.")]
        [SerializeField] private GameObject[] blockingPanels = new GameObject[0];
        [SerializeField] private bool inputBlocked;

        private Camera battleCamera;
        private DefenseBattle defense;
        private float targetSize;
        private float zoomVelocity;

        // 시간 정지를 사용하지 않는 모달 UI에서도 열기/닫기 이벤트로 호출할 수 있다.
        public void SetInputBlocked(bool blocked) => inputBlocked = blocked;

        private bool ControlsBlocked()
        {
            if (UI.BattleUIBridge.InputBlocked || inputBlocked || Time.timeScale <= 0f || SquadInput.IsFormationMenuOpen) return true;
            foreach (var panel in blockingPanels)
                if (panel != null && panel.activeInHierarchy) return true;
            return false;
        }

        private void Awake() => battleCamera = GetComponent<Camera>();

        private void Start()
        {
            if (!battleCamera.orthographic)
            {
                Debug.LogWarning("BattleCameraZoom은 Orthographic 카메라에 사용하세요.", this);
                enabled = false;
                return;
            }
            // BattlefieldGrid.Awake의 전장 전체 구도 설정이 끝난 뒤 시작 줌을 적용한다.
            defense = FindAnyObjectByType<DefenseBattle>();
            if (battlefieldBounds == null)
            {
                var grid = FindAnyObjectByType<BattlefieldGrid>();
                if (grid != null) battlefieldBounds = grid.GetComponent<BoxCollider>();
            }
            targetSize = Mathf.Clamp(initialSize, minimumSize, maximumSize);
            battleCamera.orthographicSize = targetSize;
        }

        private void LateUpdate()
        {
            if (ControlsBlocked())
            {
                // 메뉴가 열리는 순간 잔여 줌 보간도 멈추고, 닫힌 뒤 갑자기 이어지지 않게 한다.
                targetSize = battleCamera.orthographicSize;
                zoomVelocity = 0f;
                return;
            }
            Mouse mouse = Mouse.current;
            if (mouse != null && !PointerOverUI(mouse.position.ReadValue()))
            {
                float steps = mouse.scroll.ReadValue().y;
                // Input System 1.20의 기본값은 플랫폼 공통 ±1이다.
                // 설정이 Windows 원시 범위(±120)로 바뀌어도 같은 감도로 처리한다.
                if (InputSystem.settings.scrollDeltaBehavior ==
                    InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
                    (Application.platform == RuntimePlatform.WindowsEditor ||
                     Application.platform == RuntimePlatform.WindowsPlayer)) steps /= 120f;
                targetSize -= steps * zoomPerStep;
            }
            targetSize = Mathf.Clamp(targetSize, minimumSize, maximumSize);
            battleCamera.orthographicSize = Mathf.Clamp(Mathf.SmoothDamp(
                battleCamera.orthographicSize, targetSize, ref zoomVelocity, smoothTime,
                Mathf.Infinity, Time.unscaledDeltaTime), minimumSize, maximumSize);
            MoveKeyboard(ReadMovement(), Time.unscaledDeltaTime);
        }

        private static Vector2 ReadMovement()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return Vector2.zero;
            float x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
            float y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
            return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        }

        private void MoveKeyboard(Vector2 input, float deltaTime)
        {
            if (input.sqrMagnitude < 0.000001f) return;
            Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            Vector3 up = Vector3.ProjectOnPlane(transform.up, Vector3.up).normalized;
            Vector3 direction = Vector3.ClampMagnitude(right * input.x + up * input.y, 1f);
            float zoomScale = Mathf.Clamp(battleCamera.orthographicSize / referenceZoomSize, 0.35f, 2.5f);
            Vector3 step = direction * (moveSpeed * zoomScale * deltaTime);

            // 카메라 본체는 비스듬히 떨어져 있으므로 화면 중앙이 지면을 보는 점을 제한한다.
            // 카메라의 Y 좌표와 회전은 변경하지 않는다.
            Bounds bounds = battlefieldBounds != null ? battlefieldBounds.bounds :
                new Bounds(Vector3.zero, new Vector3(fallbackFieldSize.x, 0f, fallbackFieldSize.y));
            var ground = new Plane(Vector3.up, new Vector3(0f, bounds.max.y, 0f));
            Ray centerRay = battleCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!ground.Raycast(centerRay, out float distance)) return;
            Vector3 focus = centerRay.GetPoint(distance);
            Vector3 desired = focus + step;
            desired.x = Mathf.Clamp(desired.x, bounds.min.x - boundaryMargin, bounds.max.x + boundaryMargin);
            desired.z = Mathf.Clamp(desired.z, bounds.min.z - boundaryMargin, bounds.max.z + boundaryMargin);
            transform.position += new Vector3(desired.x - focus.x, 0f, desired.z - focus.z);
        }

        private bool PointerOverUI(Vector2 pointer)
        {
            if (SquadInput.IsFormationMenuOpen) return true;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return true;
            return defense != null && !defense.ExternalHUD && defense.isActiveAndEnabled && DefenseBattle.HudRect.Contains(
                new Vector2(pointer.x, Screen.height - pointer.y));
        }

        private void OnValidate()
        {
            minimumSize = Mathf.Max(0.1f, minimumSize);
            maximumSize = Mathf.Max(minimumSize, maximumSize);
            initialSize = Mathf.Clamp(initialSize, minimumSize, maximumSize);
            zoomPerStep = Mathf.Max(0.01f, zoomPerStep);
            smoothTime = Mathf.Max(0.01f, smoothTime);
            moveSpeed = Mathf.Max(0f, moveSpeed);
            referenceZoomSize = Mathf.Max(0.1f, referenceZoomSize);
            boundaryMargin = Mathf.Max(0f, boundaryMargin);
            fallbackFieldSize = new Vector2(Mathf.Max(1f, fallbackFieldSize.x), Mathf.Max(1f, fallbackFieldSize.y));
        }
    }
}
