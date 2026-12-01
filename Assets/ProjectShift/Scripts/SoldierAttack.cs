using UnityEngine;

namespace ProjectShift
{
    public sealed class SoldierAttack : MonoBehaviour
    {
        private SoldierHealth health;
        private Squad squad;
        private float nextCheck;
        public event System.Action AttackPerformed;

        public void Initialize(SoldierHealth owner, Squad unit)
        {
            health = owner;
            squad = unit;
        }

        private void Update()
        {
            if (!health.CanAct || Time.time < nextCheck) return;
            float closest = squad.AttackRange * squad.AttackRange;
            EnemyHealth target = null;
            foreach (var enemy in EnemyHealth.Active)
            {
                if (enemy == null || !enemy.isActiveAndEnabled || !enemy.IsAlive) continue;
                Vector3 offset = enemy.transform.position - transform.position;
                float distance = offset.x * offset.x + offset.z * offset.z;
                if (distance > closest || !CombatSight.Clear(transform.position, offset, squad.SightObstacles)) continue;
                closest = distance;
                target = enemy;
            }

            // 같은 프레임 안에서 유효한 표적을 고른 직후 한 번만 타격한다.
            nextCheck = Time.time + (target == null ? 0.15f : squad.AttackInterval);
            if (target == null) return;
            target.TakeDamage(squad.AttackDamage, this);
            AttackPerformed?.Invoke(); // 외형에만 알린다. 애니메이션은 피해를 적용하지 않는다.
            Debug.DrawLine(transform.position, target.transform.position, Color.cyan, 0.2f);
        }
    }
}
