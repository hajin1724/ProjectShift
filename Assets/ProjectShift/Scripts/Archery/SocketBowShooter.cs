using UnityEngine;

namespace ProjectShift
{
    [DisallowMultipleComponent]
    public sealed class SocketBowShooter : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private Transform movementRoot;
        [SerializeField] private WeaponSocket arrowSocket;
        [SerializeField] private SocketArrowProjectile projectilePrefab;
        [Header("실제 클립을 연결한 뒤 활성화")]
        [SerializeField] private bool shootClipReady;
        [SerializeField] private bool walkClipReady;
        [Tooltip("실제 Shoot 클립에서 시위를 놓는 지점으로 설정. 현재 값은 미검증 기본값입니다.")]
        [SerializeField, Range(0.01f, 0.99f)] private float releaseNormalizedTime = 0.45f;
        [SerializeField, Min(0f)] private float reloadSeconds = 1f;
        [SerializeField, Min(0f)] private float movingThreshold = 0.03f;
        [SerializeField, Min(0f)] private float stationaryDelay = 0.12f;
        [Header("Play Mode 진단")]
        [SerializeField] private bool shooting;
        [SerializeField] private bool released;
        [SerializeField] private int releasedArrowCount;
        [SerializeField] private float actualSpeed;
        private Transform target;
        private Vector3 previousPosition;
        private float stoppedFor, nextShot, startedAt;
        private EnemyHealth enemyHealth;
        private SoldierHealth soldierHealth;
        private bool wasWalking;
        private static readonly int ShootState = Animator.StringToHash("Base Layer.Shoot");
        private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
        private static readonly int WalkState = Animator.StringToHash("Base Layer.Walk");
        public int ReleasedArrowCount => releasedArrowCount;
        public bool IsShooting => shooting;
        public bool ShootClipReady => shootClipReady;

        private bool CanAct => (enemyHealth == null || enemyHealth.IsAlive) &&
                               (soldierHealth == null || soldierHealth.CanAct);

        private void Awake()
        {
            if (movementRoot == null) movementRoot = transform;
            previousPosition = movementRoot.position;
            enemyHealth = movementRoot.GetComponent<EnemyHealth>();
            soldierHealth = movementRoot.GetComponent<SoldierHealth>();
            if (animator != null) animator.applyRootMotion = false;
        }

        public void Configure(Animator rig, Transform owner, WeaponSocket socket, SocketArrowProjectile arrow)
        {
            animator = rig; movementRoot = owner; arrowSocket = socket; projectilePrefab = arrow;
        }

        public bool TryShoot(Transform aimTarget)
        {
            if (!shootClipReady || animator == null || !animator.enabled || !animator.HasState(0, ShootState) ||
                !CanBegin(aimTarget)) return false;
            target = aimTarget;
            Vector3 direction = target.position - movementRoot.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f) movementRoot.rotation = Quaternion.LookRotation(direction);
            shooting = true; released = false; startedAt = Time.time;
            animator.CrossFadeInFixedTime(ShootState, 0.05f, 0, 0f);
            return true;
        }

        private bool CanBegin(Transform aimTarget) => isActiveAndEnabled && CanAct &&
            aimTarget != null && aimTarget.gameObject.activeInHierarchy && !shooting &&
            Time.time >= nextShot && stoppedFor >= stationaryDelay &&
            (movementRoot.position - previousPosition).sqrMagnitude < 0.000001f &&
            projectilePrefab != null && arrowSocket != null;

        // 별도 테스트 패널만 사용한다. Shoot 클립을 흉내 내거나 기존 피해를 발생시키지 않는다.
        public bool DebugLaunchVisualArrow(Transform aimTarget)
        {
            if (!CanBegin(aimTarget)) return false;
            target = aimTarget; shooting = true; released = false;
            ReleaseArrow(); FinishShot();
            return true;
        }

        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            actualSpeed = (movementRoot.position - previousPosition).magnitude / Time.deltaTime;
            previousPosition = movementRoot.position;
            bool moving = actualSpeed > movingThreshold;
            stoppedFor = moving ? 0f : stoppedFor + Time.deltaTime;
            if (!CanAct || moving)
            {
                if (shooting) CancelShot();
            }
            if (shooting)
            {
                if (target == null || !target.gameObject.activeInHierarchy) { CancelShot(); return; }
                var state = animator.GetCurrentAnimatorStateInfo(0);
                // 타이머가 아니라 실제 Animator 진행률로 발사한다. 중복 이벤트도 released로 차단한다.
                if (state.fullPathHash == ShootState)
                {
                    if (state.normalizedTime >= releaseNormalizedTime) ReleaseArrow();
                    if (state.normalizedTime >= 1f) FinishShot();
                }
                else if (Time.time - startedAt > 0.5f) CancelShot();
            }
            else
            {
                if (Time.time >= nextShot) arrowSocket?.SetVisible(CanAct);
                if (animator != null && CanAct && wasWalking != moving)
                {
                    animator.CrossFadeInFixedTime(moving && walkClipReady ? WalkState : IdleState, 0.1f);
                    wasWalking = moving;
                }
            }
        }

        // Animation Event를 쓸 경우에도 동일 메서드만 호출한다. 한 발당 한 번만 생성된다.
        public void ReleaseArrow()
        {
            if (!shooting || released || !CanAct || target == null || !target.gameObject.activeInHierarchy ||
                (movementRoot.position - previousPosition).sqrMagnitude > 0.000001f) return;
            released = true;
            arrowSocket.SetVisible(false);
            var arrow = Instantiate(projectilePrefab, arrowSocket.transform.position, arrowSocket.transform.rotation);
            arrow.Launch(target.position);
            releasedArrowCount++;
        }

        private void FinishShot()
        {
            shooting = false; target = null; nextShot = Time.time + reloadSeconds;
            if (animator != null) animator.CrossFadeInFixedTime(IdleState, 0.08f);
        }

        private void CancelShot()
        {
            FinishShot();
            arrowSocket?.SetVisible(CanAct);
        }

        private void OnDisable()
        {
            shooting = false; target = null;
            arrowSocket?.SetVisible(true);
        }
    }
}
