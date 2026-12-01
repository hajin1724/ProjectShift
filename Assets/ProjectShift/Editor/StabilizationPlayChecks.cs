using System;using System.IO;using System.Linq;using System.Reflection;using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;
namespace ProjectShift.EditorTools {
[InitializeOnLoad] public static class StabilizationPlayChecks {
const string Flag="Shift.StabilizationPlay";static int stage;static float since;static Squad[] squads;static RangedAttack bow;static GameObject target;static Vector3 original;static int shots;static double deadline;static EnemyController[] routeEnemies;static double nextProgress;
static StabilizationPlayChecks(){EditorApplication.update+=Tick;}
static void Need(bool value,string message){if(!value)throw new Exception(message);}
static void Set(object obj,string name,object value)=>obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(obj,value);
static void End(string text){File.WriteAllText("Logs/StabilizationPlay.result",text);SessionState.SetBool(Flag,false);EditorApplication.isPlaying=false;}
static void Tick(){const string request="Logs/StabilizationPlay.request";
if(File.Exists(request)&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating){
File.Move(request,request+"."+DateTime.UtcNow.Ticks);for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)if(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty){File.WriteAllText("Logs/StabilizationPlay.result","Blocked: unsaved scene");return;}
stage=0;deadline=0;EditorSceneManager.OpenScene("Assets/ProjectShift/Scenes/CastleDefense.unity");SessionState.SetBool(Flag,true);EditorApplication.isPlaying=true;return;}
if(!SessionState.GetBool(Flag,false)||!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
try{
if(deadline==0){deadline=EditorApplication.timeSinceStartup+180;Application.runInBackground=true;Time.timeScale=1;EditorApplication.isPaused=false;}
if(EditorApplication.timeSinceStartup>nextProgress){nextProgress=EditorApplication.timeSinceStartup+1;File.WriteAllText("Logs/StabilizationPlay.progress",$"stage={stage} time={Time.time} since={since} scale={Time.timeScale} paused={EditorApplication.isPaused}");}if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Test timeout stage="+stage);
if(stage==0){squads=UnityEngine.Object.FindObjectsByType<Squad>().OrderBy(s=>s.name).ToArray();if(squads.Length!=4||squads.Any(s=>s.Living.Count==0))return;
foreach(var enemy in EnemyHealth.Active.ToArray())enemy.gameObject.SetActive(false);
foreach(var wave in UnityEngine.Object.FindObjectsByType<DefenseWaves>())wave.enabled=false;
Set(UnityEngine.Object.FindAnyObjectByType<DefenseCrystal>(),"chargePerSecond",0f);
Need(!squads[0].TryMoveTo(squads[1].Center),"Occupied destination accepted");
var grid=UnityEngine.Object.FindAnyObjectByType<BattlefieldGrid>();original=squads[0].Center;var reserved=original+Vector3.left*5;
Need(squads[0].TryMoveTo(reserved),"Open move rejected: "+squads[0].LastMoveFailure);grid.TryGetTile(reserved,out var tile);Need(!grid.IsAvailable(tile,squads[1]),"Missing reservation");
Need(squads[0].TryMoveTo(original),"Cancel/reassign failed");Need(grid.IsAvailable(tile,squads[1]),"Stale reservation");
foreach(var a in UnityEngine.Object.FindObjectsByType<SoldierAttack>())a.enabled=false;
foreach(var a in UnityEngine.Object.FindObjectsByType<RangedAttack>())a.enabled=false;
bow=squads[2].Living[4].GetComponent<RangedAttack>();bow.enabled=true;
target=GameObject.CreatePrimitive(PrimitiveType.Capsule);target.name="Verification target";target.transform.position=bow.transform.position+Vector3.back*13;var hp=target.AddComponent<EnemyHealth>();Set(hp,"currentHP",10000);
since=Time.time;stage=1;return;}
if(stage==1&&Time.time-since>1.5f){Need(bow.ShotsFired==0,"Fired beyond range");Need(Vector3.Angle(bow.transform.forward,Vector3.back)<10,"Did not face detection-only target");target.transform.position=bow.transform.position+Vector3.back*10;since=Time.time;stage=2;return;}
if(stage==2&&bow.ShotsFired>0){shots=bow.ShotsFired;Need(Vector3.Angle(bow.transform.forward,(target.transform.position-bow.transform.position))<10,"Shot facing wrong direction");bow.TryRelease();bow.TryRelease();Need(bow.ShotsFired==shots,"Duplicate release");Need(squads[2].TryMoveTo(squads[2].Center+Vector3.left*5),"Archer movement rejected");since=Time.time;stage=3;return;}
if(stage==3&&Time.time-since>1.8f){Need(bow.ShotsFired==shots,"Fired during move");target.SetActive(false);gridCheckDeath();
foreach(var s in squads)s.gameObject.SetActive(false);
var crystal=UnityEngine.Object.FindAnyObjectByType<DefenseCrystal>();Set(crystal,"maximumHP",100000);Set(crystal,"currentHP",100000);
routeEnemies=new EnemyController[3];for(int i=0;i<3;i++){
var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ProjectShift/Prefabs/CastleGoblin.prefab");
var enemy=UnityEngine.Object.Instantiate(prefab,new Vector3(-18,.48f,-7-i*1.2f),Quaternion.identity);routeEnemies[i]=enemy.GetComponent<EnemyController>();routeEnemies[i].SetObjectives(null,crystal);Set(routeEnemies[i],"collectCombatStats",true);}
since=Time.time;stage=4;deadline=EditorApplication.timeSinceStartup+180;return;}
if(stage==4){
bool reached=routeEnemies.All(e=>(int)typeof(EnemyController).GetField("successfulAttacks",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(e)>0);
if(reached)End("PASS: occupied tile rejection; destination reservation/reassignment; detection-only facing; aligned single release; no fire during movement; death releases occupancy; three goblins routed around west wall and attacked crystal. Play Mode automatic checks.");
else if(Time.time-since>35f)throw new Exception("Goblin route timeout: "+string.Join(";",routeEnemies.Select(e=>e.transform.position.ToString())));
}
}catch(Exception e){End(e.ToString());}}
static void gridCheckDeath(){var grid=UnityEngine.Object.FindAnyObjectByType<BattlefieldGrid>();grid.TryGetTile(squads[1].Center,out var tile);foreach(var h in squads[1].Living.ToArray())h.TakeDamage(10000);Need(grid.IsAvailable(tile,squads[0]),"Dead squad occupies tile");}
}}
