using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectShift.EditorTools
{
    [InitializeOnLoad]
    public static class FourSquadVerification
    {
        private const string Flag = "ProjectShift.FourSquadTest";
        private static Squad[] squads;
        private static Vector3[] starts;
        private static float started;
        private static int stage, errors;
        static FourSquadVerification() => EditorApplication.update += Tick;
        public static void Run()
        {
            if (!Application.isBatchMode)
                for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                    if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new Exception("Unsaved scene: verification deferred.");
            EditorSceneManager.OpenScene("Assets/ProjectShift/Scenes/CastleDefense.unity", OpenSceneMode.Single);
            Require(Object.FindObjectsByType<Squad>().Length == 4, "Expected four squads");
            SessionState.SetBool(Flag, true); EditorApplication.isPlaying = true;
        }
        private static void Tick()
        {
            const string request = "Logs/FourSquadVerification.request";
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
            {
                File.Move(request, request + "." + DateTime.UtcNow.Ticks);
                try { Run(); } catch (Exception e) { File.WriteAllText("Logs/FourSquadVerification.result", e.ToString()); }
                return;
            }
            if (!SessionState.GetBool(Flag, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (squads == null)
                {
                    squads = Object.FindObjectsByType<Squad>().OrderBy(s => s.name).ToArray();
                    if (squads.Length != 4 || squads.Any(s => s.Living.Count == 0)) { squads = null; return; }
                    Application.logMessageReceived += CountError; started = Time.time;
                    foreach (var enemy in Object.FindObjectsByType<EnemyController>()) enemy.enabled = false;
                    starts = squads.Select(s => s.Center).ToArray();
                    var input = Object.FindAnyObjectByType<SquadInput>();
                    for (int i = 0; i < squads.Length; i++)
                    {
                        CheckType(squads[i], i < 2 ? SquadUnitType.Infantry : SquadUnitType.Archer);
                        Require(squads[i].Living.Count == squads[i].Capacity, "Initial count not preserved");
                        Require(input.FindSquadOnTile(squads[i].Center) == squads[i], "Independent tile selection");
                        Require(squads[i].TryChangeFormation(FormationKind.Line) && squads[i].TryChangeFormation(FormationKind.Wedge)
                            && squads[i].TryChangeFormation(FormationKind.Compact), "Formation change");
                    }
                    Require(starts.Distinct().Count() == 4, "Overlapping start centers");
                    var ai = Object.FindObjectsByType<EnemyController>().First(a => a.GetComponent<RangedAttack>() == null);
                    var find = typeof(EnemyController).GetMethod("FindVisibleSoldier", BindingFlags.NonPublic | BindingFlags.Instance);
                    foreach (var squad in squads)
                    {
                        typeof(EnemyController).GetField("target", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(ai, null);
                        ai.transform.position = squad.Center + new Vector3(0, 0.4f, -1f); Physics.SyncTransforms();
                        var found = (SoldierHealth)find.Invoke(ai, null);
                        Require(found != null && found.GetComponentInParent<Squad>() == squad, "Melee targeting ignored " + squad.name);
                    }
                    Require(squads[0].TryMoveTo(starts[0] + Vector3.left * 5f), "Move rejected");
                    Debug.Log("FOUR_SQUAD_TYPE_SELECTION_TARGET_PASS");
                }
                if (stage == 0 && Time.time - started > 3.5f)
                {
                    Require(Vector3.Distance(squads[0].Center, starts[0]) > 4.9f, "Selected squad did not move");
                    for (int i = 1; i < 4; i++) Require(squads[i].Center == starts[i], "Other squad moved");
                    foreach (var unit in squads)
                    {
                        unit.Living[0].TakeDamage(10000);
                        Require(unit.Living.Count == unit.Capacity - 1, "Death removal");
                        Require(unit.TryReinforce(5) == 1 && unit.Living.Count == unit.Capacity, "Reinforcement capacity");
                        Require(unit.TryReinforce(1) == 0, "Exceeded capacity");
                        CheckType(unit, unit.UnitType);
                    }
                    stage = 1; started = Time.time; Debug.Log("FOUR_SQUAD_MOVE_REINFORCE_PASS");
                }
                else if (stage == 1 && Time.time - started > 0.4f)
                {
                    Require(errors == 0, "Runtime errors=" + errors);
                    Object.FindAnyObjectByType<DefenseCrystal>().TakeDamage(10000);
                    stage = 2; started = Time.time;
                }
                else if (stage == 2 && Time.time - started > 0.3f)
                {
                    var battle = Object.FindAnyObjectByType<DefenseBattle>();
                    Require(battle.Phase == DefensePhase.Retreat, "Retreat phase");
                    var exit = Object.FindAnyObjectByType<BattlefieldGrid>().StartCenter;
                    var check = typeof(DefenseBattle).GetMethod("CheckEscape", BindingFlags.NonPublic | BindingFlags.Instance);
                    for (int i = 0; i < squads.Length; i++)
                    {
                        squads[i].enabled = false;
                        foreach (var health in squads[i].Living) health.transform.position = exit + Vector3.up * 0.3f;
                        check.Invoke(battle, null);
                        Require(!squads[i].gameObject.activeSelf, "Escaped squad remains active");
                        if (i == 0) Require(battle.Phase == DefensePhase.Retreat, "Retreat ended before other squads escaped");
                    }
                    Require(battle.Phase == DefensePhase.Ended, "Retreat did not end");
                    var records = new SerializedObject(battle).FindProperty("survivors");
                    Require(records.arraySize == 4, "Lost escaped squad records");
                    for (int i = 0; i < 4; i++) Require(records.GetArrayElementAtIndex(i).FindPropertyRelative("unitType").enumValueIndex == (i < 2 ? 0 : 1), "Lost survivor unit type");
                    Require(errors == 0, "Runtime errors=" + errors);
                    Finish("PASS: four homogeneous squads; independent tile selection/movement; formations; death/reinforcement; melee roster targeting; four-squad retreat and persisted unit types.", true);
                }
            }
            catch (Exception e) { Debug.LogException(e); Finish(e.ToString(), false); }
        }
        private static void CheckType(Squad unit, SquadUnitType expected)
        {
            Require(unit.UnitType == expected, "Squad type");
            foreach (var health in unit.Living)
            {
                Require(health.GetComponent<SquadMember>().UnitType == expected, "Mixed member prefab");
                Require((health.GetComponent<RangedAttack>() != null) == (expected == SquadUnitType.Archer), "Ranged component mismatch");
                Require((health.GetComponent<SoldierAttack>() != null) == (expected == SquadUnitType.Infantry), "Melee component mismatch");
            }
        }
        private static void Finish(string result, bool success)
        {
            File.WriteAllText("Logs/FourSquadVerification.result", result); Debug.Log("FOUR_SQUAD_VERIFY " + result);
            SessionState.SetBool(Flag, false); Application.logMessageReceived -= CountError;
            if (Application.isBatchMode) EditorApplication.Exit(success ? 0 : 1);
            else EditorApplication.isPlaying = false;
        }
        private static void CountError(string message, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception) errors++; }
        private static void Require(bool value, string message) { if (!value) throw new Exception("FOUR_SQUAD_FAIL " + message); }
    }
}
