using UnityEngine;

namespace ProjectShift
{
    // BattleTest 전용. Play 중 Inspector의 컴포넌트 메뉴에서 실행한다.
    public sealed class BattleDamageTest : MonoBehaviour
    {
        [SerializeField, Min(1)] private int soldierNumber = 1;
        [SerializeField, Min(1)] private int damage = 50;

        [ContextMenu("Apply Test Damage")]
        private void ApplyTestDamage()
        {
            if (!Application.isPlaying) return;
            Transform target = transform.Find($"Soldier {soldierNumber:00}");
            if (target == null || !target.TryGetComponent(out SoldierHealth health))
            {
                Debug.LogWarning("해당 번호의 병사가 없습니다.", this);
                return;
            }
            health.TakeDamage(damage);
            Debug.Log($"{target.name}: {health.CurrentHP}/{health.MaximumHP} HP · {health.State}", target);
        }
    }
}
