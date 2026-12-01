using UnityEngine;

namespace ProjectShift
{
    // 손 본 아래의 빈 Transform이 오프셋을 담당한다. 무기 메시나 본은 변경하지 않는다.
    [DisallowMultipleComponent]
    public sealed class WeaponSocket : MonoBehaviour
    {
        [SerializeField] private GameObject equipmentPrefab;
        [SerializeField] private GameObject equippedInstance;
        public GameObject EquipmentPrefab => equipmentPrefab;
        public GameObject EquippedInstance => equippedInstance;

        public void SetVisible(bool visible)
        {
            if (equippedInstance != null) equippedInstance.SetActive(visible);
        }

        public void SetEquipment(GameObject prefab, GameObject instance)
        {
            equipmentPrefab = prefab;
            equippedInstance = instance;
        }

        public void Equip(GameObject prefab)
        {
            if (!Application.isPlaying) return;
            if (equippedInstance != null)
            {
                equippedInstance.SetActive(false);
                Destroy(equippedInstance);
            }
            equipmentPrefab = prefab;
            equippedInstance = prefab != null ? Instantiate(prefab, transform, false) : null;
        }
    }
}
