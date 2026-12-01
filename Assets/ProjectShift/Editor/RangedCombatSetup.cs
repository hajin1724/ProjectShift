using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ProjectShift.EditorTools
{
    public static class RangedCombatSetup
    {
        public const string Output = "Assets/ProjectShift/Prefabs/Archery/Combat";
        public const string Fbx = "Assets/ProjectShift/Art/GoblinArcher/Combat/GoblinArcher.fbx";
        private const string Equipment = "Assets/ProjectShift/Prefabs/Archery/";
        public static void FinishCollisionAndPreview()
        {
            var castle = EditorSceneManager.OpenScene("Assets/ProjectShift/Scenes/CastleDefense.unity", OpenSceneMode.Single);
            var crystal = castle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DefenseCrystal>()).Single();
            if (crystal.GetComponent<Collider>() == null)
            {
                crystal.gameObject.AddComponent<BoxCollider>();
                EditorSceneManager.MarkSceneDirty(castle); EditorSceneManager.SaveScene(castle);
            }
            RangedCombatVerification.RenderPreview();
        }

        public static void CorrectEquipmentAxes()
        {
            CorrectEquipmentAssets();
            RangedCombatVerification.RenderPreview();
        }

        private static void CorrectEquipmentAssets()
        {
            string modelPath = Output + "/CombatArrowModel.prefab";
            if (File.Exists(modelPath)) throw new InvalidOperationException("Arrow axis correction already applied.");
            var root = new GameObject("CombatArrowModel");
            var imported = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Equipment + "DisplayArrow.prefab"));
            imported.transform.SetParent(root.transform, false);
            Bounds bounds = GeometryBounds(imported);
            Vector3 axis = bounds.size.y >= bounds.size.x && bounds.size.y >= bounds.size.z ? Vector3.up :
                bounds.size.x >= bounds.size.z ? Vector3.right : Vector3.forward;
            imported.transform.localRotation = Quaternion.FromToRotation(axis, Vector3.forward) * imported.transform.localRotation;
            bounds = GeometryBounds(imported);
            imported.transform.localScale /= bounds.size.z;
            bounds = GeometryBounds(imported);
            imported.transform.localPosition -= new Vector3(bounds.center.x, bounds.center.y, bounds.min.z);
            var model = PrefabUtility.SaveAsPrefabAsset(root, modelPath); Object.DestroyImmediate(root);
            foreach (string name in new[] { "ArrowProjectile", "GoblinArcherVisual", "AlliedArcherEquipment" })
            {
                string path = Output + "/" + name + ".prefab";
                var contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Transform parent = name == "ArrowProjectile" ? contents.transform :
                        contents.GetComponentsInChildren<WeaponSocket>(true).Single(s => s.name == "ArrowSocket").transform;
                    foreach (Transform old in parent.Cast<Transform>().ToArray()) Object.DestroyImmediate(old.gameObject);
                    var replacement = (GameObject)PrefabUtility.InstantiatePrefab(model);
                    replacement.transform.SetParent(parent, false);
                    float size = name == "ArrowProjectile" ? 0.5f : name == "GoblinArcherVisual" ? 0.95f : 1.2f;
                    replacement.transform.localScale = Vector3.one * size;
                    if (name == "ArrowProjectile") replacement.transform.localPosition = Vector3.back * size;
                    else parent.GetComponent<WeaponSocket>().SetEquipment(model, replacement);
                    if (name == "GoblinArcherVisual")
                    {
                        var animator = contents.GetComponentInChildren<Animator>();
                        var shoot = animator.runtimeAnimatorController.animationClips.Single(c => c.name.EndsWith("Shoot"));
                        shoot.SampleAnimation(animator.gameObject, 20f / 30f);
                        var bow = contents.GetComponentsInChildren<WeaponSocket>().Single(s => s.name == "BowSocket").transform;
                        bow.rotation = Quaternion.Euler(0, 90, 0);
                        var muzzle = bow.Find("ArrowMuzzle");
                        muzzle.position = bow.position + Vector3.forward * 0.08f;
                        muzzle.rotation = Quaternion.identity;
                        animator.runtimeAnimatorController.animationClips.Single(c => c.name.EndsWith("Idle")).SampleAnimation(animator.gameObject, 0);
                    }
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("RANGED_EQUIPMENT_AXIS_PASS: arrow long axis +Z, tail at origin, bow plane YZ");
        }

        private static Bounds GeometryBounds(GameObject root)
        {
            var points = root.GetComponentsInChildren<MeshFilter>().SelectMany(f => f.sharedMesh.vertices.Select(f.transform.TransformPoint)).ToArray();
            var bounds = new Bounds(points[0], Vector3.zero); foreach (var point in points) bounds.Encapsulate(point); return bounds;
        }

        [MenuItem("Project SHIFT/Archery/Create ranged combat assets (once)")]
        public static void Build()
        {
            if (File.Exists(Output + "/GoblinArcherCombat.prefab")) throw new InvalidOperationException("Combat assets already exist; overwrite refused.");
            Directory.CreateDirectory(Output);
            Directory.CreateDirectory(Path.GetDirectoryName(Fbx));
            if (!File.Exists(Fbx)) File.Copy("Assets/ProjectShift/Art/GoblinArcher/Source~/AnimationSet/GoblinArcher_Idle_Walk_Shoot_v01.fbx", Fbx);
            AssetDatabase.Refresh();
            var importer = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true; importer.optimizeGameObjects = false;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            var settings = importer.defaultClipAnimations;
            if (settings.Length != 3) throw new Exception("Expected Idle, Walk and Shoot in source FBX.");
            foreach (var clip in settings)
            {
                string suffix = clip.name.Contains("Shoot") ? "Shoot" : clip.name.Contains("Idle") ? "Idle" : "Walk";
                clip.name = "GoblinArcher_" + suffix; clip.loopTime = suffix != "Shoot";
                clip.lockRootPositionXZ = clip.lockRootHeightY = clip.lockRootRotation = true;
                // ModelImporter의 event.time은 초가 아니라 클립 안의 정규화된 시각이다.
                clip.events = suffix == "Shoot" ? new[] { new AnimationEvent { functionName = "ReleaseRangedArrow", time = 26f / 44f } } : Array.Empty<AnimationEvent>();
                Debug.Log($"RANGED_CLIP {clip.name}: {clip.firstFrame}..{clip.lastFrame}");
            }
            importer.clipAnimations = settings; importer.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            var controller = AnimatorController.CreateAnimatorControllerAtPath(Output + "/GoblinArcherCombat.controller");
            var machine = controller.layers[0].stateMachine;
            foreach (string name in new[] { "Idle", "Walk", "Shoot" })
            {
                var state = machine.AddState(name); state.motion = clips.Single(c => c.name.EndsWith("_" + name));
                if (name == "Idle") machine.defaultState = state;
            }
            var projectileRoot = new GameObject("CombatArrowProjectile");
            var arrowModel = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Equipment + "DisplayArrow.prefab"));
            arrowModel.transform.SetParent(projectileRoot.transform, false);
            FitEquipment(arrowModel, 0.5f);
            projectileRoot.AddComponent<ArrowProjectile>();
            var projectile = PrefabUtility.SaveAsPrefabAsset(projectileRoot, Output + "/ArrowProjectile.prefab").GetComponent<ArrowProjectile>();
            Object.DestroyImmediate(projectileRoot);
            var friendly = ScriptableObject.CreateInstance<RangedWeaponData>();
            friendly.attackRange = 12f; friendly.detectionRange = 14f; friendly.damage = 12;
            AssetDatabase.CreateAsset(friendly, Output + "/AlliedShortbow.asset");
            var hostile = ScriptableObject.CreateInstance<RangedWeaponData>();
            AssetDatabase.CreateAsset(hostile, Output + "/GoblinShortbow.asset");

            var visualRoot = new GameObject("GoblinArcherGraphics");
            var alignment = new GameObject("ModelAlignment"); alignment.transform.SetParent(visualRoot.transform, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
            model.transform.SetParent(alignment.transform, false);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            model.AddComponent<RangedAnimationRelay>();
            var material = AssetDatabase.LoadAssetAtPath<Material>(Equipment + "Character_0.mat");
            foreach (var renderer in model.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = material;
            var idle = clips.Single(c => c.name.EndsWith("_Idle")); idle.SampleAnimation(model, 0f);
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            var points = skins.SelectMany(GoblinMeleeSetup.SkinWorldVertices).ToArray();
            float height = points.Max(v => v.y) - points.Min(v => v.y);
            alignment.transform.localScale = Vector3.one * (2f / height);
            alignment.transform.localPosition = Vector3.down * skins.SelectMany(GoblinMeleeSetup.SkinWorldVertices).Min(v => v.y);
            var left = model.GetComponentsInChildren<Transform>().Single(t => t.name == "LeftHand");
            var right = model.GetComponentsInChildren<Transform>().Single(t => t.name == "RightHand");
            // Shoot 조준 프레임에서 장착 축을 정하고 본 로컬 오프셋으로 저장한다.
            var shoot = clips.Single(c => c.name.EndsWith("_Shoot")); shoot.SampleAnimation(model, 20f / 30f);
            var bow = Socket(model, left, "BowSocket", "Shortbow", 1.15f);
            var arrow = Socket(model, right, "ArrowSocket", "DisplayArrow", 0.95f);
            var muzzle = new GameObject("ArrowMuzzle").transform; muzzle.SetParent(bow.transform, false);
            muzzle.localPosition = Vector3.forward * 0.08f;
            idle.SampleAnimation(model, 0f);
            var graphics = visualRoot.AddComponent<RangedVisual>();
            Set(graphics, "animator", animator); Set(graphics, "bowSocket", bow); Set(graphics, "arrowSocket", arrow);
            Set(graphics, "muzzle", muzzle); Set(graphics, "hasShoot", true);
            var visualPrefab = PrefabUtility.SaveAsPrefabAsset(visualRoot, Output + "/GoblinArcherVisual.prefab");
            Object.DestroyImmediate(visualRoot);

            // 아군은 전용 Shoot 모델을 아직 갖고 있지 않으므로 캡슐+장비로 알고리즘을 시험한다.
            var alliedRoot = new GameObject("AlliedArcherEquipment");
            var alliedBow = SimpleSocket(alliedRoot.transform, "BowSocket", "Shortbow", new Vector3(-0.48f, 0.15f, 0.25f), 1.6f);
            var alliedArrow = SimpleSocket(alliedRoot.transform, "ArrowSocket", "DisplayArrow", new Vector3(0.35f, 0.2f, 0.3f), 1.2f);
            var alliedVisual = alliedRoot.AddComponent<RangedVisual>();
            Set(alliedVisual, "bowSocket", alliedBow); Set(alliedVisual, "arrowSocket", alliedArrow); Set(alliedVisual, "muzzle", alliedBow.transform);
            var alliedPrefab = PrefabUtility.SaveAsPrefabAsset(alliedRoot, Output + "/AlliedArcherEquipment.prefab").GetComponent<RangedVisual>();
            Object.DestroyImmediate(alliedRoot);

            var enemyRoot = PrefabUtility.LoadPrefabContents("Assets/ProjectShift/Prefabs/CastleGoblin.prefab");
            GameObject enemyPrefab;
            try
            {
                enemyRoot.name = "GoblinArcherCombat";
                var melee = enemyRoot.GetComponent<GoblinMeleeVisual>(); if (melee != null) Object.DestroyImmediate(melee);
                foreach (Transform child in enemyRoot.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
                if (enemyRoot.GetComponent<Collider>() == null) enemyRoot.AddComponent<CapsuleCollider>();
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab, enemyRoot.transform);
                visual.transform.localPosition = Vector3.down;
                var attack = enemyRoot.AddComponent<RangedAttack>();
                Set(attack, "faction", 1); Set(attack, "weapon", hostile); Set(attack, "projectilePrefab", projectile);
                Set(attack, "sightObstacles", 1 << 8); Set(attack, "visual", visual.GetComponent<RangedVisual>());
                enemyPrefab = PrefabUtility.SaveAsPrefabAsset(enemyRoot, Output + "/GoblinArcherCombat.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(enemyRoot); }

            // 기존 근접 프리팹에는 피격 Collider가 없었다. AI 설정은 그대로 두고 단순 캡슐만 추가한다.
            foreach (string name in new[] { "Goblin", "CastleGoblin" })
            {
                string path = "Assets/ProjectShift/Prefabs/" + name + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try { if (root.GetComponent<Collider>() == null) { root.AddComponent<CapsuleCollider>(); PrefabUtility.SaveAsPrefabAsset(root, path); } }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            ApplyCastle(enemyPrefab, friendly, projectile, alliedPrefab);
            AssetDatabase.SaveAssets();
            CorrectEquipmentAssets();
            Debug.Log("RANGED_SETUP_PASS: copied FBX, three clips, sockets, projectile, 3 allied archers and 2 enemy archers.");
        }

        private static void ApplyCastle(GameObject prefab, RangedWeaponData data, ArrowProjectile arrow, RangedVisual visual)
        {
            const string path = "Assets/ProjectShift/Scenes/CastleDefense.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            bool wasDirty = scene.isDirty;
            var roots = scene.GetRootGameObjects();
            var squad = roots.SelectMany(r => r.GetComponentsInChildren<Squad>()).Single();
            var crystal = roots.SelectMany(r => r.GetComponentsInChildren<DefenseCrystal>()).Single();
            if (crystal.GetComponent<Collider>() == null) Undo.AddComponent<BoxCollider>(crystal.gameObject);
            Set(squad, "unitType", (int)SquadUnitType.Archer);
            Set(squad, "archerPrefab", AssetDatabase.LoadAssetAtPath<SquadMember>(FourSquadSetup.Folder + "/ArcherSoldier.prefab"));
            Set(squad, "rangedWeapon", data);
            Set(squad, "rangedProjectile", arrow); Set(squad, "rangedVisualPrefab", visual);
            foreach (var enemy in roots.SelectMany(r => r.GetComponentsInChildren<EnemyHealth>()))
                if (enemy.GetComponent<Collider>() == null) Undo.AddComponent<CapsuleCollider>(enemy.gameObject);
            for (int i = 0; i < 2; i++)
            {
                var goblin = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Undo.RegisterCreatedObjectUndo(goblin, "Add ranged goblin test unit");
                goblin.name = "Test Goblin Archer " + (i + 1);
                goblin.transform.position = new Vector3(i == 0 ? -1.5f : 1.5f, 0.48f, -23f);
                Set(goblin.GetComponent<EnemyController>(), "enemies", squad);
                Set(goblin.GetComponent<EnemyController>(), "crystal", crystal.transform);
                Set(goblin.GetComponent<RangedAttack>(), "crystal", crystal);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            // 사용자가 저장하지 않은 씬 변경은 자동으로 덮어 저장하지 않는다.
            if (!wasDirty) EditorSceneManager.SaveScene(scene);
            else Debug.LogWarning("CastleDefense already had unsaved changes. Ranged setup applied; save the scene after review.");
            if (opened && !wasDirty) EditorSceneManager.CloseScene(scene, true);
        }

        private static WeaponSocket Socket(GameObject model, Transform hand, string name, string equipment, float size)
        {
            Vector3 sum = Vector3.zero; float total = 0f;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int index = Array.IndexOf(skin.bones, hand); if (index < 0) continue;
                var points = GoblinMeleeSetup.SkinWorldVertices(skin); var weights = skin.sharedMesh.boneWeights;
                for (int i = 0; i < points.Length; i++)
                {
                    var w = weights[i]; float strength = (w.boneIndex0 == index ? w.weight0 : 0f) + (w.boneIndex1 == index ? w.weight1 : 0f) +
                        (w.boneIndex2 == index ? w.weight2 : 0f) + (w.boneIndex3 == index ? w.weight3 : 0f);
                    if (strength < 0.5f) continue; sum += points[i] * strength; total += strength;
                }
            }
            var socket = new GameObject(name).transform; socket.SetParent(hand, false);
            socket.position = total > 0f ? sum / total : hand.position;
            socket.rotation = Quaternion.identity;
            Vector3 s = socket.lossyScale; socket.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            return Equip(socket, equipment, size);
        }

        private static WeaponSocket SimpleSocket(Transform parent, string name, string equipment, Vector3 offset, float size)
        {
            var socket = new GameObject(name).transform; socket.SetParent(parent, false); socket.localPosition = offset;
            return Equip(socket, equipment, size);
        }
        private static WeaponSocket Equip(Transform socket, string equipment, float size)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Equipment + equipment + ".prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab); FitEquipment(instance, size);
            instance.transform.SetParent(socket, false);
            var component = socket.gameObject.AddComponent<WeaponSocket>(); component.SetEquipment(prefab, instance);
            return component;
        }
        private static void FitEquipment(GameObject root, float size)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds; foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            root.transform.localScale *= size / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        }

        public static void Set(Object obj, string name, object value)
        {
            var so = new SerializedObject(obj); var p = so.FindProperty(name);
            if (p == null) throw new Exception(obj.name + ": missing property " + name);
            if (value is int i) p.intValue = i;
            else if (value is bool b) p.boolValue = b;
            else if (value is float f) p.floatValue = f;
            else p.objectReferenceValue = (Object)value;
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(obj);
        }
    }
}
