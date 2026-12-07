using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class DealerSetup
{
    const string Scene = "Assets/Scenes/Garaj.unity";
    const string Data = "Assets/Resources/DealerCatalog.asset";
    const string Third = "Assets/ThirdParty/";
    const string Version = "setup-05";
    static DealerSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists("Library/GarajHikayesi-" + Version) || AssetDatabase.LoadAssetAtPath<DealerCatalog>(Data)==null)
                Prepare();
            if (!Application.isBatchMode && EditorSceneManager.GetActiveScene().path == "")
                EditorSceneManager.OpenScene(Scene);
        };
    }
    [MenuItem("Garaj Hikâyesi/Sahneyi hazırla")]
    public static void Prepare()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets","Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Generated")) AssetDatabase.CreateFolder("Assets","Generated");
        string q=Third+"Quaternius/";
        var p = AssetDatabase.LoadAssetAtPath<DealerCatalog>(Data);
        if (p == null) { p = ScriptableObject.CreateInstance<DealerCatalog>(); AssetDatabase.CreateAsset(p,Data); }
        p.cars = new [] { FBXs(Third+"Kenney/Car/","hatchback-sports")[0], FBXs(q,"Sedan")[0], FBXs(q,"SUV")[0], FBXs(q,"Sport")[0] };
        p.buildings = FBXs(Third+"Kenney/Suburban/","building-type-a","building-type-d","building-type-e","building-type-l");
        p.industrial = FBXs(Third+"Kenney/Industrial/","building-b","building-d","building-j","building-m","building-r","shipping-container-a");
        p.trees = FBXs(Third+"Kenney/Suburban/","tree-large","tree-small");
        p.props = FBXs(Third+"Kenney/Car/","cone","cone-flat","debris-tire","box");
        p.suburbanPalette=Texture("Kenney/Suburban/SuburbanPalette.png");
        p.industrialPalette=Texture("Kenney/Industrial/IndustrialPalette.png");
        p.propPalette=Texture("Kenney/Car/CarPalette.png");
        p.sportPalette=Texture("Quaternius/SportAtlas.png");
        p.asphalt=Texture("PolyHaven/Asphalt.jpg");
        var normalPath=Third+"PolyHaven/AsphaltNormal.jpg";
        var normalImporter=AssetImporter.GetAtPath(normalPath) as TextureImporter;
        if (normalImporter != null && normalImporter.textureType != TextureImporterType.NormalMap)
        {
            normalImporter.textureType=TextureImporterType.NormalMap;
            normalImporter.SaveAndReimport();
        }
        p.asphaltNormal=Texture("PolyHaven/AsphaltNormal.jpg");
        p.concrete=Texture("PolyHaven/Concrete.jpg");
        p.sky=Texture("PolyHaven/Sky.hdr");
        p.surfaceShader=Shader.Find("Standard");
        PrepareShowroomShader(p.surfaceShader);
        p.skyShader=Shader.Find("Skybox/Panoramic");
        p.engine=Sound("Engine");
        p.engineLow=Sound("EngineLow");
        p.engineStart=Sound("EngineStart");
        string[] humans = {"Dealer","Customer"};
        p.peopleControllers = humans.Select(name=>MakeNpcController(q+name+".fbx",name)).ToArray();
        p.people = FBXs(q,humans);
        if(p.cars.Any(x=>x==null) || p.people.Any(x=>x==null) || p.peopleControllers.Any(x=>x==null))
            throw new InvalidOperationException("Hazır araç, karakter veya animasyon dosyaları bulunamadı.");
        EditorUtility.SetDirty(p);
        EditorBuildSettings.scenes=new []{new EditorBuildSettingsScene(Scene,true)};
        PlayerSettings.companyName="Garaj Hikâyesi";
        PlayerSettings.productName="Garaj Hikâyesi";
        PlayerSettings.defaultScreenWidth=1440;
        PlayerSettings.defaultScreenHeight=900;
        PlayerSettings.runInBackground=false;
        AssetDatabase.SaveAssets();
        File.WriteAllText("Library/GarajHikayesi-"+Version,Version);
    }
    // Keep the Standard shader variants that are assigned dynamically when the showroom is constructed.
    static void PrepareShowroomShader(Shader shader)
    {
        const string root="Assets/Resources/Showroom/Look/";
        var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(root+"FloorNormal.jpg");
        var surface=AssetDatabase.LoadAssetAtPath<Texture2D>(root+"FloorSurface.png");
        if (shader == null || normal == null || surface == null)
            throw new InvalidOperationException("Galeri doku paketi eksik.");
        foreach (bool withSurface in new[]{false,true})
        {
            var path="Assets/Resources/Showroom-"+(withSurface?"Pbr":"Normal")+".mat";
            var sample=AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sample==null)
            {
                sample=new Material(shader);
                AssetDatabase.CreateAsset(sample,path);
            }
            sample.SetTexture("_BumpMap",normal);
            sample.EnableKeyword("_NORMALMAP");
            if (withSurface)
            {
                sample.SetTexture("_MetallicGlossMap",surface);
                sample.SetTexture("_OcclusionMap",surface);
                sample.EnableKeyword("_METALLICGLOSSMAP");
            }
            EditorUtility.SetDirty(sample);
        }
    }
    static Texture2D Texture(string path)=>AssetDatabase.LoadAssetAtPath<Texture2D>(Third+path);
    static AudioClip Sound(string name)=>AssetDatabase.LoadAssetAtPath<AudioClip>(Third+"Sound/"+name+".wav");
    static GameObject[] FBXs(string path,params string[] names)=>names.Select(n=>AssetDatabase.LoadAssetAtPath<GameObject>(path+n+".fbx")).ToArray();
    static AnimatorController MakeNpcController(string fbx,string name)
    {
        var importer=AssetImporter.GetAtPath(fbx) as ModelImporter;
        if(importer==null) return null;
        bool settings=importer.animationType!=ModelImporterAnimationType.Generic || !importer.importAnimation;
        if(settings) { importer.animationType=ModelImporterAnimationType.Generic; importer.importAnimation=true; importer.SaveAndReimport(); }
        var copy=importer.clipAnimations;
        if(copy==null || copy.Length==0) copy=importer.defaultClipAnimations;
        if(copy.Any(c=>(c.name.EndsWith("Walk",StringComparison.OrdinalIgnoreCase) || c.name.EndsWith("Idle",StringComparison.OrdinalIgnoreCase))&&!c.loopTime))
        {
            foreach(var c in copy) if(c.name.EndsWith("Walk",StringComparison.OrdinalIgnoreCase)||c.name.EndsWith("Idle",StringComparison.OrdinalIgnoreCase)) {c.loopTime=true;c.loopPose=true;}
            importer.clipAnimations=copy;
            importer.SaveAndReimport();
        }
        var clips=AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToArray();
        AnimationClip Clip(string suffix)=>clips.FirstOrDefault(c=>c.name.EndsWith(suffix,StringComparison.OrdinalIgnoreCase));
        var idle=Clip("Idle"); var walk=Clip("Walk"); var react=Clip("Clapping")??Clip("Standing");
        if(idle==null || walk==null || react==null)
        {
            Debug.LogError("Klipler eksik: "+fbx+" ("+string.Join(", ", clips.Select(c=>c.name))+")");
            return null;
        }
        var path="Assets/Generated/"+name+".controller";
        if(AssetDatabase.LoadAssetAtPath<AnimatorController>(path)!=null) AssetDatabase.DeleteAsset(path);
        var a=AnimatorController.CreateAnimatorControllerAtPath(path);
        a.AddParameter("Walking",AnimatorControllerParameterType.Bool);
        a.AddParameter("React",AnimatorControllerParameterType.Trigger);
        var sm=a.layers[0].stateMachine;
        var i=sm.AddState("Idle"); i.motion=idle;
        var w=sm.AddState("Walk"); w.motion=walk;
        var r=sm.AddState("React"); r.motion=react;
        sm.defaultState=i;
        var toW=i.AddTransition(w); toW.hasExitTime=false; toW.duration=.13f; toW.AddCondition(AnimatorConditionMode.If,0,"Walking");
        var toI=w.AddTransition(i); toI.hasExitTime=false; toI.duration=.13f; toI.AddCondition(AnimatorConditionMode.IfNot,0,"Walking");
        var toR=sm.AddAnyStateTransition(r); toR.hasExitTime=false;toR.duration=.12f;toR.canTransitionToSelf=false;toR.AddCondition(AnimatorConditionMode.If,0,"React");
        var fromR=r.AddTransition(i);fromR.hasExitTime=true;fromR.exitTime=.85f;fromR.duration=.14f;
        return a;
    }
    [MenuItem("Garaj Hikâyesi/Garaj sahnesini aç")]
    public static void Open()=>EditorSceneManager.OpenScene(Scene);
    [MenuItem("Garaj Hikâyesi/Windows sürümünü oluştur")]
    public static void BuildWindows()
    {
        Prepare();
        Directory.CreateDirectory("Builds/Windows");
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{Scene}, locationPathName="Builds/Windows/GarajHikayesi.exe", target=BuildTarget.StandaloneWindows64
        });
        if(report.summary.result!=BuildResult.Succeeded) throw new Exception("Unity Windows derlemesi başarısız: "+report.summary.result);
    }
    [MenuItem("Garaj Hikâyesi/Web sürümünü oluştur")]
    public static void BuildWeb()
    {
        ConfigureWeb();
        string id=Guid.NewGuid().ToString("N");
        string temporaryBuild=Path.Combine("Builds", "WebGL-" + id);
        string zip=Path.Combine("Builds","GarajHikayesi-WebGL.zip");
        string pending=zip+"."+id;
        Directory.CreateDirectory(temporaryBuild);
        RunWebBuild(temporaryBuild);
        System.IO.Compression.ZipFile.CreateFromDirectory(temporaryBuild,pending,System.IO.Compression.CompressionLevel.Fastest,false);
        if(File.Exists(zip)) File.Replace(pending,zip,null);
        else File.Move(pending,zip);
        Debug.Log("GitHub Pages paketi: "+Path.GetFullPath(zip));
    }
    // The GameCI action sets -customBuildPath; direct batch invocations can set it too.
    public static void BuildWebCI()
    {
        string[] args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-customBuildPath");
        if(i<0 || i+1>=args.Length) throw new ArgumentException("-customBuildPath zorunlu.");
        ConfigureWeb();
        RunWebBuild(args[i+1]);
    }
    static void ConfigureWeb()
    {
        Prepare();
        // Pages cannot attach Brotli/gzip response headers: the loader decompresses itself.
        PlayerSettings.WebGL.compressionFormat=WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback=true;
        PlayerSettings.WebGL.dataCaching=true;
        PlayerSettings.WebGL.template="PROJECT:Garaj";
        PlayerSettings.WebGL.exceptionSupport=WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
    }
    static void RunWebBuild(string path)
    {
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{Scene}, locationPathName=path, target=BuildTarget.WebGL
        });
        if(report.summary.result!=BuildResult.Succeeded) throw new Exception("Unity WebGL derlemesi başarısız: "+report.summary.result);
    }
}
