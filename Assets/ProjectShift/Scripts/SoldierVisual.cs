using UnityEngine;

namespace ProjectShift
{
    // 그래픽 자식만 제어한다. 이동 루트, 체력, 공격 주기는 변경하지 않는다.
    public sealed class SoldierVisual : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField, Min(0.01f)] private float walkReferenceSpeed = 4f;
        [SerializeField, Min(0.01f)] private float walkPlaybackSpeed = 1.25f;
        [SerializeField] private Vector2 walkSpeedLimits = new Vector2(0.65f, 1.8f);
        [SerializeField, Min(0.01f)] private float attackPlaybackSpeed = 1f;
        [Tooltip("0이면 준비→타격→복귀 전체를 표시. 피해는 기존 전투 코드가 즉시 적용합니다.")]
        [SerializeField, Min(0f)] private float attackStartSeconds = 0f;
        [SerializeField, Min(0.01f)] private float attackClipSeconds = 0.7333333f;
        [SerializeField, Min(0f)] private float movingThreshold = 0.08f;
        [SerializeField, Min(0f)] private float stoppingThreshold = 0.03f;
        [SerializeField, Min(0f)] private float stopDelay = 0.12f;
        [SerializeField] private float downTilt = 80f;
        [SerializeField] private float downLift = 0.45f;
        [Header("Animation Debug · Play Mode")]
        [Tooltip("켜면 아래 진단 값을 0.2초마다 갱신합니다. Console에는 반복 출력하지 않습니다.")]
        [SerializeField] private bool captureAnimationDebug;
        [SerializeField] private float actualMoveSpeed;
        [SerializeField] private bool movingParameter;
        [SerializeField] private float walkSpeedParameter;
        [SerializeField] private string animationState;
        [SerializeField] private float normalizedAnimationTime;
        private float nextDebugSample;

        private static readonly int Moving = Animator.StringToHash("Moving");
        private static readonly int WalkSpeed = Animator.StringToHash("WalkSpeed");
        private static readonly int AttackSpeed = Animator.StringToHash("AttackSpeed");
        private static readonly int Attack = Animator.StringToHash("Base Layer.Attack");
        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private SoldierHealth health;
        private SoldierAttack attack;
        private Squad squad;
        private Renderer[] renderers;
        private Color[][] originalColors;
        private MaterialPropertyBlock tint;
        private Transform movementRoot;
        private Vector3 previousPosition;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private float stationaryTime;
        private bool moving;
        private bool wasAble = true;

        public void Initialize(SoldierHealth owner, SoldierAttack attacker, Squad unit)
        {
            health = owner;
            attack = attacker;
            squad = unit;
            movementRoot = owner.transform;
            previousPosition = movementRoot.position;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            renderers = GetComponentsInChildren<Renderer>();
            originalColors = new Color[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] materials = renderers[i].sharedMaterials;
                originalColors[i] = new Color[materials.Length];
                for (int j = 0; j < materials.Length; j++)
                    originalColors[i][j] = materials[j] != null && materials[j].HasProperty(BaseColor)
                        ? materials[j].GetColor(BaseColor) : Color.white;
            }
            tint = new MaterialPropertyBlock();
            animator.applyRootMotion = false;
            attack.AttackPerformed += OnAttack;
            ShowState(false);
        }

        public void ShowState(bool selected)
        {
            if (health == null || renderers == null) return;
            // 병사별 색상만 덮어쓰며 공유 머티리얼과 텍스처는 변경하지 않는다.
            Color color = health.CanAct ? (selected ? new Color(0.6f, 1f, 1f) : Color.white) :
                health.IsAlive ? new Color(1f, 0.55f, 0.2f) : new Color(0.25f, 0.25f, 0.25f);
            for (int i = 0; i < renderers.Length; i++)
            {
                // 검의 칼날·손잡이처럼 여러 재질을 쓰는 메시도 각 색상을 보존한다.
                for (int j = 0; j < originalColors[i].Length; j++)
                {
                    tint.SetColor(BaseColor, originalColors[i][j] * color * Color.Lerp(Color.white, squad.TeamColor, 0.35f));
                    var properties = tint;
                    if (originalColors[i].Length == 1) renderers[i].SetPropertyBlock(properties);
                    else renderers[i].SetPropertyBlock(properties, j);
                }
            }
        }

        private void OnAttack()
        {
            if (!health.CanAct || !isActiveAndEnabled) return;
            animator.enabled = true;
            // 기상한 프레임의 첫 공격을 LateUpdate의 Idle 복귀가 덮어쓰지 않게 한다.
            wasAble = true;
            float start = Mathf.Clamp(attackStartSeconds, 0f, attackClipSeconds - 0.01f);
            float speed = Mathf.Max(attackPlaybackSpeed,
                (attackClipSeconds - start) / Mathf.Max(0.05f, squad.AttackInterval * 0.9f));
            animator.SetFloat(AttackSpeed, speed);
            animator.CrossFadeInFixedTime(Attack, 0.04f, 0, start);
        }

        private void LateUpdate()
        {
            if (health == null || Time.deltaTime <= 0f) return;
            Vector3 delta = movementRoot.position - previousPosition;
            previousPosition = movementRoot.position;
            delta.y = 0f;
            float actualSpeed = delta.magnitude / Time.deltaTime;
            bool able = health.CanAct;
            if (!able)
            {
                animator.enabled = false;
                moving = false;
                stationaryTime = 0f;
            }
            else
            {
                if (!wasAble)
                {
                    animator.enabled = true;
                    animator.Play(Idle, 0, 0f);
                }
                // 정지 임계값과 짧은 대기 시간을 따로 두어 슬롯 근처의 미세 보정에 떨지 않게 한다.
                if (actualSpeed > movingThreshold) { moving = true; stationaryTime = 0f; }
                else if (actualSpeed < stoppingThreshold)
                {
                    stationaryTime += Time.deltaTime;
                    if (stationaryTime >= stopDelay) moving = false;
                }
                else stationaryTime = 0f;
                animator.SetBool(Moving, moving);
                animator.SetFloat(WalkSpeed, Mathf.Clamp(actualSpeed / Mathf.Max(0.01f, walkReferenceSpeed)
                    * walkPlaybackSpeed, walkSpeedLimits.x, walkSpeedLimits.y), 0.12f, Time.deltaTime);
            }
            wasAble = able;
            Quaternion rotation = able ? restRotation : restRotation * Quaternion.Euler(downTilt, 0f, 0f);
            Vector3 position = restPosition + (able ? Vector3.zero : Vector3.up * downLift);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, rotation, 1f - Mathf.Exp(-12f * Time.deltaTime));
            transform.localPosition = Vector3.Lerp(transform.localPosition, position, 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (captureAnimationDebug && Time.time >= nextDebugSample)
            {
                nextDebugSample = Time.time + 0.2f;
                actualMoveSpeed = actualSpeed;
                movingParameter = animator.GetBool(Moving);
                walkSpeedParameter = animator.GetFloat(WalkSpeed);
                var state = animator.GetCurrentAnimatorStateInfo(0);
                animationState = !able ? "Paused: " + health.State :
                    state.IsName("Walk") ? "Walk" : state.IsName("Attack") ? "Attack" : "Idle";
                normalizedAnimationTime = state.normalizedTime;
            }
        }

        private void OnDestroy()
        {
            if (attack != null) attack.AttackPerformed -= OnAttack;
        }
    }
}


