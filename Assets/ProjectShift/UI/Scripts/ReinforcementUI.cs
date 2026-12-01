using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectShift.UI
{
    public sealed class ReinforcementUI : MonoBehaviour
    {
        [SerializeField] private GameObject content;
        [SerializeField] private Image progressFill;
        [SerializeField] private TMP_Text count, progressText;

        public void SetSquadNumber(int id) { count.text = $"부대 {id:00} · " + count.text; }

        public void SetVisible(bool visible) => content.SetActive(visible);

        // progress는 다음 병사 한 명이 충원되기까지의 0~1 비율입니다.
        public void SetProgress(int current, int maximum, float progress)
        {
            maximum = Mathf.Max(0, maximum);
            progress = Mathf.Clamp01(progress);
            count.text = $"{Mathf.Clamp(current, 0, maximum)} / {maximum}";
            progressFill.fillAmount = progress;
            progressText.text = $"{Mathf.RoundToInt(progress * 100f)}%";
        }
    }
}
