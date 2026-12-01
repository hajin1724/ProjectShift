using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectShift.EditorTools
{
    public static class FourSquadSetup
    {
        [InitializeOnLoadMethod]
        private static void Register() => EditorApplication.update += Poll;
        private static void Poll()
        {
            const string request = "Logs/FourSquadSetup.request";
            if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Move(request, request + "." + DateTime.UtcNow.Ticks);
            try
            {
                for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                    if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new Exception("Unsaved scene changes: setup deferred, no scene overwritten.");
                Build(); File.WriteAllText("Logs/FourSquadSetup.result", "PASS");
            }
            catch (Exception e) { File.WriteAllText("Logs/FourSquadSetup.result", e.ToString()); Debug.LogException(e); }
        }
        public const string Folder = "Assets/ProjectShift/Prefabs/Units";
        public static void Build()
        {
            const string path = "Assets/ProjectShift/Scenes/CastleDefense.unity";
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var original = Object.FindAnyObjectByType<Squad>();
            if (Object.FindObjectsByType<Squad>().Length != 1) throw new Exception("Expected one original squad; overwrite refused.");
            string backup = "Assets/ProjectShift/Art/GoblinArcher/Source~/BeforeFourSquads_CastleDefense.unity";
            if (!File.Exists(backup)) File.Copy(path, backup);
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var so = new SerializedObject(original);
            var infantryVisual = (SoldierVisual)so.FindProperty("soldierVisualPrefab").objectReferenceValue;
            var archerVisual = (RangedVisual)so.FindProperty("rangedVisualPrefab").objectReferenceValue;
            var material = (Material)so.FindProperty("uniform").objectReferenceValue;
            SquadMember Make(SquadUnitType kind)
            {
                string memberPath = Folder + "/" + kind + "Soldier.prefab";
                if (File.Exists(memberPath)) throw new Exception("Existing member prefab: " + memberPath);
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); body.name = kind + "Soldier";
                body.GetComponent<Renderer>().sharedMaterial = material;
                var member = body.AddComponent<SquadMember>(); RangedCombatSetup.Set(member, "unitType", (int)kind);
                body.AddComponent<SoldierMovement>(); body.AddComponent<SoldierHealth>();
                if (kind == SquadUnitType.Infantry)
                {
                    body.AddComponent<SoldierAttack>();
                    Object.Instantiate(infantryVisual, body.transform, false);
                    body.GetComponent<Renderer>().enabled = false;
                }
                else
                {
                    body.AddComponent<RangedAttack>(); Object.Instantiate(archerVisual, body.transform, false);
                }
                var result = PrefabUtility.SaveAsPrefabAsset(body, memberPath).GetComponent<SquadMember>();
                Object.DestroyImmediate(body); return result;
            }
            var infantry = Make(SquadUnitType.Infantry); var archer = Make(SquadUnitType.Archer);
            var squads = new Squad[4]; squads[0] = original;
            for (int i = 1; i < squads.Length; i++) squads[i] = Object.Instantiate(original.gameObject).GetComponent<Squad>();
            for (int i = 0; i < squads.Length; i++)
            {
                var unit = squads[i]; var type = i < 2 ? SquadUnitType.Infantry : SquadUnitType.Archer;
                unit.name = $"Squad {i + 1} - {type}";
                RangedCombatSetup.Set(unit, "unitType", (int)type);
                RangedCombatSetup.Set(unit, "infantryPrefab", infantry); RangedCombatSetup.Set(unit, "archerPrefab", archer);
                RangedCombatSetup.Set(unit, "useSceneStartTile", true);
                unit.transform.position = new Vector3(i % 2 == 0 ? -2.5f : 2.5f, 0f, i < 2 ? -12.5f : -7.5f);
                // 인원/HP/속도/진형 수치는 원래 부대의 직렬화 값을 그대로 복제한다.
            }
            var battle = new SerializedObject(Object.FindAnyObjectByType<DefenseBattle>());
            var roster = battle.FindProperty("squads"); roster.arraySize = squads.Length;
            for (int i = 0; i < squads.Length; i++) roster.GetArrayElementAtIndex(i).objectReferenceValue = squads[i];
            battle.ApplyModifiedPropertiesWithoutUndo();
            Physics.SyncTransforms();
            foreach (var unit in squads)
                if (Physics.CheckSphere(unit.transform.position + Vector3.up * 0.35f, 1.25f, 1 << 8, QueryTriggerInteraction.Ignore))
                    throw new Exception(unit.name + " start formation overlaps obstacle");
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("FOUR_SQUAD_SETUP_PASS: Infantry, Infantry, Archer, Archer; original soldierCount preserved");
        }
    }
}
