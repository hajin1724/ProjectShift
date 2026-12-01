using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectShift.UI
{
    public sealed class SquadCardView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image flag, emblem, border;
        [SerializeField] private TMP_Text number, count;
        [SerializeField] private Sprite archerEmblem;

        private static readonly Color32[] FlagColors =
        {
            new(51, 115, 185, 255), new(177, 66, 71, 255),
            new(60, 133, 112, 255), new(122, 97, 169, 255)
        };
        private static readonly Color32 Gold = new(255, 207, 118, 255);
        private static readonly Color32 Slate = new(76, 96, 124, 255);
        public int SquadId { get; private set; }

        public void Initialize(Action<int> onSelected)
        {
            button.onClick.AddListener(() => onSelected(SquadId));
        }

        public void SetData(BattleHUD.SquadStatus squad)
        {
            SquadId = squad.Id;
            number.text = $"부대 {squad.Id:00}";
            count.text = $"{squad.Current} / {squad.Maximum}";
            // ID를 기준으로 기본색을 고르면 카드 순서가 바뀌어도 같은 부대는 색을 유지합니다.
            int paletteIndex = ((squad.Id % FlagColors.Length) + FlagColors.Length - 1) % FlagColors.Length;
            flag.color = squad.Color ?? FlagColors[paletteIndex];
            emblem.sprite = archerEmblem;
            emblem.enabled = squad.Role == BattleHUD.SquadRole.Archer && archerEmblem != null;
        }

        public void SetSelected(bool selected) => border.color = selected ? Gold : Slate;
    }
}
