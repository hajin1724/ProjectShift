using UnityEngine;

namespace ProjectShift
{
    [RequireComponent(typeof(EnemyHealth))]
    public sealed class EnemyController : MonoBehaviour
    {
        // 피해와 쿨다운은 AI가 소유하고 외형은 공격 사실만 전달받는다.
        public event System.Action<float> AttackPerformed;
        [SerializeField] private Squad enemies;
        [SerializeField] private Transform crystal;
        [SerializeField] private LayerMask sightObstacles;
        [SerializeField, Min(0f)] private float crystalStopDistance = 1.2f;
        [SerializeField, Min(0f)] private float moveSpeed = 2.8f;
        [SerializeField, Min(0f)] private float detectionRange = 18f;
        [SerializeField, Min(0f)] private float attackRange = 0.85f;
        private SoldierHealth target;
        private RangedAttack rangedAttack;
        private void Awake() => rangedAttack = GetComponent<RangedAttack>();
        private float nextScan;
        [SerializeField, Min(1)] private int attackDamage = 15;
        [SerializeField, Min(0.05f)] private float attackInterval = 1f;
        private float nextAttack;
        [SerializeField, Min(1)] private int crystalDamage = 12;
        [SerializeField, Min(0.05f)] private float crystalAttackInterval = 1.5f;
        private DefenseCrystal crystalHealth;
        [SerializeField, Min(0.1f)] private float approachSpacing = 0.6f;
        [SerializeField, Min(0.05f)] private float bodyRadius = 0.24f;
        private Transform reservedGoal;
        private Vector3 reservedOffset;
        private bool hasPlace;
        private float nextPlaceSearch;
        [SerializeField, Min(0f)] private float attackHoldMargin = 0.12f;
        private bool holdingAttack;
        private Transform attackGoal;
        private Transform observedGoal;
        [SerializeField] private bool collectCombatStats;
        [SerializeField] private int successfulAttacks, rangeFailures, sightFailures, targetChanges, positionAssignments;
        private float nextDiagnostic;
        private float nextRouteCheck;
        private Vector3 routeWaypoint;
        private Transform routeGoal;
        private bool routeFound;

        [ContextMenu("Log Combat Stats")]
        private void LogCombatStats() => Debug.Log($"{name}: hits={successfulAttacks}, range={rangeFailures}, sight={sightFailures}, targets={targetChanges}, positions={positionAssignments}", this);

        [ContextMenu("Reset Combat Stats")]
        private void ResetCombatStats()
        {
            successfulAttacks = rangeFailures = sightFailures = targetChanges = positionAssignments = 0;
            nextDiagnostic = 0f;
        }

        private void OnDisable()
        {
            reservedGoal = null;
            hasPlace = false;
            holdingAttack = false;
        }

        private bool ReservePlace(Transform goal, float range, out Vector3 point)
        {
            point = transform.position;
            if (reservedGoal != goal)
            {
                reservedGoal = goal;
                hasPlace = false;
                nextPlaceSearch = 0f;
            }
            // 목표의 이동을 따라가되, 가려진 자리와 공격 거리 밖의 예약은 다시 고른다.
            Vector3 held = goal.position + reservedOffset;
            held.y = transform.position.y;
            if (hasPlace && (reservedOffset.magnitude > range ||
                Physics.CheckSphere(held, bodyRadius, sightObstacles, QueryTriggerInteraction.Ignore) ||
                !CombatSight.Clear(held, goal.position - held, sightObstacles))) hasPlace = false;
            float radius = range * 0.9f;
            float spacing = Mathf.Max(approachSpacing, bodyRadius * 2f + 0.02f);
            int count = Mathf.Clamp(Mathf.FloorToInt(Mathf.PI /
                Mathf.Asin(Mathf.Min(1f, spacing / Mathf.Max(0.001f, 2f * radius)))), 1, 32);
            if (!hasPlace)
            {
                if (Time.time < nextPlaceSearch) return false;
                nextPlaceSearch = Time.time + 0.15f;
                float best = float.PositiveInfinity;
                for (int i = 0; i < count; i++)
                {
                    float angle = i * Mathf.PI * 2f / count;
                    Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    Vector3 candidate = goal.position + offset;
                    candidate.y = transform.position.y;
                    if (Physics.CheckSphere(candidate, bodyRadius, sightObstacles, QueryTriggerInteraction.Ignore) ||
                        !CombatSight.Clear(candidate, goal.position - candidate, sightObstacles)) continue;
                    bool occupied = false;
                    foreach (var enemy in EnemyHealth.Active)
                    {
                        if (!enemy.TryGetComponent(out EnemyController ai) || ai == this || !ai.hasPlace) continue;
                        Vector3 other = ai.reservedGoal != null ? ai.reservedGoal.position + ai.reservedOffset : enemy.transform.position;
                        other.y = candidate.y;
                        float clearance = Mathf.Max(spacing, Mathf.Max(ai.approachSpacing, bodyRadius + ai.bodyRadius + 0.02f));
                        if ((candidate - other).sqrMagnitude < clearance * clearance * 0.99f)
                        {
                            occupied = true;
                            break;
                        }
                    }
                    float distance = (candidate - transform.position).sqrMagnitude;
                    if (occupied || distance >= best) continue;
                    best = distance;
                    reservedOffset = offset;
                    hasPlace = true;
                }
                if (hasPlace && collectCombatStats) positionAssignments++;
            }
            if (!hasPlace) return false;
            point = goal.position + reservedOffset;
            point.y = transform.position.y;
            return true;
        }

        private void Start()
        {
            if (crystal != null) crystalHealth = crystal.GetComponent<DefenseCrystal>();
        }

        public void SetObjectives(Squad squad, DefenseCrystal objective)
        {
            enemies = squad;
            crystal = objective.transform;
            crystalHealth = objective;
            if (rangedAttack != null) rangedAttack.SetCrystal(objective);
        }

        private void Update()
        {
            if (Time.time >= nextScan || (target != null && (!target.isActiveAndEnabled || !target.IsAlive)))
            {
                nextScan = Time.time + 0.15f;
                if (collectCombatStats && target != null && target.IsAlive && Time.time >= nextAttack &&
                    !CombatSight.Clear(transform.position, target.transform.position - transform.position, sightObstacles))
                {
                    sightFailures++;
                    nextDiagnostic = Time.time + 0.15f;
                }
                if (SoldierHealth.Active.Count > 0)
                    target = FindVisibleSoldier();
                else target = null;
            }
            bool trackingSoldier = target != null && target.isActiveAndEnabled && target.IsAlive;
            Transform goal = trackingSoldier ? target.transform :
                (crystalHealth == null || crystalHealth.Vulnerable ? crystal : null);
            if (observedGoal != goal)
            {
                if (collectCombatStats) targetChanges++;
                observedGoal = goal;
                holdingAttack = false;
            }
            if (!trackingSoldier && crystalHealth != null && !crystalHealth.Vulnerable)
            {
                hasPlace = false;
                return;
            }
            if (goal == null) { hasPlace = false; return; }
            Vector3 direction = goal.position - transform.position;
            direction.y = 0f;
            float distance = direction.magnitude;
            float stopDistance = rangedAttack != null ? rangedAttack.Range * 0.9f :
                trackingSoldier ? attackRange : crystalStopDistance;
            // 예약 자리는 접근용이다. 실제 사거리 안에서는 움직이는 예약점을 쫓지 않고 공격한다.
            bool visible = rangedAttack != null ? rangedAttack.HasSight(trackingSoldier ? (Component)target : crystalHealth) :
                CombatSight.Clear(transform.position, goal.position - transform.position, sightObstacles);
            bool inRange = distance <= stopDistance + 0.0001f;
            bool wasHolding = holdingAttack && attackGoal == goal;
            if (collectCombatStats && Time.time >= nextDiagnostic && Time.time >= nextAttack)
            {
                nextDiagnostic = Time.time + 0.15f;
                if (!inRange) rangeFailures++;
                else if (!visible) sightFailures++;
            }
            if (visible && (inRange || (wasHolding && distance <= stopDistance + attackHoldMargin && Time.time < nextAttack)))
            {
                if (!wasHolding)
                {
                    reservedGoal = goal;
                    reservedOffset = transform.position - goal.position;
                    reservedOffset.y = 0f;
                    hasPlace = true;
                    if (collectCombatStats) positionAssignments++;
                }
                holdingAttack = true;
                attackGoal = goal;
                if (direction.sqrMagnitude > 0.000001f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 540f * Time.deltaTime);
                // 궁수는 접근/자리 예약만 공유한다. 피해와 발사 주기는 RangedAttack이 전담한다.
                if (rangedAttack != null) return;
                if (inRange && Time.time >= nextAttack)
                {
                    if (trackingSoldier)
                    {
                        nextAttack = Time.time + attackInterval;
                        target.TakeDamage(attackDamage);
                    }
                    else if (crystalHealth != null && crystalHealth.Vulnerable)
                    {
                        nextAttack = Time.time + crystalAttackInterval;
                        crystalHealth.TakeDamage(crystalDamage);
                    }
                    else return;
                    AttackPerformed?.Invoke(trackingSoldier ? attackInterval : crystalAttackInterval);
                    if (collectCombatStats) successfulAttacks++;
                    Debug.DrawLine(transform.position, goal.position, trackingSoldier ? Color.red : Color.magenta, 0.2f);
                }
                return;
            }
            holdingAttack = false;
            if (!ReservePlace(goal, stopDistance, out Vector3 approach)) return;
            Vector3 toPlace = approach - transform.position;
            if (toPlace.sqrMagnitude < 0.000001f) return;
            // 반대편 예약으로 직진하면 목표와 앞선 공격자를 관통하므로 바깥 원을 따라 접근한다.
            Vector3 radial = transform.position - goal.position;
            radial.y = 0f;
            float angle = Vector3.SignedAngle(radial, reservedOffset, Vector3.up);
            Vector3 waypoint = approach;
            if (radial.sqrMagnitude > 0.0001f && Mathf.Abs(angle) > 12f)
            {
                float outerRadius = reservedOffset.magnitude + Mathf.Max(approachSpacing, bodyRadius * 2f) + bodyRadius * 2f;
                Vector3 around = Quaternion.AngleAxis(Mathf.Clamp(angle, -25f, 25f), Vector3.up) * radial.normalized;
                waypoint = goal.position + around * outerRadius;
                waypoint.y = transform.position.y;
            }
            var routes = CastleApproachRoutes.Active;
            if (routes != null && routes.Clear(transform.position, approach, bodyRadius) &&
                (radial.magnitude > stopDistance + approachSpacing * 3f || !routes.Clear(transform.position, waypoint, bodyRadius)))
                waypoint = approach;
            if (routes != null && !routes.Clear(transform.position, approach, bodyRadius))
            {
                if (Time.time >= nextRouteCheck || routeGoal != goal || Vector3.Distance(transform.position, routeWaypoint) < 0.35f)
                {
                    routeGoal = goal; nextRouteCheck = Time.time + 0.5f;
                    routeFound = routes.TryNext(transform.position, approach, bodyRadius, out routeWaypoint);
                }
                if (!routeFound) return;
                waypoint = routeWaypoint;
            }
            Vector3 travel = waypoint - transform.position;
            Vector3 next = Vector3.MoveTowards(transform.position, waypoint, moveSpeed * Time.deltaTime);
            if (!CanStep(next))
            {
                // 한 방향으로 비켜가므로 양쪽으로 번갈아 밀며 떨지 않는다. 막히면 대기한다.
                Vector3 side = Vector3.Cross(Vector3.up, travel.normalized);
                next = transform.position + (side + travel.normalized * 0.25f).normalized *
                    Mathf.Min(moveSpeed * Time.deltaTime, travel.magnitude);
                if (!CanStep(next)) return;
            }
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(next - transform.position), 540f * Time.deltaTime);
            transform.position = next;
        }

        private bool CanStep(Vector3 next)
        {
            Vector3 step = next - transform.position;
            if (step.sqrMagnitude < 0.00000001f) return false;
            Vector3 up = Vector3.up * bodyRadius;
            if (Physics.CheckCapsule(next-up, next+up, bodyRadius, sightObstacles, QueryTriggerInteraction.Ignore) ||
                Physics.CapsuleCast(transform.position-up, transform.position+up, bodyRadius, step.normalized,
                    step.magnitude, sightObstacles, QueryTriggerInteraction.Ignore)) return false;
            foreach (var other in EnemyHealth.Active)
            {
                if (other.gameObject == gameObject) continue;
                Vector3 offset = other.transform.position - transform.position;
                offset.y = 0f;
                float clearance = bodyRadius + (other.TryGetComponent(out EnemyController ai) ? ai.bodyRadius : bodyRadius);
                float oldGap = offset.magnitude;
                // 경로 전체를 검사해 낮은 프레임률에서도 다른 고블린을 뚫고 지나가지 않는다.
                Vector3 closest = step * Mathf.Clamp01(Vector3.Dot(offset, step) / step.sqrMagnitude);
                if (oldGap >= clearance)
                {
                    if ((offset - closest).magnitude < clearance) return false;
                }
                else if ((offset - step).magnitude <= oldGap + 0.00001f) return false;
            }
            return true;
        }

        private void OnDrawGizmosSelected()
        {
            if (!hasPlace || reservedGoal == null) return;
            Gizmos.color = Color.yellow;
            Vector3 point = reservedGoal.position + reservedOffset;
            point.y = transform.position.y;
            Gizmos.DrawWireSphere(point, bodyRadius);
            Gizmos.DrawLine(transform.position, point);
        }

        private SoldierHealth FindVisibleSoldier()
        {
            if (rangedAttack != null) return rangedAttack.FindSoldier(rangedAttack.DetectionRange);
            float closest = detectionRange * detectionRange;
            SoldierHealth visible = null;
            // 유효한 현재 표적은 유지해 가까운 병사 사이에서 예약이 계속 바뀌는 것을 막는다.
            if (target != null && target.isActiveAndEnabled && target.IsAlive)
            {
                Vector3 delta = target.transform.position - transform.position;
                if (delta.x * delta.x + delta.z * delta.z <= closest &&
                    CombatSight.Clear(transform.position, delta, sightObstacles)) return target;
            }
            // 탐지 규칙은 유지하고, 특정 한 부대 대신 현재 전장의 아군 명단을 사용한다.
            foreach (SoldierHealth soldier in SoldierHealth.Active)
            {
                if (soldier == null || !soldier.isActiveAndEnabled || !soldier.IsAlive) continue;
                Vector3 offset = soldier.transform.position - transform.position;
                Vector3 sightLine = offset;
                offset.y = 0f;
                if (offset.sqrMagnitude > closest) continue;
                // 탐지는 XZ 평면에서, 시야는 두 유닛의 몸체 중심 사이에서 검사한다.
                if (!CombatSight.Clear(transform.position, sightLine, sightObstacles)) continue;
                closest = offset.sqrMagnitude;
                visible = soldier;
            }
            return visible;
        }
    }
}
