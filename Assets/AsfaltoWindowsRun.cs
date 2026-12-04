#if (UNITY_STANDALONE_WIN || UNITY_ANDROID) && !UNITY_EDITOR && DEVELOPMENT_BUILD
using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class AsfaltoWindowsRun
{
    const int Limit = 1800;
    static readonly double[] wallMs = new double[Limit];
    static readonly long[] cpuNs = new long[Limit], gc = new long[Limit], draw = new long[Limit];
    static readonly int[] frame = new int[Limit];
    static readonly CultureInfo inv = CultureInfo.InvariantCulture;
    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static EnemySystem enemies;
    static WaveSystem waves;
    static GameManager game;
    static Rigidbody body;
    static ProfilerRecorder mainThread, gcAlloc, drawCalls;
    static int count, stage, lastActive;
    static bool priorTen, rapid;
    static double previous, start, startSample, end;
    static Vector3 initialPos;
    static string folder;
    sealed class BenchmarkTick : IUpdatable
    {
        public void Tick(float elapsed) => AsfaltoWindowsRun.Tick();
    }
    static int width, height;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        #if UNITY_ANDROID
        string mode;
        using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
        using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
            mode = intent.Call<string>("getStringExtra", "asfaltoMedicion");
        if (mode != "natural" && mode != "preload") return;
        rapid = mode == "preload";
        folder = Path.Combine(Application.persistentDataPath, "punto18-" + mode);
        Directory.CreateDirectory(folder);
        #else
        var args = Environment.GetCommandLineArgs();
        int idx = Array.IndexOf(args, "-asfalto-bench-output");
        if (idx < 0 || idx+1 >= args.Length) return;
        rapid = Array.IndexOf(args, "-asfalto-bench-preload")>=0;
        folder = Path.GetFullPath(args[idx+1]); Directory.CreateDirectory(folder);
        #endif
        Application.runInBackground = true;
        start = Time.realtimeSinceStartupAsDouble;
        Log("Player active: "+Application.unityVersion+" | "+SystemInfo.deviceModel+" | "+SystemInfo.processorType+" | "+SystemInfo.graphicsDeviceName+" | "+SystemInfo.graphicsDeviceType+" | "+Debug.isDebugBuild);
        CustomUpdateManager.RegisterUpdate(new BenchmarkTick(), priority: 100,
            group: UpdateGroup.Interface, unscaledTime: true);
    }
    static object Get(object obj,string key) => obj.GetType().GetField(key,flags).GetValue(obj);
    static void Log(string s) => File.AppendAllText(Path.Combine(folder,"contexto.txt"),s+"\n");
    static void Tick()
    {
        try { Step(); }
        catch(Exception e) { Log(e.ToString()); Application.Quit(3); }
    }
    static void Step()
    {
        double now=Time.realtimeSinceStartupAsDouble;
        if (stage==0)
        {
            if (now-start<1) return;
            stage=1;
            SceneManager.LoadScene("SampleScene");
            return;
        }
        if (stage==1)
        {
            if(SceneManager.GetActiveScene().name!="SampleScene")return;
            game=UnityEngine.Object.FindFirstObjectByType<GameManager>();
            var tutorial=UnityEngine.Object.FindFirstObjectByType<TutorialManager>();
            if(game==null || tutorial==null) return;
            for(int i=0;i<30&&!game.CanPause;i++)tutorial.NextImage();
            if(!game.CanPause)throw new InvalidOperationException("No pudo finalizar el tutorial");
            var combat=Get(game,"combat");
            enemies=(EnemySystem)Get(combat,"enemies");waves=(WaveSystem)Get(combat,"waves");
            body=((CarController)Get(game,"carController")).Body;
            var begin=typeof(WaveSystem).GetMethod("StartWave",flags);
            const int fourthWaveIndex = 3;
            begin.Invoke(waves, new object[] { fourthWaveIndex });
            if (rapid)
            {
                var settings = (WaveSettings[])Get(waves, "waves");
                WaveSettings wave = settings[fourthWaveIndex];
                for (int i = enemies.ActiveCount; i < wave.EnemyCount; i++)
                    enemies.Spawn(wave.SpeedMultiplier, wave.EnemyHealth);
            }
            width=Screen.width;height=Screen.height;
            Log("wave="+((int)Get(waves,"currentWave")+1)+" mode="+(rapid?"preload":"natural")+" resolution="+width+"x"+height+" quality="+QualitySettings.names[QualitySettings.GetQualityLevel()]+" vSync="+QualitySettings.vSyncCount+" targetFPS="+Application.targetFrameRate);
            // El benchmark mide CPU, draw calls y memoria asignada en la misma oleada.
            mainThread=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread");
            drawCalls=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
            gcAlloc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            Log("counter valid cpu="+mainThread.Valid+" draws="+drawCalls.Valid+" gc="+gcAlloc.Valid);
            previous=now;stage=2;return;
        }
        if(stage==3)
        {
            if(now-end<1.5)return;
            stage=4;Application.Quit();return;
        }
        if(stage!=2)return;
        int active=enemies.ActiveCount;
        bool ten=active==10 && game.CanPause;
        if(active!=lastActive){Log("time="+(now-start).ToString("F3",inv)+" active="+active);lastActive=active;}
        if(ten && priorTen)
        {
            if(count==0){initialPos=body.position;startSample=previous;}
            frame[count]=Time.frameCount;
            wallMs[count]=(now-previous)*1000;
            cpuNs[count]=mainThread.Valid && mainThread.Count>0?mainThread.LastValue:-1;
            draw[count]=drawCalls.Valid && drawCalls.Count>0?drawCalls.LastValue:-1;
            gc[count]=gcAlloc.Valid && gcAlloc.Count>0?gcAlloc.LastValue:-1;
            count++;
        }
        previous=now;priorTen=ten;
        if(count==Limit || (count>=600 && now-startSample>=5) || (count>0 && !ten) || !game.CanPause || now-start>95)
        {
            string report="sample="+count+" enemiesEnd="+active+" waveEnd="+((int)Get(waves,"currentWave")+1)+" gameEnabled="+game.CanPause+" displ_m="+(body.position-initialPos).magnitude.ToString("F2",inv);
            Log(report);
            mainThread.Dispose();gcAlloc.Dispose();drawCalls.Dispose();
            using(var writer=new StreamWriter(Path.Combine(folder,"frames.csv"),false,new UTF8Encoding(false)))
            {
                writer.WriteLine("frame,wall_ms,main_ns,gc_bytes,draw_calls");
                for(int i=0;i<count;i++)writer.WriteLine(string.Format(inv,"{0},{1:F5},{2},{3},{4}",frame[i],wallMs[i],cpuNs[i],gc[i],draw[i]));
            }
            #if UNITY_ANDROID
            ScreenCapture.CaptureScreenshot("punto18-" + (rapid ? "preload" : "natural") + "/oleada4-android.png");
            #else
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"oleada4-windows.png"));
            #endif
            stage=3;end=now;
        }
    }
}
#endif
