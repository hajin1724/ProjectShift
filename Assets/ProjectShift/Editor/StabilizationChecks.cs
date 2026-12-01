using System;using System.IO;using System.Text;using UnityEditor;using UnityEngine;
namespace ProjectShift.EditorTools {
[InitializeOnLoad] public static class StabilizationChecks {
static StabilizationChecks(){EditorApplication.update+=Poll;}
static void Poll(){const string r="Logs/StabilizationChecks.request";if(!File.Exists(r)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Move(r,r+"."+DateTime.UtcNow.Ticks);Run();}
static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
public static void Run(){var report=new StringBuilder();GameObject helper=null;try{
Physics.SyncTransforms();helper=new GameObject("Temporary route check"){hideFlags=HideFlags.HideAndDontSave};var routes=helper.AddComponent<CastleApproachRoutes>();
foreach(var start in new[]{new Vector3(-18,.48f,-8),new Vector3(18,.48f,8),new Vector3(0,.48f,15),new Vector3(0,.48f,-20)}){
var p=start;var goal=new Vector3(0,.48f,-2.2f);int steps=0;
while(Vector3.Distance(p,goal)>.1f && steps++<1000){Require(routes.TryNext(p,goal,.24f,out var next),"No route "+p);var moved=Vector3.MoveTowards(p,next,.2f);Require(routes.Clear(p,moved,.24f),"Wall crossing");p=moved;}
Require(steps<1000,"Route did not converge "+start);report.AppendLine("PASS route "+start+" steps="+steps);
}
float width=0;for(float x=-5;x<=5;x+=.05f)if(routes.Clear(new Vector3(x,.48f,12),new Vector3(x,.48f,8),.24f))width+=.05f;report.AppendLine("North gate passable center-width at radius .24: "+width);
var input=UnityEngine.Object.FindAnyObjectByType<SquadInput>();var cam=Camera.main;float size=cam.orthographicSize;
try{foreach(float zoom in new[]{6f,16f,40f}){cam.orthographicSize=zoom;foreach(var p in new[]{new Vector3(-2.5f,0,-7.5f),new Vector3(2.5f,0,2.5f),new Vector3(12.5f,0,12.5f)}){var screen=cam.WorldToScreenPoint(p);Require(input.TryGroundPoint(cam.ScreenPointToRay(screen),out var hit)&&Vector3.Distance(p,hit)<.01f,"Zoom pick "+zoom);}report.AppendLine("PASS camera ray projection zoom="+zoom);}}finally{cam.orthographicSize=size;}
File.WriteAllText("Logs/StabilizationChecks.result",report+"PASS");
}catch(Exception e){File.WriteAllText("Logs/StabilizationChecks.result",report+e.ToString());}finally{if(helper!=null)UnityEngine.Object.DestroyImmediate(helper);}}
}}
