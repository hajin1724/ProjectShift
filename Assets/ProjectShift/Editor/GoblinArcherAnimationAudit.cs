using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectShift.EditorTools
{
    // 배치 검사 전용. 원본 에셋/씬을 저장하지 않고 검사 후 에디터를 종료한다.
    [InitializeOnLoad]
    public static class GoblinArcherAnimationAudit
    {
        private const string Flag = "ProjectShift.ArcherAnimationAudit";
        private static RangedAttack attack;
        private static EnemyController ai;
        private static Animator animator;
        private static DefenseCrystal crystal;
        private static float started, previousShotTime;
        private static int previousShots, errors;
        private static bool idle, walk, shoot, returnedIdle, movingStarted;
        static GoblinArcherAnimationAudit() => EditorApplication.update += Tick;

        public static void Run()
        {
            RangedCombatVerification.ValidateAssets();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RangedCombatSetup.Output + "/GoblinArcherCombat.prefab");
            var root = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                var a = root.GetComponentInChildren<Animator>();
                Require(a.avatar != null && a.avatar.isValid, "Invalid Avatar");
                var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>();
                Debug.Log("ARCHER_SKINS " + string.Join(", ", skins.Select(s => s.name + ":" + s.sharedMesh.vertexCount)));
                var quiver = skins.Single(s => s.name.IndexOf("Quiver", StringComparison.OrdinalIgnoreCase) >= 0);
                var spine = a.GetComponentsInChildren<Transform>().Single(t => t.name == "Spine");
                int spineIndex = Array.IndexOf(quiver.bones, spine);
                Require(spineIndex >= 0, "Quiver has no Spine binding");
                foreach (var w in quiver.sharedMesh.boneWeights)
                    Require(w.boneIndex0 == spineIndex && w.weight0 > 0.9999f && w.weight1 + w.weight2 + w.weight3 < 0.0001f,
                        "Quiver influenced by other bones");
                foreach (var clip in a.runtimeAnimatorController.animationClips.Distinct())
                {
                    Vector3[] baseline = null;
                    float maxError = 0f;
                    var socket = a.GetComponentsInChildren<WeaponSocket>(true).Single(s => s.name == "BowSocket").transform;
                    Vector3 socketOffset = socket.localPosition;
                    Vector3 firstHead = default; float headMotion = 0;
                    var head = a.GetComponentsInChildren<Transform>().Single(t => t.name == "Head");
                    for (int frame = 0; frame <= Mathf.RoundToInt(clip.length * 30); frame++)
                    {
                        clip.SampleAnimation(a.gameObject, frame / 30f);
                        var points = GoblinMeleeSetup.SkinWorldVertices(quiver).Select(spine.InverseTransformPoint).ToArray();
                        if (baseline == null) { baseline = points; firstHead = head.position; }
                        else for (int i = 0; i < points.Length; i++) maxError = Mathf.Max(maxError, Vector3.Distance(points[i], baseline[i]));
                        headMotion = Mathf.Max(headMotion, Vector3.Distance(head.position, firstHead));
                        Require((socket.localPosition - socketOffset).sqrMagnitude < 0.000001f, "Bow socket offset changed");
                    }
                    Require(maxError < 0.001f, "Quiver deforms in " + clip.name);
                    Debug.Log($"ARCHER_CLIP_AUDIT {clip.name}: quiverSpineLocalError={maxError}, headMotion={headMotion}, seconds={clip.length}");
                }
                Debug.Log("ARCHER_RIG_PASS Generic Avatar, Spine-only quiver, all clip frames preserve quiver shape");
            }
            finally { Object.DestroyImmediate(root); }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Flag, true); EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(Flag, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (attack == null)
                {
                    Application.logMessageReceived += (message, stack, type) => { if (type == LogType.Error || type == LogType.Exception) errors++; };
                    started = Time.time;
                    var target = GameObject.CreatePrimitive(PrimitiveType.Cube); target.transform.position = new Vector3(0, 0.6f, 15);
                    crystal = target.AddComponent<DefenseCrystal>();
                    RangedCombatSetup.Set(crystal, "maximumHP", 1000); RangedCombatSetup.Set(crystal, "currentHP", 1000);
                    var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RangedCombatSetup.Output + "/GoblinArcherCombat.prefab"),
                        new Vector3(0, 0.48f, 0), Quaternion.identity);
                    attack = root.GetComponent<RangedAttack>(); ai = root.GetComponent<EnemyController>();
                    animator = root.GetComponentInChildren<Animator>(); ai.enabled = false;
                }
                var state = animator.GetCurrentAnimatorStateInfo(0);
                idle |= state.IsName("Idle"); walk |= state.IsName("Walk"); shoot |= state.IsName("Shoot");
                returnedIdle |= shoot && attack.ShotsFired > 0 && state.IsName("Idle");
                if (!movingStarted && Time.time - started > 0.5f)
                { movingStarted = true; ai.SetObjectives(null, crystal); ai.enabled = true; }
                if (attack.ShotsFired != previousShots)
                {
                    Require(attack.ShotsFired == previousShots + 1, "More than one arrow per release");
                    Require(previousShots == 0 || Time.time - previousShotTime >= 1.5f, "Reload bypassed");
                    previousShotTime = Time.time; previousShots = attack.ShotsFired;
                    attack.TryRelease(); attack.TryRelease();
                    Require(attack.ShotsFired == previousShots, "Duplicate release not blocked");
                    Debug.Log($"ARCHER_RELEASE_PASS shot={previousShots}, animator={state.shortNameHash}, time={Time.time-started}");
                }
                if (previousShots >= 3 && Time.time - previousShotTime > 0.8f)
                {
                    Require(idle && walk && shoot && returnedIdle, $"Animator state missing idle={idle} walk={walk} shoot={shoot} return={returnedIdle}");
                    Require(crystal.HP < 1000, "Existing AI/projectile did not damage crystal");
                    Require(errors == 0, "Runtime errors " + errors);
                    Debug.Log($"ARCHER_ANIMATION_PLAY_PASS Idle={idle} Walk={walk} Shoot={shoot} ReturnIdle={returnedIdle} shots={previousShots} crystalHP={crystal.HP}");
                    SessionState.SetBool(Flag, false); EditorApplication.Exit(0);
                }
                if (Time.time - started > 20f) throw new Exception("Archer animation audit timeout");
            }
            catch (Exception error) { Debug.LogException(error); SessionState.SetBool(Flag, false); EditorApplication.Exit(1); }
        }
        private static void Require(bool condition, string message) { if (!condition) throw new Exception("ARCHER_AUDIT_FAIL " + message); }
    }
}
