using System;
using UnityEngine;

namespace ProjectShift
{
    // 물리 시뮬레이션 대신 매 프레임 이동 구간을 검사한다. 발사 후 목표를 추적하지 않는다.
    public sealed class ArrowProjectile : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float speed = 16f;
        [SerializeField, Min(1)] private int damage = 12;
        [SerializeField, Min(0.1f)] private float lifetime = 4f;
        [SerializeField, Min(0.001f)] private float radius = 0.025f;
        private RangedFaction faction;
        private Transform owner;
        private LayerMask obstacles;
        private Vector3 direction;
        private float expires;
        private bool launched, spent;
        private DefenseBattle battle;

        public void Launch(Transform source, RangedFaction team, Vector3 aim, LayerMask walls,
            float velocity, int amount, float seconds, DefenseBattle defense = null)
        {
            owner = source; faction = team; obstacles = walls;
            speed = Mathf.Max(0.1f, velocity); damage = Mathf.Max(0, amount); lifetime = Mathf.Max(0.1f, seconds);
            direction = (aim - transform.position).normalized;
            if (direction.sqrMagnitude < 0.5f) direction = source.forward;
            transform.rotation = Quaternion.LookRotation(direction);
            expires = Time.time + lifetime; battle = defense; launched = true;
        }

        private void Update()
        {
            if (!launched || spent) return;
            if (Time.time >= expires || (battle != null &&
                (battle.Phase == DefensePhase.Victory || battle.Phase == DefensePhase.Ended)))
            { Finish(); return; }
            // 발사 지점이 다른 적의 Collider 안에 있는 경우도 놓치지 않는다.
            foreach (var collider in Physics.OverlapSphere(transform.position, radius, ~0, QueryTriggerInteraction.Ignore))
                if (Hit(collider)) return;
            float distance = speed * Time.deltaTime;
            var hits = Physics.SphereCastAll(transform.position, radius, direction, distance, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
                if (Hit(hit.collider)) return;
            transform.position += direction * distance;
        }

        private bool Hit(Collider collider)
        {
            if (spent || collider == null || (owner != null && collider.transform.IsChildOf(owner))) return false;
            if ((obstacles.value & (1 << collider.gameObject.layer)) != 0) { Finish(); return true; }
            if (faction == RangedFaction.Allied)
            {
                var health = collider.GetComponentInParent<EnemyHealth>();
                if (health == null || !health.isActiveAndEnabled || !health.IsAlive) return false;
                Finish(); health.TakeDamage(damage, owner != null ? owner : this); return true;
            }
            var soldier = collider.GetComponentInParent<SoldierHealth>();
            if (soldier != null && soldier.isActiveAndEnabled && soldier.IsAlive)
            { Finish(); soldier.TakeDamage(damage); return true; }
            var crystal = collider.GetComponentInParent<DefenseCrystal>();
            if (crystal != null && crystal.Vulnerable)
            { Finish(); crystal.TakeDamage(damage); return true; }
            return false;
        }

        private void Finish() { spent = true; Destroy(gameObject); }
    }
}
