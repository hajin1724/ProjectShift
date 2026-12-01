using System; using System.IO; using System.Linq; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine.SceneManagement;
namespace ProjectShift.EditorTools {
[InitializeOnLoad] public static class AlliedArcherAnimationVerification {
static AlliedArcherAnimationVerification(){EditorApplication.update+=Poll;}
static void Poll(){const string r="Logs/AlliedArcherVerify.request";if(!File.Exists(r)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;File.Move(r,r+"."+DateTime.UtcNow.Ticks);Run();}
public static void Run(){var scene=EditorSceneManager.NewPreviewScene();GameObject root=null;try{
root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ProjectShift/Prefabs/Units/ArcherSoldier.prefab"));SceneManager.MoveGameObjectToScene(root,scene);root.transform.position=Vector3.zero;
var a=root.GetComponentInChildren<Animator>();var walk=a.runtimeAnimatorController.animationClips.Single(c=>c.name.Contains("Walk"));var idle=a.runtimeAnimatorController.animationClips.Single(c=>c.name.Contains("Idle"));
var bones=a.GetComponentsInChildren<Transform>();var arm=bones.Single(t=>t.name=="LeftArm");walk.SampleAnimation(a.gameObject,0);var rotation=arm.localRotation;walk.SampleAnimation(a.gameObject,.5f);float angle=Quaternion.Angle(rotation,arm.localRotation);if(angle<1)throw new Exception("Walk arm motion missing");
var sockets=root.GetComponentsInChildren<WeaponSocket>(true);if(sockets.Length!=2||sockets.Single(s=>s.name=="BowSocket").transform.parent.name!="LeftHand"||sockets.Single(s=>s.name=="ArrowSocket").transform.parent.name!="RightHand")throw new Exception("Socket link");
if(a.applyRootMotion)throw new Exception("Root motion");idle.SampleAnimation(a.gameObject,0);
var cam=new GameObject("PreviewCamera").AddComponent<Camera>();SceneManager.MoveGameObjectToScene(cam.gameObject,scene);cam.orthographic=true;cam.orthographicSize=1.7f;cam.transform.position=new Vector3(3,1.8f,4);cam.transform.LookAt(Vector3.zero);cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.gray;cam.scene=scene;
var light=new GameObject("PreviewLight").AddComponent<Light>();SceneManager.MoveGameObjectToScene(light.gameObject,scene);light.type=LightType.Directional;light.intensity=2;light.transform.rotation=Quaternion.Euler(30,-30,0);
var rt=new RenderTexture(700,700,24);var old=RenderTexture.active;cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;var tex=new Texture2D(700,700);tex.ReadPixels(new Rect(0,0,700,700),0,0);tex.Apply();File.WriteAllBytes("Logs/AlliedArcherPreview.png",tex.EncodeToPNG());RenderTexture.active=old;cam.targetTexture=null;UnityEngine.Object.DestroyImmediate(tex);rt.Release();UnityEngine.Object.DestroyImmediate(rt);
File.WriteAllText("Logs/AlliedArcherVerify.result","PASS: Walk left arm delta="+angle+" degrees; two hand sockets; root motion off; Idle placeholder. Edit-mode sampling only.");
}catch(Exception e){File.WriteAllText("Logs/AlliedArcherVerify.result",e.ToString());}finally{EditorSceneManager.ClosePreviewScene(scene);}}
}}
