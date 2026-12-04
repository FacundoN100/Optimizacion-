using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditorInternal;
using UnityEngine.Profiling;

[InitializeOnLoad]
internal static class AsfaltoEditorFinalReview
{
    const string Work="Library/MedicionesFinal";
    const string Key="Asfalto.FinalReview.";
    const string Evidence="Evidencias/Punto18/Oleada4-Editor";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static int phase, count, previous, waveTarget, previousCount=-1;
    static int[] frame=new int[20000],active=new int[20000];
    static float[] elapsed=new float[20000],speed=new float[20000];
    static long[] main=new long[20000],draws=new long[20000],gc=new long[20000];
    static double started, sampleTime, nextHeartbeat;
    static ProfilerRecorder cpu,draw,alloc;
    static WaveSystem waves;
    static EnemySystem enemies;
    static GameManager gm;
    static Rigidbody body;
    static float lastInputTime=-5;
    static EditorWindow gameView;
    static void Log(string s)=>File.AppendAllText(Work+"/editor-log.txt",DateTime.Now.ToString("HH:mm:ss")+" "+s+"\n");
    static object Field(object o,string n)=>o.GetType().GetField(n,Flags).GetValue(o);
    static void View(bool restore)
    {
        try{
            var t=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            gameView=EditorWindow.GetWindow(t);
            var prop=t.GetProperty("selectedSizeIndex",Flags);
            if(restore) {int index=SessionState.GetInt(Key+"size",-1); if(index>=0)prop.SetValue(gameView,index); return;}
            SessionState.SetInt(Key+"size",(int)prop.GetValue(gameView));
            var sizes=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes");
            var all=sizes.BaseType.GetProperty("instance",BindingFlags.Public|BindingFlags.Static).GetValue(null);
            var group=sizes.GetProperty("currentGroup",Flags).GetValue(all);
            var entries=(string[])group.GetType().GetMethod("GetDisplayTexts",Flags).Invoke(group,null);
            for(int i=0;i<entries.Length;i++)if(entries[i].Replace(" ","").Contains("1920x1080") && entries[i].IndexOf("portrait",StringComparison.OrdinalIgnoreCase)<0) {prop.SetValue(gameView,i);break;}
            gameView.Focus();
        }catch(Exception ex){Log("Game View: "+ex.GetBaseException().Message);}
    }
    static AsfaltoEditorFinalReview()
    {
        EditorApplication.update+=Tick;
        EditorApplication.playModeStateChanged+=state=>{
            if(state!=PlayModeStateChange.EnteredEditMode||!SessionState.GetBool(Key+"run",false))return;
            string scene=SessionState.GetString(Key+"scene","");
            EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(scene)?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(scene);
            SessionState.SetBool(Key+"run",false);
            ProfilerDriver.enabled=SessionState.GetBool(Key+"profile",false);
            ProfilerDriver.profileEditor=SessionState.GetBool(Key+"target",false);
            ProfilerDriver.SetAreaEnabled(ProfilerArea.CPU,SessionState.GetBool(Key+"cpu",true));
            ProfilerDriver.SetAreaEnabled(ProfilerArea.Rendering,SessionState.GetBool(Key+"render",true));
            View(true);
            File.WriteAllText(Work+"/editor-terminado.txt",DateTime.Now.ToString("O"));
        };
    }
    static void Stop(string reason){
        Log(reason); phase=4;
        if(UnityEngine.InputSystem.Keyboard.current!=null)UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState());
        if(cpu.Valid)cpu.Dispose();if(draw.Valid)draw.Dispose();if(alloc.Valid)alloc.Dispose();
        EditorApplication.isPlaying=false;
    }
    static void Tick()
    {
        if(EditorApplication.isUpdating||EditorApplication.isCompiling)return;
        try{
            if(!SessionState.GetBool(Key+"run",false)){
                if(EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(Work+"/iniciar-editor"))return;
                File.Delete(Work+"/iniciar-editor");
                SessionState.SetString(Key+"scene",AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
                SessionState.SetBool(Key+"profile",ProfilerDriver.enabled);SessionState.SetBool(Key+"target",ProfilerDriver.profileEditor);
                SessionState.SetBool(Key+"cpu",ProfilerDriver.IsAreaEnabled(ProfilerArea.CPU));
                SessionState.SetBool(Key+"render",ProfilerDriver.IsAreaEnabled(ProfilerArea.Rendering));
                SessionState.SetBool(Key+"run",true);
                EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/SampleScene.unity");
                View(false);
                EditorApplication.isPlaying=true;return;
            }
            if(EditorApplication.isPlaying && phase==1 && EditorApplication.timeSinceStartup>nextHeartbeat){nextHeartbeat=EditorApplication.timeSinceStartup+6;Log("avance frame="+Time.frameCount+" t="+Time.time+" real="+Time.realtimeSinceStartup+" pause="+EditorApplication.isPaused+" scale="+Time.timeScale+" foco="+Application.isFocused+" activos="+enemies.ActiveCount+" wave="+Field(waves,"currentWave")+" puedePausar="+gm.CanPause);}
            if(!EditorApplication.isPlaying||EditorApplication.isPaused||SceneManager.GetActiveScene().name!="SampleScene"||Time.frameCount<12)return;
            if(phase==0){
                gm=UnityEngine.Object.FindFirstObjectByType<GameManager>();if(gm==null)return;
                var tut=UnityEngine.Object.FindFirstObjectByType<TutorialManager>();
                if(tut!=null)for(int i=0;i<20&&!gm.CanPause;i++)tut.NextImage();
                if(!gm.CanPause)return; Application.runInBackground=true;
                var combat=Field(gm,"combat");waves=(WaveSystem)Field(combat,"waves");enemies=(EnemySystem)Field(combat,"enemies");
                body=((CarController)Field(gm,"carController")).Body;
                var config=(WaveSettings[])Field(waves,"waves");
                WaveSettings finalWave = config[config.Length - 1];
                waveTarget = finalWave.EnemyCount;
                typeof(WaveSystem).GetMethod("StartWave",Flags).Invoke(waves,new object[]{config.Length-1});
                // Simula los patrulleros que llegaron vivos desde la oleada anterior.
                if (config.Length > 1 && File.Exists(Work + "/con-seis"))
                {
                    WaveSettings previousWave = config[config.Length - 2];
                    for (int i = 0; i < previousWave.EnemyCount; i++)
                        enemies.Spawn(previousWave.SpeedMultiplier, previousWave.EnemyHealth);
                }
                if (File.Exists(Work + "/carga-inmediata"))
                {
                    for (int i = enemies.ActiveCount; i < waveTarget; i++)
                        enemies.Spawn(finalWave.SpeedMultiplier, finalWave.EnemyHealth);
                }
                ProfilerDriver.profileEditor=false;
                ProfilerDriver.SetAreaEnabled(ProfilerArea.CPU,true);ProfilerDriver.SetAreaEnabled(ProfilerArea.Rendering,true);
                ProfilerDriver.enabled=true;
                cpu=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",1);
                draw=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);
                alloc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);
                Log("Oleada="+config.Length+" objetivo="+waveTarget+" escenario="+Screen.width+"x"+Screen.height+" inicioConSeis="+File.Exists(Work+"/con-seis"));
                started=EditorApplication.timeSinceStartup;phase=1;previous=-1;
            }
            if(phase==3){if(EditorApplication.timeSinceStartup-started>1.5)Stop("COMPLETADO");return;}
            if(phase!=1||Time.frameCount==previous)return; previous=Time.frameCount;
            if(Time.time-lastInputTime>=.45f && UnityEngine.InputSystem.Keyboard.current!=null){
                lastInputTime=Time.time;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.D));
            }
            int deployed=enemies.ActiveCount;
            if(deployed!=previousCount){Log("activos="+deployed+" t="+Time.time);previousCount=deployed;}
            if(deployed==waveTarget&&gm.CanPause&&count<frame.Length){
                frame[count]=previous; active[count]=deployed; elapsed[count]=Time.unscaledDeltaTime*1000f;speed[count]=body.velocity.magnitude;
                main[count]=cpu.Valid?cpu.LastValue:-1; draws[count]=draw.Valid?draw.LastValue:-1;gc[count]=alloc.Valid?alloc.LastValue:-1;
                count++;sampleTime+=Time.unscaledDeltaTime;
            }
            if((count>=600&&sampleTime>=5)||count>=frame.Length||!gm.CanPause||EditorApplication.timeSinceStartup-started>118){
                if(count<2){Stop("SIN MUESTRA — fin de carrera o tiempo agotado");return;}
                Directory.CreateDirectory(Evidence);var b=new StringBuilder("game_frame,patrols,wall_ms,main_ns,draw_calls,gc_bytes,speed_m_s\n");
                for(int i=0;i<count;i++)b.AppendFormat(CultureInfo.InvariantCulture,"{0},{1},{2:F4},{3},{4},{5},{6:F3}\n",frame[i],active[i],elapsed[i],main[i],draws[i],gc[i],speed[i]);
                File.WriteAllText(Evidence+"/frames.csv",b.ToString());
                File.WriteAllText(Evidence+"/equipo.txt",Application.unityVersion+" | "+SystemInfo.processorType+" | "+SystemInfo.graphicsDeviceName+" | "+Screen.width+"x"+Screen.height+" | frames "+count+" | crucero y direccion derecha por el control habitual | wave=4 | activos="+waveTarget+" | inicio con seis="+File.Exists(Work+"/con-seis")+" | carga inmediata="+File.Exists(Work+"/carga-inmediata"));
                ScreenCapture.CaptureScreenshot(Path.GetFullPath(Evidence+"/oleada4.png"));
                ProfilerDriver.enabled=false;ProfilerDriver.SaveProfile(Path.GetFullPath(Evidence+"/oleada4.data"));
                Log("Guardado frames="+count+" t="+sampleTime);started=EditorApplication.timeSinceStartup;phase=3;
            }
        }catch(Exception ex){if(SessionState.GetBool(Key+"run",false))Stop(ex.ToString());}
    }
}
