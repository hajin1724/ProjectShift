using System;using System.IO;using System.Linq;using System.Text;using UnityEngine;using UnityEditor;using UnityEditor.Animations;using UnityEditor.SceneManagement;using UnityEngine.EventSystems;using UnityEngine.InputSystem.UI;using ProjectShift.UI;
namespace ProjectShift.EditorTools {
public static class UIIntegrationSetup {
const string Scene="Assets/ProjectShift/Scenes/CastleDefense.unity", Menu="Assets/ProjectShift/UI/Scenes/MainMenu.unity", Output="Assets/ProjectShift/Prefabs/Reinforcement";
static void Set(UnityEngine.Object obj,string field,object value){ if(value is string text){var so=new SerializedObject(obj);so.FindProperty(field).stringValue=text;so.ApplyModifiedPropertiesWithoutUndo();}else RangedCombatSetup.Set(obj,field,value); }
public static void Run(){try{Build();File.WriteAllText("Logs/UIIntegration.result","PASS");}catch(Exception e){File.WriteAllText("Logs/UIIntegration.result",e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}}
public static void Build(){
Directory.CreateDirectory(Output+"/Source~");if(File.Exists(Output+"/Station.prefab"))throw new Exception("Already applied; not overwriting.");
if(!File.Exists(Output+"/Source~/CastleDefense.before.unity"))File.Copy(Scene,Output+"/Source~/CastleDefense.before.unity");if(!File.Exists(Output+"/Source~/MainMenu.before.unity"))File.Copy(Menu,Output+"/Source~/MainMenu.before.unity");AssetDatabase.Refresh();
var report=new StringBuilder();
foreach(string path in Directory.GetFiles("Assets/ProjectShift/UI/Prefabs","*.prefab")){
var p=AssetDatabase.LoadAssetAtPath<GameObject>(path);foreach(var c in p.GetComponentsInChildren<Component>(true)){if(c==null)throw new Exception("Missing Script "+path);var so=new SerializedObject(c);var prop=so.GetIterator();while(prop.NextVisible(true))if(prop.propertyType==SerializedPropertyType.ObjectReference&&prop.objectReferenceValue==null&&!prop.objectReferenceEntityIdValue.Equals(default(UnityEngine.EntityId)))throw new Exception("Missing reference "+path+" "+prop.propertyPath);}report.AppendLine("References OK "+path);}
EditorSceneManager.OpenScene(Menu);var menu=UnityEngine.Object.FindAnyObjectByType<MainMenuController>();if(menu==null)throw new Exception("No menu controller");Set(menu,"gameScenePath",Scene);EditorSceneManager.SaveScene(menu.gameObject.scene);
var scene=EditorSceneManager.OpenScene(Scene);var battle=UnityEngine.Object.FindAnyObjectByType<DefenseBattle>();var crystal=UnityEngine.Object.FindAnyObjectByType<DefenseCrystal>();Set(battle,"survivalMode",true);Set(battle,"survivalSeconds",480f);Set(battle,"externalHUD",true);
T Spawn<T>(string name)where T:Component=>((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ProjectShift/UI/Prefabs/"+name+".prefab"))).GetComponent<T>();
var hud=Spawn<BattleHUD>("BattleHUD");var aug=Spawn<AugmentPanel>("AugmentPanel");var result=Spawn<ProjectShift.UI.ResultPanel>("ResultPanel");var reinforcement=Spawn<ReinforcementUI>("ReinforcementUI");
if(UnityEngine.Object.FindAnyObjectByType<EventSystem>()==null)new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));
var bridge=new GameObject("Battle UI Binding").AddComponent<BattleUIBridge>();Set(bridge,"hud",hud);Set(bridge,"augment",aug);Set(bridge,"result",result);Set(bridge,"reinforcement",reinforcement);Set(bridge,"battle",battle);Set(bridge,"crystal",crystal);
const string fbx="Assets/ProjectShift/ReinforcementStation/ReinforcementStation_Animated.fbx";
var importer=(ModelImporter)AssetImporter.GetAtPath(fbx);importer.animationType=ModelImporterAnimationType.Generic;importer.importAnimation=true;importer.optimizeGameObjects=false;
var clips=importer.defaultClipAnimations;foreach(var c in clips){c.loopTime=false;report.AppendLine("Station clip "+c.name+" "+c.firstFrame+".."+c.lastFrame);}importer.clipAnimations=clips;importer.SaveAndReimport();
var stationRoot=new GameObject("ReinforcementStation");stationRoot.transform.position=new Vector3(-7.5f,0,2.5f);
var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));var scaleRoot=new GameObject("Building Scale").transform;scaleRoot.SetParent(stationRoot.transform,false);scaleRoot.localScale=Vector3.one*5;model.transform.SetParent(scaleRoot,false);model.transform.localScale=Vector3.one;
var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ProjectShift/ReinforcementStation/ReinforcementStation_BaseColor.png"));AssetDatabase.CreateAsset(material,Output+"/Station.mat");foreach(var r in model.GetComponentsInChildren<Renderer>())r.sharedMaterial=material;
var anim=model.GetComponent<Animator>();if(anim==null)anim=model.AddComponent<Animator>();var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(Output+"/Door.controller");if(controller==null)controller=AnimatorController.CreateAnimatorControllerAtPath(Output+"/Door.controller");var loaded=AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToArray();
foreach(string name in new[]{"Close","Open"}){var state=controller.layers[0].stateMachine.states.Select(s=>s.state).FirstOrDefault(s=>s.name==name);if(state==null)state=controller.layers[0].stateMachine.AddState(name);state.motion=loaded.First(c=>c.name.Contains("Door_"+name));if(name=="Close")controller.layers[0].stateMachine.defaultState=state;}
anim.runtimeAnimatorController=controller;anim.applyRootMotion=false;
var door=model.GetComponentsInChildren<Transform>().First(t=>t.name=="Door");var bounds=door.GetComponent<Renderer>().bounds;Vector3 outward=Vector3.ProjectOnPlane(bounds.center-stationRoot.transform.position,Vector3.up).normalized;
// 문 앞의 빈 구간을 남기고 건물의 뒤쪽/양쪽에만 간단한 벽 충돌을 둔다.
var building=model.GetComponentsInChildren<Transform>().First(t=>t.name=="BuildingModel").GetComponent<Renderer>().bounds;
foreach(var t in model.GetComponentsInChildren<Transform>())report.AppendLine("Station node "+t.name+" "+t.position);
Vector3 origin=stationRoot.transform.position;
var colliderObject=new GameObject("Building Collision");colliderObject.transform.SetParent(stationRoot.transform,false);colliderObject.layer=8;
var box=colliderObject.AddComponent<BoxCollider>();box.center=new Vector3(0,1.8f,-.3f);box.size=new Vector3(4.1f,3.6f,1.8f);
float doorLeft=bounds.min.x-origin.x-.04f, doorRight=bounds.max.x-origin.x+.04f;
foreach(var span in new[]{new Vector2(-2.05f,doorLeft),new Vector2(doorRight,2.05f)}){
var side=new GameObject("Front Wall Collision");side.transform.SetParent(stationRoot.transform,false);side.layer=8;var wall=side.AddComponent<BoxCollider>();wall.center=new Vector3((span.x+span.y)/2,1.8f,1.05f);wall.size=new Vector3(span.y-span.x,3.6f,.9f);}
// 원본 출입구 마커를 보존하고 게임용 생성점은 충돌 영역 밖에 둔다.
Transform Point(string name,Vector3 pos){var t=new GameObject(name).transform;t.SetParent(stationRoot.transform,false);t.position=pos;return t;}
var spawn=Point("Gameplay SpawnPoint",new Vector3(bounds.center.x,.3f,origin.z+.8f));var exit=Point("Gameplay ExitPoint",spawn.position+Vector3.forward*1.1f);var zone=Point("ReinforcementZone",new Vector3(-7.5f,0,7.5f));var trigger=zone.gameObject.AddComponent<SphereCollider>();trigger.radius=2.8f;trigger.isTrigger=true;
var station=stationRoot.AddComponent<ReinforcementStation>();Set(station,"spawnPoint",spawn);Set(station,"exitPoint",exit);Set(station,"zone",zone);Set(station,"doorAnimator",anim);Set(station,"battle",battle);Set(station,"zoneRadius",2.8f);Set(bridge,"station",station);
Physics.SyncTransforms();if(!SoldierClearance.Clear(spawn.position,exit.position,.15f,256))throw new Exception("Station exit blocked");
PrefabUtility.SaveAsPrefabAssetAndConnect(stationRoot,Output+"/Station.prefab",InteractionMode.AutomatedAction);
EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Menu,true),new EditorBuildSettingsScene(Scene,true)}.Concat(EditorBuildSettings.scenes.Where(s=>s.path!=Menu&&s.path!=Scene)).ToArray();AssetDatabase.SaveAssets();File.WriteAllText("Logs/UIIntegration.audit",report.ToString());
}}
}

