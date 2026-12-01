using System;
using System.Collections;
using UnityEngine;

namespace ProjectShift
{
    public enum SoldierState { Ready, Down, Incapacitated }

    public sealed class SoldierHealth : MonoBehaviour
    {
        private static readonly System.Collections.Generic.List<SoldierHealth> active = new();
        public static System.Collections.Generic.IReadOnlyList<SoldierHealth> Active => active;
        private void OnEnable() { if (!active.Contains(this)) active.Add(this); }
        private void OnDisable() => active.Remove(this);
        [SerializeField] private int maximumHP;
        [SerializeField] private int currentHP;
        [SerializeField] private SoldierState state;
        private float knockdownThreshold;
        private float downSeconds;
        private Squad squad;

        public int MaximumHP => maximumHP;
        public int CurrentHP => currentHP;
        public SoldierState State => state;
        public bool IsAlive => state != SoldierState.Incapacitated;
        public bool CanAct => state == SoldierState.Ready;
        public event Action<SoldierHealth> StateChanged;

        public void Initialize(int maximum, float threshold, float duration)
        {
            maximumHP = currentHP = Mathf.Max(1, maximum);
            squad = GetComponentInParent<Squad>();
            knockdownThreshold = maximumHP * threshold;
            downSeconds = duration;
        }

        public void IncreaseMaximumHP(float factor)
        {
            if (!IsAlive) return;
            int newMaximum = Mathf.Max(maximumHP + 1, Mathf.CeilToInt(maximumHP * factor));
            currentHP += newMaximum - maximumHP;
            knockdownThreshold *= (float)newMaximum / maximumHP;
            maximumHP = newMaximum;
        }

        public void TakeDamage(int amount)
        {
            if (!IsAlive || amount <= 0) return;
            amount = Mathf.Max(0, Mathf.RoundToInt(amount * (squad != null ? squad.IncomingMultiplier : 1f)));
            int previous = currentHP;
            currentHP = Mathf.Max(0, currentHP - amount);
            if (currentHP == 0)
                SetState(SoldierState.Incapacitated);
            else if (previous > knockdownThreshold && currentHP <= knockdownThreshold)
            {
                SetState(SoldierState.Down);
                StartCoroutine(Recover());
            }
        }

        private IEnumerator Recover()
        {
            yield return new WaitForSeconds(downSeconds);
            if (state == SoldierState.Down) SetState(SoldierState.Ready);
        }

        private void SetState(SoldierState next)
        {
            state = next;
            StateChanged?.Invoke(this);
        }
    }
}
