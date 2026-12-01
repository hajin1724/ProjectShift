using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectShift.UI
{
    public sealed class BattleHUD : MonoBehaviour
    {
        public enum SquadRole
        {
            Infantry,
            Archer
        }

        public readonly struct SquadStatus
        {
            public readonly int Id, Current, Maximum;
            public readonly SquadRole Role;
            public readonly Color32? Color;

            public SquadStatus(int id, int current, int maximum, SquadRole role = SquadRole.Infantry, Color32? color = null)
            {
                Id = id;
                Current = current;
                Maximum = maximum;
                Role = role;
                Color = color;
            }
        }

        [SerializeField] private Image chargeFill, healthFill;
        [SerializeField] private TMP_Text chargeText, healthText, timerText;
        [SerializeField] private Transform squadList;
        [SerializeField] private SquadCardView squadTemplate;
        [SerializeField] private PauseMenuView pauseMenu;
        [SerializeField] private Button pauseButton;
        [SerializeField, Min(0f)] private float gaugeTransitionSeconds = 0.3f;

        private float chargeTarget, chargeVelocity, healthTarget;
        private int shownCharge = -1, shownMaxCharge = -1;

        private readonly List<SquadCardView> cards = new();
        private int? selectedSquad;
        public event Action<int> SquadSelected;
        public PauseMenuView PauseMenu => pauseMenu;

        private void Awake() => pauseButton.onClick.AddListener(() => pauseMenu.SetOpen(true));

        public void SetCrystal(int charge, int maxCharge, int health, int maxHealth)
        {
            SetCrystalCharge(charge, maxCharge);
            SetCrystalHealth(health, maxHealth);
        }

        // 소수점 충전량을 받아 막대는 매 프레임 갱신하고, 수치는 정수로 표시합니다.
        public void SetCrystalCharge(float charge, int maxCharge)
        {
            maxCharge = Mathf.Max(0, maxCharge);
            charge = Mathf.Clamp(charge, 0f, maxCharge);
            chargeTarget = maxCharge > 0 ? charge / maxCharge : 0f;

            int wholeCharge = Mathf.FloorToInt(charge);
            if (shownCharge != wholeCharge || shownMaxCharge != maxCharge)
            {
                shownCharge = wholeCharge;
                shownMaxCharge = maxCharge;
                chargeText.text = $"{wholeCharge} / {maxCharge}";
            }

            if (gaugeTransitionSeconds <= 0f)
            {
                chargeFill.fillAmount = chargeTarget;
                chargeVelocity = 0f;
            }
        }

        public void SetCrystalHealth(int health, int maxHealth)
        {
            healthTarget = SetMeterTarget(healthText, health, maxHealth);
            if (gaugeTransitionSeconds <= 0f)
                healthFill.fillAmount = healthTarget;
        }

        public void SetRemainingTime(float seconds)
        {
            var total = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            timerText.text = $"{total / 60:00}:{total % 60:00}";
        }

        public void SetSquads(IReadOnlyList<SquadStatus> squads)
        {
            // 같은 카드에 새 데이터를 바인딩하므로 병력 수치가 갱신돼도 오브젝트를 재생성하지 않습니다.
            while (cards.Count < squads.Count)
            {
                var card = Instantiate(squadTemplate, squadList);
                card.Initialize(SelectFromCard);
                cards.Add(card);
            }

            bool previousSelectionFound = false;
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                card.gameObject.SetActive(i < squads.Count);
                if (i >= squads.Count) continue;
                card.SetData(squads[i]);
                previousSelectionFound |= squads[i].Id == selectedSquad;
            }
            SetSelectedSquad(previousSelectionFound ? selectedSquad : null);
        }

        // 월드 클릭으로 선택한 부대를 HUD에 반영할 때 호출합니다. 이벤트를 다시 발행하지 않습니다.
        public void SetSelectedSquad(int? id)
        {
            selectedSquad = id;
            foreach (var card in cards)
                card.SetSelected(card.gameObject.activeSelf && card.SquadId == id);
        }

        private void SelectFromCard(int id)
        {
            SetSelectedSquad(id);
            SquadSelected?.Invoke(id);
        }

        private void Update()
        {
            if (chargeFill.fillAmount == chargeTarget && healthFill.fillAmount == healthTarget) return;

            // 목표값이 자주 바뀌어도 현재 채움 위치에서 계속 따라갑니다.
            // 설정한 시간에 남은 차이의 약 99%만큼 이동하며, 일시정지 중에도 진행합니다.
            float blend = gaugeTransitionSeconds > 0f
                ? 1f - Mathf.Pow(0.01f, Time.unscaledDeltaTime / gaugeTransitionSeconds)
                : 1f;
            // 속도를 보존하여 새 충전 값이 들어와도 갑자기 출발하거나 멈추지 않습니다.
            if (chargeFill.fillAmount != chargeTarget)
            {
                float next = gaugeTransitionSeconds > 0f
                    ? Mathf.SmoothDamp(chargeFill.fillAmount, chargeTarget, ref chargeVelocity,
                        gaugeTransitionSeconds / 3f, Mathf.Infinity, Time.unscaledDeltaTime)
                    : chargeTarget;
                if (Mathf.Abs(next - chargeTarget) < 0.0001f && Mathf.Abs(chargeVelocity) < 0.001f)
                {
                    next = chargeTarget;
                    chargeVelocity = 0f;
                }

                chargeFill.fillAmount = next;
            }
            AnimateFill(healthFill, healthTarget, blend);
        }

        private static void AnimateFill(Image fill, float target, float blend)
        {
            if (fill.fillAmount == target) return;
            float next = Mathf.Lerp(fill.fillAmount, target, blend);
            fill.fillAmount = Mathf.Abs(next - target) < 0.001f ? target : next;
        }

        private static float SetMeterTarget(TMP_Text label, int current, int maximum)
        {
            maximum = Mathf.Max(0, maximum);
            current = Mathf.Clamp(current, 0, maximum);
            label.text = $"{current} / {maximum}";
            return maximum > 0 ? (float)current / maximum : 0f;
        }
    }
}
