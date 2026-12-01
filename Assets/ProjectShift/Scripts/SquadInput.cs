using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace ProjectShift
{
    public sealed class SquadInput : MonoBehaviour
    {
        [SerializeField] private Camera battleCamera;
        [SerializeField] private BoxCollider ground;
        [SerializeField] private BattlefieldGrid grid;
        private Squad selected;
        public static Squad Selected => inputOwner != null ? inputOwner.selected : null;
        public static void SelectSquad(Squad squad)
        {
            if (inputOwner == null || UI.BattleUIBridge.InputBlocked) return;
            if (inputOwner.selected != null) inputOwner.selected.SetSelected(false);
            inputOwner.selected = squad;
            if (squad != null) squad.SetSelected(true);
            inputOwner.menuOpen = false;
        }
        private static SquadInput inputOwner;
        public static bool IsFormationMenuOpen => inputOwner != null && inputOwner.menuOpen;

        private void OnDisable()
        {
            if (inputOwner == this) inputOwner = null;
            if (selected != null) selected.SetSelected(false);
            selected = null;
            menuOpen = false;
        }

        private bool menuOpen;
        private string message;
        [SerializeField] private bool logInputDiagnostics;
        [SerializeField] private string lastInputResult;
        private float noticeUntil;
        private void Report(string text, bool notice = false)
        {
            lastInputResult = text;
            if (notice) { message = text; noticeUntil = Time.unscaledTime + 2.5f; }
            if (logInputDiagnostics) Debug.Log(text, this);
        }

        private void OnGUI()
        {
            if (inputOwner != this) return;
            if (!menuOpen)
            {
                // 기존 IMGUI 안내만 재사용한다. 별도 UI 에셋은 만들지 않는다.
                if (Time.unscaledTime < noticeUntil) GUI.Label(new Rect(16, Screen.height - 45, 650, 30), message);
                return;
            }
            if (selected == null) return;
            GUILayout.BeginArea(new Rect(16, 16, 240, 195), GUI.skin.box);
            GUILayout.Label("SHIFT · 진형 선택");
            FormationButton("밀집 진형", FormationKind.Compact);
            FormationButton("일자 진형", FormationKind.Line);
            FormationButton("쐐기 진형", FormationKind.Wedge);
            GUILayout.Label(message);
            GUILayout.EndArea();
        }

        private void FormationButton(string label, FormationKind kind)
        {
            if (!GUILayout.Button(label)) return;
            if (selected.TryChangeFormation(kind)) menuOpen = false;
            else message = "장애물 없는 넓은 공간으로 이동한 뒤 선택하세요.";
        }

        private void Update()
        {
            // 부대를 복제해도 입력을 처리하는 컴포넌트는 하나만 사용한다.
            if (inputOwner == null) inputOwner = this;
            if (inputOwner != this || UI.BattleUIBridge.InputBlocked) return;
            if (selected != null && (!selected.isActiveAndEnabled || selected.Living.Count == 0))
            {
                selected.SetSelected(false);
                selected = null;
                menuOpen = false;
            }
            Keyboard keyboard = Keyboard.current;
            if (selected != null && keyboard != null &&
                (keyboard.leftShiftKey.wasPressedThisFrame || keyboard.rightShiftKey.wasPressedThisFrame))
            {
                menuOpen = !menuOpen;
                message = "Shift 키로 닫기";
            }
            if (menuOpen) return;

            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            bool select = mouse.leftButton.wasPressedThisFrame;
            bool move = mouse.rightButton.wasPressedThisFrame;
            if (!select && !move) return;
            Vector2 pointer = mouse.position.ReadValue();
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) { Report("UI에서 입력 차단"); return; }
            var defense = FindFirstObjectByType<DefenseBattle>();
            if (defense != null && !defense.ExternalHUD && defense.isActiveAndEnabled && DefenseBattle.HudRect.Contains(
                new Vector2(pointer.x, Screen.height - pointer.y))) { Report("방어전 HUD에서 입력 차단"); return; }

            Camera active = Camera.main;
            if (active == null || !active.isActiveAndEnabled) active = battleCamera;
            if (active == null || !active.isActiveAndEnabled || !active.pixelRect.Contains(pointer)) { Report("활성 카메라/화면 범위 확인 필요", true); return; }
            Ray ray = active.ScreenPointToRay(pointer);
            if (select)
            {
                if (selected != null) selected.SetSelected(false);
                selected = SelectFromRay(ray);
                if (selected != null) selected.SetSelected(true);
            }

            if (move)
            {
                if (selected == null) { Report("선택된 부대 없음", true); return; }
                if (!TryGroundPoint(ray, out Vector3 point)) { Report("전장 바닥 밖 클릭", true); return; }
                if (!grid.TryGetWalkableTile(point, out BattleTile tile)) { Report("금지 타일 또는 그리드 밖", true); return; }
                if (!selected.TryMoveTo(tile.Center)) { Report(selected.LastMoveFailure, true); return; }
                grid.ShowDestination(tile);
                Report($"이동 승인: {tile.Coordinates}, 클릭 {point}");
            }
        }

        public bool TryGroundPoint(Ray ray, out Vector3 point)
        {
            point = default;
            if (ground == null || Mathf.Abs(ray.direction.y) < 0.00001f) return false;
            Bounds bounds = ground.bounds;
            // 평평한 전장의 수학적 바닥면. 줌에 따른 near-plane 원점/거리와 다른 Collider에 영향받지 않는다.
            float distance = (bounds.max.y - ray.origin.y) / ray.direction.y;
            point = ray.GetPoint(distance);
            return point.x >= bounds.min.x && point.x <= bounds.max.x && point.z >= bounds.min.z && point.z <= bounds.max.z;
        }

        private Squad SelectFromRay(Ray ray)
        {
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                var soldier = hit.collider.GetComponentInParent<SoldierHealth>();
                var squad = soldier != null && soldier.IsAlive ? soldier.GetComponentInParent<Squad>() : null;
                if (squad != null && squad.isActiveAndEnabled) return squad;
            }
            return TryGroundPoint(ray, out Vector3 floor) ? FindSquadOnTile(floor) : null;
        }

        public Squad FindSquadOnTile(Vector3 point)
        {
            if (!grid.TryGetTile(point, out BattleTile tile)) return null;
            Squad nearest = null;
            float best = float.PositiveInfinity;
            // 클릭할 때만 조회한다. 같은 타일에서는 클릭점과 부대 중심이 가까운 부대를 선택한다.
            foreach (var squad in FindObjectsByType<Squad>(FindObjectsSortMode.InstanceID))
            {
                if (!squad.isActiveAndEnabled || squad.Living.Count == 0) continue;
                bool occupies = grid.TryGetTile(squad.Center, out BattleTile centerTile) && centerTile == tile;
                if (!occupies)
                    foreach (var soldier in squad.Living)
                        if (soldier != null && soldier.isActiveAndEnabled && soldier.IsAlive &&
                            grid.TryGetTile(soldier.transform.position, out BattleTile memberTile) && memberTile == tile)
                        { occupies = true; break; }
                if (!occupies) continue;
                Vector3 delta = squad.Center - point;
                float distance = delta.x * delta.x + delta.z * delta.z;
                if (distance >= best) continue;
                nearest = squad;
                best = distance;
            }
            return nearest;
        }
    }
}
