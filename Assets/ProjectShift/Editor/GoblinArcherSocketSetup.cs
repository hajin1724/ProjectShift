using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectShift.EditorTools
{
    public static class GoblinArcherSocketSetup
    {
        private const string AssetsRoot = "Assets/ProjectShift/Art/GoblinArcher/SocketAssets";
        private const string Output = "Assets/ProjectShift/Prefabs/Archery";
        private const string ScenePath = "Assets/ProjectShift/Scenes/ArcherSocketTest.unity";

        [MenuItem("Project SHIFT/Archery/Create socket test assets (once)")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Output + "/GoblinArcherSocket.prefab") != null)
                throw new InvalidOperationException("Socket assets already exist. Existing edits will not be overwritten.");
            Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();
            string characterPath = AssetsRoot + "/Character/GoblinArcher.fbx";
            string bowPath = FindFbx("Bow"), arrowPath = FindFbx("Arrow"), walkingPath = FindFbx("Walking");
            ImportRig(characterPath, false);
            ImportRig(walkingPath, true);
            var characterAsset = AssetDatabase.LoadAssetAtPath<GameObject>(characterPath);
            var rigClips = Clips(characterPath);
            var walkClips = Clips(walkingPath);
            Debug.Log("ARCHER_CLIPS rig=" + string.Join(",", rigClips.Select(c => c.name + ":" + c.length)) +
                      " walk=" + string.Join(",", walkClips.Select(c => c.name + ":" + c.length)));

            var controller = AnimatorController.CreateAnimatorControllerAtPath(Output + "/GoblinArcher.controller");
            var machine = controller.layers[0].stateMachine;
            var idle = machine.AddState("Idle");
            idle.motion = rigClips.FirstOrDefault(); // 제공된 짧은 bind-pose 클립. 실제 Idle 대체 필요.
            machine.defaultState = idle;
            var walk = machine.AddState("Walk"); walk.motion = walkClips.FirstOrDefault();
            machine.AddState("Shoot"); // 없는 Shoot을 임의로 만들어 정상 동작처럼 표시하지 않는다.

            var bow = CreateEquipment(bowPath, "Shortbow", new Vector3(0.26f, 0f, 0f), Vector3.zero, 0.8f);
            var arrow = CreateEquipment(arrowPath, "DisplayArrow", new Vector3(0f, 0f, 0.476f), new Vector3(90f, 0f, 0f), 0.5f);
            var projectileObject = new GameObject("ArrowProjectile");
            var projectileVisual = (GameObject)PrefabUtility.InstantiatePrefab(arrow);
            projectileVisual.transform.SetParent(projectileObject.transform, false);
            projectileVisual.transform.localScale = Vector3.one * 0.4f;
            projectileObject.AddComponent<SocketArrowProjectile>();
            var projectile = PrefabUtility.SaveAsPrefabAsset(projectileObject, Output + "/ArrowProjectile.prefab").GetComponent<SocketArrowProjectile>();
            UnityEngine.Object.DestroyImmediate(projectileObject);

            var root = new GameObject("GoblinArcherSocket");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(characterAsset);
            model.name = "Graphics"; model.transform.SetParent(root.transform, false);
            var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            ApplyMaterials(model, characterPath, "Character");
            var left = FindBone(model, "LeftHand"); var right = FindBone(model, "RightHand");
            var bowSocket = MakeSocket(model, left, "BowSocket", bow, false);
            var arrowSocket = MakeSocket(model, right, "ArrowSocket", arrow, true);
            var quiverSocket = new GameObject("QuiverSocket");
            quiverSocket.transform.SetParent(FindBone(model, "Spine"), false);
            var shooter = root.AddComponent<SocketBowShooter>();
            shooter.Configure(animator, root.transform, arrowSocket, projectile);
            var serialized = new SerializedObject(shooter);
            serialized.FindProperty("walkClipReady").boolValue = walk.motion != null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            root.transform.localScale = Vector3.one * 0.4f; // 원본 2.5m → 게임용 약 1m. 원본 메시 불변.
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Output + "/GoblinArcherSocket.prefab");
            Debug.Log($"ARCHER_SOCKET left={left.name} right={right.name} avatar={animator.avatar?.isValid} human={animator.isHuman}" +
                      $" bowLocal={bowSocket.transform.localPosition} arrowLocal={arrowSocket.transform.localPosition}");
            UnityEngine.Object.DestroyImmediate(root);
            BuildScene(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("ARCHER_SETUP_PASS");
        }

        private static string FindFbx(string folder) => Directory.GetFiles(AssetsRoot + "/" + folder, "*.fbx").Single().Replace('\\', '/');
        private static AnimationClip[] Clips(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToArray();

        private static void ImportRig(string path, bool loop)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            // 동일 Meshy 스켈레톤의 로컬 본 애니메이션을 보존한다. 새 Humanoid 리타게팅은 하지 않는다.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.loopTime = loop; clip.lockRootPositionXZ = true;
                clip.lockRootHeightY = true; clip.lockRootRotation = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        private static GameObject CreateEquipment(string path, string name, Vector3 position, Vector3 rotation, float scale)
        {
            var root = new GameObject(name);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            visual.name = "Model"; visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = position; visual.transform.localRotation = Quaternion.Euler(rotation);
            visual.transform.localScale = Vector3.one * scale;
            ApplyMaterials(visual, path, name);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Output + "/" + name + ".prefab");
            UnityEngine.Object.DestroyImmediate(root); return prefab;
        }

        private static Transform FindBone(GameObject rig, string name) => rig.GetComponentsInChildren<Transform>(true)
            .First(t => t.name == name);

        private static WeaponSocket MakeSocket(GameObject model, Transform hand, string name, GameObject equipment, bool arrow)
        {
            var socket = new GameObject(name); socket.transform.SetParent(hand, false);
            // Hand 가중치를 가진 정점의 중심을 파지의 초기 위치로 사용한다. 최종 파지는 Shoot 클립으로 확인해야 한다.
            Vector3 sum = Vector3.zero; float total = 0f;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int index = Array.IndexOf(skin.bones, hand); if (index < 0) continue;
                var weights = skin.sharedMesh.boneWeights; var vertices = skin.sharedMesh.vertices;
                for (int i = 0; i < weights.Length; i++)
                {
                    var w = weights[i];
                    float strength = (w.boneIndex0 == index ? w.weight0 : 0f) + (w.boneIndex1 == index ? w.weight1 : 0f) +
                                     (w.boneIndex2 == index ? w.weight2 : 0f) + (w.boneIndex3 == index ? w.weight3 : 0f);
                    if (strength < 0.5f) continue;
                    sum += skin.transform.TransformPoint(vertices[i]) * strength; total += strength;
                }
            }
            socket.transform.position = total > 0f ? sum / total : hand.position;
            socket.transform.rotation = Quaternion.identity;
            Vector3 s = hand.lossyScale;
            socket.transform.localScale = new Vector3(1f / Mathf.Abs(s.x), 1f / Mathf.Abs(s.y), 1f / Mathf.Abs(s.z));
            var component = socket.AddComponent<WeaponSocket>();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(equipment);
            instance.transform.SetParent(socket.transform, false);
            component.SetEquipment(equipment, instance);
            return component;
        }

        private static void ApplyMaterials(GameObject model, string fbx, string label)
        {
            string textureFolder = Path.GetDirectoryName(fbx).Replace('\\', '/') + "/Textures";
            Directory.CreateDirectory(textureFolder);
            ((ModelImporter)AssetImporter.GetAtPath(fbx)).ExtractTextures(textureFolder);
            AssetDatabase.Refresh();
            int counter = 0;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                var replacements = renderer.sharedMaterials.Select(source =>
                {
                    var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    material.name = label + "_" + counter++;
                    Texture color = source != null ? source.mainTexture : null;
                    if (color == null)
                    {
                        string file = Directory.GetFiles(Path.GetDirectoryName(fbx), "*.png", SearchOption.AllDirectories)
                            .FirstOrDefault(p => !p.Contains("_normal") && !p.Contains("_roughness") && !p.Contains("_metallic"));
                        if (file != null) color = AssetDatabase.LoadAssetAtPath<Texture2D>(file.Replace('\\', '/'));
                    }
                    material.SetTexture("_BaseMap", color); material.SetFloat("_Smoothness", 0.15f);
                    AssetDatabase.CreateAsset(material, Output + "/" + material.name + ".mat");
                    return material;
                }).ToArray();
                renderer.sharedMaterials = replacements;
            }
        }

        private static void BuildScene(GameObject prefab)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var unit = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "Test Ground";
            ground.transform.localScale = Vector3.one * 0.5f;
            var target = GameObject.CreatePrimitive(PrimitiveType.Sphere); target.name = "Visual Arrow Target";
            target.transform.position = new Vector3(0f, 0.65f, 2.5f); target.transform.localScale = Vector3.one * 0.2f;
            var panel = new GameObject("Socket Test Panel").AddComponent<ArcherSocketTestPanel>();
            panel.shooter = unit.GetComponent<SocketBowShooter>(); panel.target = target.transform;
            var light = new GameObject("Directional Light").AddComponent<Light>(); light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            var camera = new GameObject("Main Camera").AddComponent<Camera>(); camera.tag = "MainCamera";
            camera.transform.position = new Vector3(2.6f, 2.2f, -4f); camera.transform.LookAt(new Vector3(0f, 0.6f, 0.6f));
            camera.orthographic = true; camera.orthographicSize = 1.8f;
            camera.backgroundColor = new Color(0.12f, 0.17f, 0.21f); camera.clearFlags = CameraClearFlags.SolidColor;
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), ScenePath);
        }
    }
}
