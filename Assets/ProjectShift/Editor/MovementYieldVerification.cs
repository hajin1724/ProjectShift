using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace ProjectShift.EditorTools {
[InitializeOnLoad] public static class MovementYieldVerification {
static MovementYieldVerification(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("FinalCombatTest",false)){SessionState.SetBool("FinalCombatTest",false);Application.runInBackground=true;EditorApplication.isPaused=false;new GameObject("Final combat test").AddComponent<MovementYieldProbe>();}};}
static void Poll(){const string r="Logs/FinalCombat.request";if(!File.Exists(r)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Move(r,r+"."+DateTime.UtcNow.Ticks);if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty){File.WriteAllText("Logs/FinalCombat.result","BLOCKED unsaved scene");return;}Run();}
public static void Run(){File.WriteAllText("Logs/FinalCombat.result","START\n");EditorSceneManager.OpenScene("Assets/ProjectShift/Scenes/CastleDefense.unity");SessionState.SetBool("FinalCombatTest",true);EditorApplication.EnterPlaymode();}
}
public sealed class MovementYieldProbe:MonoBehaviour {
static void Set(object o,string n,object v)=>o.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(o,v);
static T Get<T>(object o,string n)=>(T)o.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);
static void Note(string s)=>File.AppendAllText("Logs/FinalCombat.result",s+"\n");
static void Check(bool b,string s){Note((b?"PASS ":"FAIL ")+s);if(!b)throw new Exception(s);}
static void Finish(int code){Time.timeScale=1;if(Application.isBatchMode)EditorApplication.Exit(code);else EditorApplication.isPlaying=false;}
void OnEnable(){Application.logMessageReceived+=Log;} void OnDisable(){Application.logMessageReceived-=Log;}
void Log(string m,string st,LogType t){if(t==LogType.Exception){Note(m+st);Finish(1);}}
static void CheckQuiet(bool b,string s){if(!b)Check(false,s);}
static void Place(Squad s,Vector3 p){s.transform.position+=p-s.Center;foreach(var h in s.Living)h.GetComponent<SoldierMovement>().Stop();Set(s,"center",p);Set(s,"destination",p);Get<System.Collections.Generic.List<Squad>>(s,"yieldingUnits").Clear();}
IEnumerator Start(){yield return null;yield return null;Time.timeScale=3;Application.runInBackground=true;
var squads=Squad.Active.OrderBy(s=>s.Number).ToArray();foreach(var s in squads)s.gameObject.SetActive(false);
foreach(var e in EnemyHealth.Active.ToArray())e.gameObject.SetActive(false);
foreach(var w in FindObjectsByType<DefenseWaves>(FindObjectsSortMode.None))w.enabled=false;
var battle=FindAnyObjectByType<DefenseBattle>();Set(battle,"waves",null);Set(battle,"survivalSeconds",10000f);
var crystal=FindAnyObjectByType<DefenseCrystal>();Set(crystal,"maximumHP",1000000);Set(crystal,"currentHP",1000000);Set(crystal,"chargePerSecond",0f);
FindAnyObjectByType<ReinforcementStation>().enabled=false;
foreach(var t in FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(t=>t.name.Contains("Gate")))Note("GATE "+t.name+" active="+t.gameObject.activeInHierarchy+" colliders="+t.GetComponentsInChildren<Collider>(true).Length);
var starts=new[]{new Vector3(-18,.48f,-8),new Vector3(-18,.48f,0),new Vector3(-18,.48f,8),new Vector3(18,.48f,-8),new Vector3(18,.48f,0),new Vector3(18,.48f,8),new Vector3(-8,.48f,15),new Vector3(0,.48f,15),new Vector3(8,.48f,15)};
var units=starts.Select((p,i)=>{var g=Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ProjectShift/Prefabs/CastleGoblin.prefab"),p,Quaternion.identity);g.name="Route test "+i;var ai=g.GetComponent<EnemyController>();ai.SetObjectives(null,crystal);Set(ai,"collectCombatStats",true);return ai;}).ToArray();
float end=Time.time+55;while(Time.time<end){if(units.All(e=>Get<int>(e,"successfulAttacks")>0))break;yield return null;}
foreach(var ai in units)Note("ROUTE "+ai.name+" pos="+ai.transform.position+" hp="+Get<int>(ai.GetComponent<EnemyHealth>(),"currentHP")+" attacks="+Get<int>(ai,"successfulAttacks")+" place="+Get<bool>(ai,"hasPlace")+" route="+Get<bool>(ai,"routeFound")+" waypoint="+Get<Vector3>(ai,"routeWaypoint"));
Check(units.All(e=>e.GetComponent<EnemyHealth>().IsAlive),"Moving goblins retain HP without allied attacks");
Check(units.All(e=>Get<int>(e,"successfulAttacks")>0),"All nine goblins reach and attack crystal");
foreach(var e in units)e.gameObject.SetActive(false);
foreach(var prefabPath in new[]{"Assets/ProjectShift/Prefabs/Units/ArcherSoldier.prefab","Assets/ProjectShift/Prefabs/Archery/Combat/GoblinArcherCombat.prefab"}){
var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);var anim=prefab.GetComponentInChildren<Animator>();
Note("ANIM "+prefabPath+" animator="+anim.name+" localRot="+anim.transform.localEulerAngles+" rootMotion="+anim.applyRootMotion);
foreach(var clip in anim.runtimeAnimatorController.animationClips.Distinct()){
Note("CLIP "+clip.name+" len="+clip.length+" human="+clip.humanMotion+" asset="+AssetDatabase.GetAssetPath(clip));
foreach(var binding in AnimationUtility.GetCurveBindings(clip).Where(b=>b.path==""||b.path.Split('/').Length<2))Note("CURVE "+binding.path+" "+binding.propertyName);
}}
var a=squads[0];var b=squads[2];a.gameObject.SetActive(true);b.gameObject.SetActive(true);
foreach(var attack in FindObjectsByType<SoldierAttack>(FindObjectsSortMode.None))attack.enabled=false;
foreach(var attack in FindObjectsByType<RangedAttack>(FindObjectsSortMode.None))attack.enabled=false;
foreach(var spec in new[]{(9,FormationKind.Compact),(12,FormationKind.Line),(16,FormationKind.Wedge),(16,FormationKind.Line)}){
Place(a,new Vector3(-7.5f,0,-7.5f));Place(b,new Vector3(-2.5f,0,-7.5f));
foreach(var squad in new[]{a,b}){Set(squad,"capacity",spec.Item1);Set(squad,"framePositions",new Vector3[spec.Item1]);if(squad.Living.Count<spec.Item1)squad.TryReinforce(spec.Item1-squad.Living.Count);}
yield return new WaitForSeconds(.5f);Check(a.TryChangeFormation(spec.Item2)&&b.TryChangeFormation(spec.Item2),"Formation "+spec);yield return new WaitForSeconds(.7f);
var bStart=b.Center;Check(a.TryMoveTo(new Vector3(2.5f,0,-7.5f)),"Through ally accepted "+spec);float until=Time.time+15;
while(!a.IsStationary&&Time.time<until){CheckQuiet(b.Center==bStart,"Path occupant moved");yield return null;}
Check(a.IsStationary&&a.Center.x>2&&b.Center==bStart,"Through ally reaches goal, occupant unchanged "+spec);
Place(a,new Vector3(-7.5f,0,-7.5f));Place(b,new Vector3(-2.5f,0,-7.5f));yield return new WaitForSeconds(.5f);
Check(a.TryMoveTo(b.Center),"Destination yielding accepted "+spec);until=Time.time+15;while((!a.IsStationary||!b.IsStationary)&&Time.time<until)yield return null;
Check(a.IsStationary&&b.IsStationary&&Mathf.Abs(a.Center.x+2.5f)<.1f&&Vector3.Distance(a.Center,b.Center)>4,"Destination yield converges "+spec);
}
Place(a,new Vector3(-7.5f,0,-17.5f));Place(b,new Vector3(2.5f,0,-17.5f));yield return new WaitForSeconds(.5f);
Check(a.TryMoveTo(new Vector3(7.5f,0,-17.5f))&&b.TryMoveTo(new Vector3(-12.5f,0,-17.5f)),"Opposite crossing accepted "+a.LastMoveFailure+" / "+b.LastMoveFailure);float crossing=Time.time+20;while((!a.IsStationary||!b.IsStationary)&&Time.time<crossing)yield return null;
Check(a.IsStationary&&b.IsStationary&&a.Center.x>7&&b.Center.x<-12,"Opposite crossing converges");
StabilizationChecks.Run();Note(File.ReadAllText("Logs/StabilizationChecks.result"));
yield return ArcherChecks(squads,crystal);
Note("COMPLETE");Finish(0);
}
IEnumerator ArcherChecks(Squad[] squads, DefenseCrystal crystal){
foreach(var s in squads)s.gameObject.SetActive(false);
var s3=squads[2];s3.gameObject.SetActive(true);Place(s3,new Vector3(-2.5f,0,-17.5f));yield return new WaitForSeconds(1);
var bow=s3.Living[0].GetComponent<RangedAttack>();bow.enabled=true;
var victim=Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ProjectShift/Prefabs/CastleGoblin.prefab"),bow.transform.position+Vector3.right*13,Quaternion.identity);victim.GetComponent<EnemyController>().enabled=false;var hp=victim.GetComponent<EnemyHealth>();Set(hp,"currentHP",10000);
int shots=bow.ShotsFired;yield return new WaitForSeconds(2);
Check(bow.ShotsFired==shots,"Detection-only target receives no shots");
Check(Vector3.Angle(bow.transform.forward,Vector3.right)<10,"Detection-only target facing");
victim.transform.position=bow.transform.position+Vector3.right*6;float until=Time.time+6;while(bow.ShotsFired==shots&&Time.time<until)yield return null;
Check(bow.ShotsFired==shots+1,"Single ranged release");Check(Vector3.Angle(bow.transform.forward,Vector3.right)<10,"Allied archer aims at target on release");bow.TryRelease();bow.TryRelease();Check(bow.ShotsFired==shots+1,"Duplicate release guarded");yield return new WaitForSeconds(1);
Note("DAMAGE hp="+hp.CurrentHP+" source="+Get<string>(hp,"lastDamageSource"));
foreach(var visual in new[]{bow.GetComponentInChildren<RangedVisual>()}){
var animator=visual.GetComponentInChildren<Animator>();var bones=animator.GetComponentsInChildren<Transform>();
foreach(var t in bones.Where(t=>t.name.Contains("Toe")||t.name=="LeftFoot"||t.name=="RightFoot"||t.name=="Head"))Note("BONE "+t.name+" root-local="+bow.transform.InverseTransformPoint(t.position));
Check(!animator.applyRootMotion,"Allied archer root motion disabled");
}
victim.SetActive(false);bow.enabled=false;
}

}
}
