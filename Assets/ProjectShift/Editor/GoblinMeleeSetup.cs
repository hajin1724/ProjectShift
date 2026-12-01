using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectShift.EditorTools
{
    public static class GoblinMeleeSetup
    {
        private const string Folder = "Assets/ProjectShift/Art/GoblinMelee/Animated";
        private const string Fbx = Folder + "/GoblinMelee.fbx";
        private const string VisualPath = "Assets/ProjectShift/Prefabs/GoblinMeleeVisual.prefab";

        [MenuItem("Project SHIFT/Melee/Apply animated goblin (once)")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(VisualPath) != null)
                throw new InvalidOperationException("Animated goblin already exists; automatic overwrite refused.");
            AssetDatabase.Refresh();
            var importer = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.optimizeGameObjects = false; // RightHand를 소켓에서 접근할 수 있도록 보존.
            var settings = importer.defaultClipAnimations;
            if (settings.Length != 3) throw new Exception("Expected exactly three melee clips.");
            foreach (var clip in settings)
            {
                string suffix = clip.name.Contains("Idle") ? "Idle" : clip.name.Contains("Walk") ? "Walk" : "Attack";
                clip.name = "GoblinMelee_" + suffix;
                clip.loopTime = suffix != "Attack";
                clip.lockRootPositionXZ = clip.lockRootHeightY = clip.lockRootRotation = true;
                clip.events = Array.Empty<AnimationEvent>();
                Debug.Log($"MELEE_IMPORT {clip.name}: {clip.firstFrame}..{clip.lastFrame}");
            }
            importer.clipAnimations = settings;
            importer.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            AnimationClip Clip(string n) => clips.Single(c => c.name == "GoblinMelee_" + n);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(Folder + "/GoblinMelee.controller");
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter(new AnimatorControllerParameter { name = "WalkSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter(new AnimatorControllerParameter { name = "AttackSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            var machine = controller.layers[0].stateMachine;
            var idle = machine.AddState("Idle"); idle.motion = Clip("Idle");
            var walk = machine.AddState("Walk"); walk.motion = Clip("Walk");
            var attack = machine.AddState("Attack"); attack.motion = Clip("Attack");
            machine.defaultState = idle;
            walk.speedParameter = "WalkSpeed"; walk.speedParameterActive = true;
            attack.speedParameter = "AttackSpeed"; attack.speedParameterActive = true;
            Transition(idle, walk, "IsMoving", AnimatorConditionMode.If, false);
            Transition(walk, idle, "IsMoving", AnimatorConditionMode.IfNot, false);
            Transition(idle, attack, "Attack", AnimatorConditionMode.If, false);
            Transition(walk, attack, "Attack", AnimatorConditionMode.If, false);
            Transition(attack, idle, "IsMoving", AnimatorConditionMode.IfNot, true);
            Transition(attack, walk, "IsMoving", AnimatorConditionMode.If, true);

            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/ProjectShift/Art/GoblinMelee/Goblin_Image_0.jpg"));
            material.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(material, Folder + "/GoblinMelee.mat");
            var graphics = new GameObject("GoblinGraphics");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
            model.transform.SetParent(graphics.transform, false);
            // 별도 소켓을 삽입할 수 있도록 이 인스턴스만 해제. 원본 FBX는 변경하지 않는다.
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = material;
            var hand = model.GetComponentsInChildren<Transform>(true).Single(t => t.name == "RightHand");
            var sword = model.GetComponentsInChildren<MeshRenderer>(true).Single(t => t.name.Contains("Sword"));
            var socket = new GameObject("SwordSocket"); socket.transform.SetParent(hand, false);
            sword.transform.SetParent(socket.transform, true); // 검의 기존 파지 오프셋 유지.
            FitModel(graphics);
            var visualPrefab = PrefabUtility.SaveAsPrefabAsset(graphics, VisualPath);
            UnityEngine.Object.DestroyImmediate(graphics);

            foreach (string name in new[] { "Goblin", "CastleGoblin" })
            {
                string path = "Assets/ProjectShift/Prefabs/" + name + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try { Attach(root, visualPrefab, Clip("Attack").length); PrefabUtility.SaveAsPrefabAsset(root, path); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            foreach (string name in new[] { "BattleTest", "CastleDefense" })
            {
                string path = "Assets/ProjectShift/Scenes/" + name + ".unity";
                if (!File.Exists(path)) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var ai in scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<EnemyController>(true)))
                    if (ai.GetComponent<GoblinMeleeVisual>() == null) Attach(ai.gameObject, visualPrefab, Clip("Attack").length);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("MELEE_SETUP_PASS");
        }

        private static void Attach(GameObject root, GameObject visual, float seconds)
        {
            if (root.GetComponent<GoblinMeleeVisual>() != null) return;
            var graphics = (GameObject)PrefabUtility.InstantiatePrefab(visual, root.transform);
            graphics.transform.localPosition = new Vector3(0f, -1f, 0f);
            graphics.transform.localRotation = Quaternion.identity;
            var capsule = root.GetComponent<Renderer>();
            if (capsule != null) capsule.enabled = false;
            root.AddComponent<GoblinMeleeVisual>().Configure(graphics.GetComponentInChildren<Animator>(), graphics.transform, seconds);
        }

        public static void CorrectGroundAlignment()
        {
            var root = PrefabUtility.LoadPrefabContents(VisualPath);
            try { FitModel(root); PrefabUtility.SaveAsPrefabAsset(root, VisualPath); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            GoblinMeleeVerification.ValidateAssets();
        }

        private static void FitModel(GameObject graphics)
        {
            var animator = graphics.GetComponentInChildren<Animator>();
            var alignment = graphics.transform.Find("ModelAlignment");
            if (alignment == null)
            {
                alignment = new GameObject("ModelAlignment").transform;
                alignment.SetParent(graphics.transform, false);
                animator.transform.SetParent(alignment, false);
            }
            alignment.localPosition = Vector3.zero;
            alignment.localRotation = Quaternion.identity;
            alignment.localScale = Vector3.one;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx).transform;
            animator.transform.localPosition = source.localPosition;
            animator.transform.localRotation = source.localRotation;
            animator.transform.localScale = source.localScale;
            var idle = animator.runtimeAnimatorController.animationClips.Single(c => c.name.Contains("Idle"));
            idle.SampleAnimation(animator.gameObject, 0f);
            var body = animator.GetComponentInChildren<SkinnedMeshRenderer>();
                var points = SkinWorldVertices(body).Select(v => graphics.transform.InverseTransformPoint(v)).ToArray();
                float min = points.Min(v => v.y), max = points.Max(v => v.y);
                float factor = 2f / (max - min);
                alignment.localScale *= factor;
                // Prefab 편집 씬의 스키닝 캐시 대신 현재 본 행렬과 bind pose로 발 위치를 계산한다.
                min = SkinWorldVertices(body).Min(v => graphics.transform.InverseTransformPoint(v).y);
                alignment.localPosition -= Vector3.up * min;
                Debug.Log($"MELEE_FIT factor={factor} originalHeight={max-min} alignment={alignment.localPosition}");
        }

        public static Vector3[] SkinWorldVertices(SkinnedMeshRenderer body)
        {
            var mesh = body.sharedMesh;
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var poses = mesh.bindposes;
            var matrices = body.bones.Select((bone, i) => bone.localToWorldMatrix * poses[i]).ToArray();
            for (int i = 0; i < vertices.Length; i++)
            {
                var w = weights[i]; var v = vertices[i];
                vertices[i] = matrices[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0
                    + matrices[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                    + matrices[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2
                    + matrices[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
            }
            return vertices;
        }

        private static void Transition(AnimatorState from, AnimatorState to, string parameter, AnimatorConditionMode mode, bool exit)
        {
            var t = from.AddTransition(to); t.hasExitTime = exit; t.exitTime = 1f;
            t.hasFixedDuration = true; t.duration = 0.06f;
            t.interruptionSource = TransitionInterruptionSource.None;
            t.AddCondition(mode, 0f, parameter);
        }
    }
}
