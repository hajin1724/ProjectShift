using System.Collections.Generic;
using UnityEngine;

namespace ProjectShift
{
    public sealed class Squad : MonoBehaviour
    {
        [SerializeField, Range(1, 16)] private int soldierCount = 9;
        [SerializeField, Min(0.05f)] private float modelDiameter = 0.30f;
        [SerializeField, Min(0.05f)] private float soldierSpacing = 0.60f;
        [SerializeField] private Material uniform;
        [SerializeField] private BoxCollider battlefield;
        [SerializeField, Min(0.1f)] private float moveSpeed = 4f;

        [SerializeField, Min(1)] private int soldierMaxHP = 100;
        [SerializeField, Min(1)] private int attackDamage = 8;
        [SerializeField, Min(0.05f)] private float attackInterval = 1.2f;
        [SerializeField, Min(0f)] private float attackRange = 1.25f;
        [SerializeField] private LayerMask sightObstacles;
        public int AttackDamage => attackDamage;
        public float AttackInterval => attackInterval;
        public float AttackRange => attackRange;
        public LayerMask SightObstacles => sightObstacles;
        [SerializeField, Min(0f)] private float engagementRange = 5f;
        [SerializeField, Min(0f)] private float combatMoveLimit = 4f;
        [SerializeField, Min(0.1f)] private float approachSpacing = 0.55f;
        private readonly EngagementPositions engagement = new();
        private float nextAssignment;
        [SerializeField, Range(0.01f, 0.99f)] private float knockdownThreshold = 0.5f;
        [SerializeField, Min(0.1f)] private float downSeconds = 3f;

        private readonly List<SoldierHealth> living = new();
        public IReadOnlyList<SoldierHealth> Living => living;
        private readonly List<SoldierMovement> soldiers = new();
        private bool selected;
        private FormationKind formation;
        private Vector3 center;
        private Quaternion facing = Quaternion.identity;
        private float spacing;
        // 챙의 가장 먼 모서리까지 회전해도 들어갈 반경과 가장자리 여백.
        private float Margin => modelDiameter * 0.69f + 0.08f;
        private Vector3 destination;
        private Vector3[] framePositions;
        [SerializeField, Min(1f)] private float turnSpeed = 540f;

        private void Awake()
        {
            BattlefieldGrid grid = battlefield.GetComponent<BattlefieldGrid>();
            // 가장 넓은 횡대와 쐐기까지 고려해 모든 진형에 같은 병사 간격을 쓴다.
            float halfSpan = Mathf.Max(3.2f, (Mathf.CeilToInt(soldierCount / 2f) - 1) * 0.5f);
            spacing = Mathf.Min(soldierSpacing, (grid.TileSize * 0.5f - Margin) / halfSpan);
            if (spacing * 0.8f < modelDiameter * 1.38f)
            {
                Debug.LogError("타일 크기 또는 병사 간격을 늘리거나 모델 지름을 줄이세요.", this);
                enabled = false;
                gameObject.SetActive(false);
                return;
            }
            transform.position = grid.StartCenter;
            center = destination = transform.position;
            framePositions = new Vector3[soldierCount];
            for (int i = 0; i < soldierCount; i++)
            {
                Vector3 slot = FormationController.GetSlot(formation, i, soldierCount, spacing);
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = $"Soldier {i + 1:00}";
                body.transform.SetParent(transform, false);
                body.transform.localPosition = slot + Vector3.up * modelDiameter;
                body.transform.localScale = Vector3.one * modelDiameter;
                body.GetComponent<Renderer>().sharedMaterial = uniform;

                // 캡슐의 앞쪽에 짧은 챙을 달아 바라보는 방향을 보여 준다.
                GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visor.name = "Visor";
                visor.transform.SetParent(body.transform, false);
                visor.transform.localPosition = new Vector3(0f, 0.52f, 0.37f);
                visor.transform.localScale = new Vector3(0.62f, 0.13f, 0.48f);
                visor.GetComponent<Renderer>().sharedMaterial = uniform;
                Destroy(visor.GetComponent<BoxCollider>());

                var movement = body.AddComponent<SoldierMovement>();
                movement.Configure(i);
                soldiers.Add(movement);
                var health = body.AddComponent<SoldierHealth>();
                health.Initialize(soldierMaxHP, knockdownThreshold, downSeconds);
                body.AddComponent<SoldierAttack>().Initialize(health, this);
                health.StateChanged += OnStateChanged;
                living.Add(health);
            }
        }

        private Vector3 Slot(int index, FormationKind kind)
        {
            return FormationController.GetSlot(kind, index, soldiers.Count, spacing);
        }

        // 전장 경계 안의 두 지점을 잇는 직선도 경계 안에 있다.
        // 현재 중심과 목적지에서 모두 펼칠 수 있어야 이동 중 전환을 허용한다.
        private bool Fits(Vector3 anchor, FormationKind kind)
        {
            Bounds bounds = battlefield.bounds;
            float margin = Margin;
            for (int i = 0; i < soldiers.Count; i++)
            {
                Vector3 p = anchor + Slot(i, kind);
                if (p.x < bounds.min.x + margin || p.x > bounds.max.x - margin ||
                    p.z < bounds.min.z + margin || p.z > bounds.max.z - margin)
                    return false;
            }
            return true;
        }

        public bool TryChangeFormation(FormationKind kind)
        {
            if (!Fits(center, kind) || !Fits(destination, kind)) return false;
            formation = kind;
            return true;
        }

        public void SetSelected(bool selected)
        {
            this.selected = selected;
            foreach (var health in living) ShowState(health);
        }

        private void OnStateChanged(SoldierHealth health)
        {
            ShowState(health);
            if (!health.CanAct)
            {
                var movement = health.GetComponent<SoldierMovement>();
                engagement.Release(movement);
                movement.Stop();
            }
            if (!health.IsAlive)
            {
                int index = living.IndexOf(health);
                living.RemoveAt(index);
                soldiers.RemoveAt(index);
                health.GetComponent<Collider>().enabled = false;
            }
        }

        private void ShowState(SoldierHealth health)
        {
            var properties = new MaterialPropertyBlock();
            Color color = health.CanAct ? Color.cyan :
                health.IsAlive ? new Color(1f, 0.55f, 0.1f) : Color.gray;
            properties.SetColor("_BaseColor", color);
            health.GetComponent<Renderer>().SetPropertyBlock(health.CanAct && !selected ? null : properties);
        }

        public bool TryMoveTo(Vector3 point)
        {
            if (soldiers.Count == 0 || !Fits(point, formation)) return false;
            if (center == destination && point != destination)
                foreach (var soldier in soldiers) soldier.ReactFromRest();
            destination = new Vector3(point.x, center.y, point.z);
            engagement.Clear();
            nextAssignment = Time.time + 0.2f;
            Vector3 direction = destination - center;
            if (direction.sqrMagnitude > 0.000001f)
                facing = Quaternion.LookRotation(direction);
            return true;
        }

        private void Update()
        {
            float step = moveSpeed * Time.deltaTime;
            center = Vector3.MoveTowards(center, destination, step);
            // 같은 시점의 위치를 비교해 먼저 움직인 병사가 다음 병사를 밀지 않게 한다.
            for (int i = 0; i < soldiers.Count; i++)
                framePositions[i] = soldiers[i].transform.position;

            Bounds bounds = battlefield.bounds;
            bounds.Expand(new Vector3(-2f * Margin, 0f, -2f * Margin));
            float clearance = Mathf.Min(modelDiameter * 1.25f, spacing * 0.8f);
            bool assign = center == destination && Time.time >= nextAssignment;
            if (assign) nextAssignment = Time.time + 0.2f;
            for (int i = 0; i < soldiers.Count; i++)
            {
                Vector3 target = center + Slot(i, formation) + Vector3.up * modelDiameter;
                if (!living[i].CanAct) continue;
                var movement = soldiers[i];
                if (assign)
                    engagement.Assign(movement, center, bounds, engagementRange, combatMoveLimit,
                        attackRange * 0.85f, Mathf.Max(approachSpacing, clearance), modelDiameter / 2f, sightObstacles);
                Quaternion desiredFacing = facing;
                bool engaging = engagement.TryGet(movement, out Vector3 approach, out Vector3 enemy);
                if (engaging)
                {
                    target = approach;
                    Vector3 look = enemy - framePositions[i];
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.0001f) desiredFacing = Quaternion.LookRotation(look);
                }
                // 가까운 동료에게서 조금 비켜서되 최종 슬롯과 전장 가장자리에서 멀어지지 않게 한다.
                Vector3 separation = Vector3.zero;
                Vector3 position = framePositions[i];
                for (int j = 0; j < soldiers.Count; j++)
                {
                    if (j == i) continue;
                    Vector3 away = position - framePositions[j];
                    float distance = away.magnitude;
                    if (distance >= clearance) continue;
                    Vector3 outward = distance > 0.001f ? away / distance :
                        (Slot(i, formation) - Slot(j, formation)).normalized;
                    separation += outward * (clearance - distance);
                }
                target += Vector3.ClampMagnitude(separation, modelDiameter);
                if (engaging)
                {
                    Vector3 anchor = center + Vector3.up * modelDiameter;
                    target = anchor + Vector3.ClampMagnitude(target - anchor, combatMoveLimit);
                    // 배정된 자리의 작은 오차는 허용해 정지한 적 주위에서 발이 떨리지 않게 한다.
                    if ((target - position).sqrMagnitude < 0.0025f &&
                        (position - anchor).sqrMagnitude <= combatMoveLimit * combatMoveLimit)
                    {
                        movement.Stop();
                        target = position;
                    }
                }
                movement.Follow(target, desiredFacing, moveSpeed * 1.6f, turnSpeed, bounds,
                    sightObstacles, modelDiameter / 2f);
            }
        }
    }
}
