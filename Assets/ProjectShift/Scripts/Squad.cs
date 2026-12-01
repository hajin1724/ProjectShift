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
        [SerializeField] private SoldierVisual soldierVisualPrefab;
        [Header("Squad unit type")]
        [SerializeField] private SquadUnitType unitType;
        [SerializeField] private SquadMember infantryPrefab;
        [SerializeField] private SquadMember archerPrefab;
        [SerializeField] private bool useSceneStartTile;
        private SquadUnitType activeUnitType;
        private SquadMember memberPrefab;
        private int capacity, nextMemberId;
        public SquadUnitType UnitType => Application.isPlaying ? activeUnitType : unitType;
        public int Capacity => capacity;
        public int Number { get; private set; }
        public Color TeamColor { get; private set; } = Color.white;
        public bool IsStationary => center == destination && soldiers.TrueForAll(s => (s.transform.position - center - Slot(soldiers.IndexOf(s), formation) - Vector3.up * modelDiameter).sqrMagnitude < 0.04f);
        public void SetIdentity(int number, Color color) { Number = number; TeamColor = color; foreach(var h in living) ShowState(h); }
        private sealed class Arrival { public Vector3 exit; public bool exited; public float deadline; }
        private readonly Dictionary<SoldierMovement, Arrival> arrivals = new();
        public bool HasArrivals => arrivals.Count > 0;
        [SerializeField] private RangedWeaponData rangedWeapon;
        [SerializeField] private ArrowProjectile rangedProjectile;
        [SerializeField] private RangedVisual rangedVisualPrefab;
        private readonly Dictionary<SoldierMovement, RangedAttack> rangedSoldiers = new();
        public int RangedCommandVersion { get; private set; }
        public static float AugmentAttackMultiplier { get; private set; } = 1f;
        public static float AugmentHealthMultiplier { get; private set; } = 1f;
        public static void ResetAugments() { AugmentAttackMultiplier = 1f; AugmentHealthMultiplier = 1f; }
        public static void IncreaseAttack() => AugmentAttackMultiplier *= 1.15f;
        public static void IncreaseHealth()
        {
            AugmentHealthMultiplier *= 1.15f;
            foreach (var soldier in SoldierHealth.Active) soldier.IncreaseMaximumHP(1.15f);
        }
        public float OutgoingMultiplier => Mathf.Max(0f, outgoingMultipliers[(int)formation]) * AugmentAttackMultiplier;
        [SerializeField] private BoxCollider battlefield;
        [SerializeField, Min(0.1f)] private float moveSpeed = 4f;

        [SerializeField, Min(1)] private int soldierMaxHP = 100;
        [SerializeField, Min(1)] private int attackDamage = 8;
        [SerializeField, Min(0.05f)] private float attackInterval = 1.2f;
        [SerializeField, Min(0f)] private float attackRange = 1.25f;
        [SerializeField] private LayerMask sightObstacles;
        [Tooltip("X: 밀집, Y: 일자, Z: 쐐기. 기본 공격력에 곱하며 누적하지 않습니다.")]
        [SerializeField] private Vector3 outgoingMultipliers = new Vector3(1f, 0.9f, 1.25f);
        [Tooltip("X: 밀집, Y: 일자, Z: 쐐기. 받은 피해에 곱합니다.")]
        [SerializeField] private Vector3 incomingMultipliers = new Vector3(1f, 0.8f, 1.2f);
        [SerializeField, Min(0f)] private float compactMoveLimit = 2f;
        [Tooltip("일자 진형에서 각 병사의 원래 슬롯을 기준으로 허용하는 전투 이동 반경")]
        [SerializeField, Min(0f)] private float lineSlotMoveLimit = 1.2f;
        public Vector3 Center => center;
        public int AttackDamage => Mathf.Max(0, Mathf.RoundToInt(attackDamage * OutgoingMultiplier));
        public float IncomingMultiplier => Mathf.Max(0f, incomingMultipliers[(int)formation]);
        private float ActiveMoveLimit => Mathf.Max(0f, formation == FormationKind.Compact ?
            Mathf.Min(compactMoveLimit, combatMoveLimit) : combatMoveLimit);

        [ContextMenu("Log Current Formation Stats")]
        private void LogFormationStats() =>
            Debug.Log($"{formation} · Attack {AttackDamage} (x{outgoingMultipliers[(int)formation]}) · Incoming x{IncomingMultiplier}", this);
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
        private BattlefieldGrid movementGrid;
        [SerializeField, Range(1, 6)] private int placementSearchRings = 4;
        private Vector3[] framePositions;
        [SerializeField, Min(1f)] private float turnSpeed = 540f;

        public static readonly HashSet<Squad> Active = new();
        public string LastMoveFailure { get; private set; }
        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        private readonly List<Squad> yieldingUnits = new();
        public bool WaitingFor(Squad other) => yieldingUnits.Contains(other);
        public bool WaitingForClearance => yieldingUnits.Count > 0;

        public bool UsesTile(BattlefieldGrid grid, BattleTile tile, bool includeReservation = true)
        {
            if (grid != movementGrid || soldiers.Count == 0 || !isActiveAndEnabled) return false;
            if (grid.TryGetTile(center, out var c) && c == tile) return true;
            if (includeReservation && grid.TryGetTile(destination, out var d) && d == tile) return true;
            foreach (var member in soldiers)
                if (TouchesTile(grid, tile, member.transform.position, modelDiameter / 2f)) return true;
            for (int i = 0; includeReservation && i < soldiers.Count; i++)
                if (TouchesTile(grid, tile, destination + Slot(i, formation), Margin)) return true;
            return false;
        }
        // 통과 중인 현재 타일은 독점하지 않는다. 최종 배치와 정지 부대의 실제 공간만 예약한다.
        public bool ReservesTile(BattlefieldGrid grid, BattleTile tile)
        {
            if (grid != movementGrid || soldiers.Count == 0 || !isActiveAndEnabled) return false;
            if (grid.TryGetTile(destination, out var d) && d == tile) return true;
            for (int i = 0; i < soldiers.Count; i++)
                if (TouchesTile(grid, tile, destination + Slot(i, formation), Margin)) return true;
            return center == destination && UsesTile(grid, tile, false);
        }
        private static bool TouchesTile(BattlefieldGrid grid, BattleTile tile, Vector3 p, float radius) =>
            Mathf.Abs(p.x - tile.Center.x) < grid.TileSize / 2f + radius &&
            Mathf.Abs(p.z - tile.Center.z) < grid.TileSize / 2f + radius;

        private bool FreeTiles(Vector3 anchor, FormationKind kind, int count)
        {
            for (int i = -1; i < count; i++)
            {
                Vector3 p = anchor + (i < 0 ? Vector3.zero : FormationController.GetSlot(kind, i, count, spacing));
                float radius = i < 0 ? 0 : Margin;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector3 offset = new Vector3((corner % 2 == 0 ? -1 : 1) * radius, 0, (corner < 2 ? -1 : 1) * radius);
                    if (!movementGrid.TryGetTile(p + offset, out var tile) || !movementGrid.IsAvailable(tile, this)) return false;
                }
            }
            return true;
        }

        private void Awake()
        {
            activeUnitType = unitType;
            memberPrefab = unitType == SquadUnitType.Archer ? archerPrefab : infantryPrefab;
            capacity = Mathf.Clamp(soldierCount, 1, 16);
            if ((memberPrefab != null && memberPrefab.UnitType != activeUnitType) ||
                (activeUnitType == SquadUnitType.Archer && (memberPrefab == null || rangedWeapon == null || rangedProjectile == null)))
            {
                Debug.LogError($"{name}: 병종에 맞는 프리팹과 원거리 설정을 연결하세요. 다른 병종으로 대체하지 않습니다.", this);
                enabled = false; return;
            }
            BattlefieldGrid grid = battlefield.GetComponent<BattlefieldGrid>();
            movementGrid = grid;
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
            if (useSceneStartTile)
            {
                if (!grid.TryGetWalkableTile(transform.position, out BattleTile tile))
                { Debug.LogError($"{name}: 시작 위치가 이동 가능한 타일 밖입니다.", this); enabled = false; return; }
                transform.position = tile.Center;
            }
            else transform.position = grid.StartCenter;
            center = destination = transform.position;
            framePositions = new Vector3[capacity];
            for (int i = 0; i < capacity; i++) SpawnMember(i, capacity);
        }

        // 시작 편성과 향후 병력 보충이 반드시 같은 병종/프리팹 생성 경로를 사용한다.
        private void SpawnMember(int i, int total)
        {
            bool ranged = activeUnitType == SquadUnitType.Archer;
            Vector3 slot = FormationController.GetSlot(formation, i, total, spacing);
            GameObject body = memberPrefab != null ? Instantiate(memberPrefab.gameObject) : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = $"{activeUnitType} {++nextMemberId:00}";
            body.transform.SetParent(transform, false);
            body.transform.position = center + slot + Vector3.up * modelDiameter;
            body.transform.localScale = Vector3.one * modelDiameter;
            body.GetComponent<Renderer>().sharedMaterial = uniform;

            if (memberPrefab == null && soldierVisualPrefab == null && !ranged)
            {
                // 모델이 연결되지 않은 테스트 부대는 기존 캡슐을 사용한다.
                GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visor.name = "Visor";
                visor.transform.SetParent(body.transform, false);
                visor.transform.localPosition = new Vector3(0f, 0.52f, 0.37f);
                visor.transform.localScale = new Vector3(0.62f, 0.13f, 0.48f);
                visor.GetComponent<Renderer>().sharedMaterial = uniform;
                Destroy(visor.GetComponent<BoxCollider>());
            }

            var member = body.GetComponent<SquadMember>();
            if (member != null) member.Initialize(this);
            var movement = body.GetComponent<SoldierMovement>() ?? body.AddComponent<SoldierMovement>();
            movement.Configure(nextMemberId - 1);
            soldiers.Add(movement);
            var health = body.GetComponent<SoldierHealth>() ?? body.AddComponent<SoldierHealth>();
            health.Initialize(Mathf.CeilToInt(soldierMaxHP * AugmentHealthMultiplier), knockdownThreshold, downSeconds);
            SoldierAttack attack = null;
            if (ranged)
            {
                var bowAttack = body.GetComponent<RangedAttack>() ?? body.AddComponent<RangedAttack>();
                var graphics = body.GetComponentInChildren<RangedVisual>();
                if (graphics == null && rangedVisualPrefab != null) graphics = Instantiate(rangedVisualPrefab, body.transform, false);
                bowAttack.Configure(rangedWeapon, rangedProjectile, sightObstacles, graphics);
                rangedSoldiers.Add(movement, bowAttack);
            }
            else
            {
                attack = body.GetComponent<SoldierAttack>() ?? body.AddComponent<SoldierAttack>();
                attack.Initialize(health, this);
            }
            if (!ranged && soldierVisualPrefab != null)
            {
                body.GetComponent<Renderer>().enabled = false;
                var visual = body.GetComponentInChildren<SoldierVisual>() ?? Instantiate(soldierVisualPrefab, body.transform, false);
                visual.Initialize(health, attack, this);
            }
            health.StateChanged += OnStateChanged;
            living.Add(health);
            ShowState(health);
        }

        public int TryReinforce(int requestedCount)
        {
            if (!isActiveAndEnabled || living.Count == 0 || requestedCount <= 0 || capacity == 0) return 0;
            int added = Mathf.Min(requestedCount, capacity - living.Count);
            int total = living.Count + added;
            if (added <= 0 || !FreeTiles(center, formation, total) || !FreeTiles(destination, formation, total) || !FitsCount(center, formation, total) || !FitsCount(destination, formation, total)) return 0;
            int first = living.Count;
            for (int i = first; i < total; i++) SpawnMember(i, total);
            engagement.Clear(); nextAssignment = 0f; RangedCommandVersion++;
            return added;
        }

        public bool ReinforceFrom(Vector3 spawn, Vector3 exit)
        {
            if (living.Count == 0 || living.Count >= Capacity || !IsStationary || HasArrivals || !SoldierClearance.Clear(spawn, exit, modelDiameter / 2f, sightObstacles)) return false;
            Vector3 slot = center + FormationController.GetSlot(formation, living.Count, living.Count + 1, spacing) + Vector3.up * modelDiameter;
            if (!SoldierClearance.Clear(exit, slot, modelDiameter / 2f, sightObstacles) || TryReinforce(1) != 1) return false;
            var soldier = soldiers[soldiers.Count - 1]; soldier.transform.position = spawn;
            arrivals.Add(soldier, new Arrival { exit = exit, deadline = Time.time + 15f });
            if (soldier.TryGetComponent<SoldierAttack>(out var melee)) melee.enabled = false;
            if (soldier.TryGetComponent<RangedAttack>(out var ranged)) ranged.SetSlotReady(false);
            return true;
        }

        private Vector3 Slot(int index, FormationKind kind)
        {
            return FormationController.GetSlot(kind, index, soldiers.Count, spacing);
        }

        // 전장 경계 안의 두 지점을 잇는 직선도 경계 안에 있다.
        // 현재 중심과 목적지에서 모두 펼칠 수 있어야 이동 중 전환을 허용한다.
        private bool Fits(Vector3 anchor, FormationKind kind)
            => FitsCount(anchor, kind, soldiers.Count);

        private bool FitsCount(Vector3 anchor, FormationKind kind, int count)
        {
            Bounds bounds = battlefield.bounds;
            float margin = Margin;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = anchor + FormationController.GetSlot(kind, i, count, spacing);
                if (p.x < bounds.min.x + margin || p.x > bounds.max.x - margin ||
                    p.z < bounds.min.z + margin || p.z > bounds.max.z - margin)
                    return false;
                Vector3 body = p + Vector3.up * modelDiameter;
                if (!SoldierClearance.Clear(body, body, modelDiameter / 2f, sightObstacles)) return false;
            }
            return true;
        }

        private bool ClearRoutes(Vector3 anchor, FormationKind kind)
        {
            for (int i = 0; i < soldiers.Count; i++)
            {
                Vector3 slot = Slot(i, kind) + Vector3.up * modelDiameter;
                // 현재 실제 위치→현재 슬롯과 슬롯→목적지 모두 검사한다.
                if (!SoldierClearance.Clear(soldiers[i].transform.position, center + slot, modelDiameter / 2f, sightObstacles)
                    || !SoldierClearance.Clear(center + slot, anchor + slot, modelDiameter / 2f, sightObstacles)) return false;
            }
            return true;
        }

        private bool TryPlacement(BattleTile tile, out Vector3 anchor, bool ignoreUnits = false)
        {
            // 진형 폭을 뺀 실제 여유 폭으로 후보 간격을 정한다. 좁은 여백도 건너뛰지 않는다.
            Vector3 min = Vector3.zero, max = Vector3.zero;
            for (int i = 0; i < soldiers.Count; i++) { min = Vector3.Min(min, Slot(i, formation)); max = Vector3.Max(max, Slot(i, formation)); }
            float half = movementGrid.TileSize / 2f - Margin;
            float left = -half - min.x, right = half - max.x, back = -half - min.z, front = half - max.z;
            int rings = Mathf.Clamp(placementSearchRings, 1, 6);
            // 중심 우선, 이후 가까운 사각 고리 순서. 전체 진형은 선택 타일 안에 남는다.
            for (int ring = 0; ring <= rings; ring++)
            for (int z = -ring; z <= ring; z++)
            for (int x = -ring; x <= ring; x++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                anchor = tile.Center + new Vector3(x < 0 ? -x * left / rings : x * right / rings, 0, z < 0 ? -z * back / rings : z * front / rings);
                bool inside = true;
                for (int i = 0; i < soldiers.Count; i++)
                {
                    Vector3 offset = anchor + Slot(i, formation) - tile.Center;
                    if (Mathf.Abs(offset.x) + Margin > movementGrid.TileSize / 2f ||
                        Mathf.Abs(offset.z) + Margin > movementGrid.TileSize / 2f) { inside = false; break; }
                }
                if (inside && (ignoreUnits || FreeTiles(anchor, formation, soldiers.Count)) && Fits(anchor, formation) && ClearRoutes(anchor, formation)) return true;
            }
            anchor = default;
            return false;
        }

        private bool InsideDestinationTile(FormationKind kind)
        {
            if (!movementGrid.TryGetTile(destination, out BattleTile tile)) return false;
            for (int i = 0; i < soldiers.Count; i++)
            {
                Vector3 offset = destination + Slot(i, kind) - tile.Center;
                if (Mathf.Abs(offset.x) + Margin > movementGrid.TileSize / 2f ||
                    Mathf.Abs(offset.z) + Margin > movementGrid.TileSize / 2f) return false;
            }
            return true;
        }

        public bool TryChangeFormation(FormationKind kind)
        {
            if (!FreeTiles(center, kind, soldiers.Count) || !FreeTiles(destination, kind, soldiers.Count) || !InsideDestinationTile(kind) || !Fits(center, kind) || !Fits(destination, kind) || !ClearRoutes(destination, kind)) return false;
            formation = kind;
            RangedCommandVersion++;
            engagement.Clear();
            nextAssignment = 0f;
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
                arrivals.Remove(soldiers[index]);
                rangedSoldiers.Remove(soldiers[index]);
                living.RemoveAt(index);
                soldiers.RemoveAt(index);
                health.GetComponent<Collider>().enabled = false;
            }
        }

        private void ShowState(SoldierHealth health)
        {
            var visual = health.GetComponentInChildren<SoldierVisual>();
            if (visual != null)
            {
                visual.ShowState(selected);
                return;
            }
            var rangedVisual = health.GetComponentInChildren<RangedVisual>();
            if (rangedVisual != null && health.IsAlive) rangedVisual.SetTeamColor(TeamColor);
            var properties = new MaterialPropertyBlock();
            Color color = health.CanAct ? Color.cyan :
                health.IsAlive ? new Color(1f, 0.55f, 0.1f) : Color.gray;
            properties.SetColor("_BaseColor", color);
            health.GetComponent<Renderer>().SetPropertyBlock(health.CanAct && !selected ? null : properties);
        }

        public bool TryMoveTo(Vector3 point)
        {
            LastMoveFailure = null;
            if (soldiers.Count == 0 || !movementGrid.TryGetWalkableTile(point, out BattleTile tile))
            { LastMoveFailure = "전장 밖 또는 금지 타일입니다."; return false; }
            // 먼저 지형/진형만 검사한다. 타 부대는 별도의 양보 계획으로 해결한다.
            if (!TryPlacement(tile, out point, true))
            { LastMoveFailure = "진형 배치 공간 또는 직선 이동 경로가 막혀 있습니다."; return false; }
            var corridor = PlacementTiles(point);
            var blockers = new List<Squad>();
            foreach (var other in Active)
            {
                if (other == null || other == this || other.movementGrid != movementGrid || other.Living.Count == 0) continue;
                foreach (var cell in corridor)
                    if (other.ReservesTile(movementGrid, cell)) { blockers.Add(other); break; }
            }
            blockers.Sort((a,b) => a.Number.CompareTo(b.Number));
            var plans = new Dictionary<Squad, Vector3>();
            var yieldPaths = new HashSet<BattleTile>();
            foreach (var blocker in blockers)
            {
                if (!blocker.TryPlanYield(corridor, yieldPaths, out var parking))
                { LastMoveFailure = "앞 부대가 비킬 안전한 빈 타일이 없습니다. 주변 공간을 먼저 확보하세요."; return false; }
                plans.Add(blocker, parking);
                yieldPaths.UnionWith(blocker.PlacementTiles(parking));
            }
            // 모든 양보 목적지를 확보한 뒤 한 번에 적용한다. 실패 시 기존 명령은 보존된다.
            yieldingUnits.Clear();
            foreach (var plan in plans) yieldingUnits.Add(plan.Key);
            foreach (var plan in plans) { plan.Key.yieldingUnits.Clear(); plan.Key.SetDestination(plan.Value); }
            SetDestination(point);
            return true;
        }

        private bool TryPlanYield(HashSet<BattleTile> requestedCorridor, HashSet<BattleTile> otherYieldPaths, out Vector3 parking)
        {
            parking = default;
            if (HasArrivals) return false;
            var candidates = new List<BattleTile>(movementGrid.Tiles);
            candidates.Sort((a,b) => {
                int distance = (a.Center-center).sqrMagnitude.CompareTo((b.Center-center).sqrMagnitude);
                return distance != 0 ? distance : a.Coordinates.x != b.Coordinates.x ? a.Coordinates.x.CompareTo(b.Coordinates.x) : a.Coordinates.y.CompareTo(b.Coordinates.y);
            });
            foreach (var candidate in candidates)
            {
                if (!candidate.Walkable || requestedCorridor.Contains(candidate) || otherYieldPaths.Contains(candidate)) continue;
                if (!TryPlacement(candidate, out var anchor)) continue;
                var path = PlacementTiles(anchor);
                bool clear = true;
                foreach (var cell in path)
                    if (!movementGrid.IsAvailable(cell, this) || otherYieldPaths.Contains(cell)) { clear = false; break; }
                if (!clear) continue;
                parking = anchor;
                return true;
            }
            return false;
        }

        private HashSet<BattleTile> PlacementTiles(Vector3 anchor)
        {
            var result = new HashSet<BattleTile>();
            for (int i = -1; i < soldiers.Count; i++)
            {
                Vector3 position = anchor + (i < 0 ? Vector3.zero : Slot(i, formation));
                float radius = i < 0 ? 0 : Margin;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector3 offset = new Vector3((corner % 2 == 0 ? -1 : 1) * radius, 0,
                        (corner < 2 ? -1 : 1) * radius);
                    if (movementGrid.TryGetTile(position + offset, out var cell)) result.Add(cell);
                }
            }
            return result;
        }

        private void SetDestination(Vector3 point)
        {
            if (center == destination && point != destination)
                foreach (var soldier in soldiers) soldier.ReactFromRest();
            destination = new Vector3(point.x, center.y, point.z);
            RangedCommandVersion++;
            engagement.Clear();
            nextAssignment = Time.time + 0.2f;
            Vector3 direction = destination - center;
            if (direction.sqrMagnitude > 0.000001f)
                facing = Quaternion.LookRotation(direction);
        }

        private void Update()
        {
            yieldingUnits.RemoveAll(unit => unit == null || !unit.isActiveAndEnabled || unit.Living.Count == 0 || unit.IsStationary);
            float step = WaitingForClearance ? 0f : moveSpeed * Time.deltaTime;
            Vector3 nextCenter = Vector3.MoveTowards(center, destination, step);
            // 아군과는 통과 중 겹칠 수 있다. 목적지 양보 완료만 기다리며,
            // 실제 성벽/크리스탈은 명령 시 ClearRoutes와 병사별 Follow에서 계속 검사한다.
            center = nextCenter;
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
                Vector3 combatAnchor = formation == FormationKind.Line ? target : center + Vector3.up * modelDiameter;
                float leash = formation == FormationKind.Line ? Mathf.Max(0f, lineSlotMoveLimit) : ActiveMoveLimit;
                if (!living[i].CanAct) continue;
                var movement = soldiers[i];
                bool ranged = rangedSoldiers.TryGetValue(movement, out var bowAttack);
                bool arriving = arrivals.TryGetValue(movement, out var arrival);
                if (assign && !ranged && !arriving)
                    engagement.Assign(movement, combatAnchor, bounds, engagementRange, leash,
                        attackRange * 0.85f, Mathf.Max(approachSpacing, clearance), modelDiameter / 2f, sightObstacles);
                Quaternion desiredFacing = ranged && bowAttack.ControlsFacing ? movement.transform.rotation : facing;
                Vector3 approach = default, enemy = default;
                bool engaging = !ranged && !arriving && engagement.TryGet(movement, out approach, out enemy);
                if (engaging)
                {
                    target = approach;
                    Vector3 look = enemy - framePositions[i];
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.0001f) desiredFacing = Quaternion.LookRotation(look);
                    // 이미 공격 가능한 병사는 적 중심을 따라 원을 계속 움직이지 않는다.
                    // 그렇지 않으면 빠른 병사가 느린 근접 적에게서 영원히 같은 간격으로 물러난다.
                    if (look.sqrMagnitude <= attackRange * attackRange &&
                        CombatSight.Clear(framePositions[i], enemy - framePositions[i], sightObstacles))
                        target = framePositions[i];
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
                if (arriving)
                {
                    if ((position - arrival.exit).sqrMagnitude < 0.04f) arrival.exited = true;
                    if (!arrival.exited) target = arrival.exit;
                    bool joined = arrival.exited && (target - position).sqrMagnitude < 0.04f;
                    // 장애물/명령 변경으로 합류가 막히면 이번 충원만 취소한다.
                    // 목록과 실제 오브젝트를 함께 정리하여 다음 충원이 영구 대기하지 않게 한다.
                    if (!joined && Time.time >= arrival.deadline)
                    {
                        var recruit = living[i];
                        recruit.StateChanged -= OnStateChanged;
                        arrivals.Remove(movement);
                        rangedSoldiers.Remove(movement);
                        living.RemoveAt(i);
                        soldiers.RemoveAt(i);
                        Destroy(recruit.gameObject);
                        return; // 다음 프레임에 변경된 인원으로 슬롯과 위치 스냅샷을 다시 계산한다.
                    }
                    if (joined)
                    {
                        arrivals.Remove(movement);
                        if (movement.TryGetComponent<SoldierAttack>(out var melee)) melee.enabled = true;
                        if (ranged) bowAttack.enabled = true;
                    }
                }
                if (ranged)
                    bowAttack.SetSlotReady(!arriving && center == destination && (target - position).sqrMagnitude < 0.0025f);
                if (engaging)
                {
                    Vector3 anchor = combatAnchor;
                    target = anchor + Vector3.ClampMagnitude(target - anchor, leash);
                    // 배정된 자리의 작은 오차는 허용해 정지한 적 주위에서 발이 떨리지 않게 한다.
                    if ((target - position).sqrMagnitude < 0.0025f &&
                        (position - anchor).sqrMagnitude <= leash * leash)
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


