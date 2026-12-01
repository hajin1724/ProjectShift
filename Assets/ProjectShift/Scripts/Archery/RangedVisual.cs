using UnityEngine;

namespace ProjectShift
{
    // 외형만 담당한다. Animation Event는 공격 컴포넌트에 신호를 보낼 뿐 피해를 주지 않는다.
    public sealed class RangedVisual : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private WeaponSocket bowSocket;
        [SerializeField] private WeaponSocket arrowSocket;
        [SerializeField] private Transform muzzle;
        [SerializeField] private bool hasShoot;
        private float shootUntil;
        private string current;
        private Quaternion restRotation;
        private bool incapacitated;
        private bool deathTintApplied;
        private Renderer[] renderers;
        public Vector3 Muzzle => muzzle != null ? muzzle.position : transform.position + Vector3.up * 0.3f;
        public Quaternion MuzzleRotation => muzzle != null ? muzzle.rotation : transform.rotation;

        public void Initialize(RangedAttack attack)
        {
            restRotation = transform.localRotation;
            renderers = GetComponentsInChildren<Renderer>(true);
            if (animator != null)
            {
                animator.applyRootMotion = false;
                var relay = animator.GetComponent<RangedAnimationRelay>() ?? animator.gameObject.AddComponent<RangedAnimationRelay>();
                relay.Owner = attack;
            }
        }

        public void SetTeamColor(Color color)
        {
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                var materials=renderer.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    Color original=materials[i]!=null && materials[i].HasProperty("_BaseColor")?materials[i].GetColor("_BaseColor"):Color.white;
                    properties.SetColor("_BaseColor",original*Color.Lerp(Color.white,color,.35f));
                    renderer.SetPropertyBlock(properties,i);
                }
            }
        }

        public void BeginShot(float seconds)
        {
            shootUntil = Time.time + seconds;
            if (hasShoot && animator != null)
            {
                animator.speed = 1f;
                animator.CrossFadeInFixedTime("Shoot", 0.06f, 0, 0f);
                current = "Shoot";
            }
        }

        public void CancelShot() { shootUntil = 0f; current = null; }
        public void ShowArrow(bool visible) { if (arrowSocket != null) arrowSocket.SetVisible(visible); }

        public void Tick(bool moving, bool canAct, bool alive)
        {
            if (!canAct)
            {
                if (animator != null) animator.enabled = false;
                transform.localRotation = restRotation * Quaternion.Euler(0f, 0f, 75f);
                ShowArrow(false); incapacitated = true;
                if (!alive && !deathTintApplied)
                {
                    var properties = new MaterialPropertyBlock(); properties.SetColor("_BaseColor", Color.gray);
                    foreach (var renderer in renderers)
                        for(int i=0;i<renderer.sharedMaterials.Length;i++)renderer.SetPropertyBlock(properties,i);
                    deathTintApplied = true;
                }
                return;
            }
            if (incapacitated) { transform.localRotation = restRotation; incapacitated = false; current = null; }
            if (animator == null) return;
            animator.enabled = true;
            if (!moving && Time.time < shootUntil && hasShoot) return;
            string next = moving ? "Walk" : "Idle";
            if (next == current) return;
            animator.CrossFadeInFixedTime(next, 0.1f); current = next;
        }
    }
}
