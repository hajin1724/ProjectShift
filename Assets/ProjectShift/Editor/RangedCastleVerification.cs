using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectShift.EditorTools
{
    [InitializeOnLoad]
    public static class RangedCastleVerification
    {
        private const string Flag = "ProjectShift.RangedCastleVerification";
        private static Squad squad;
        private static RangedAttack[] archers;
        private static EnemyHealth victim;
        private static DefenseBattle battle;
        private static DefenseCrystal crystal;
        private static float started;
        private static int stage, shotCount, errors;
        static RangedCastleVerification() => EditorApplication.update += Tick;
        public static void Run()
        {
            // 혼성 1개 부대 대신 현재의 단일 병종 4개 부대 검사를 실행한다.
            FourSquadVerification.Run();
        }
        private static void Tick()
        {
            if (!SessionState.GetBool(Flag, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (squad == null)
                {
                    Application.logMessageReceived += (message, trace, type) => { if (type == LogType.Error || type == LogType.Exception) errors++; };
                    squad = Object.FindAnyObjectByType<Squad>();
                    if (squad == null || squad.Living.Count == 0) return;
                    started = Time.time; archers = squad.GetComponentsInChildren<RangedAttack>();
                    battle = Object.FindAnyObjectByType<DefenseBattle>(); crystal = Object.FindAnyObjectByType<DefenseCrystal>();
                    Require(archers.Length == 3 && squad.Living.Count == 9, "Mixed squad count");
                    Require(squad.GetComponentsInChildren<SoldierAttack>().Length == 6, "Melee count");
                    Require(archers.All(a => a.GetComponent<SoldierAttack>() == null), "Archer has melee attack");
                    var target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    target.name = "Temporary Archer Target"; target.transform.localScale = Vector3.one * 0.5f;
                    target.transform.position = squad.Center + new Vector3(0, 0.5f, 4);
                    victim = target.AddComponent<EnemyHealth>();
                    RangedCombatSetup.Set(victim, "currentHP", 10000);
                    foreach (var archer in archers)
                    {
                        var data = Object.Instantiate((RangedWeaponData)new SerializedObject(archer).FindProperty("weapon").objectReferenceValue);
                        data.accuracy = 1f; data.releaseSeconds = 0.1f; data.reloadSeconds = 0.4f;
                        RangedCombatSetup.Set(archer, "weapon", data);
                    }
                    Debug.Log("RANGED_CASTLE_STARTED");
                }
                float elapsed = Time.time - started;
                if (stage == 0 && elapsed > 2f)
                {
                    Require(archers.All(a => a.ShotsFired > 0), "All allied archers must fire");
                    shotCount = archers.Sum(a => a.ShotsFired);
                    Require(squad.TryChangeFormation(FormationKind.Line), "Line rejected");
                    Require(squad.TryMoveTo(squad.Center + Vector3.right * 5), "Move rejected");
                    stage = 1; started = Time.time; Debug.Log("RANGED_CASTLE_ALLIED_FIRE_PASS");
                }
                else if (stage == 1 && elapsed > 0.7f)
                {
                    Require(archers.Sum(a => a.ShotsFired) == shotCount, "Shot during squad move/SHIFT");
                    Require(squad.TryChangeFormation(FormationKind.Wedge), "Wedge rejected");
                    stage = 2; started = Time.time;
                    Debug.Log("RANGED_CASTLE_MOVE_SHIFT_CANCEL_PASS");
                }
                else if (stage == 2 && elapsed > 3f)
                {
                    Require(archers.Sum(a => a.ShotsFired) > shotCount, "Did not resume after regroup");
                    var health = archers[0].GetComponent<SoldierHealth>();
                    health.TakeDamage(42); // 쐐기 받는 피해 1.2배: 100 -> 50, 기존 쓰러짐 적용.
                    Require(!health.CanAct && health.IsAlive, "Down state");
                    shotCount = archers[0].ShotsFired; stage = 3; started = Time.time;
                }
                else if (stage == 3 && elapsed > 1f)
                {
                    Require(archers[0].ShotsFired == shotCount, "Shot while down");
                    stage = 4; started = Time.time;
                }
                else if (stage == 4 && elapsed > 3f)
                {
                    Require(archers[0].GetComponent<SoldierHealth>().CanAct, "Recovery failed");
                    Require(archers[0].ShotsFired > shotCount, "No fire after recovery");
                    int beforeDeath = squad.Living.Count;
                    archers[0].GetComponent<SoldierHealth>().TakeDamage(10000);
                    Require(squad.Living.Count == beforeDeath - 1, "Death did not reform squad");
                    Require(battle.Phase == DefensePhase.Defending && crystal.Charge > 0, "Defense progression");
                    RangedCombatSetup.Set(crystal, "charge", 100f);
                    stage = 5; started = Time.time; Debug.Log("RANGED_CASTLE_DOWN_RECOVER_DEATH_PASS");
                }
                else if (stage == 5 && elapsed > 0.3f)
                {
                    Require(battle.Phase == DefensePhase.Victory, "Defense victory");
                    shotCount = archers.Sum(a => a.ShotsFired); stage = 6; started = Time.time;
                }
                else if (stage == 6 && elapsed > 1f)
                {
                    Require(archers.Sum(a => a.ShotsFired) == shotCount, "Shot after victory");
                    Require(errors == 0, "Runtime errors " + errors);
                    Debug.Log("RANGED_CASTLE_PLAY_PASS: mixed squad, all three formations, move/SHIFT priority, down/recovery/death/reform, charge/victory stop");
                    SessionState.SetBool(Flag, false); EditorApplication.Exit(0);
                }
                if (elapsed > 15f) throw new Exception("Castle timeout stage=" + stage);
            }
            catch (Exception error) { Debug.LogException(error); SessionState.SetBool(Flag, false); EditorApplication.Exit(1); }
        }
        private static void Require(bool value, string message) { if (!value) throw new Exception("RANGED_CASTLE_FAIL " + message); }
    }
}
