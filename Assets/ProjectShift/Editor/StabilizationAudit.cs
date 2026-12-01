using System; using System.IO; using System.Text; using System.Linq; using UnityEngine; using UnityEditor;
namespace ProjectShift.EditorTools {
[InitializeOnLoad] public static class StabilizationAudit {
static StabilizationAudit(){EditorApplication.update+=Poll;}
static void Poll(){const string r="Logs/StabilizationAudit.request";if(!File.Exists(r)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Move(r,r+"."+DateTime.UtcNow.Ticks);try{Run();}catch(Exception e){File.WriteAllText("Logs/StabilizationAudit.result",e.ToString());}}
public static void Run(){Physics.SyncTransforms();var b=new StringBuilder();foreach(var c in UnityEngine.Object.FindObjectsByType<Collider>()){if(c.gameObject.layer==8||c.GetComponent<DefenseCrystal>()!=null)b.AppendLine($"{c.name}|{c.GetType().Name}|{c.bounds.center:F3}|{c.bounds.size:F3}|layer={c.gameObject.layer}|active={c.enabled}");}
b.AppendLine("GRID: X -16..16, Z 16..-16, step .5, radius .24, y .48");for(float z=16;z>=-16;z-=.5f){b.Append(z.ToString("F1")+" ");for(float x=-16;x<=16;x+=.5f)b.Append(Physics.CheckSphere(new Vector3(x,.48f,z),.24f,256,QueryTriggerInteraction.Ignore)?'#':'.');b.AppendLine();}
foreach(string path in new[]{"Assets/ProjectShift/Prefabs/Units/ArcherSoldier.prefab","Assets/ProjectShift/Prefabs/Archery/Combat/GoblinArcherVisual.prefab"}){var root=PrefabUtility.LoadPrefabContents(path);try{var bones=root.GetComponentsInChildren<Transform>();b.AppendLine(path);foreach(var t in bones.Where(t=>t.name.ToLower().Contains("head")))b.AppendLine(t.name+" "+t.position.ToString("F3"));var a=root.GetComponentInChildren<Animator>();b.AppendLine("rootMotion="+a.applyRootMotion);}finally{PrefabUtility.UnloadPrefabContents(root);}}
File.WriteAllText("Logs/StabilizationAudit.result",b.ToString());}}
}
