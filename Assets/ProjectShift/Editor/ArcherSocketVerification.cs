using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectShift.EditorTools
{
    // 메뉴에서 명시적으로 실행하는 검증. 실제 전투 씬이나 에셋은 저장하지 않는다.
    [InitializeOnLoad]
    public static class ArcherSocketVerification
    {
        private static int phase;
        private static double next;
        private static ArcherSocketTestPanel panel;
        private static Vector3 start;
        static ArcherSocketVerification()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("ArcherSocketVerify", false)) return;
                SessionState.SetBool("ArcherSocketVerify", false);
                phase = 0; next = EditorApplication.timeSinceStartup + 0.5;
                EditorApplication.update += Tick;
            };
        }

        [MenuItem("Project SHIFT/Archery/Verify socket test scene")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/ProjectShift/Scenes/ArcherSocketTest.unity");
            var shooter = UnityEngine.Object.FindAnyObjectByType<SocketBowShooter>();
            var animator = shooter.GetComponentInChildren<Animator>();
            var sockets = shooter.GetComponentsInChildren<WeaponSocket>();
            Check(sockets.Single(s => s.name == "BowSocket").transform.parent.name == "LeftHand", "BowSocket parent LeftHand");
            Check(sockets.Single(s => s.name == "ArrowSocket").transform.parent.name == "RightHand", "ArrowSocket parent RightHand");
            Check(!animator.applyRootMotion && animator.avatar != null && animator.avatar.isValid, "valid Generic Avatar, root motion off");
            var walk = animator.runtimeAnimatorController.animationClips.First(c => c.length > 0.1f);
            var hand = sockets.Single(s => s.name == "BowSocket").transform.parent;
            var socket = sockets.Single(s => s.name == "BowSocket").transform;
            Vector3 local = socket.localPosition;
            AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(animator.gameObject, walk, 0f); AnimationMode.EndSampling();
            Vector3 first = hand.position;
            AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(animator.gameObject, walk, walk.length * 0.5f); AnimationMode.EndSampling();
            Check((hand.position - first).magnitude > 0.005f, "Walking clip animates hand on target skeleton");
            Check((socket.localPosition - local).sqrMagnitude < 0.000001f, "socket local offset survives Walk sampling");
            AnimationMode.StopAnimationMode();
            RenderPreview();
            SessionState.SetBool("ArcherSocketVerify", true);
            EditorApplication.EnterPlaymode();
        }

        private static void RenderPreview()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var camera = Camera.main;
            var rt = new RenderTexture(1000, 800, 24);
            var image = new Texture2D(1000, 800, TextureFormat.RGB24, false);
            camera.targetTexture = rt; camera.Render();
            RenderTexture.active = rt; image.ReadPixels(new Rect(0, 0, 1000, 800), 0, 0); image.Apply();
            File.WriteAllBytes("Library/ArcherSocketPreview.png", image.EncodeToPNG());
            camera.targetTexture = null; RenderTexture.active = null;
            rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(image);
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < next) return;
            try
            {
                if (phase == 0)
                {
                    panel = UnityEngine.Object.FindAnyObjectByType<ArcherSocketTestPanel>();
                    start = panel.shooter.transform.position;
                    Check(panel.shooter.DebugLaunchVisualArrow(panel.target), "stationary debug projectile launches");
                    panel.shooter.ReleaseArrow(); panel.shooter.ReleaseArrow();
                    Check(panel.shooter.ReleasedArrowCount == 1, "duplicate release calls produce only one arrow");
                    Check(!panel.shooter.DebugLaunchVisualArrow(panel.target), "reload blocks immediate next arrow");
                    Check(!panel.shooter.GetComponentsInChildren<WeaponSocket>().Single(s => s.name == "ArrowSocket").EquippedInstance.activeSelf,
                        "display arrow hidden on release");
                }
                else if (phase == 1)
                {
                    Check(panel.shooter.GetComponentsInChildren<WeaponSocket>().Single(s => s.name == "ArrowSocket").EquippedInstance.activeSelf,
                        "display arrow restored after reload");
                    Check(UnityEngine.Object.FindObjectsByType<SocketArrowProjectile>(FindObjectsSortMode.None).Length == 0,
                        "visual projectile completes and is removed");
                    panel.shooter.transform.position += Vector3.right * 0.2f;
                    Check(!panel.shooter.DebugLaunchVisualArrow(panel.target), "new movement immediately blocks attack");
                }
                else if (phase == 2)
                {
                    panel.target.gameObject.SetActive(false);
                    Check(!panel.shooter.DebugLaunchVisualArrow(panel.target), "inactive target rejected");
                    panel.target.gameObject.SetActive(true);
                    Check(!panel.shooter.TryShoot(panel.target), "missing Shoot clip safely blocks real attack");
                    Check(panel.shooter.DebugLaunchVisualArrow(panel.target), "next stationary shot after reload");
                    Check(panel.shooter.ReleasedArrowCount == 2, "two accepted shots produce two arrows");
                    Debug.Log("ARCHER_SOCKET_PLAY_PASS (Shoot clip not supplied; visual projectile tests only)");
                    EditorApplication.update -= Tick;
                    EditorApplication.Exit(0); return;
                }
                phase++; next = EditorApplication.timeSinceStartup + 1.4;
            }
            catch (Exception e)
            {
                Debug.LogException(e); EditorApplication.update -= Tick; EditorApplication.Exit(2);
            }
        }

        private static void Check(bool passed, string message)
        {
            if (!passed) throw new Exception("ARCHER_CHECK_FAILED " + message);
            Debug.Log("ARCHER_CHECK " + message);
        }
    }
}
