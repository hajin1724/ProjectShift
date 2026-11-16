using System.Collections.Generic;
using UnityEngine;

namespace ProjectShift
{
    public sealed class EnemyHealth : MonoBehaviour
    {
        private static readonly List<EnemyHealth> active = new();
        public static IReadOnlyList<EnemyHealth> Active => active;
        [SerializeField, Min(1)] private int maximumHP = 100;
        [SerializeField] private int currentHP;
        public bool IsAlive => currentHP > 0;

        private void Awake() => currentHP = Mathf.Max(1, maximumHP);
        private void OnEnable()
        {
            if (IsAlive) active.Add(this);
        }

        private void OnDisable() => active.Remove(this);

        public void TakeDamage(int amount)
        {
            if (!isActiveAndEnabled || !IsAlive || amount <= 0) return;
            currentHP = Mathf.Max(0, currentHP - amount);
            if (IsAlive) return;

            active.Remove(this);
            var ai = GetComponent<EnemyController>();
            if (ai != null) ai.enabled = false;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", Color.gray);
            GetComponent<Renderer>()?.SetPropertyBlock(properties);
        }
    }
}
