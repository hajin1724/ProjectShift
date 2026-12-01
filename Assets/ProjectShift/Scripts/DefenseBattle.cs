using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectShift
{
    public enum DefensePhase { Preparation, Defending, Victory, Captured, Retreat, Ended }

    [Serializable]
    public sealed class EscapedSquad
    {
        public string squadName;
        public SquadUnitType unitType;
        public int capacity;
        public List<int> soldierHP = new();
        public List<string> heroIds = new();
    }

    public sealed class DefenseBattle : MonoBehaviour
    {
        [SerializeField] private DefenseCrystal crystal;
        [SerializeField] private BattlefieldGrid grid;
        [SerializeField] private Squad squad;
        [SerializeField] private Squad[] squads = Array.Empty<Squad>();
        [SerializeField] private DefenseWaves waves;
        [SerializeField] private DefensePhase phase;
        [SerializeField] private List<EscapedSquad> survivors = new();
        public DefensePhase Phase => phase;
        [SerializeField] private bool survivalMode;
        [SerializeField, Min(1)] private float survivalSeconds = 480;
        [SerializeField] private bool externalHUD;
        public bool ExternalHUD => externalHUD;
        public float RemainingSeconds => Mathf.Max(0, survivalSeconds - elapsed);
        public event Action PortalStabilized;
        private float elapsed;
        private bool chargeNotified;
        private Bounds exitArea;
        private string result;
        public static Rect HudRect => new Rect(Screen.width - 260, 12, 248, 180);

        private void Start()
        {
            if (squads.Length == 0) squads = new[] { squad }; // 기존 BattleTest의 단일 부대 연결 유지.
            exitArea = new Bounds(grid.StartCenter + Vector3.up, new Vector3(grid.TileSize, 2f, grid.TileSize));
            phase = DefensePhase.Defending;
            crystal.AllowDamageWhenStable = survivalMode;
        }

        private void LateUpdate()
        {
            if (externalHUD && UI.BattleUIBridge.InputBlocked) return;
            if (phase == DefensePhase.Defending)
            {
                crystal.ResolveFrame(Time.deltaTime);
                elapsed += Time.deltaTime;
                if (crystal.Captured)
                {
                    phase = survivalMode ? DefensePhase.Ended : DefensePhase.Captured;
                    if (survivalMode) { result = "방어 실패"; StopCombat(); }
                }
                else if ((survivalMode && RemainingSeconds <= 0) || (!survivalMode && crystal.Stable))
                {
                    phase = DefensePhase.Victory;
                    result = "방어 성공";
                    StopCombat();
                }
                else if (waves != null) waves.Advance(Time.deltaTime, squad, crystal);
                if (crystal.Stable && !chargeNotified && phase == DefensePhase.Defending)
                { chargeNotified = true; PortalStabilized?.Invoke(); }
            }
            else if (phase == DefensePhase.Captured)
                phase = DefensePhase.Retreat;
            else if (phase == DefensePhase.Retreat)
                CheckEscape();
        }

        public void BeginNextCharge()
        {
            if (phase != DefensePhase.Defending || !crystal.Stable) return;
            crystal.BeginNextCharge();
            chargeNotified = false;
        }

        private void CheckEscape()
        {
            bool pending = false;
            foreach (var unit in squads)
            {
                if (unit == null || !unit.gameObject.activeInHierarchy || unit.Living.Count == 0) continue;
                // 실제 생존 병사가 모두 영역에 들어와야 하며 쓰러진 병사는 기상 후 탈출한다.
                bool inside = true;
                foreach (var soldier in unit.Living)
                    if (!soldier.CanAct || !exitArea.Contains(soldier.transform.position)) { inside = false; break; }
                if (!inside) { pending = true; continue; }

                var record = new EscapedSquad { squadName = unit.name, unitType = unit.UnitType, capacity = unit.Capacity };
                foreach (var soldier in unit.Living) record.soldierHP.Add(soldier.CurrentHP);
                survivors.Add(record);
                unit.gameObject.SetActive(false);
            }
            if (pending) { result = $"후퇴 중 · {survivors.Count}개 부대 탈출"; return; }
            int count = 0; foreach (var record in survivors) count += record.soldierHP.Count;
            result = $"크리스탈 점령 · 후퇴 종료 ({survivors.Count}개 부대, {count}명 생존)";
            phase = DefensePhase.Ended;
            StopCombat();
        }

        private void StopCombat()
        {
            foreach (var enemy in EnemyHealth.Active)
                if (enemy.TryGetComponent(out EnemyController controller)) controller.enabled = false;
            foreach (var unit in squads)
            {
                if (unit == null) continue;
                foreach (var health in unit.Living)
                    if (health.TryGetComponent(out SoldierAttack attack)) attack.enabled = false;
                unit.enabled = false;
                if (unit.TryGetComponent(out SquadInput input)) input.enabled = false;
            }
        }

        private void OnGUI()
        {
            if (externalHUD) return;
            GUILayout.BeginArea(HudRect, GUI.skin.box);
            GUILayout.Label($"크리스탈 HP   {crystal.HP} / {crystal.MaximumHP}");
            GUILayout.Label($"포탈 충전   {crystal.Charge:F1}%");
            Rect bar = GUILayoutUtility.GetRect(100, 10);
            GUI.Box(bar, GUIContent.none);
            bar.width *= crystal.Charge / 100f;
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            if (phase == DefensePhase.Defending) GUILayout.Label("방어 진행 중");
            if (phase == DefensePhase.Preparation) GUILayout.Label("준비");
            if (phase == DefensePhase.Captured || phase == DefensePhase.Retreat)
                GUILayout.Label("크리스탈 점령 · 시작 타일로 후퇴하세요");
            if (result != null) GUILayout.Label(result);
            if (phase == DefensePhase.Victory && GUILayout.Button("전투 종료")) phase = DefensePhase.Ended;
            GUILayout.EndArea();
            if (phase == DefensePhase.Retreat && Camera.main != null)
            {
                Vector3 screen = Camera.main.WorldToScreenPoint(grid.StartCenter);
                GUI.Label(new Rect(screen.x - 45, Screen.height - screen.y - 28, 110, 24), "▼ 탈출 지점");
            }
        }
    }
}
