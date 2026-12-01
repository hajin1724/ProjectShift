using UnityEngine;

namespace ProjectShift
{
    // AI 루트는 그대로 두고 자식 그래픽과 Animator만 제어한다.
    public sealed class GoblinMeleeVisual : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private Transform graphics;
        [SerializeField, Min(0.01f)] private float walkReferenceSpeed = 2.8f;
        [SerializeField, Min(0.01f)] private float walkPlaybackSpeed = 1.25f;
        [SerializeField, Min(0.01f)] private float attackPlaybackSpeed = 1f;
        [SerializeField, Min(0.01f)] private float attackClipSeconds = 1.1666667f;
        [SerializeField, Min(0f)] private float moveThreshold = 0.08f;
        [SerializeField, Min(0f)] private float stopThreshold = 0.03f;
        [SerializeField, Min(0f)] private float stopDelay = 0.12f;
        [Header("Play Mode diagnostics")]
        [SerializeField] private float actualSpeed;
        [SerializeField] private bool isMoving;
        [SerializeField] private int attacksObserved;
        private EnemyController ai;
        private EnemyHealth health;
        private Renderer[] renderers;
        private Vector3 previousPosition;
        private float stoppedFor;
        private bool deathShown;
        private static readonly int Moving = Animator.StringToHash("IsMoving");
        private static readonly int Attack = Animator.StringToHash("Attack");
        private static readonly int WalkSpeed = Animator.StringToHash("WalkSpeed");
        private static readonly int AttackSpeed = Animator.StringToHash("AttackSpeed");

        public void Configure(Animator target, Transform model, float clipSeconds)
        {
            animator = target;
            graphics = model;
            attackClipSeconds = clipSeconds;
        }

        private void Awake()
        {
            ai = GetComponent<EnemyController>();
            health = GetComponent<EnemyHealth>();
            renderers = graphics.GetComponentsInChildren<Renderer>(true);
            animator.applyRootMotion = false;
        }

        private void OnEnable()
        {
            previousPosition = transform.position;
            stoppedFor = 0f;
            if (ai != null) ai.AttackPerformed += OnAttack;
        }

        private void OnDisable()
        {
            if (ai != null) ai.AttackPerformed -= OnAttack;
            if (animator != null) animator.ResetTrigger(Attack);
        }

        private void OnAttack(float interval)
        {
            if (!health.IsAlive || deathShown || !animator.isActiveAndEnabled) return;
            // 기존 즉시 피해를 유지한다. 애니메이션 종료가 다음 공격을 막지 않도록 길이만 맞춘다.
            animator.SetFloat(AttackSpeed, Mathf.Max(attackPlaybackSpeed,
                attackClipSeconds / Mathf.Max(0.01f, interval * 0.85f)));
            animator.ResetTrigger(Attack);
            animator.SetTrigger(Attack);
            attacksObserved++;
        }

        private void LateUpdate()
        {
            if (!health.IsAlive)
            {
                if (!deathShown)
                {
                    deathShown = true;
                    animator.ResetTrigger(Attack);
                    animator.enabled = false;
                    graphics.localRotation *= Quaternion.Euler(0f, 0f, 80f);
                    var tint = new MaterialPropertyBlock();
                    tint.SetColor("_BaseColor", new Color(0.3f, 0.3f, 0.3f));
                    foreach (var renderer in renderers) renderer.SetPropertyBlock(tint);
                }
                return;
            }
            if (Time.deltaTime <= 0f) return;
            Vector3 delta = transform.position - previousPosition;
            previousPosition = transform.position;
            delta.y = 0f;
            actualSpeed = delta.magnitude / Time.deltaTime;
            if (actualSpeed > moveThreshold) { isMoving = true; stoppedFor = 0f; }
            else if (actualSpeed < stopThreshold)
            {
                stoppedFor += Time.deltaTime;
                if (stoppedFor >= stopDelay) isMoving = false;
            }
            else stoppedFor = 0f;
            animator.SetBool(Moving, isMoving);
            animator.SetFloat(WalkSpeed, Mathf.Clamp(actualSpeed / Mathf.Max(0.01f, walkReferenceSpeed)
                * walkPlaybackSpeed, 0.65f, 2f), 0.1f, Time.deltaTime);
        }
    }
}
