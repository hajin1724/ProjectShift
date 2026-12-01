using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using static ProjectShift.UI.BattleHUD;

namespace ProjectShift.UI
{
    public sealed class UIShowcaseController : MonoBehaviour
    {
        [SerializeField] private BattleHUD hud;
        [SerializeField] private AugmentPanel augments;
        [SerializeField] private ReinforcementUI reinforcement;
        [SerializeField] private ResultPanel result;
        [SerializeField] private TMP_Text status;
        [SerializeField] private Sprite[] icons;

        private static readonly Color32[] SquadColors =
        {
            new(51, 115, 185, 255), new(177, 66, 71, 255),
            new(60, 133, 112, 255), new(122, 97, 169, 255)
        };

        private readonly List<SquadStatus> squads = new()
        {
            new(1, 7, 9, SquadRole.Infantry, SquadColors[0]),
            new(2, 9, 9, SquadRole.Archer, SquadColors[1]),
            new(3, 5, 9, SquadRole.Infantry, SquadColors[2]),
            new(4, 8, 9, SquadRole.Archer, SquadColors[3])
        };
        private int selectedSquadId = 1;
        private float time = 480f, replenishTime;
        private int lastSecond = -1, nextChoice, soldiers = 5;
        private bool paused, augmentOpen, replenishing, resultOpen;

        private void Start()
        {
            hud.SetSquads(squads);
            hud.SetSelectedSquad(1);
            status.text = "B: Infantry / Archer   C: Flag Color";
            hud.SquadSelected += id =>
            {
                selectedSquadId = id;
                status.text = $"부대 {id} 선택   B / C";
            };
            hud.PauseMenu.OpenChanged += open => paused = open;
            hud.PauseMenu.MainMenuRequested += () =>
            {
                hud.PauseMenu.SetOpen(false);
                status.text = "메인 메뉴 요청";
            };
            augments.Chosen += id =>
            {
                augmentOpen = false;
                status.text = $"{id} 선택";
            };
            result.MainMenuRequested += () => CloseResult("메인 메뉴 요청");
            result.RestartRequested += () =>
            {
                time = 480f;
                DrawClock();
                CloseResult("다시 시작 요청");
            };
            DrawClock();
        }

        private void Update()
        {
            if (paused || augmentOpen || resultOpen) return;
            TestFlagChanges();
            time = Mathf.Max(0f, time - Time.unscaledDeltaTime);
            DrawClock();
            if (!replenishing || soldiers >= 9) return;
            replenishTime += Time.unscaledDeltaTime;
            if (replenishTime >= 2f)
            {
                replenishTime -= 2f;
                soldiers++;
                var squad = squads[2];
                squads[2] = new SquadStatus(squad.Id, soldiers, squad.Maximum, squad.Role, squad.Color);
                hud.SetSquads(squads);
            }
            reinforcement.SetProgress(soldiers, 9, soldiers == 9 ? 1f : replenishTime / 2f);
        }

        public void ShowAugments()
        {
            var options = new[]
            {
                Choice("부대 추가", "새 부대 1개 편성", 4),
                Choice("병력 증가", "선택 부대 최대 병력 +2\n현재 병력 +2", 0),
                Choice("공격력 증가", "아군 공격력 +15%", 1),
                Choice("체력 증가", "아군 최대 HP +15%", 2),
                Choice("명중률 증가", "궁수 명중률 +5%p", 5),
                Choice("마력핵 충전 효율 증가", "획득 충전량 +25%", 3),
                Choice("크리스탈 강화", "최대 HP +20%\n증가분만큼 현재 HP 증가", 3)
            };
            augments.Show(new[]
            {
                options[nextChoice],
                options[(nextChoice + 1) % options.Length],
                options[(nextChoice + 2) % options.Length]
            });
            nextChoice = (nextChoice + 3) % options.Length;
            augmentOpen = true;
        }

        public void ToggleReinforcement()
        {
            replenishing = !replenishing;
            reinforcement.SetProgress(soldiers, 9, soldiers == 9 ? 1f : replenishTime / 2f);
            reinforcement.SetVisible(replenishing);
        }

        public void AddSquad()
        {
            if (squads.Count >= 12)
            {
                status.text = "테스트 부대 최대 12개";
                return;
            }
            int index = squads.Count;
            var role = index % 2 == 0 ? SquadRole.Infantry : SquadRole.Archer;
            squads.Add(new SquadStatus(index + 1, 9, 9, role, SquadColors[index % SquadColors.Length]));
            hud.SetSquads(squads);
        }

        public void ShowVictory() => ShowResult(true);
        public void ShowDefeat() => ShowResult(false);

        private AugmentPanel.Choice Choice(string name, string detail, int icon)
            => new(name, name, detail, icons[icon]);

        private void TestFlagChanges()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || (!keyboard.bKey.wasPressedThisFrame && !keyboard.cKey.wasPressedThisFrame))
                return;

            int index = squads.FindIndex(squad => squad.Id == selectedSquadId);
            if (index < 0) return;
            var squad = squads[index];
            var role = squad.Role;
            var color = squad.Color;
            if (keyboard.bKey.wasPressedThisFrame)
                role = role == SquadRole.Infantry ? SquadRole.Archer : SquadRole.Infantry;
            if (keyboard.cKey.wasPressedThisFrame)
            {
                int paletteIndex = color.HasValue ? System.Array.IndexOf(SquadColors, color.Value) : -1;
                color = SquadColors[(paletteIndex + 1) % SquadColors.Length];
            }

            squads[index] = new SquadStatus(squad.Id, squad.Current, squad.Maximum, role, color);
            hud.SetSquads(squads);
            status.text = $"{squad.Id:00} · {role}   B / C";
        }

        private void DrawClock()
        {
            float elapsed = 480f - time;
            hud.SetCrystalCharge(Mathf.Repeat(38f + elapsed * 3f, 101f), 100);
            int seconds = Mathf.CeilToInt(time);
            if (seconds == lastSecond) return;
            lastSecond = seconds;
            hud.SetRemainingTime(time);
            int elapsedSeconds = 480 - seconds;
            // 테스트에서는 HP가 4초마다 피해와 회복을 번갈아 표시합니다.
            int health = elapsedSeconds / 4 % 2 == 0 ? 860 : 540;
            hud.SetCrystalHealth(health, 1000);
        }

        private void ShowResult(bool victory)
        {
            resultOpen = true;
            result.Show(victory);
        }

        private void CloseResult(string message)
        {
            result.Hide();
            resultOpen = false;
            status.text = message;
        }
    }
}
