using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectShift.EditorTools
{
    // 배치 모드 전용: 저장하지 않는 임시 씬에서 실제 Update/물리 충돌/Animator를 실행한다.
    [InitializeOnLoad]
    public static class RangedCombatVerification
    {
        private const string Flag = "ProjectShift.RangedVerification";
        private static int stage, countAtMove, hpAtWall, errors;
        private static float started, phaseStarted;
        private static RangedAttack shooter;
        private static SoldierHealth victim;
        private static RangedWeaponData weapon;
        private static GameObject wall;
        private static EnemyHealth hostileVictim;
        private static ArrowProjectile arrowPrefab;
        private static bool sawShoot;
        private static Vector3 flightDirection;
        private static ArrowProjectile miss;
        private static DefenseCrystal testCrystal;
        static RangedCombatVerification() => EditorApplication.update += Tick;

        public static void Run()
        {
            ValidateAssets();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Flag, true);
            EditorApplication.isPlaying = true;
        }

        public static void RenderPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) throw new Exception("Preview requires a graphics device.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RangedCombatSetup.Output + "/GoblinArcherCombat.prefab");
            var root = Object.Instantiate(prefab, new Vector3(0, 0.48f, 0), Quaternion.identity);
            var animator = root.GetComponentInChildren<Animator>();
            var light = new GameObject("Preview Light").AddComponent<Light>(); light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(35, -25, 0); light.intensity = 1.4f;
            RenderSettings.ambientLight = Color.gray;
            var camera = new GameObject("Preview Camera").AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 0.85f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(0.18f, 0.22f, 0.25f);
            foreach (string state in new[] { "Idle", "Shoot" })
            {
                var clip = animator.runtimeAnimatorController.animationClips.Single(c => c.name.EndsWith(state));
                clip.SampleAnimation(animator.gameObject, state == "Idle" ? 0f : 20f / 30f);
                // 즉시 샘플링 뒤의 렌더 캐시 대신 실제 본 행렬로 미리보기 전용 메시를 만든다.
                var temporarySkins = new System.Collections.Generic.List<GameObject>();
                foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var mesh = Object.Instantiate(skin.sharedMesh);
                    mesh.vertices = GoblinMeleeSetup.SkinWorldVertices(skin); mesh.RecalculateBounds(); mesh.RecalculateNormals();
                    var frozen = new GameObject("Preview Skin"); frozen.AddComponent<MeshFilter>().sharedMesh = mesh;
                    frozen.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                    skin.enabled = false; temporarySkins.Add(frozen);
                }
                foreach (bool front in new[] { true, false })
                {
                    camera.transform.position = front ? new Vector3(0, 0.8f, 3) : new Vector3(2, 1.4f, 3);
                    camera.transform.LookAt(new Vector3(0, 0.5f, 0));
                    var rt = new RenderTexture(900, 900, 24); var image = new Texture2D(900, 900, TextureFormat.RGB24, false);
                    camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
                    image.ReadPixels(new Rect(0, 0, 900, 900), 0, 0); image.Apply();
                    System.IO.File.WriteAllBytes("Logs/Ranged_" + state + (front ? "_Front" : "_Quarter") + ".png", image.EncodeToPNG());
                    camera.targetTexture = null; RenderTexture.active = null;
                    rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(image);
                }
                foreach (var frozen in temporarySkins) { Object.DestroyImmediate(frozen.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(frozen); }
            }
            Debug.Log("RANGED_PREVIEW_PASS");
        }

        public static void ValidateAssets()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RangedCombatSetup.Output + "/GoblinArcherCombat.prefab");
            Require(prefab != null && prefab.GetComponent<RangedAttack>() != null, "Enemy prefab missing");
            Require(prefab.GetComponent<Collider>() != null && prefab.GetComponent<EnemyController>() != null, "Enemy components");
            var bones = prefab.GetComponentsInChildren<Transform>(true);
            Require(bones.Single(t => t.name == "BowSocket").parent.name == "LeftHand", "Bow parent");
            Require(bones.Single(t => t.name == "ArrowSocket").parent.name == "RightHand", "Arrow parent");
            Require(!prefab.GetComponentInChildren<Animator>().applyRootMotion, "Root motion");
            foreach (string name in new[] { "Shortbow", "DisplayArrow" })
            {
                var equipment = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ProjectShift/Prefabs/Archery/" + name + ".prefab");
                long triangles = equipment.GetComponentsInChildren<MeshFilter>().Sum(f =>
                    Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (long)f.sharedMesh.GetIndexCount(i) / 3));
                Debug.Log($"RANGED_SOURCE_GEOMETRY {name} triangles={triangles}");
            }
            var clips = AssetDatabase.LoadAllAssetsAtPath(RangedCombatSetup.Fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            Require(clips.Length == 3, "Clip count");
            foreach (var clip in clips)
            {
                bool shoot = clip.name.EndsWith("Shoot");
                Require(clip.isLooping != shoot, "Loop " + clip.name);
                Require(!shoot || (clip.events.Length == 1 && Mathf.Abs(clip.events[0].time - 26f / 30f) < 0.001f), "Release event");
                Debug.Log($"RANGED_ASSET_CLIP {clip.name} seconds={clip.length} loop={clip.isLooping} events={clip.events.Length}");
            }
            var instance = Object.Instantiate(prefab);
            try
            {
                var animator = instance.GetComponentInChildren<Animator>();
                var hand = animator.GetComponentsInChildren<Transform>().Single(t => t.name == "LeftHand");
                var socket = hand.Find("BowSocket"); Vector3 offset = socket.localPosition;
                foreach (var clip in clips)
                {
                    foreach (float time in new[] { 0f, clip.length * 0.5f, clip.length })
                    {
                        clip.SampleAnimation(animator.gameObject, time);
                        Require((socket.localPosition - offset).sqrMagnitude < 0.00001f, "Socket drift");
                    }
                }
                Debug.Log("RANGED_SOCKET_SAMPLE_PASS Idle/Walk/Shoot start-middle-end; hand-local offset preserved");
            }
            finally { Object.DestroyImmediate(instance); }
            var scene = EditorSceneManager.OpenScene("Assets/ProjectShift/Scenes/CastleDefense.unity", OpenSceneMode.Single);
            var squads = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Squad>()).ToArray();
            Require(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DefenseCrystal>()).Single().GetComponent<Collider>() != null,
                "Castle crystal hit collider missing");
            Require(squads.Count(s => s.UnitType == SquadUnitType.Infantry) == 2 &&
                squads.Count(s => s.UnitType == SquadUnitType.Archer) == 2, "Castle squad unit types");
            Require(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RangedAttack>()).Count() == 2, "Castle enemy count");
            Debug.Log("RANGED_ASSET_PASS");
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(Flag, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (shooter == null)
                {
                    Application.logMessageReceived += CountErrors;
                    started = phaseStarted = Time.time;
                    arrowPrefab = AssetDatabase.LoadAssetAtPath<ArrowProjectile>(RangedCombatSetup.Output + "/ArrowProjectile.prefab");
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RangedCombatSetup.Output + "/GoblinArcherCombat.prefab");
                    var root = Object.Instantiate(prefab, new Vector3(0, 0.48f, 0), Quaternion.identity);
                    shooter = root.GetComponent<RangedAttack>();
                    weapon = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RangedWeaponData>(RangedCombatSetup.Output + "/GoblinShortbow.asset"));
                    weapon.accuracy = 1f; weapon.damage = 10; weapon.reloadSeconds = 0.4f;
                    RangedCombatSetup.Set(shooter, "weapon", weapon);
                    var target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    target.name = "Target Soldier"; target.transform.position = new Vector3(0, 0.5f, 5);
                    target.transform.localScale = Vector3.one * 0.5f;
                    victim = target.AddComponent<SoldierHealth>(); victim.Initialize(10000, 0.1f, 3f);
                    Debug.Log("RANGED_PLAY_STARTED");
                }
                float elapsed = Time.time - phaseStarted;
                var animator = shooter.GetComponentInChildren<Animator>();
                sawShoot |= animator.GetCurrentAnimatorStateInfo(0).IsName("Shoot");
                // 0: 실애니메이션 Event와 타이머가 함께 있어도 1회 발사/피해만 발생해야 한다.
                if (stage == 0 && shooter.ShotsFired >= 2)
                {
                    Require(sawShoot, "Shoot state never played");
                    Require(victim.CurrentHP < 10000, "Arrows did not damage target");
                    Require((10000 - victim.CurrentHP) <= shooter.ShotsFired * 10, "Duplicate damage");
                    Require(!shooter.GetComponentsInChildren<WeaponSocket>(true).Single(s => s.name == "ArrowSocket").EquippedInstance.activeSelf,
                        "Display arrow not hidden after release");
                    countAtMove = shooter.ShotsFired; stage = 1; phaseStarted = Time.time;
                    Debug.Log($"RANGED_FIRE_PASS shots={countAtMove} targetHP={victim.CurrentHP}");
                }
                else if (stage == 1)
                {
                    shooter.transform.position += Vector3.right * Time.deltaTime;
                    if (elapsed > 2f)
                    {
                        Require(shooter.ShotsFired == countAtMove, "Shot while moving");
                        wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.name = "Sight Wall"; wall.layer = 8;
                        wall.transform.position = new Vector3(0, 1, 2.5f); wall.transform.localScale = new Vector3(20, 5, 0.2f);
                        Physics.SyncTransforms(); stage = 2; phaseStarted = Time.time; hpAtWall = victim.CurrentHP;
                        Debug.Log("RANGED_MOVEMENT_CANCEL_PASS");
                    }
                }
                else if (stage == 2 && elapsed > 2f)
                {
                    Require(shooter.ShotsFired == countAtMove, "Shot through LOS wall");
                    Require(victim.CurrentHP == hpAtWall, "Damage through wall");
                    Object.Destroy(wall); stage = 3; phaseStarted = Time.time;
                    Debug.Log("RANGED_LOS_PASS");
                }
                else if (stage == 3 && shooter.ShotsFired > countAtMove)
                {
                    shooter.enabled = false;
                    // 고속 화살이 얇은 Collider를 넘어가지 않고 아군 진영으로 적에게 피해를 준다.
                    var target = GameObject.CreatePrimitive(PrimitiveType.Capsule); target.transform.position = new Vector3(30, 0.5f, 5);
                    target.transform.localScale = new Vector3(0.2f, 0.5f, 0.2f);
                    hostileVictim = target.AddComponent<EnemyHealth>();
                    Physics.SyncTransforms();
                    var arrow = Object.Instantiate(arrowPrefab, new Vector3(30, 0.5f, 0), Quaternion.identity);
                    arrow.Launch(shooter.transform, RangedFaction.Allied, target.transform.position, 1 << 8, 300f, 17, 3f);
                    stage = 4; phaseStarted = Time.time;
                }
                else if (stage == 4 && elapsed > 0.3f)
                {
                    Require(HP(hostileVictim) == 83, "Swept collision or allied damage failed");
                    var wall2 = GameObject.CreatePrimitive(PrimitiveType.Cube); wall2.layer = 8;
                    wall2.transform.position = new Vector3(30, 0.5f, 2); wall2.transform.localScale = new Vector3(2, 3, 0.05f);
                    Physics.SyncTransforms();
                    var arrow = Object.Instantiate(arrowPrefab, new Vector3(30, 0.5f, 0), Quaternion.identity);
                    arrow.Launch(shooter.transform, RangedFaction.Allied, hostileVictim.transform.position, 1 << 8, 300f, 17, 3f);
                    stage = 5; phaseStarted = Time.time; Debug.Log("RANGED_SWEEP_ALLIED_DAMAGE_PASS");
                }
                else if (stage == 5 && elapsed > 0.3f)
                {
                    Require(HP(hostileVictim) == 83, "Arrow passed thin wall");
                    miss = Object.Instantiate(arrowPrefab, new Vector3(50, 2, 0), Quaternion.identity);
                    miss.Launch(shooter.transform, RangedFaction.Allied, new Vector3(53, 2, 8), 1 << 8, 2f, 17, 0.8f);
                    flightDirection = miss.transform.forward; stage = 6; phaseStarted = Time.time;
                    Debug.Log("RANGED_WALL_COLLISION_PASS");
                }
                else if (stage == 6)
                {
                    victim.transform.position += Vector3.left * Time.deltaTime * 5;
                    if (miss != null) Require(Vector3.Dot(flightDirection, miss.transform.forward) > 0.99999f, "Homing arrow");
                    if (elapsed > 1f)
                    {
                        Require(miss == null, "Arrow lifetime failed"); Require(errors == 0, "Runtime errors " + errors);
                        victim.transform.position = new Vector3(0, 0.5f, 5);
                        weapon.accuracy = 0f; weapon.releaseSeconds = 0.1f; weapon.reloadSeconds = 0.25f;
                        hpAtWall = victim.CurrentHP; countAtMove = shooter.ShotsFired;
                        shooter.enabled = true; stage = 7; phaseStarted = Time.time;
                    }
                }
                else if (stage == 7 && elapsed > 2f)
                {
                    Require(shooter.ShotsFired > countAtMove + 2, "Miss test did not fire");
                    Require(victim.CurrentHP == hpAtWall, "Zero accuracy damaged original stationary target");
                    victim.gameObject.SetActive(false); weapon.accuracy = 1f;
                    var crystalObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    crystalObject.transform.position = shooter.transform.position + Vector3.forward * 14;
                    testCrystal = crystalObject.AddComponent<DefenseCrystal>();
                    shooter.GetComponent<EnemyController>().SetObjectives(null, testCrystal);
                    stage = 8; phaseStarted = Time.time; countAtMove = shooter.ShotsFired;
                    Debug.Log("RANGED_ZERO_ACCURACY_PASS");
                }
                else if (stage == 8 && testCrystal.HP < 300)
                {
                    Require(shooter.ShotsFired > countAtMove, "No crystal shot");
                    Require(Vector3.Distance(shooter.transform.position, testCrystal.transform.position) < 14f, "Enemy did not approach crystal");
                    testCrystal.TakeDamage(10000); testCrystal.ResolveFrame(0);
                    Require(testCrystal.Captured, "Crystal not captured");
                    countAtMove = shooter.ShotsFired; stage = 9; phaseStarted = Time.time;
                    Debug.Log("RANGED_CRYSTAL_APPROACH_DAMAGE_PASS");
                }
                else if (stage == 9 && elapsed > 1.5f)
                {
                    Require(shooter.ShotsFired == countAtMove, "Shot at captured crystal"); Require(errors == 0, "Runtime errors " + errors);
                    Debug.Log("RANGED_PLAY_PASS: single-shot, reload, movement, LOS, both factions, sweep, nonhoming, lifetime, zero accuracy, crystal approach/damage/capture");
                    SessionState.SetBool(Flag, false); EditorApplication.Exit(0);
                }
                if (Time.time - started > 45f) throw new Exception("Ranged verification timeout stage=" + stage + " shots=" + shooter.ShotsFired + " HP=" + victim.CurrentHP);
            }
            catch (Exception e)
            { Debug.LogException(e); SessionState.SetBool(Flag, false); EditorApplication.Exit(1); }
        }
        private static int HP(EnemyHealth health) => (int)typeof(EnemyHealth).GetField("currentHP", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(health);
        private static void CountErrors(string message, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception) errors++; }
        private static void Require(bool value, string message) { if (!value) throw new Exception("RANGED_VERIFY_FAIL " + message); }
    }
}
