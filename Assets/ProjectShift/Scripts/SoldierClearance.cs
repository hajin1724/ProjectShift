using UnityEngine;

namespace ProjectShift
{
    // 바닥/유닛은 제외하고 실제 장애물 형상과 크리스탈만 검사한다.
    public static class SoldierClearance
    {
        private static readonly Collider[] overlaps = new Collider[256];
        private static readonly RaycastHit[] hits = new RaycastHit[256];
        private static bool Blocks(Collider collider, LayerMask walls) =>
            ((1 << collider.gameObject.layer) & walls.value) != 0 ||
            collider.GetComponentInParent<DefenseCrystal>() != null;

        public static bool Clear(Vector3 from, Vector3 to, float radius, LayerMask walls)
        {
            // 기본 병사 캡슐은 높이=지름의 2배. from/to는 발이 아닌 이동 루트 좌표다.
            Vector3 up = Vector3.up * radius;
            int count = Physics.OverlapCapsuleNonAlloc(to - up, to + up, radius, overlaps,
                ~0, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return false;
            for (int i = 0; i < count; i++) if (Blocks(overlaps[i], walls)) return false;
            Vector3 delta = to - from;
            if (delta.sqrMagnitude < 1e-10f) return true;
            count = Physics.CapsuleCastNonAlloc(from - up, from + up, radius, delta.normalized,
                hits, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return false;
            for (int i = 0; i < count; i++) if (Blocks(hits[i].collider, walls)) return false;
            return true;
        }
    }
}
