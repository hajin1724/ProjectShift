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
        public int CurrentHP => currentHP;
        [SerializeField] private bool logDamage;
        [SerializeField] private string lastDamageSource;
        [SerializeField] private int lastDamageAmount;
        [SerializeField] private float lastDamageTime;

        private void Awake() => currentHP = Mathf.Max(1, maximumHP);
        private void OnEnable()
        {
            if (IsAlive) active.Add(this);
        }

        private void OnDisable() => active.Remove(this);

        public void TakeDamage(int amount, Component source = null)
        {
            if (!isActiveAndEnabled || !IsAlive || amount <= 0) return;
            lastDamageSource = source != null ? source.name + " / " + source.GetType().Name : "Unspecified caller";
            lastDamageAmount = amount;
            lastDamageTime = Time.time;
            currentHP = Mathf.Max(0, currentHP - amount);
            if (logDamage) Debug.Log($"{name}: {lastDamageSource} damage={amount}, HP={currentHP}, dead={!IsAlive}", this);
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
