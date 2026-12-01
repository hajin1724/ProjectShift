using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace ProjectShift.UI
{
    public sealed class BattleUIBridge : MonoBehaviour
    {
        [SerializeField] private BattleHUD hud;
        [SerializeField] private ResultPanel result;
        [SerializeField] private ReinforcementUI reinforcement;
        [SerializeField] private AugmentPanel augment;
        [SerializeField] private DefenseBattle battle;
        [SerializeField] private DefenseCrystal crystal;
        [SerializeField] private ReinforcementStation station;
        public static bool InputBlocked { get; private set; }
        public event System.Action ChargeCompleted;
        private readonly Dictionary<Squad,int> ids = new();
        private readonly List<BattleHUD.SquadStatus> statuses = new();
        private int nextId = 1;
        private bool ended, paused, augmentOpen;
        private float nextRefresh;
        private readonly HashSet<string> offered = new();
        private static readonly AugmentPanel.Choice[] Bonuses = {
            new("attack", "공격력 강화", "모든 아군 공격력 +15%", null),
            new("health", "체력 강화", "모든 아군 최대 HP +15% · 증가분 회복", null),
            new("accuracy", "명중률 강화", "모든 아군 궁병 명중률 +5%p", null),
            new("crystal", "크리스탈 강화", "크리스탈 최대 HP +20% · 증가분 회복", null)
        };
        private static readonly Color[] Colors = {new Color32(51,115,185,255),new Color32(177,66,71,255),new Color32(60,133,112,255),new Color32(122,97,169,255)};
        private void Start()
        {
            Squad.ResetAugments();RangedAttack.ResetAugments();
            Time.timeScale=1;InputBlocked=false;result.Hide();augment.Hide();reinforcement.SetVisible(false);
            hud.SquadSelected += id => SquadInput.SelectSquad(ids.FirstOrDefault(p=>p.Value==id).Key);
            hud.PauseMenu.OpenChanged += open => {paused=open;ApplyPause();};
            hud.PauseMenu.MainMenuRequested += MainMenu;
            result.MainMenuRequested += MainMenu;
            result.RestartRequested += () => Load("CastleDefense");
            augment.Chosen += ChooseAugment;
            battle.PortalStabilized += OnCharged;
            RefreshSquads();
        }
        private void OnCharged()
        {
            ChargeCompleted?.Invoke();
            if (ended || augmentOpen || battle.Phase != DefensePhase.Defending) return;
            offered.Clear();
            var pool = Bonuses.ToList();
            var choices = new AugmentPanel.Choice[3];
            for (int i = 0; i < choices.Length; i++)
            {
                int pick = Random.Range(0, pool.Count);
                choices[i] = pool[pick];
                offered.Add(choices[i].Id);
                pool.RemoveAt(pick);
            }
            augment.Show(choices);
            augmentOpen = true;
            ApplyPause();
        }

        private void ChooseAugment(string id)
        {
            if (!augmentOpen) return;
            bool applied = offered.Remove(id);
            offered.Clear();
            if (applied && battle.Phase == DefensePhase.Defending)
            {
                switch (id)
                {
                    case "attack": Squad.IncreaseAttack(); break;
                    case "health": Squad.IncreaseHealth(); break;
                    case "accuracy": RangedAttack.IncreaseAccuracy(); break;
                    case "crystal": crystal.IncreaseMaximumHP(1.2f); break;
                    default: applied = false; break;
                }
                if (applied) battle.BeginNextCharge();
            }
            augmentOpen = false;
            ApplyPause();
        }
        private void Update()
        {
            hud.SetCrystalCharge(crystal.Charge,100);hud.SetCrystalHealth(crystal.HP,crystal.MaximumHP);hud.SetRemainingTime(battle.RemainingSeconds);
            if(!ended && (battle.Phase==DefensePhase.Victory || battle.Phase==DefensePhase.Ended))
            {ended=true;hud.PauseMenu.SetOpen(false);augment.Hide();result.Show(battle.Phase==DefensePhase.Victory);ApplyPause();}
            if(!ended && Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.15f;RefreshSquads();}
            var selected=SquadInput.Selected;hud.SetSelectedSquad(selected!=null && ids.TryGetValue(selected,out int id)?id:(int?)null);
            bool filling=!ended && station!=null && station.Current!=null;
            reinforcement.SetVisible(filling);
            if(filling){reinforcement.SetProgress(station.Current.Living.Count,station.Current.Capacity,station.Progress);reinforcement.SetSquadNumber(station.Current.Number);}
        }
        private void RefreshSquads()
        {
            statuses.Clear();
            foreach(var s in Squad.Active.Where(s=>s!=null&&s.gameObject.activeInHierarchy).OrderBy(s=>s.name))
            {
                if(!ids.TryGetValue(s,out int id)){id=nextId++;ids.Add(s,id);s.SetIdentity(id,Colors[(id-1)%Colors.Length]);}
                statuses.Add(new BattleHUD.SquadStatus(id,s.Living.Count,s.Capacity,s.UnitType==SquadUnitType.Archer?BattleHUD.SquadRole.Archer:BattleHUD.SquadRole.Infantry,(Color32)s.TeamColor));
            }
            hud.SetSquads(statuses);
        }
        private void ApplyPause(){InputBlocked=paused||augmentOpen||ended;Time.timeScale=InputBlocked?0:1;}
        private void MainMenu()=>Load("MainMenu");
        private void Load(string scene){Time.timeScale=1;InputBlocked=false;SceneManager.LoadScene(scene);}
        private void OnDestroy(){if(battle!=null)battle.PortalStabilized-=OnCharged;Time.timeScale=1;InputBlocked=false;}
    }
}
