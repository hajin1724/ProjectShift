using UnityEngine;

namespace ProjectShift
{
    public static class CombatSight
    {
        public static bool Clear(Vector3 origin, Vector3 offset, LayerMask obstacles)
        {
            return !Physics.Raycast(origin, offset.normalized, offset.magnitude,
                obstacles, QueryTriggerInteraction.Ignore);
        }
    }
}
