using UnityEngine;

namespace ProjectShift
{
    public enum RangedState { Idle, Aiming, Reloading }

    [DisallowMultipleComponent]
    public sealed class RangedAttack : MonoBehaviour
    {
        [SerializeField] private RangedFaction faction;
        [SerializeField] private RangedWeaponData weapon;
        [SerializeField] private ArrowProjectile projectilePrefab;
        [SerializeField] private LayerMask sightObstacles;
        [SerializeField] private RangedVisual visual;
        [SerializeField] private DefenseCrystal crystal;
        [SerializeField, Min(0f)] private float stationarySeconds = 0.12f;
        [SerializeField, Min(0.001f)] private float movementThreshold = 0.04f;
        [SerializeField] private RangedState state;
        [SerializeField] private int shotsFired;
        [SerializeField, Min(1f)] private float turnSpeed = 360f;
        [SerializeField, Range(1f, 45f)] private float fireAngle = 8f;
        public bool ControlsFacing => target != null && slotReady && CanAct;
        private SoldierHealth soldier;
        private EnemyHealth enemy;
        private EnemyController controller;
        private Squad squad;
        private DefenseBattle battle;
        private Component target;
        private Vector3 previousPosition;
        private float stableSince, nextScan, aimStarted, reloadUntil;
        private bool released, slotReady = true;
        private int commandVersion;
        public static float AugmentAccuracyBonus { get; private set; }
        public static void ResetAugments() => AugmentAccuracyBonus = 0f;
        public static void IncreaseAccuracy() => AugmentAccuracyBonus += 0.05f;
        public float Range => weapon != null ? weapon.attackRange : 10f;
        public float DetectionRange => weapon != null ? weapon.detectionRange : 14f;
        public RangedState State => state;
        public int ShotsFired => shotsFired;
        public Vector3 AimOrigin => visual != null ? visual.Muzzle : transform.position + Vector3.up * 0.1f;

        public void Configure(RangedWeaponData data, ArrowProjectile arrow, LayerMask walls, RangedVisual graphics)
        { faction = RangedFaction.Allied; weapon = data; projectilePrefab = arrow; sightObstacles = walls; visual = graphics; }

        private void Start()
        {
            soldier = GetComponent<SoldierHealth>(); enemy = GetComponent<EnemyHealth>();
            controller = GetComponent<EnemyController>(); squad = GetComponentInParent<Squad>();
            battle = FindAnyObjectByType<DefenseBattle>();
            previousPosition = transform.position; stableSince = Time.time;
            if (visual == null) visual = GetComponentInChildren<RangedVisual>();
            if (visual != null) visual.Initialize(this);
            if (squad != null) commandVersion = squad.RangedCommandVersion;
        }

        public void SetCrystal(DefenseCrystal objective) => crystal = objective;
        public void SetSlotReady(bool ready) => slotReady = ready;

        private bool CanAct => isActiveAndEnabled && weapon != null && projectilePrefab != null &&
            (soldier == null || (soldier.isActiveAndEnabled && soldier.CanAct && squad != null && squad.isActiveAndEnabled)) &&
            (enemy == null || (enemy.isActiveAndEnabled && enemy.IsAlive && controller != null && controller.isActiveAndEnabled)) &&
            (battle == null || battle.Phase == DefensePhase.Defending || battle.Phase == DefensePhase.Retreat);

        private bool OrderPending => squad != null && (commandVersion != squad.RangedCommandVersion || !slotReady);

        private void LateUpdate()
        {
            float speed = (transform.position - previousPosition).magnitude / Mathf.Max(0.00001f, Time.deltaTime);
            previousPosition = transform.position;
            bool moving = speed > movementThreshold || OrderPending;
            if (squad != null) commandVersion = squad.RangedCommandVersion;
            bool alive = soldier != null ? soldier.IsAlive : enemy == null || enemy.IsAlive;
            // 전투 종료는 쓰러짐이 아니다. 외형의 다운 판정은 HP 상태만 사용한다.
            bool bodyCanAct = soldier != null ? soldier.CanAct : alive;
            if (visual != null) visual.Tick(moving, bodyCanAct, alive);
            if (!CanAct || moving)
            {
                stableSince = Time.time;
                CancelAim();
                return;
            }
            if (target != null && !Valid(target, DetectionRange, true)) CancelAim();
            if (target != null) Face(target.transform.position);
            // 이동/쓰러짐으로 조준이 취소되어도 발사 후의 재장전 시각은 초기화하지 않는다.
            if (Time.time < reloadUntil) { state = RangedState.Reloading; return; }
            if (state == RangedState.Reloading)
            { state = RangedState.Idle; if (visual != null) visual.ShowArrow(true); }
            if (Time.time - stableSince < stationarySeconds) return;
            if (state == RangedState.Aiming)
            {
                if (!Valid(target, Range, true)) { CancelAim(); return; }
                if (Time.time - aimStarted >= weapon.releaseSeconds) TryRelease();
                return;
            }
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + Mathf.Max(0.05f, weapon.scanInterval);
                target = FindTarget();
            }
            // 감지 범위에서는 바라보기만 한다. 사거리/시야/정렬을 통과해야 조준을 시작한다.
            if (target == null || !Valid(target, Range, true) || !Aligned(target.transform.position)) return;
            released = false; aimStarted = Time.time; state = RangedState.Aiming;
            if (visual != null) { visual.ShowArrow(true); visual.BeginShot(weapon.shootSeconds); }
        }

        private void CancelAim()
        {
            if (state == RangedState.Aiming && visual != null) visual.CancelShot();
            target = null;
            state = Time.time < reloadUntil ? RangedState.Reloading : RangedState.Idle;
            if (visual != null) visual.ShowArrow(CanAct && Time.time >= reloadUntil);
        }

        // 타이머와 Animation Event가 같은 프레임에 호출되어도 화살은 한 개만 생성된다.
        public void TryRelease()
        {
            if (state != RangedState.Aiming || released || !CanAct || OrderPending ||
                Time.time - aimStarted < weapon.releaseSeconds - 0.02f) return;
            if ((transform.position - previousPosition).magnitude > movementThreshold * Mathf.Max(Time.deltaTime, 0.00001f) ||
                !Valid(target, Range, true)) { CancelAim(); return; }
            if (!Aligned(target.transform.position)) return;
            Vector3 aim = TargetPoint(target);
            if (Mathf.Clamp01(weapon.accuracy + (faction == RangedFaction.Allied ? AugmentAccuracyBonus : 0f)) < 1f &&
                Random.value >= Mathf.Clamp01(weapon.accuracy + (faction == RangedFaction.Allied ? AugmentAccuracyBonus : 0f)))
            {
                Vector3 side = Vector3.Cross(Vector3.up, (aim - AimOrigin).normalized).normalized;
                float width = target.TryGetComponent<Collider>(out var collider) ? collider.bounds.extents.magnitude : 0.5f;
                aim += side * (width + weapon.missOffset) * (Random.value < 0.5f ? -1f : 1f);
            }
            released = true; shotsFired++;
            reloadUntil = Time.time + Mathf.Max(0.05f, weapon.reloadSeconds);
            state = RangedState.Reloading;
            int damage = Mathf.RoundToInt(weapon.damage * (squad != null ? squad.OutgoingMultiplier : 1f));
            var arrow = Instantiate(projectilePrefab, AimOrigin, Quaternion.identity);
            arrow.Launch(transform, faction, aim, sightObstacles, weapon.arrowSpeed, damage, weapon.arrowLifetime, battle);
            if (visual != null) visual.ShowArrow(false);
            // 재장전 동안에도 같은 유효 표적을 바라본다.
        }

        private Component FindTarget()
        {
            Component best = null;
            float closest = DetectionRange;
            if (faction == RangedFaction.Allied)
            {
                foreach (var candidate in EnemyHealth.Active)
                    if (Valid(candidate, closest, true)) { best = candidate; closest = PlanarDistance(candidate.transform.position); }
            }
            else
            {
                best = FindSoldier(closest);
                if (best == null && Valid(crystal, closest, true)) best = crystal;
            }
            return best;
        }

        public SoldierHealth FindSoldier(float range)
        {
            SoldierHealth best = null;
            foreach (var candidate in SoldierHealth.Active)
                if (Valid(candidate, range, true)) { best = candidate; range = PlanarDistance(candidate.transform.position); }
            return best;
        }

        public bool HasSight(Component candidate) => candidate != null &&
            CombatSight.Clear(AimOrigin, TargetPoint(candidate) - AimOrigin, sightObstacles);

        private bool Valid(Component candidate, float range, bool sight)
        {
            if (candidate == null || !candidate.gameObject.activeInHierarchy) return false;
            if (candidate is SoldierHealth s && (!s.isActiveAndEnabled || !s.IsAlive || s.CurrentHP <= 0)) return false;
            if (candidate is EnemyHealth e && (!e.isActiveAndEnabled || !e.IsAlive)) return false;
            if (candidate is DefenseCrystal c && !c.Vulnerable) return false;
            return PlanarDistance(candidate.transform.position) <= range && (!sight || HasSight(candidate));
        }

        private static Vector3 TargetPoint(Component candidate) => candidate.TryGetComponent<Collider>(out var collider)
            ? collider.bounds.center : candidate.transform.position;
        private float PlanarDistance(Vector3 position)
        { Vector3 delta = position - transform.position; delta.y = 0f; return delta.magnitude; }
        private void Face(Vector3 position)
        {
            Vector3 direction = position - transform.position; direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.Euler(0f, Mathf.MoveTowardsAngle(transform.eulerAngles.y,
                    Quaternion.LookRotation(direction).eulerAngles.y, turnSpeed * Time.deltaTime), 0f);
        }
        private bool Aligned(Vector3 position)
        {
            Vector3 direction = position - transform.position; direction.y = 0;
            return direction.sqrMagnitude < 0.0001f || Vector3.Angle(transform.forward, direction) <= fireAngle;
        }
        private void OnDisable() { target = null; if (visual != null) visual.CancelShot(); }
        private void OnDrawGizmosSelected()
        { Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, Range); }
    }
}
