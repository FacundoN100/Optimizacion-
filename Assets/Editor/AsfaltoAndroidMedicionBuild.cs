using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
[InitializeOnLoad]
internal static class AsfaltoAndroidMedicionBuild
{
    const string Dir="Library/MedicionesFinal/Android";
    const string Key="Asfalto.Final.Movil.";
    static bool busy;
    static double next;
    static AsfaltoAndroidMedicionBuild() { EditorApplication.update+=Update; }
    static void Log(string line) => File.AppendAllText(Path.Combine(Dir,"build.txt"),DateTime.Now.ToString("O")+" "+line+"\n");
    static void Update()
    {
        if(busy || EditorApplication.isUpdating || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer || EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+.4;
        if(!File.Exists(Path.Combine(Dir,"iniciar")))return;
        if(File.Exists("Library/MedicionesFinal/Windows/iniciar") || !File.Exists("Library/MedicionesFinal/Windows/resultado.txt")) return;
        busy=true;
        try
        {
            var target=EditorUserBuildSettings.activeBuildTarget;
            if(!SessionState.GetBool(Key+"run",false))
            {
                SessionState.SetBool(Key+"run",true);SessionState.SetInt(Key+"original",(int)target);
                Log("Plataforma de origen "+target);
            }
            if(SessionState.GetBool(Key+"restore",false))
            {
                var original=(BuildTarget)SessionState.GetInt(Key+"original",(int)target);
                if(original!=target){Log("Restaurando "+original); if(!EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildPipeline.GetBuildTargetGroup(original),original))End("No se pudo restaurar plataforma "+original);next=EditorApplication.timeSinceStartup+8;return;}
                End("Fin. Plataforma restaurada "+original);return;
            }
            if(target!=BuildTarget.Android)
            {
                Log("Cambio a Android");if(!EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildTargetGroup.Android,BuildTarget.Android)){End("No se pudo cambiar plataforma");}next=EditorApplication.timeSinceStartup+8;return;
            }
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            string dest=Path.GetFullPath(Path.Combine("Builds","MedicionFinalAndroid","AsfaltoRebeldeMedicion.apk"));
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            Log("Compilando Android Development en "+dest);
            bool bundle = EditorUserBuildSettings.buildAppBundle;
            bool export = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            BuildReport result;
            try {
                EditorUserBuildSettings.buildAppBundle = false;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=scenes,target=BuildTarget.Android,locationPathName=dest,options=BuildOptions.Development});
            } finally {EditorUserBuildSettings.buildAppBundle = bundle; EditorUserBuildSettings.exportAsGoogleAndroidProject = export;}
            foreach(var step in result.steps) foreach(var msg in step.messages) if(msg.type==LogType.Error || msg.type==LogType.Exception)Log(msg.content);
            Log("Build result="+result.summary.result+" errors="+result.summary.totalErrors+" warnings="+result.summary.totalWarnings+" bytes="+result.summary.totalSize+" duration="+result.summary.totalTime);
            File.WriteAllText(Path.Combine(Dir,"resultado.txt"),result.summary.result.ToString());
            SessionState.SetBool(Key+"restore",true);
        }
        catch(Exception e){Log(e.ToString());File.WriteAllText(Path.Combine(Dir,"resultado.txt"),"Error");SessionState.SetBool(Key+"restore",true);}
        finally{busy=false;}
    }
    static void End(string status)
    {
        Log(status);
        File.Delete(Path.Combine(Dir,"iniciar"));SessionState.SetBool(Key+"run",false);SessionState.SetBool(Key+"restore",false);
    }
}
