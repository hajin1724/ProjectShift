using UnityEngine;

namespace ProjectShift
{
    public enum SquadUnitType { Infantry, Archer }

    // 프리팹의 병종을 검사한다. 생성·보충 시 다른 병종 프리팹을 섞지 않는다.
    public sealed class SquadMember : MonoBehaviour
    {
        [SerializeField] private SquadUnitType unitType;
        public SquadUnitType UnitType => unitType;
        public Squad Owner { get; private set; }
        public void Initialize(Squad owner) => Owner = owner;
    }
}
