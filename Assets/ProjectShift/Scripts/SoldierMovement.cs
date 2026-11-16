using UnityEngine;

namespace ProjectShift
{
    public sealed class SoldierMovement : MonoBehaviour
    {
        private float speedFactor;
        private float reactionTime;
        private float resumeAt;
        private Vector3 velocity;

        public void Configure(int index)
        {
            speedFactor = 0.9f + (index * 7 % 11) * 0.02f;
            reactionTime = (index * 5 % 13) * 0.01f;
        }

        public void ReactFromRest()
        {
            if (velocity.sqrMagnitude < 0.0001f && Time.time >= resumeAt)
                resumeAt = Time.time + reactionTime;
        }

        public void Stop()
        {
            velocity = Vector3.zero;
            resumeAt = 0f;
        }

        public void Follow(Vector3 target, Quaternion settledFacing, float speed, float turnSpeed,
            Bounds bounds, LayerMask walls, float radius)
        {
            if (Time.time < resumeAt || Time.deltaTime <= 0f) return;
            Vector3 position = transform.position;
            Vector3 next = Vector3.SmoothDamp(position, target, ref velocity, 0.10f, speed * speedFactor);
            next.x = Mathf.Clamp(next.x, bounds.min.x, bounds.max.x);
            next.z = Mathf.Clamp(next.z, bounds.min.z, bounds.max.z);
            Vector3 direction = next - position;
            if (direction.sqrMagnitude > 0.00000001f &&
                Physics.SphereCast(position, radius, direction.normalized, out RaycastHit hit,
                    direction.magnitude, walls, QueryTriggerInteraction.Ignore))
            {
                next = position + direction.normalized * Mathf.Max(0f, hit.distance - 0.002f);
                velocity = Vector3.zero;
                direction = next - position;
            }
            Quaternion facing = velocity.sqrMagnitude > 0.0025f && direction.sqrMagnitude > 1e-10f
                ? Quaternion.LookRotation(direction) : settledFacing;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * Time.deltaTime);
            transform.position = next;
        }
    }
}
