using System.Collections.Generic;
using UnityEngine;

namespace ProjectShift
{
    // 한 부대의 병사가 배정받은 위치를 적 기준 오프셋으로 보관한다.
    internal sealed class EngagementPositions
    {
        private struct Place
        {
            public EnemyHealth enemy;
            public Vector3 offset;
        }

        private readonly Dictionary<SoldierMovement, Place> places = new();
        public void Clear() => places.Clear();
        public void Release(SoldierMovement soldier) => places.Remove(soldier);

        public bool TryGet(SoldierMovement soldier, out Vector3 point, out Vector3 enemyPosition)
        {
            if (places.TryGetValue(soldier, out Place place) && place.enemy != null &&
                place.enemy.isActiveAndEnabled && place.enemy.IsAlive)
            {
                enemyPosition = place.enemy.transform.position;
                point = enemyPosition + place.offset;
                point.y = soldier.transform.position.y;
                return true;
            }
            point = enemyPosition = default;
            return false;
        }

        public void Assign(SoldierMovement soldier, Vector3 center, Bounds bounds, float detection,
            float leash, float radius, float spacing, float bodyRadius, LayerMask walls)
        {
            Vector3 from = soldier.transform.position;
            center.y = from.y;
            bool Fits(Vector3 point)
            {
                point.y = from.y;
                return (point - center).sqrMagnitude <= leash * leash &&
                    point.x >= bounds.min.x && point.x <= bounds.max.x &&
                    point.z >= bounds.min.z && point.z <= bounds.max.z &&
                    !Physics.CheckSphere(point, bodyRadius, walls, QueryTriggerInteraction.Ignore);
            }
            bool Visible(EnemyHealth enemy)
            {
                Vector3 delta = enemy.transform.position - from;
                return delta.x * delta.x + delta.z * delta.z <= detection * detection &&
                    CombatSight.Clear(from, delta, walls);
            }
            if (TryGet(soldier, out Vector3 current, out _) && Fits(current) && Visible(places[soldier].enemy))
                return;

            Release(soldier);
            if (radius <= bodyRadius) return;
            int count = Mathf.Clamp(Mathf.FloorToInt(Mathf.PI /
                Mathf.Asin(Mathf.Min(1f, spacing / (2f * radius)))), 1, 32);
            float nearestEnemy = float.PositiveInfinity;
            foreach (var enemy in EnemyHealth.Active)
            {
                if (!enemy.IsAlive || !Visible(enemy)) continue;
                Vector3 origin = enemy.transform.position;
                origin.y = from.y;
                float distance = (origin - from).sqrMagnitude;
                if (distance >= nearestEnemy) continue;
                float nearestPlace = float.PositiveInfinity;
                for (int i = 0; i < count; i++)
                {
                    float angle = i * (2f * Mathf.PI / count);
                    Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
                    Vector3 point = origin + offset;
                    float travel = (point - from).sqrMagnitude;
                    if (travel >= nearestPlace || !Fits(point) ||
                        !CombatSight.Clear(point, enemy.transform.position - point, walls)) continue;
                    bool occupied = false;
                    foreach (var entry in places)
                    {
                        if (entry.Key == soldier || !TryGet(entry.Key, out Vector3 other, out _)) continue;
                        if ((point - other).sqrMagnitude < spacing * spacing * 0.999f)
                        {
                            occupied = true;
                            break;
                        }
                    }
                    if (occupied) continue;
                    places[soldier] = new Place { enemy = enemy, offset = offset };
                    nearestPlace = travel;
                    nearestEnemy = distance;
                }
            }
        }
    }
}
