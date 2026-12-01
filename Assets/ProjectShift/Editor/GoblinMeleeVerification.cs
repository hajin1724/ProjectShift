using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectShift.EditorTools
{
    // 임시 씬의 실제 AI/Animator를 실행한다. 프로젝트 씬을 저장하지 않는다.
    [InitializeOnLoad]
    public static class GoblinMeleeVerification
    {
        private const string Flag = "ProjectShift.MeleeVerification";
        private static EnemyController ai;
        private static EnemyHealth health;
        private static DefenseCrystal crystal;
        private static Animator animator;
        private static int attacks;
        private static bool sawWalk, sawAttack, sawIdle, killed;
        private static double start;
        private static int hpBeforeDeath;

        static GoblinMeleeVerification() { EditorApplication.update += Tick; }

        public static void Run()
        {
            foreach (string n in new[] { "Goblin", "CastleGoblin" })
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ProjectShift/Prefabs/" + n + ".prefab");
                Require(p.GetComponent<GoblinMeleeVisual>() != null, n + " visual missing");
                Require(!p.GetComponent<Renderer>().enabled, "Capsule still visible");
                Require(p.GetComponentsInChildren<Transform>(true).Count(t => t.name == "SwordSocket") == 1, "Socket count");
                Require(!p.GetComponentInChildren<Animator>().applyRootMotion, "Root motion enabled");
            }
            var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/ProjectShift/Art/GoblinMelee/Animated/GoblinMelee.fbx")
                .OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            Require(clips.Length == 3, "Clip count");
            foreach (var c in clips)
            {
                Require(c.events.Length == 0, "Unexpected damage event");
                Debug.Log($"MELEE_VERIFY_CLIP {c.name} seconds={c.length} fps={c.frameRate} loop={c.isLooping}");
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Flag, true);
            EditorApplication.isPlaying = true;
        }

        public static void ValidateAssets()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ProjectShift/Prefabs/Goblin.prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                var a = instance.GetComponentInChildren<Animator>();
                var bones = a.GetComponentsInChildren<Transform>();
                var hand = bones.Single(t => t.name == "RightHand");
                var foot = bones.Single(t => t.name == "LeftFoot");
                var socket = bones.Single(t => t.name == "SwordSocket");
                Require(socket.parent == hand && socket.childCount == 1, "Sword hierarchy");
                var sword = socket.GetChild(0);
                Vector3 localSword = sword.localPosition;
                foreach (var c in a.runtimeAnimatorController.animationClips.Distinct())
                {
                    c.SampleAnimation(a.gameObject, 0.1f);
                    Vector3 first = c.name.Contains("Walk") ? foot.position : hand.position;
                    c.SampleAnimation(a.gameObject, c.length * 0.55f);
                    Vector3 second = c.name.Contains("Walk") ? foot.position : hand.position;
                    float delta = Vector3.Distance(first, second);
                    Require(delta > 0.00001f, "No bone movement in " + c.name);
                    Require(Vector3.Distance(sword.localPosition, localSword) < 0.0001f, "Sword offset changed");
                    Debug.Log($"MELEE_BONE_PASS {c.name} movement={delta}");
                }
                var idle = a.runtimeAnimatorController.animationClips.Single(c => c.name.Contains("Idle"));
                idle.SampleAnimation(a.gameObject, 0f);
                var body = a.GetComponentInChildren<SkinnedMeshRenderer>();
                var points = GoblinMeleeSetup.SkinWorldVertices(body);
                float minY = points.Min(v => v.y);
                float maxY = points.Max(v => v.y);
                Debug.Log($"MELEE_MEASURE min={minY} max={maxY}");
                Require(Mathf.Abs(minY + 0.48f) < 0.002f, "Feet do not match capsule base");
                Require(Mathf.Abs(maxY - minY - 0.96f) < 0.002f, "Unexpected model height");
                Debug.Log($"MELEE_GEOMETRY minYAtRootZero={minY} height={maxY-minY} bodyBounds={body.bounds.size} socket={socket.parent.name}");
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
            foreach (string n in new[] { "BattleTest", "CastleDefense" })
            {
                var scene = EditorSceneManager.OpenScene("Assets/ProjectShift/Scenes/" + n + ".unity", OpenSceneMode.Single);
                var enemies = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<EnemyController>(true)).ToArray();
                foreach (var enemy in enemies) Require(enemy.GetComponent<GoblinMeleeVisual>() != null, n + " missing visual");
                var waves = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<DefenseWaves>(true)).Single();
                var wavePrefab = new SerializedObject(waves).FindProperty("goblinPrefab").objectReferenceValue as EnemyController;
                Require(wavePrefab != null && wavePrefab.GetComponent<GoblinMeleeVisual>() != null, n + " wave prefab");
                Debug.Log($"MELEE_SCENE_PASS {n} enemies={enemies.Length} waves={wavePrefab.name}");
            }
        }

        private static void Require(bool value, string message)
        {
            if (!value) throw new Exception("MELEE_VERIFY_FAIL " + message);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(Flag, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (ai == null)
                {
                    start = EditorApplication.timeSinceStartup;
                    crystal = new GameObject("Verification Crystal").AddComponent<DefenseCrystal>();
                    crystal.transform.position = new Vector3(0, 0.48f, 6);
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ProjectShift/Prefabs/Goblin.prefab");
                    var instance = UnityEngine.Object.Instantiate(prefab, new Vector3(0, 0.48f, 0), Quaternion.identity);
                    ai = instance.GetComponent<EnemyController>(); health = instance.GetComponent<EnemyHealth>();
                    animator = instance.GetComponentInChildren<Animator>();
                    ai.AttackPerformed += _ => attacks++;
                    // 첫 0.4초는 정지 상태, 이후 크리스탈로 이동/공격한다.
                    ai.enabled = false;
                    for (int i = 1; i <= 2; i++)
                    {
                        var otherCrystal = new GameObject("Parallel Crystal " + i).AddComponent<DefenseCrystal>();
                        otherCrystal.transform.position = new Vector3(i * 10, 0.48f, 6);
                        var other = UnityEngine.Object.Instantiate(prefab, new Vector3(i * 10, 0.48f, 0), Quaternion.identity);
                        other.GetComponent<EnemyController>().SetObjectives(null, otherCrystal);
                        Require(other.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh ==
                            instance.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh, "Mesh resource duplicated");
                    }
                    Debug.Log("MELEE_PLAY_STARTED");
                }
                double elapsed = EditorApplication.timeSinceStartup - start;
                var state = animator.GetCurrentAnimatorStateInfo(0);
                sawIdle |= state.IsName("Idle"); sawWalk |= state.IsName("Walk"); sawAttack |= state.IsName("Attack");
                if (elapsed > 0.4 && !killed && !ai.enabled) { ai.SetObjectives(null, crystal); ai.enabled = true; }
                if (attacks >= 3 && !killed)
                {
                    Require(crystal.HP == 300 - attacks * 12, "Damage did not match one hit per event");
                    Require(sawIdle && sawWalk && sawAttack, $"Missing states idle={sawIdle}, walk={sawWalk}, attack={sawAttack}");
                    hpBeforeDeath = crystal.HP;
                    health.TakeDamage(10000);
                    killed = true;
                    start = EditorApplication.timeSinceStartup; // 사망 후 추가 공격이 없는지 확인.
                }
                if (killed && elapsed > 2 && EditorApplication.timeSinceStartup - start > 2)
                {
                    Require(!ai.enabled && !health.IsAlive && !animator.enabled, "Death did not stop AI/animation");
                    Require(crystal.HP == hpBeforeDeath, "Attack after death");
                    Debug.Log($"MELEE_PLAY_PASS idle={sawIdle} walk={sawWalk} attack={sawAttack} attacks={attacks} crystalHP={crystal.HP}");
                    SessionState.SetBool(Flag, false); EditorApplication.Exit(0);
                }
                else if (!killed && elapsed > 25) throw new Exception("MELEE_VERIFY_TIMEOUT attacks=" + attacks);
            }
            catch (Exception e)
            {
                Debug.LogException(e); SessionState.SetBool(Flag, false); EditorApplication.Exit(1);
            }
        }
    }
}
