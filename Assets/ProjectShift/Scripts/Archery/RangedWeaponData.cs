using UnityEngine;

namespace ProjectShift
{
    public enum RangedFaction { Allied, Enemy }

    [CreateAssetMenu(menuName = "Project SHIFT/Ranged weapon")]
    public sealed class RangedWeaponData : ScriptableObject
    {
        [Min(0.1f)] public float detectionRange = 14f;
        [Min(0.1f)] public float attackRange = 10f;
        [Min(1)] public int damage = 12;
        [Range(0f, 1f)] public float accuracy = 0.85f;
        [Min(0.05f)] public float reloadSeconds = 1.5f;
        [Min(0.1f)] public float arrowSpeed = 16f;
        [Min(0.1f)] public float arrowLifetime = 4f;
        [Min(0.05f)] public float scanInterval = 0.15f;
        [Min(0f)] public float releaseSeconds = 26f / 30f;
        [Min(0.05f)] public float shootSeconds = 44f / 30f;
        [Min(0.1f)] public float missOffset = 0.8f;
    }
}
