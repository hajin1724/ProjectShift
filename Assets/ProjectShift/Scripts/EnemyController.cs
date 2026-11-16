using UnityEngine;

namespace ProjectShift
{
    [RequireComponent(typeof(EnemyHealth))]
    public sealed class EnemyController : MonoBehaviour
    {
        [SerializeField] private Squad enemies;
        [SerializeField] private Transform crystal;
        [SerializeField] private LayerMask sightObstacles;
        [SerializeField, Min(0f)] private float crystalStopDistance = 1.2f;
        [SerializeField, Min(0f)] private float moveSpeed = 2.8f;
        [SerializeField, Min(0f)] private float detectionRange = 18f;
        [SerializeField, Min(0f)] private float attackRange = 0.85f;
        private SoldierHealth target;
        private float nextScan;
        [SerializeField, Min(1)] private int attackDamage = 15;
        [SerializeField, Min(0.05f)] private float attackInterval = 1f;
        private float nextAttack;

        private void Update()
        {
            if (Time.time >= nextScan || (target != null && (!target.isActiveAndEnabled || !target.IsAlive)))
            {
                nextScan = Time.time + 0.15f;
                target = null;
                if (enemies != null && enemies.isActiveAndEnabled)
                    target = FindVisibleSoldier();
            }
            bool trackingSoldier = target != null && target.isActiveAndEnabled && target.IsAlive;
            Transform goal = trackingSoldier ? target.transform : crystal;
            if (goal == null) return;
            Vector3 direction = goal.position - transform.position;
            direction.y = 0f;
            float distance = direction.magnitude;
            float stopDistance = trackingSoldier ? attackRange : crystalStopDistance;
            if (distance <= stopDistance + 0.0001f)
            {
                if (trackingSoldier && Time.time >= nextAttack)
                {
                    if (!CombatSight.Clear(transform.position, goal.position - transform.position, sightObstacles))
                    {
                        target = null;
                        nextScan = 0f;
                        return;
                    }
                    nextAttack = Time.time + attackInterval;
                    target.TakeDamage(attackDamage);
                    Debug.DrawLine(transform.position, goal.position, Color.red, 0.2f);
                }
                return;
            }
            transform.rotation = Quaternion.LookRotation(direction);
            transform.position += direction.normalized * Mathf.Min(moveSpeed * Time.deltaTime, distance - stopDistance);
        }

        private SoldierHealth FindVisibleSoldier()
        {
            float closest = detectionRange * detectionRange;
            SoldierHealth visible = null;
            foreach (SoldierHealth soldier in enemies.Living)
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
