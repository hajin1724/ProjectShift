using System;using System.Collections;using System.Collections.Generic;using System.IO;using System.Linq;using System.Reflection;using UnityEditor;using UnityEngine;using ProjectShift.UI;
namespace ProjectShift.EditorTools {
[InitializeOnLoad] public static class AugmentVerification {
static AugmentVerification(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=Changed;}
static void Poll(){const string p="Logs/AugmentVerification.request";if(!File.Exists(p)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Move(p,p+"."+DateTime.UtcNow.Ticks);File.WriteAllText("Logs/AugmentVerification.result","START\n");SessionState.SetBool("AugmentVerification",true);EditorApplication.EnterPlaymode();}
static void Changed(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("AugmentVerification",false)){SessionState.SetBool("AugmentVerification",false);new GameObject("Augment verification").AddComponent<AugmentProbe>();}}
}
public sealed class AugmentProbe:MonoBehaviour {
static void Set(object o,string n,object v)=>o.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(o,v);
static T Get<T>(object o,string n)=>(T)o.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);
static void Check(bool b,string s){File.AppendAllText("Logs/AugmentVerification.result",(b?"PASS ":"FAIL ")+s+"\n");if(!b)throw new Exception(s);}
void OnEnable(){Application.logMessageReceived+=Log;}void OnDisable(){Application.logMessageReceived-=Log;}
void Log(string m,string stack,LogType type){if(type!=LogType.Exception)return;File.AppendAllText("Logs/AugmentVerification.result",m+"\n"+stack);Time.timeScale=1;EditorApplication.isPlaying=false;}
IEnumerator Start(){yield return null;yield return null;Application.runInBackground=true;Time.timeScale=1;
var battle=FindAnyObjectByType<DefenseBattle>();var crystal=FindAnyObjectByType<DefenseCrystal>();var bridge=FindAnyObjectByType<BattleUIBridge>();var panel=FindAnyObjectByType<AugmentPanel>();
Set(battle,"waves",null);Set(battle,"survivalSeconds",10000f);Set(crystal,"maximumHP",100000);Set(crystal,"currentHP",100000);foreach(var e in EnemyHealth.Active.ToArray())e.gameObject.SetActive(false);
var soldier=SoldierHealth.Active.First();var squad=soldier.GetComponentInParent<Squad>();int initialHP=soldier.MaximumHP, initialDamage=squad.AttackDamage, initialCrystal=crystal.MaximumHP;float initialAccuracy=RangedAttack.AugmentAccuracyBonus;var seen=new HashSet<string>();
for(int cycle=0;cycle<12&&seen.Count<4;cycle++){
float requirement=crystal.ChargeRequirement;Set(crystal,"charge",requirement-.01f);yield return null;yield return null;
Check(crystal.Stable&&Time.timeScale==0&&battle.Phase==DefensePhase.Defending,"Charge opens paused augment choice");
var choices=Get<AugmentPanel.Choice[]>(panel,"choices");Check(choices.Length==3&&choices.Select(c=>c.Id).Distinct().Count()==3,"Three unique choices");
int index=Array.FindIndex(choices,c=>!seen.Contains(c.Id));if(index<0)index=0;string id=choices[index].Id;seen.Add(id);
var slots=(Array)typeof(AugmentPanel).GetField("slots",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(panel);var slot=slots.GetValue(index);var button=(UnityEngine.UI.Button)slot.GetType().GetField("button").GetValue(slot);button.onClick.Invoke();
Check(!crystal.Stable&&crystal.Charge<1f&&Mathf.Approximately(crystal.ChargeRequirement,requirement*1.2f)&&Time.timeScale==1,"Selection resets charge and resumes with +20% requirement");
Check(id!="attack"||squad.AttackDamage>initialDamage,"Attack bonus changes damage");
Check(id!="health"||soldier.MaximumHP>initialHP,"Health bonus changes maximum HP");
Check(id!="accuracy"||RangedAttack.AugmentAccuracyBonus>initialAccuracy,"Accuracy bonus changes hit chance");
Check(id!="crystal"||crystal.MaximumHP>initialCrystal,"Crystal bonus changes maximum HP");
yield return null;
}
Check(seen.Count==4,"All four augment effects checked");File.AppendAllText("Logs/AugmentVerification.result","COMPLETE\n");Time.timeScale=1;EditorApplication.isPlaying=false;
}
}
}
