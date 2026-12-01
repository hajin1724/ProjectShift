using System;using System.IO;using System.Linq;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;
namespace ProjectShift.EditorTools {
public static class MovementSceneWork {
[Serializable] public class MeshData {public Vector3[] vertices;public int[] triangles;}
public static void Apply(){
const string scenePath="Assets/ProjectShift/Scenes/CastleDefense.unity";
string backup="Logs/CastleDefense.before-yield-layout.unity";if(!File.Exists(backup))File.Copy(scenePath,backup);
var scene=EditorSceneManager.OpenScene(scenePath);var station=UnityEngine.Object.FindAnyObjectByType<ReinforcementStation>();
station.transform.SetPositionAndRotation(new Vector3(-7.5f,0,7.5f),Quaternion.Euler(0,180,0));
PrefabUtility.RecordPrefabInstancePropertyModifications(station.transform);Physics.SyncTransforms();
var so=new SerializedObject(station);var spawn=(Transform)so.FindProperty("spawnPoint").objectReferenceValue;var exit=(Transform)so.FindProperty("exitPoint").objectReferenceValue;var zone=(Transform)so.FindProperty("zone").objectReferenceValue;
if(!SoldierClearance.Clear(spawn.position,exit.position,.15f,256)||!SoldierClearance.Clear(exit.position,zone.position+Vector3.up*.3f,.15f,256))throw new Exception("Station entry path blocked");
foreach(var own in station.GetComponentsInChildren<Collider>().Where(c=>!c.isTrigger))foreach(var other in UnityEngine.Object.FindObjectsByType<Collider>().Where(c=>c.gameObject.layer==8&&!c.isTrigger&&c.GetComponentInParent<ReinforcementStation>()==null))
if(Physics.ComputePenetration(own,own.transform.position,own.transform.rotation,other,other.transform.position,other.transform.rotation,out var direction,out float depth)&&depth>.02f)throw new Exception("Station overlaps "+other.name);
EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllText("Logs/MovementLayoutApplied.txt","Station "+station.transform.position+" rotation "+station.transform.eulerAngles+" zone "+zone.position+" spawn "+spawn.position+" exit "+exit.position+"\nPASS station collision/exit corridor checks. Existing disabled north gate preserved.");
StabilizationChecks.Run();
var camera=Camera.main;var rt=new RenderTexture(1280,960,24);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var image=new Texture2D(1280,960,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,960),0,0);image.Apply();File.WriteAllBytes("Logs/CastleAfter.png",image.EncodeToPNG());RenderTexture.active=null;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(rt);
}
public static void Read(){EditorSceneManager.OpenScene("Assets/ProjectShift/Scenes/CastleDefense.unity");Audit();var lines=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t=>t.name.StartsWith("Fort_")||t.GetComponentInParent<ReinforcementStation>()!=null).Select(t=>t.name+" active="+t.gameObject.activeSelf+" pos="+t.position+" rot="+t.eulerAngles);File.WriteAllText("Logs/MovementLayoutCurrent.txt",string.Join("\n",lines));}
public static void Audit(){var all=UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include);File.WriteAllText("Logs/CurrentMeshNames.txt",string.Join("\n",all.Select(f=>f.name)));var gate=all.FirstOrDefault(f=>f.name.Contains("Gatehouse"));if(gate==null)return;var data=new MeshData{vertices=gate.sharedMesh.vertices.Select(v=>gate.transform.TransformPoint(v)).ToArray(),triangles=gate.sharedMesh.triangles};File.WriteAllText("Logs/NorthGateMesh.json",JsonUtility.ToJson(data));}
}}
