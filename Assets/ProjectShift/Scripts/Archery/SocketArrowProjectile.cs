using UnityEngine;

namespace ProjectShift
{
    // 소켓/발사 연동 검증용 직선 투사체. 기존 피해 시스템에는 아직 연결하지 않는다.
    public sealed class SocketArrowProjectile : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float speed = 8f;
        [SerializeField, Min(0.1f)] private float maximumLifetime = 5f;
        private Vector3 destination;
        private float age;
        private bool launched;

        public void Launch(Vector3 point)
        {
            destination = point;
            Vector3 direction = point - transform.position;
            if (direction.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(direction);
            launched = true;
        }

        private void Update()
        {
            if (!launched) return;
            age += Time.deltaTime;
            transform.position = Vector3.MoveTowards(transform.position, destination, speed * Time.deltaTime);
            if (age >= maximumLifetime || (destination - transform.position).sqrMagnitude < 0.0001f)
                Destroy(gameObject);
        }
    }
}
