using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectShift.UI;
namespace ProjectShift.EditorTools
{
    // 테스트의 설정 변경은 Play Mode 안에서만 수행하며 에셋에는 저장하지 않는다.
    [InitializeOnLoad]
    public static class UIIntegrationVerification
    {
        static UIIntegrationVerification(){EditorApplication.playModeStateChanged+=Changed;}
        [MenuItem("Tools/Project SHIFT/Verify UI Integration")]
        public static void Run()
        {
            FixStationScale();
            File.WriteAllText("Logs/UIPlayTest.txt", "START\n");
            SessionState.SetBool("UIIntegrationTest",true);
            EditorSceneManager.OpenScene("Assets/ProjectShift/UI/Scenes/MainMenu.unity");
            EditorApplication.EnterPlaymode();
        }
        static void FixStationScale()
        {
            const string path="Assets/ProjectShift/Prefabs/Reinforcement/Station.prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var animator=root.GetComponentInChildren<Animator>();
                if(animator.transform.parent.name=="Building Scale")return;
                var wrapper=new GameObject("Building Scale").transform;
                wrapper.SetParent(root.transform,false);wrapper.localScale=Vector3.one*5;
                animator.transform.SetParent(wrapper,false);animator.transform.localScale=Vector3.one;
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        static void Changed(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("UIIntegrationTest",false))
            {
                SessionState.SetBool("UIIntegrationTest",false);
                var go=new GameObject("Temporary UI Integration Test");
                UnityEngine.Object.DontDestroyOnLoad(go);go.AddComponent<UIIntegrationProbe>();
            }
        }
    }
    public sealed class UIIntegrationProbe:MonoBehaviour
    {
        static void Set(object obj,string name,object value)=>obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(obj,value);
        static T Get<T>(object obj,string name)=>(T)obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(obj);
        static void Check(bool success,string message){File.AppendAllText("Logs/UIPlayTest.txt",(success?"PASS ":"FAIL ")+message+"\n");if(!success)throw new Exception(message);}
        private void OnEnable()=>Application.logMessageReceived+=Log;
        private void OnDisable()=>Application.logMessageReceived-=Log;
        private void Log(string message,string stack,LogType type){if(type==LogType.Exception||type==LogType.Error){File.AppendAllText("Logs/UIPlayTest.txt","ERROR "+message+"\n"+stack+"\n");Finish(1);}}
        private static void Finish(int code) { if(Application.isBatchMode)EditorApplication.Exit(code);else EditorApplication.isPlaying=false; }
        private IEnumerator Start()
        {
            yield return null;
            Check(SceneUtility.GetScenePathByBuildIndex(0).EndsWith("MainMenu.unity"),"MainMenu build index 0");
            FindAnyObjectByType<MainMenuController>().StartGame();
            yield return null;yield return null;
            Check(SceneManager.GetActiveScene().name=="CastleDefense","MainMenu start loads CastleDefense");
            var battle=FindAnyObjectByType<DefenseBattle>();var crystal=FindAnyObjectByType<DefenseCrystal>();
            Set(battle,"waves",null);Set(crystal,"chargePerSecond",0f);
            foreach(var enemy in EnemyHealth.Active.ToArray())enemy.gameObject.SetActive(false);
            var squads=Squad.Active.OrderBy(s=>s.Number).ToArray();
            Check(squads.Length==4,"Four squad cards and squads");
            Check(squads.Count(s=>s.UnitType==SquadUnitType.Infantry)==2&&squads.Count(s=>s.UnitType==SquadUnitType.Archer)==2,"2 infantry + 2 archers");
            var hud=FindAnyObjectByType<BattleHUD>();var bridge=FindAnyObjectByType<BattleUIBridge>();var station=FindAnyObjectByType<ReinforcementStation>();
            Check(hud!=null && bridge!=null && station!=null,"HUD and reinforcement station bindings");
            hud.PauseMenu.SetOpen(true);float remaining=battle.RemainingSeconds;
            yield return new WaitForSecondsRealtime(.3f);
            Check(Time.timeScale==0 && Mathf.Abs(battle.RemainingSeconds-remaining)<.001f,"Pause freezes battle timer");
            hud.PauseMenu.SetOpen(false);yield return null;
            Check(Time.timeScale==1 && !BattleUIBridge.InputBlocked,"Resume restores controls");
            var card=hud.GetComponentsInChildren<SquadCardView>().First(c=>c.SquadId==squads[0].Number);
            Get<UnityEngine.UI.Button>(card,"button").onClick.Invoke();yield return null;
            Check(SquadInput.Selected==squads[0],"UI squad selection");
            var animator=Get<Animator>(station,"doorAnimator");
            var pivot=animator.GetComponentsInChildren<Transform>().First(t=>t.name=="DoorPivot");
            animator.Play("Close",0,1);animator.Update(0);Quaternion closed=pivot.localRotation;
            animator.Play("Open",0,1);animator.Update(0);
            Check(Quaternion.Angle(closed,pivot.localRotation)>10,"Imported door open/close animation moves pivot");
            animator.Play("Close",0,0);animator.Update(.1f);
            var building=animator.GetComponentsInChildren<Renderer>().First(r=>r.name=="BuildingModel");
            File.AppendAllText("Logs/UIPlayTest.txt","Station bounds "+building.bounds+" model scale "+animator.transform.localScale+"\n");
            Check(building.bounds.size.y>3f,"Station scale preserved during door animation");
            Set(station,"secondsPerSoldier",10f);
            Vector3 zone=Get<Transform>(station,"zone").position;
            foreach(var squad in new[]{squads[0],squads[2]})
            {
                Vector3 old=squad.Center,delta=zone-old;
                foreach(var h in squad.Living)h.transform.position+=delta;
                Set(squad,"center",zone);Set(squad,"destination",zone);squad.transform.position=zone;
                // 루트 이동으로 더해진 자식 위치 변화를 되돌린다.
                foreach(var h in squad.Living)h.transform.position-=delta;
                squad.Living[0].TakeDamage(10000);int before=squad.Living.Count;
                float settleDeadline=Time.realtimeSinceStartup+5;
                while(station.Progress<=0 && Time.realtimeSinceStartup<settleDeadline)yield return null;
                Check(station.Current==squad,"One eligible squad selected for reinforcement");
                Set(squad,"destination",zone+Vector3.right*.25f);yield return null;yield return null;
                Check(station.Current==null && station.Progress==0,"Movement cancels reinforcement timer");
                Set(squad,"destination",zone);Set(station,"secondsPerSoldier",.25f);
                float timeout=Time.realtimeSinceStartup+12;
                while(squad.Living.Count==before && Time.realtimeSinceStartup<timeout)yield return null;
                Check(squad.Living.Count==before+1,"Real reinforcement spawned: "+squad.UnitType);
                if(squad.UnitType==SquadUnitType.Infantry)
                {
                    var pending=Get<IDictionary>(squad,"arrivals");
                    foreach(var arrival in pending.Values)arrival.GetType().GetField("deadline").SetValue(arrival,Time.time-1);
                    yield return null;yield return null;
                    Check(squad.Living.Count==before && !squad.HasArrivals,"Blocked arrival rolls back count and owned object");
                    timeout=Time.realtimeSinceStartup+12;
                    while(squad.Living.Count==before && Time.realtimeSinceStartup<timeout)yield return null;
                    Check(squad.Living.Count==before+1,"Reinforcement recovers after blocked arrival");
                }
                var member=squad.Living.Last();
                Check(member.GetComponent<SquadMember>().UnitType==squad.UnitType,"Reinforcement keeps unit type");
                Check(member.GetComponentInParent<Squad>()==squad,"Reinforcement ownership");
                timeout=Time.realtimeSinceStartup+18;
                while(squad.HasArrivals && Time.realtimeSinceStartup<timeout)yield return null;
                Check(!squad.HasArrivals && squad.IsStationary,"Exit to formation completed: "+squad.UnitType);
                Check(squad.TryReinforce(1)==0,"No over-capacity reinforcement");
                delta=old-zone;squad.transform.position=old;Set(squad,"center",old);Set(squad,"destination",old);
                yield return new WaitForSeconds(.3f);Set(station,"secondsPerSoldier",10f);
            }
            foreach(var dead in squads[1].Living.ToArray())dead.TakeDamage(10000);
            Check(squads[1].Living.Count==0 && squads[1].TryReinforce(1)==0,"Destroyed squad cannot reinforce");
            int events=0;bridge.ChargeCompleted+=()=>events++;
            Set(crystal,"chargePerSecond",10000f);yield return new WaitForSeconds(.1f);
            Check(crystal.Stable && events==1 && battle.Phase==DefensePhase.Defending,"Charge 100 event without premature survival victory");
            Set(battle,"elapsed",479.95f);yield return new WaitForSecondsRealtime(.5f);
            Check(battle.Phase==DefensePhase.Victory && Time.timeScale==0,"Eight minute victory and result pause");
            Time.timeScale=1;SceneManager.LoadScene("CastleDefense");yield return null;yield return null;
            battle=FindAnyObjectByType<DefenseBattle>();crystal=FindAnyObjectByType<DefenseCrystal>();
            crystal.TakeDamage(100000);yield return null;yield return null;
            Check(battle.Phase==DefensePhase.Ended && Time.timeScale==0,"Crystal destruction shows defeat");
            File.AppendAllText("Logs/UIPlayTest.txt","COMPLETE\n");Finish(0);
        }
    }
}

