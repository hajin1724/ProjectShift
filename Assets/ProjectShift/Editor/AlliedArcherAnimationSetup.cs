using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using Object = UnityEngine.Object;
namespace ProjectShift.EditorTools {
[InitializeOnLoad] public static class AlliedArcherAnimationSetup {
const string Folder="Assets/ProjectShift/Art/AlliedArcher/Walking";
const string Member="Assets/ProjectShift/Prefabs/Units/ArcherSoldier.prefab";
static AlliedArcherAnimationSetup(){EditorApplication.update+=Poll;}
static void Poll(){const string request="Logs/AlliedArcherAnimation.request";if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
File.Move(request,request+"."+DateTime.UtcNow.Ticks);try{Build();File.WriteAllText("Logs/AlliedArcherAnimation.result","PASS");}catch(Exception e){File.WriteAllText("Logs/AlliedArcherAnimation.result",e.ToString());Debug.LogException(e);}}
[MenuItem("Project SHIFT/Archery/Apply allied walking FBX")]
public static void Build(){
if(File.Exists(Folder+"/AlliedArcher.controller"))throw new Exception("Already created; overwrite refused.");
string source=Directory.GetFiles("Assets/ProjectShift/Art","*.fbx",SearchOption.AllDirectories).Single(p=>p.Contains("Blue_Archer_Rigged")&&!p.Contains("Source~"));
Directory.CreateDirectory(Folder);Directory.CreateDirectory(Folder+"/Source~");File.Copy(Member,Folder+"/Source~/ArcherSoldier.before.prefab",false);
File.Copy(source,Folder+"/BlueArcher.fbx",false);AssetDatabase.Refresh();string path=Folder+"/BlueArcher.fbx";
var importer=(ModelImporter)AssetImporter.GetAtPath(path);importer.animationType=ModelImporterAnimationType.Generic;importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;importer.importAnimation=true;importer.optimizeGameObjects=false;
var settings=importer.defaultClipAnimations;if(settings.Length!=1)throw new Exception("Unexpected source clips: "+settings.Length);
settings[0].name="AlliedArcher_Walk";settings[0].loopTime=true;settings[0].lockRootPositionXZ=true;settings[0].lockRootHeightY=true;settings[0].lockRootRotation=true;settings[0].events=Array.Empty<AnimationEvent>();importer.clipAnimations=settings;importer.SaveAndReimport();
var walk=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Single(c=>!c.name.StartsWith("__preview__"));
// Idle 원본이 없으므로 Walk 첫 포즈를 고정한 대체 클립. 새 Idle 동작을 제작한 것은 아니다.
var idle=new AnimationClip{name="AlliedArcher_Idle_Placeholder",frameRate=30};
foreach(var binding in AnimationUtility.GetCurveBindings(walk)){var curve=AnimationUtility.GetEditorCurve(walk,binding);float value=curve.Evaluate(0);AnimationUtility.SetEditorCurve(idle,binding,AnimationCurve.Constant(0,2,value));}
var clipSettings=AnimationUtility.GetAnimationClipSettings(idle);clipSettings.loopTime=true;AnimationUtility.SetAnimationClipSettings(idle,clipSettings);AssetDatabase.CreateAsset(idle,Folder+"/IdlePlaceholder.anim");
var controller=AnimatorController.CreateAnimatorControllerAtPath(Folder+"/AlliedArcher.controller");var machine=controller.layers[0].stateMachine;var state=machine.AddState("Idle");state.motion=idle;machine.defaultState=state;machine.AddState("Walk").motion=walk;
var root=PrefabUtility.LoadPrefabContents(Member);try{
var graphics=root.GetComponentInChildren<RangedVisual>(true);if(graphics==null)throw new Exception("Missing existing equipment");
var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));model.transform.SetParent(graphics.transform,false);
var animator=model.GetComponent<Animator>();if(animator==null)animator=model.AddComponent<Animator>();animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>();if(skins.Length==0)throw new Exception("No skinned mesh");
var points=skins.SelectMany(GoblinMeleeSetup.SkinWorldVertices).ToArray();float h=points.Max(v=>v.y)-points.Min(v=>v.y);model.transform.localScale=Vector3.one*(2f/h);points=skins.SelectMany(GoblinMeleeSetup.SkinWorldVertices).ToArray();model.transform.localPosition+=Vector3.down*(points.Min(v=>v.y)+1f);
var shader=Shader.Find("Universal Render Pipeline/Lit");var material=new Material(shader);
string texture=Directory.GetFiles(Path.GetDirectoryName(source),"*.png").First(p=>!p.Contains("_normal")&&!p.Contains("_metallic")&&!p.Contains("_roughness"));material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(texture.Replace('\\','/')));AssetDatabase.CreateAsset(material,Folder+"/BlueArcher.mat");foreach(var skin in skins)skin.sharedMaterial=material;
var bones=model.GetComponentsInChildren<Transform>();var left=bones.Single(t=>t.name=="LeftHand");var right=bones.Single(t=>t.name=="RightHand");
foreach(var socket in graphics.GetComponentsInChildren<WeaponSocket>(true)){
Transform hand=socket.name=="BowSocket"?left:right;socket.transform.SetParent(hand,true);socket.transform.position=hand.position; // 기존 장비 크기와 축은 유지하며 손 본을 따라간다.
}
RangedCombatSetup.Set(graphics,"animator",animator);RangedCombatSetup.Set(graphics,"hasShoot",false);
root.GetComponent<Renderer>().enabled=false;
PrefabUtility.SaveAsPrefabAsset(root,Member);
File.WriteAllText("Logs/AlliedArcherAnimation.audit",$"Rig: Generic, bones={bones.Length}; clip={walk.name}, seconds={walk.length}, curves={AnimationUtility.GetCurveBindings(walk).Length}; hands={left.name}/{right.name}; Idle=static placeholder; Shoot=missing; original timer retained.");
}finally{PrefabUtility.UnloadPrefabContents(root);}AssetDatabase.SaveAssets();Debug.Log("ALLIED_ARCHER_ANIMATION_PASS");
}
}}
