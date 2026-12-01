using UnityEngine;

namespace ProjectShift
{
    public sealed class DefenseWaves : MonoBehaviour
    {
        [SerializeField] private EnemyController goblinPrefab;
        [SerializeField] private Vector3 spawnPoint = new Vector3(-12f, 0.48f, 8f);
        [SerializeField, Min(1)] private int enemiesPerWave = 2;
        [SerializeField, Min(1f)] private float interval = 20f;
        private float elapsed;

        // 방어 진행 중인 프레임만 전달받는다. 점령 뒤 증원 규칙은 별도로 확장할 수 있다.
        public void Advance(float delta, Squad squad, DefenseCrystal crystal)
        {
            elapsed += delta;
            if (elapsed < interval || goblinPrefab == null) return;
            elapsed = 0f;
            for (int i = 0; i < enemiesPerWave; i++)
            {
                Vector3 offset = new Vector3(i % 4, 0f, -(i / 4)) * 0.65f;
                var goblin = Instantiate(goblinPrefab, spawnPoint + offset, Quaternion.identity);
                goblin.SetObjectives(squad, crystal);
            }
        }
    }
}
