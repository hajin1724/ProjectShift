using UnityEngine;

namespace ProjectShift
{
    public sealed class DefenseCrystal : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maximumHP = 300;
        [SerializeField, Min(0)] private int currentHP = 300;
        [SerializeField, Min(0f)] private float chargePerSecond = 1.5f;
        [SerializeField, Min(1f)] private float chargeRequirement = 100f;
        [SerializeField, Min(1f)] private float requirementGrowth = 1.2f;
        [SerializeField, Min(0f)] private float charge;
        public int HP => currentHP;
        public int MaximumHP => maximumHP;
        public float Charge => Mathf.Clamp01(charge / Mathf.Max(1f, chargeRequirement)) * 100f;
        public float ChargeRequirement => chargeRequirement;
        public bool Captured { get; private set; }
        public bool Stable { get; private set; }
        public bool AllowDamageWhenStable { get; set; }
        public bool Vulnerable => isActiveAndEnabled && currentHP > 0 && !Captured && (!Stable || AllowDamageWhenStable);

        private void OnValidate() => currentHP = Mathf.Clamp(currentHP, 0, maximumHP);

        public void IncreaseMaximumHP(float factor)
        {
            int newMaximum = Mathf.Max(maximumHP + 1, Mathf.CeilToInt(maximumHP * factor));
            currentHP += newMaximum - maximumHP;
            maximumHP = newMaximum;
        }

        public void BeginNextCharge()
        {
            if (Captured || !Stable) return;
            charge = 0f;
            chargeRequirement *= Mathf.Max(1f, requirementGrowth);
            Stable = false;
        }

        public void TakeDamage(int damage)
        {
            if (Vulnerable && damage > 0) currentHP = Mathf.Max(0, currentHP - damage);
        }

        // 모든 적의 Update가 끝난 뒤 한 번만 판정한다. 치명타가 충전 완료보다 우선한다.
        public void ResolveFrame(float delta)
        {
            if (!isActiveAndEnabled || Captured) return;
            if (currentHP <= 0)
            {
                Captured = true;
                var tint = new MaterialPropertyBlock();
                tint.SetColor("_BaseColor", new Color(0.85f, 0.16f, 0.09f));
                GetComponent<Renderer>()?.SetPropertyBlock(tint);
                return;
            }
            if (Stable) return;
            charge = Mathf.Min(chargeRequirement, charge + chargePerSecond * delta);
            Stable = charge >= chargeRequirement;
        }
    }
}
