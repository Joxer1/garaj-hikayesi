using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public sealed class DealerGame : MonoBehaviour
{
    [SerializeField] public DealerCatalog catalog;
    DealerMotion motion;
    DealerUI ui;
    DealerEconomy state;
    Camera eye;
    Transform player;
    readonly Dictionary<string, Transform> parked = new Dictionary<string, Transform>();
    readonly Dictionary<Transform, string> hits = new Dictionary<Transform, string>();
    readonly List<Transform> stock = new List<Transform>();
    readonly Vector3 start = new Vector3(-12.15f, .035f, -3.82f);
    Material asphalt, concrete, trim, paint, dirt;
    AudioSource engineSource, ignition;
    Animator clerk, client;
    Transform clientRoot;
    Transform demoCar;
    Vector3 demoStart;
    Quaternion demoRotation;
    float driveUntil, lastTalk, customerPhase, sampleAt;
    string focused;
    bool started;
    const string AppSave = "garaj-hikayesi-save-v1.json";
#if UNITY_WEBGL && !UNITY_EDITOR
    const string WebSave = "garage-hikayesi-v1";
    const string WebBackup = "garage-hikayesi-v1-backup";
#endif
    static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");
    string SavePath => Path.Combine(Application.persistentDataPath, AppSave);
    string BackupPath => SavePath + ".bak";
    static string Money(int amount) => amount.ToString("N0", TR) + " ₺";

    void Awake()
    {
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowDistance = 36;
#if UNITY_WEBGL && !UNITY_EDITOR
        QualitySettings.pixelLightCount = 1;
#endif
        QualitySettings.antiAliasing = 2;
        if (catalog == null) catalog = Resources.Load<DealerCatalog>("DealerCatalog");
        MakeLocation();
        player = new GameObject("Oyuncu").transform;
        player.SetPositionAndRotation(start, Quaternion.Euler(0, 52, 0));
        var cameraObject = new GameObject("Oyuncu Kamerası");
        eye = cameraObject.AddComponent<Camera>();
        eye.tag = "MainCamera";
        eye.nearClipPlane = .07f;
        eye.farClipPlane = 230;
        eye.fieldOfView = 68;
        eye.backgroundColor = new Color(.49f, .66f, .76f);
        cameraObject.AddComponent<AudioListener>();
        motion = player.gameObject.AddComponent<DealerMotion>();
        motion.Initialize(eye);
        motion.Interacted += Interact;
        motion.Teleport(start, Quaternion.Euler(0, 52, 0));
        ui = gameObject.AddComponent<DealerUI>();
        ui.Configure(NewCareer, LoadCareer, SaveAndTitle, HasSave);
        ui.ShowTitle();
        motion.SetPaused(true);
        state = DealerEconomy.NewGame();
        SyncStock();
    }
    bool HasSave()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return PlayerPrefs.HasKey(WebSave) || PlayerPrefs.HasKey(WebBackup);
#else
        return File.Exists(SavePath) || File.Exists(BackupPath);
#endif
    }
    void NewCareer()
    {
        state = DealerEconomy.NewGame();
        started = true;
        OnEnterGame();
        SaveCareer();
    }
    void LoadCareer()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        var slots = new [] { WebSave, WebBackup };
#else
        var slots = new [] { SavePath, BackupPath };
#endif
        foreach (string slot in slots)
        {
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                var raw = PlayerPrefs.GetString(slot, "");
#else
                var raw = File.Exists(slot) ? File.ReadAllText(slot) : "";
#endif
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var saved = JsonUtility.FromJson<DealerEconomy>(raw);
                if (saved == null || saved.market == null || saved.inventory == null || saved.day < 1 || saved.cash < 0 || saved.market.Exists(c => c == null) || saved.inventory.Exists(c => c == null)) continue;
                state = saved;
                started = true;
                OnEnterGame();
                return;
            }
            catch (Exception e) { Debug.LogWarning("Kayıt okunamadı: " + e.Message); }
        }
        ui.Toast("Sağlam kayıt bulunamadı. Yeni kariyer açabilirsin.", 5);
    }
    void SaveCareer()
    {
        if (!started) return;
        try
        {
            var json = JsonUtility.ToJson(state);
#if UNITY_WEBGL && !UNITY_EDITOR
            if (PlayerPrefs.HasKey(WebSave)) PlayerPrefs.SetString(WebBackup, PlayerPrefs.GetString(WebSave));
            PlayerPrefs.SetString(WebSave, json);
            PlayerPrefs.Save();
#else
            var tmp = SavePath + ".tmp";
            File.WriteAllText(tmp, json);
            if (File.Exists(SavePath)) File.Replace(tmp, SavePath, BackupPath);
            else File.Move(tmp, SavePath);
#endif
        }
        catch (Exception e)
        {
            Debug.LogWarning("Kayıt yazılamadı: " + e.Message);
            ui.Toast("Kayıt diske yazılamadı.", 5);
        }
    }
    void OnApplicationQuit() => SaveCareer();
    void SaveAndTitle()
    {
        if (motion.IsDriving) ReturnDrive(true);
        SaveCareer();
        motion.Teleport(start, Quaternion.Euler(0, 52, 0));
        ui.ShowTitle();
    }
    void OnEnterGame()
    {
        motion.Teleport(start, Quaternion.Euler(0,52,0));
        SyncStock();
        ui.ShowGame();
        ui.Toast("Ön avludaki araçları E ile incele. Galeri masası solda.");
    }

    void Update()
    {
        if (ui == null) return;
        if (motion.IsPaused != ui.BlocksControls) motion.SetPaused(ui.BlocksControls);
        if (motion.IsDriving)
        {
            if (engineSource != null)
            {
                float speed = motion.SpeedKph;
                engineSource.pitch = .77f + Mathf.Clamp01(speed / 92) * .88f;
                engineSource.volume = .21f + Mathf.Clamp01(speed / 70) * .27f;
            }
            if (Time.unscaledTime >= driveUntil && !ui.BlocksControls)
            {
                ReturnDrive(true);
                ui.Toast("Test sürüşü tamamlandı.");
            }
        }
        if (Time.unscaledTime >= sampleAt)
        {
            sampleAt = Time.unscaledTime + .075f;
            focused = motion.IsDriving || ui.BlocksControls ? null : FindTarget();
            string prompt = motion.IsDriving ? Mathf.RoundToInt(motion.SpeedKph) + " km/sa  •  E  Testi bitir  •  C  Kamera" :
                focused == "$desk" ? "E  Galeri masası" : focused == "$client" ? "E  Alıcıyla konuş" :
                focused != null && state.Find(focused) != null ? "E  " + state.Find(focused).model : "";
            string goal = state.sold != 0 ? "Satış: " + state.sold + "  •  İtibar: " + state.reputation + "  •  Galeri: " + state.inventory.Count + "/" + state.Capacity :
                state.inventory.Count == 0 ? "Bir araç seç, incele ve satıcıyla pazarlık et." : "Aracı hazırla, alıcıdan teklif al ve ilk satışını yap.";
            ui.SetHud(state.cash, state.day, goal, prompt);
        }
        if (clientRoot != null && !ui.BlocksControls)
        {
            customerPhase = (customerPhase + Time.deltaTime / 12) % 4f;
            Vector3 a = new Vector3(-2.20f,0,.96f), b = new Vector3(-7.05f,0,3.05f);
            bool moving = customerPhase < 1f || (customerPhase > 2f && customerPhase < 3f);
            float pos = customerPhase < 1f ? customerPhase : customerPhase < 2f ? 1f : 3f - customerPhase;
            clientRoot.position = Vector3.Lerp(a,b,Mathf.Clamp01(pos));
            Vector3 heading = moving ? (customerPhase < 1f ? b-a : a-b) : (pos>0.5f ? Vector3.forward : Vector3.left);
            clientRoot.rotation = Quaternion.Slerp(clientRoot.rotation,Quaternion.LookRotation(heading),Time.deltaTime*5);
            if (Time.time > lastTalk && client != null && client.runtimeAnimatorController != null) client.SetBool("Walking", moving);
        }
    }
    string FindTarget()
    {
        if (!Physics.Raycast(motion.LookRay, out RaycastHit hit, 4.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return null;
        Transform t = hit.collider.transform;
        while (t != null) { if (hits.TryGetValue(t, out string id)) return id; t = t.parent; }
        return null;
    }
    void Interact()
    {
        if (ui.BlocksControls) return;
        if (motion.IsDriving) { ReturnDrive(); return; }
        string id = FindTarget();
        if (id == "$desk") ShowDesk();
        else if (id == "$client") ShowBuyer();
        else if (id != null) ShowCar(id);
    }
    void Speak(Animator actor)
    {
        if (actor == null || actor.runtimeAnimatorController == null) return;
        actor.SetBool("Walking", false);
        actor.SetTrigger("React");
        lastTalk = Time.time + 2;
    }
    void ShowDesk()
    {
        Speak(clerk);
        var options = new List<DealerUI.Option>();
        foreach (var c in state.inventory)
        {
            string id = c.id;
            options.Add(new DealerUI.Option(c.model, () => ShowCar(id), true, "Satın alınan araç · " + Money(c.acquiredPrice)));
        }
        options.Add(new DealerUI.Option("Alıcı tekliflerine bak", ShowBuyer, state.inventory.Count > 0));
        options.Add(new DealerUI.Option("Galeriyi büyüt", () => Apply(state.DealerUpgrade(), ShowDesk, true), state.UpgradeCost > 0 && state.cash >= state.UpgradeCost, state.UpgradeCost > 0 ? Money(state.UpgradeCost) : "En yüksek seviye"));
        options.Add(new DealerUI.Option("Ertesi güne geç", () => ui.ShowPanel("Günü kapat", "Yarın yeni araçlar ve yeni alıcı teklifleri gelir. Garajdaki araçlar kalır.", new []{
            new DealerUI.Option("Yeni güne başla", () => Apply(state.DealerNextDay(), ui.ShowGame, true)),
            new DealerUI.Option("Geri dön", ShowDesk)
        })));
        options.Add(new DealerUI.Option("Kaydet", () => { SaveCareer(); ui.Toast("Kariyer kaydedildi."); }));
        ui.ShowPanel("Galeri masası", "Araçlar " + state.inventory.Count + "/" + state.Capacity + " · İtibar " + state.reputation + " · Toplam satış " + state.sold, options);
    }
    void ShowBuyer()
    {
        Speak(client);
        var options = new List<DealerUI.Option>();
        foreach (var c in state.inventory)
        {
            string id = c.id;
            options.Add(new DealerUI.Option(c.model, () => ShowCar(id), true, c.offerPrice == 0 ? "Alıcıdan teklif iste" : "Teklif: " + Money(c.offerPrice)));
        }
        options.Add(new DealerUI.Option("Galeri masası", ShowDesk));
        ui.ShowPanel("Alıcı", state.inventory.Count == 0 ? "Satışta araban olunca tekrar uğra." : "Temiz ve bakımlı bir araç için daha iyi teklif veririm.", options);
    }
    void ShowCar(string id)
    {
        DealerCar c = state.Find(id);
        if (c == null) { ui.ShowGame(); return; }
        bool owned = state.inventory.Contains(c);
        string info = c.mileage.ToString("N0", TR) + " km · " + c.body + "\n";
        info += (c.inspected || owned) ? "Kondisyon %" + c.condition + " · Temizlik %" + c.cleanliness + " · Piyasa " + Money(state.Estimate(c)) : "Ekspertiz yaparak aracın gerçek durumunu öğren.";
        info += "\n" + (owned ? "Alış: " + Money(c.acquiredPrice) : "Satıcı: " + c.seller + " · İstenen: " + Money(c.CurrentPrice));
        var options = new List<DealerUI.Option>();
        options.Add(new DealerUI.Option("Test sürüşü", () => BeginDrive(id), parked.ContainsKey(id), "90 saniye · E ile erken bitir"));
        if (owned)
        {
            var repair = state.RepairCost(c); var clean = state.CleanCost(c);
            options.Add(new DealerUI.Option("Tamir ettir", () => Apply(state.DealerRepair(id), () => ShowCar(id)), repair > 0 && state.cash >= repair, Money(repair)));
            options.Add(new DealerUI.Option("Aracı yıkat", () => Apply(state.DealerClean(id), () => ShowCar(id)), clean > 0 && state.cash >= clean, Money(clean)));
            if (c.offerPrice == 0) options.Add(new DealerUI.Option("Alıcıdan teklif iste", () => { Speak(client); Apply(state.DealerRequestOffer(id), () => ShowCar(id)); }));
            else options.Add(new DealerUI.Option("Teklifi kabul et", () => Apply(state.DealerSell(id), ui.ShowGame, true), true, Money(c.offerPrice)));
        }
        else
        {
            options.Add(new DealerUI.Option("Ekspertiz yap", () => Apply(state.DealerInspect(id), () => ShowCar(id)), !c.inspected));
            options.Add(new DealerUI.Option("Pazarlık et", () => HaggleOptions(id), c.negotiationAttempts < DealerEconomy.MaxNegotiationAttempts));
            options.Add(new DealerUI.Option("Satın al", () => Apply(state.DealerBuy(id), ui.ShowGame, true), state.cash >= c.CurrentPrice && state.inventory.Count < state.Capacity, Money(c.CurrentPrice)));
        }
        options.Add(new DealerUI.Option("Kapat", ui.ShowGame));
        ui.ShowPanel(c.model, info, options);
    }
    void HaggleOptions(string id)
    {
        var c = state.Find(id);
        if (c == null) return;
        var options = new List<DealerUI.Option>();
        foreach (int pct in new [] { 97, 93, 88, 82 })
        {
            int price = (int)(c.CurrentPrice * (long)pct / 100 / 25 * 25);
            options.Add(new DealerUI.Option("Teklif ver: " + Money(price), () => { Speak(clerk); Apply(state.DealerHaggle(id, price), () => ShowCar(id)); }));
        }
        options.Add(new DealerUI.Option("Vazgeç", () => ShowCar(id)));
        ui.ShowPanel("Pazarlık", c.model + " · İstenen " + Money(c.CurrentPrice) + "\nKalan deneme: " + Math.Max(0, DealerEconomy.MaxNegotiationAttempts - c.negotiationAttempts), options);
    }
    void Apply(DealerResult result, Action then, bool rebuild = false)
    {
        // A declined offer can still use a negotiation attempt.
        SaveCareer();
        if (rebuild && result.ok) SyncStock();
        then();
        ui.Toast(result.message, 3.6f);
    }
    void BeginDrive(string id)
    {
        if (!parked.TryGetValue(id, out Transform unit)) return;
        demoStart = unit.position;
        demoRotation = unit.rotation;
        if (!motion.EnterVehicle(unit, unit.position + unit.right * -1.8f))
        {
            ui.Toast("Araç şu anda sürüşe hazır değil.");
            return;
        }
        demoCar = unit;
        driveUntil = Time.unscaledTime + 90;
        if (catalog != null)
        {
            if (!unit.gameObject.TryGetComponent<AudioSource>(out engineSource))
                engineSource = unit.gameObject.AddComponent<AudioSource>();
            engineSource.spatialBlend = .72f;
            engineSource.minDistance = 2;
            engineSource.maxDistance = 21;
            engineSource.loop = true;
            engineSource.clip = catalog.engineLow != null ? catalog.engineLow : catalog.engine;
            if (engineSource.clip != null) engineSource.Play();
            ignition = unit.Find("Motor sesi")?.GetComponent<AudioSource>();
            if (ignition == null)
            {
                var node = new GameObject("Motor sesi");
                node.transform.SetParent(unit, false);
                ignition = node.AddComponent<AudioSource>();
                ignition.spatialBlend = .7f;
                ignition.minDistance = 2;
                ignition.maxDistance = 18;
            }
            if (catalog.engineStart != null) ignition.PlayOneShot(catalog.engineStart, .45f);
        }
        ui.ShowGame();
    }
    void ReturnDrive(bool force = false)
    {
        if (!motion.IsDriving || demoCar == null) return;
        Transform unit = demoCar;
        if (force) { var rb = unit.GetComponent<Rigidbody>(); if (rb != null) { rb.position = demoStart; rb.rotation = demoRotation; } unit.SetPositionAndRotation(demoStart, demoRotation); Physics.SyncTransforms(); }
        motion.ExitVehicle();
        if (motion.IsDriving) { ui.Toast("Kapının önü kapalı, biraz ilerle."); return; }
        if (engineSource != null) engineSource.Stop();
        if (ignition != null) ignition.Stop();
        unit.SetPositionAndRotation(demoStart, demoRotation);
        var body = unit.GetComponent<Rigidbody>();
        if (body != null) { body.position = demoStart; body.rotation = demoRotation; }
        motion.Teleport(demoStart + Vector3.left * 1.9f + Vector3.up * .035f, Quaternion.Euler(0,90,0));
        Physics.SyncTransforms();
        demoCar = null;
    }
    void MakeLocation()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.69f,.67f,.64f);
        RenderSettings.ambientEquatorColor = new Color(.50f,.44f,.39f);
        RenderSettings.ambientGroundColor = new Color(.33f,.26f,.20f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 75;
        RenderSettings.fogEndDistance = 174;
        RenderSettings.fogColor = new Color(.80f,.70f,.60f);
        var sunset = Resources.Load<Texture2D>("Showroom/Look/SunsetSky");
        if (catalog != null && (sunset != null || catalog.sky != null))
        {
            Shader s = catalog.skyShader != null ? catalog.skyShader : Shader.Find("Skybox/Panoramic");
            if (s != null)
            {
                var sky = new Material(s);
                sky.SetTexture("_MainTex", sunset != null ? sunset : catalog.sky);
                sky.SetColor("_Tint",new Color(.56f,.50f,.455f));
                sky.SetFloat("_Exposure", .97f);
                sky.SetFloat("_Rotation", 148);
                RenderSettings.skybox = sky;
            }
        }
        var sun = new GameObject("İkindi güneşi").AddComponent<Light>();
        sun.type = LightType.Directional;
        // A single shadow source: low sunlight crosses the tall south windows onto the concrete.
        sun.transform.rotation = Quaternion.Euler(24, 23, 0);
        sun.intensity = 1.58f;
        sun.color = new Color(1,.755f,.505f);
        sun.shadowStrength = .82f;
        sun.shadowBias = .043f;
        sun.shadowNormalBias = .27f;
        sun.shadows = LightShadows.Soft;
        RenderSettings.sun = sun;
        asphalt = Mat(new Color(.74f,.72f,.69f), catalog?.asphalt, new Vector2(8, 16));
        if(catalog != null && catalog.asphaltNormal != null && asphalt.HasProperty("_BumpMap"))
        {
            asphalt.SetTexture("_BumpMap",catalog.asphaltNormal);
            asphalt.SetTextureScale("_BumpMap",new Vector2(8,16));
            asphalt.SetFloat("_BumpScale",.73f);
            asphalt.EnableKeyword("_NORMALMAP");
        }
        concrete = Mat(new Color(.76f,.74f,.71f), catalog?.concrete, new Vector2(12, 8));
        trim = Mat(new Color(.19f,.24f,.27f));
        paint = Mat(new Color(.91f,.79f,.36f));
        dirt = Mat(new Color(.36f,.37f,.26f));
        Floor("Arazi", new Vector3(0,-.21f,38), new Vector3(240,.2f,240), dirt);
        Floor("Galeri avlusu", new Vector3(0,-.07f,8), new Vector3(37,.14f,33), concrete);
        Floor("Ana yol", new Vector3(24,-.08f,18), new Vector3(12,.15f,135), asphalt);
        Floor("Deneme rotası", new Vector3(3,-.105f,39), new Vector3(13,.17f,78), asphalt);
        Floor("Yan yol bağlantısı", new Vector3(13,-.10f,47), new Vector3(34,.17f,8), asphalt);
        for (int i = 0; i < 22; i++)
            Floor("Kesikli yol çizgisi", new Vector3(24,.004f,-43+i*5.4f), new Vector3(.13f,.006f,2.25f), paint, false);
        for (int i=0;i<10;i++)
        {
            float x = 1.4f + i*3.5f;
            Floor("Park çizgisi", new Vector3(x,.008f,9), new Vector3(.10f,.01f,5.9f), paint, false);
            Floor("Park çizgisi", new Vector3(x,.008f,18), new Vector3(.10f,.01f,5.9f), paint, false);
        }
        Floor("Avlu sınırı", new Vector3(-16.7f, .32f, 9), new Vector3(.44f,.64f,35), trim);
        var bmat=Mat(Color.white,catalog?.suburbanPalette);
        var imat=Mat(Color.white,catalog?.industrialPalette);
        var pmat=Mat(Color.white,catalog?.propPalette);
        for (int i=0;i<6;i++) AddPiece(catalog?.buildings,i, new Vector3(i<3 ? 36f : -29f,0,-12 + (i%3)*24), (i<3 ? -90 : 90), 7.5f, bmat, true);
        AddPiece(catalog?.industrial, 0, new Vector3(-11.4f,0,16.4f), 90, 6.4f, imat, true);
        AddPiece(catalog?.industrial, 1, new Vector3(-19.5f,0,23), 90, 7.5f, imat, true);
        AddPiece(catalog?.industrial, 2, new Vector3(38,0,48), -90, 8.5f, imat, true);
        AddPiece(catalog?.industrial, 3, new Vector3(-15,0,62), 90, 8.5f, imat, true);
        for (int i=0;i<25;i++)
        {
            float side = i%2==0 ? 1 : -1;
            AddPiece(catalog?.trees,i,new Vector3(side*(34 + 4*Mathf.Sin(i*2.3f)),0,-31+i*4.65f), i*35, 3.7f + .48f*(i%4),bmat,false);
        }
        AddPiece(catalog?.props,0,new Vector3(.64f,0,34),0,2.4f,pmat,false);
        AddPiece(catalog?.props,0,new Vector3(5.35f,0,34),0,2.4f,pmat,false);
        AddPiece(catalog?.props,2,new Vector3(-13.1f,0,8.2f),124,1.3f,pmat,false);
        AddPiece(catalog?.industrial,5,new Vector3(-13.4f,0,23.5f),0,5.5f,imat,true);
        MakeShowroom();
        Label("İKİNCİ EL  /  PAZAR",new Vector3(6,2.12f,4.65f),0,.13f);
        Label("GALERİ STOKU",new Vector3(6,2.12f,13.45f),0,.13f);
    }
    void MakeShowroom()
    {
        // The stock and market stay in SyncStock's exterior bays. This is a walk-in sales office, not a second car park.
        var room=new GameObject("Garaj Hikâyesi • satış ofisi");
        var olive=ShowroomSurface("WallSkirtColor","Wall",Color.white,new Vector2(4.5f,1),.19f,.50f);
        var upper=ShowroomSurface("WallColor","Wall",Color.white,new Vector2(4.5f,1),.23f,.53f);
        var iron=ShowroomSurface("IronColor",null,Color.white,Vector2.one,.32f,0,.32f);
        var wood=ShowroomSurface("WoodColor","Wood",new Color(.95f,.88f,.76f),new Vector2(1.3f,.70f),.51f,.47f);
        var walnut=ShowroomSurface("WoodColor","Wood",new Color(.67f,.56f,.44f),new Vector2(1.2f,.61f),.43f,.28f);
        var leather=ShowroomSurface("LeatherColor","Leather",Color.white,new Vector2(1.2f,1.2f),.36f,.46f);
        var linen=Mat(new Color(.62f,.50f,.34f));
        var cream=Mat(new Color(.78f,.72f,.57f));
        var slab=ShowroomSurface("FloorColor","Floor",Color.white,new Vector2(2.35f,2.42f),.63f,.40f);
        var soffit=new Material(walnut) { mainTextureScale=new Vector2(2.8f,2.5f) };
        soffit.SetTextureScale("_BumpMap",soffit.mainTextureScale);
        soffit.SetTextureScale("_MetallicGlossMap",soffit.mainTextureScale);
        // An explicit unlit pass keeps the windows transparent in WebGL without
        // depending on a dynamically selected Standard shader variant.
        var glassShader=Resources.Load<Shader>("Showroom/Look/ShowroomGlass");
        var glass=glassShader != null ? new Material(glassShader) : Mat(Color.clear);
        glass.color=new Color(.74f,.82f,.80f,.055f);
        var lit=Mat(new Color(1,.84f,.55f));
        lit.EnableKeyword("_EMISSION"); lit.SetColor("_EmissionColor",new Color(1.1f,.66f,.29f)*1.08f);
        var screen=Mat(new Color(.19f,.28f,.23f));
        screen.EnableKeyword("_EMISSION"); screen.SetColor("_EmissionColor",new Color(.065f,.14f,.092f));
        var creamRug=Mat(new Color(.40f,.33f,.226f));
        var ochre=Mat(new Color(.77f,.475f,.115f));
        var galleryGlass = new Material(glass);
        var detailBatches = new Dictionary<Material,List<GameObject>>();
        GameObject Part(string name,float x,float y,float z,float w,float h,float d,Material mat,bool solid=false)
        {
            var piece=Floor(name,new Vector3(x,y,z),new Vector3(w,h,d),mat,solid);
            piece.transform.SetParent(room.transform,true);
            if (mat == glass || mat == galleryGlass)
            {
                var pane=piece.GetComponent<Renderer>();
                pane.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                pane.receiveShadows=false;
                pane.enabled=glassShader != null;
            }
            if (!solid && (name == "Izgara dişi" || name == "Tavan lambrisi" ||
                          name == "Armatür askısı" || name == "Sıcak çift tüplü armatür" ||
                          name == "Kepenk üst cam dikmesi" || name.StartsWith("Pencere çelik",StringComparison.Ordinal)))
            {
                if (!detailBatches.TryGetValue(mat,out var parts)) detailBatches[mat] = parts = new List<GameObject>();
                parts.Add(piece);
            }
            return piece;
        }
        void Wall(float x,float z,float width,float depth)
        {
            Part("Yeşil duvar",x,.75f,z,width,1.50f,depth,olive,true);
            Part("Üst duvar",x,2.51f,z,width,2.02f,depth,upper,true);
            Part("Sarı şerit",x,1.46f,z,width+.022f,.115f,depth+.022f,ochre);
        }
        Part("Atölye betonu", -9.66f,.007f,-.13f,12.24f,.016f,12.7f,slab);
        Part("Tavan", -9.65f,3.58f,-.10f,12.36f,.17f,12.8f,soffit,true);
        Wall(-15.86f,-.1f,.2f,12.8f);
        Wall(-9.68f,6.29f,12.32f,.20f);
        Part("Cam önü alçak duvar",-9.66f,.38f,-6.40f,12.32f,.76f,.20f,olive,true);
        Part("Cam üstü kiriş",-9.66f,3.27f,-6.40f,12.32f,.50f,.20f,iron,true);
        Part("Tek parça yan cam çarpışması",-9.71f,1.91f,-6.39f,12.09f,2.39f,.025f,galleryGlass,true);
        for(int i=0;i<=10;i++)
        {
            float x=-15.74f+i*1.207f;
            Part("Pencere çelik dikmesi",x,1.91f,-6.375f,.088f,2.42f,.16f,iron);
        }
        for(int i=0;i<3;i++)
            Part("Pencere çelik yatay kayıt",-9.71f,.82f+i*1.07f,-6.34f,12.13f,.065f,.15f,iron);
        Part("Pencere eşiği",-9.71f,.764f,-6.325f,12.15f,.067f,.30f,iron);
        // Street-facing entrance: almost five metres clear, full-height shop windows on both sides.
        foreach(float z in new[]{-4.15f,4.86f})
        {
            float span=z<0?4.26f:2.78f;
            Part("Cephe alçak kaidesi",-3.54f,.36f,z,.21f,.72f,span,olive,true);
            Part("Park manzarası camı",-3.53f,1.88f,z,.027f,2.32f,span-.06f,glass,true);
            Part("Vitrin yatay kayıt",-3.51f,1.59f,z,.11f,.06f,span,iron);
        }
        foreach(float z in new[]{-6.36f,-4.15f,-2.02f,3.46f,4.86f,6.23f})
            Part("Cephe çelik dikmesi",-3.54f,1.77f,z,.22f,3.54f,.13f,iron,true);
        Part("Sürgülü kapı üst kutusu",-3.50f,3.26f,-.07f,.46f,.53f,12.66f,iron,true);
        for(int i=0;i<5;i++) Part("Yukarı toplanmış kepenk çıtası",-3.47f,3.04f+i*.075f,.72f,.19f,.047f,5.34f,walnut);
        Part("Kepenk üst camı",-3.48f,2.64f,.72f,.035f,.49f,5.23f,glass);
        Part("Kepenk üst cam alt traversi",-3.48f,2.375f,.72f,.16f,.085f,5.35f,iron);
        for(int i=0;i<5;i++) Part("Kepenk üst cam dikmesi",-3.48f,2.65f,-1.86f+i*1.285f,.12f,.58f,.062f,iron);
        Part("Düz giriş eşiği",-3.49f,.014f,.72f,1.02f,.024f,5.35f,iron);
        Part("Yağmur ızgarası tabanı",-2.91f,.01f,.73f,.24f,.015f,5.25f,iron);
        for(int i=0;i<23;i++) Part("Izgara dişi",-2.91f,.021f,-1.69f+i*.22f,.196f,.014f,.035f,walnut);
        // Warm fixtures: two unshadowed lights; daylight remains the only shadow caster.
        for(int i=0;i<5;i++) Part("Tavan kirişi",-9.68f,3.39f,-5.39f+2.64f*i,12.26f,.17f,.16f,iron);
        for(int i=0;i<12;i++) Part("Tavan lambrisi",-15.13f+i*.99f,3.495f,-.10f,.042f,.040f,12.56f,wood);
        for(int i=0;i<3;i++) Part("Taşıyıcı tavan profili",-14.35f+i*4.45f,3.415f,-.10f,.21f,.147f,12.40f,iron);
        foreach(var p in new[]{new Vector3(-7.05f,3.27f,3.94f),new Vector3(-10.50f,3.27f,-2.85f),
                               new Vector3(-6.15f,3.27f,-3.16f),new Vector3(-13.14f,3.27f,3.49f)})
        {
            Part("Endüstriyel armatür",p.x,3.275f,p.z,1.53f,.11f,.32f,iron);
            foreach(float side in new[]{-.53f,.53f})
                Part("Armatür askısı",p.x+side,3.387f,p.z,.031f,.18f,.031f,iron);
            foreach(float side in new[]{-.069f,.069f})
                Part("Sıcak çift tüplü armatür",p.x,3.205f,p.z+side,1.375f,.034f,.078f,lit);
        }
        foreach(var p in new[]{new Vector3(-7.45f,2.93f,3.12f),new Vector3(-10.15f,2.99f,-2.37f)})
        {
            var lamp=new GameObject("Sıcak galeri ışığı").AddComponent<Light>();
            lamp.transform.SetParent(room.transform,false); lamp.transform.position=p;
            lamp.type=LightType.Point;lamp.range=6.4f;lamp.intensity=1.38f;
#if UNITY_WEBGL && !UNITY_EDITOR
            lamp.renderMode=LightRenderMode.ForceVertex;
#endif
            lamp.color=new Color(1f,.78f,.53f);lamp.shadows=LightShadows.None;
        }
        // Accessible desk, with the same interaction identifier and NPCs as before.
        var counter=Part("Satış masası", -7.22f,.43f,4.54f,2.62f,.86f,.92f,wood,true);
        hits[counter.transform]="$desk";
        var top=Part("Satış masası tezgâhı",-7.22f,.91f,4.53f,2.78f,.115f,1.04f,walnut,true);
        hits[top.transform]="$desk";
        Part("Masa alt lambri",-7.22f,.16f,4.065f,2.52f,.17f,.032f,walnut);
        for(int i=0;i<3;i++) Part("Masa paneli",-8.04f+i*.82f,.47f,4.074f,.72f,.48f,.031f,wood);
        // Compact period terminal built from the same spare rectangular shapes as the room.
        Part("Terminal kasa",-6.61f,1.18f,4.52f,.41f,.35f,.36f,cream);
        Part("Terminal ekranı",-6.61f,1.19f,4.702f,.32f,.245f,.027f,screen);
        Part("Terminal kaide",-6.61f,.99f,4.54f,.34f,.055f,.30f,iron);
        Part("Klavye",-6.61f,.979f,4.80f,.34f,.025f,.13f,cream);
        for(int i=0;i<4;i++) Part("Sözleşme dosyası",-7.96f,.977f+i*.031f,4.48f,.34f,.024f,.26f,i%2==0?cream:olive);
        Part("Tabela çerçevesi",-7.29f,2.625f,6.136f,2.67f,.99f,.133f,walnut);
        Part("Tabelada pirinç kenar",-7.29f,2.625f,6.052f,2.54f,.88f,.038f,ochre);
        Part("Koyu tabela yüzeyi",-7.29f,2.625f,6.025f,2.49f,.83f,.031f,iron);
        Label("GARAJ",new Vector3(-7.29f,2.778f,6.002f),0,.062f);
        Label("HİKÂYESİ",new Vector3(-7.29f,2.474f,6.002f),0,.062f);
        Part("Anahtarlık panosu",-5.04f,1.76f,6.13f,.94f,.62f,.12f,wood);
        for(int i=0;i<7;i++)
        {
            float x=-5.36f+(i%4)*.21f, y=1.86f-(i/4)*.26f;
            Part("Anahtar kancası",x,y+.055f,6.04f,.061f,.034f,.055f,iron);
            Part("Anahtar etiketi",x,y-.014f,6.04f,.070f,.104f,.025f,i%2==0?cream:paint);
        }
        Part("Dosya dolabı",-4.55f,.83f,5.79f,.61f,1.65f,.66f,iron,true);
        for(int i=0;i<4;i++)
        {
            float y=.26f+i*.36f;
            Part("Dosya çekmecesi",-4.55f,y,5.447f,.53f,.32f,.043f,upper);
            Part("Dosya çekmece kulbu",-4.55f,y+.09f,5.412f,.153f,.033f,.038f,cream);
        }
        Part("Bekleme köşesi halısı",-12.64f,.025f,4.86f,3.65f,.02f,2.22f,creamRug);
        for (int i=0;i<9;i++)
            Part("Halı çizgisi",-14.18f+i*.39f,.037f,4.86f,.035f,.005f,2.06f,linen);
        var guestChair=Resources.Load<GameObject>("Showroom/GuestChair");
        var plantPrefab=Resources.Load<GameObject>("Showroom/OfficePlant");
        if(plantPrefab!=null)
        {
            var plantAtlas=Resources.Load<Texture2D>("Showroom/OfficePlantAtlas");
            var plantMat=Mat(Color.white,plantAtlas);
            var plant=Instantiate(plantPrefab,new Vector3(-14.89f,0,5.62f),Quaternion.identity,room.transform);
            var plantBounds=NormalizeFloor(plant);
            if(plantBounds.size.y>.01f) {plant.transform.localScale*=1.27f/plantBounds.size.y;NormalizeFloor(plant);}
            if(plantAtlas!=null)
                foreach(var renderer in plant.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial=plantMat;
        }
        foreach(float x in new[]{-13.82f,-11.57f})
        {
            // Ready-made Quaternius furniture, fitted to the showroom and recolored.
            if(guestChair!=null)
            {
                var seat=Instantiate(guestChair,new Vector3(x,0,5.51f),Quaternion.Euler(0,180,0),room.transform);
                var b=NormalizeFloor(seat);
                if(b.size.y>.10f) {seat.transform.localScale*=.89f/b.size.y; NormalizeFloor(seat);}
                foreach(var renderer in seat.GetComponentsInChildren<Renderer>())
                {
                    var materials=renderer.sharedMaterials;
                    for(int i=0;i<materials.Length;i++)
                        materials[i]=materials[i]!=null && materials[i].name.IndexOf("Chair",StringComparison.OrdinalIgnoreCase)>=0?leather:iron;
                    renderer.sharedMaterials=materials;
                }
                Part("Bekleme sandalyesi çarpışması",x,.40f,5.51f,.64f,.80f,.58f,iron,true).GetComponent<Renderer>().enabled=false;
            }
            else
            {
                Part("Bekleme koltuğu şasesi",x,.36f,5.52f,.81f,.15f,.81f,walnut,true);
                Part("Deri oturak",x,.46f,5.49f,.79f,.15f,.69f,leather);
                Part("Deri sırtlık",x,.78f,5.84f,.79f,.58f,.15f,leather,true);
                foreach(float off in new[]{-.39f,.39f})
                    Part("Kolçak",x+off,.58f,5.53f,.078f,.24f,.72f,walnut);
                for(int i=0;i<4;i++) Part("Sandalye ayağı",x+((i%2==0)?-.30f:.30f),.165f,5.52f+(i<2?-.28f:.28f),.074f,.33f,.074f,iron);
            }
        }
        Part("Bekleme sehpası",-12.69f,.39f,5.28f,.80f,.10f,.67f,wood,true);
        Part("Sehpa ayağı",-12.69f,.17f,5.28f,.45f,.34f,.39f,iron);
        Part("Sehpada dergi",-12.79f,.447f,5.20f,.25f,.019f,.20f,cream);
        // Small old town garage details: baseboards and stripes, not floating labels or an indoor car display.
        Part("Duvar alt süpürgelik",-9.66f,.08f,6.147f,12.10f,.16f,.08f,iron);
        Part("Duvar resmi çerçevesi",-13.02f,2.34f,6.132f,.95f,1.12f,.095f,walnut);
        Part("Duvar resmi krem paspartu",-13.02f,2.34f,6.067f,.81f,.94f,.028f,cream);
        Part("Duvar resmi renk alanı",-13.02f,2.34f,6.049f,.69f,.77f,.014f,olive);
        var clock=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        clock.name="Galeri saati";clock.transform.SetParent(room.transform,false);
        clock.transform.SetPositionAndRotation(new Vector3(-11.47f,2.62f,6.111f),Quaternion.Euler(90,0,0));
        clock.transform.localScale=new Vector3(.42f,.028f,.42f);clock.GetComponent<Renderer>().sharedMaterial=cream;
        Destroy(clock.GetComponent<Collider>());
        Part("Saat akrebi",-11.44f,2.64f,6.075f,.098f,.019f,.013f,iron).transform.rotation=Quaternion.Euler(0,0,36);
        Part("Saat yelkovanı",-11.48f,2.67f,6.074f,.019f,.145f,.013f,iron).transform.rotation=Quaternion.Euler(0,0,22);
        foreach (var entry in detailBatches)
        {
            var batch = new GameObject("Galeri • birleşik dekor");
            batch.transform.SetParent(room.transform,false);
            var combined = new Mesh { name="Galeri sabit detayları" };
            var instances = new CombineInstance[entry.Value.Count];
            for (int i=0;i<instances.Length;i++)
            {
                var piece=entry.Value[i];
                instances[i]=new CombineInstance {
                    mesh=piece.GetComponent<MeshFilter>().sharedMesh,
                    transform=batch.transform.worldToLocalMatrix * piece.transform.localToWorldMatrix
                };
                piece.GetComponent<Renderer>().enabled=false;
                Destroy(piece);
            }
            combined.CombineMeshes(instances,true,true);
            batch.AddComponent<MeshFilter>().sharedMesh=combined;
            batch.AddComponent<MeshRenderer>().sharedMaterial=entry.Key;
        }
        clerk=CreateNpc(0,"Galeri çalışanı",new Vector3(-7.22f,0,5.32f),180,"$desk",out _);
        client=CreateNpc(1,"Alıcı",new Vector3(-2.20f,0,.96f),270,"$client",out clientRoot);
    }
    Animator CreateNpc(int index,string name,Vector3 pos,float yaw,string interaction,out Transform root)
    {
        root = new GameObject(name).transform;
        root.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
        var c = root.gameObject.AddComponent<CapsuleCollider>();
        c.height=1.68f; c.radius=.29f; c.center=new Vector3(0,.84f,0);
        hits[root] = interaction;
        if (catalog == null || catalog.people == null || catalog.people.Length <= index || catalog.people[index] == null) return null;
        var figure = Instantiate(catalog.people[index], root, false);
        NormalizeFloor(figure);
        if (!figure.TryGetComponent<Animator>(out var anim))
            anim = figure.AddComponent<Animator>();
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        if (catalog.peopleControllers != null && catalog.peopleControllers.Length>index) anim.runtimeAnimatorController=catalog.peopleControllers[index];
        return anim;
    }
    Material Mat(Color color,Texture texture=null,Vector2 tiling=default)
    {
        var shader = catalog != null && catalog.surfaceShader != null ? catalog.surfaceShader : Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        var m = new Material(shader){ color=color };
        if(texture!=null) m.mainTexture=texture;
        if(tiling!=Vector2.zero) m.mainTextureScale=tiling;
        if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",.12f);
        return m;
    }
    Material ShowroomSurface(string albedoName,string profile,Color tint,Vector2 tiling,
                             float gloss,float bump,float metallic=0f)
    {
        const string TexRoot="Showroom/Look/";
        var albedo=Resources.Load<Texture2D>(TexRoot+albedoName);
        Material m=Mat(albedo!=null?tint:tint*new Color(.52f,.48f,.42f,1),albedo,tiling);
        m.SetFloat("_Glossiness",gloss);
        m.SetFloat("_Metallic",metallic);
        if(string.IsNullOrEmpty(profile)) return m;
        var normal=Resources.Load<Texture2D>(TexRoot+profile+"Normal");
        if(normal!=null)
        {
            m.SetTexture("_BumpMap",normal);
            m.SetFloat("_BumpScale",bump);
            m.EnableKeyword("_NORMALMAP");
        }
        var surface=Resources.Load<Texture2D>(TexRoot+profile+"Surface");
        if(surface!=null)
        {
            // Red: metalness; green: ambient occlusion; alpha: smoothness.
            m.SetTexture("_MetallicGlossMap",surface);
            m.SetTexture("_OcclusionMap",surface);
            m.SetFloat("_GlossMapScale",.96f);
            m.SetFloat("_OcclusionStrength",.72f);
            m.EnableKeyword("_METALLICGLOSSMAP");
        }
        return m;
    }
    GameObject Floor(string name,Vector3 pos,Vector3 size,Material m,bool coll=true)
    {
        var f=GameObject.CreatePrimitive(PrimitiveType.Cube); f.name=name;
        f.transform.SetPositionAndRotation(pos,Quaternion.identity);
        f.transform.localScale=size;
        f.GetComponent<Renderer>().sharedMaterial=m;
        if(!coll) Destroy(f.GetComponent<Collider>());
        return f;
    }
    void Label(string name,Vector3 pos,float yaw,float scale)
    {
        var a=new GameObject(name);
        a.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
        var t=a.AddComponent<TextMesh>();t.text=name; t.fontSize=60;
        t.characterSize=scale;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;
        t.color=new Color(.98f,.93f,.79f);
    }
    void AddPiece(GameObject[] assets,int index,Vector3 pos,float yaw,float size,Material palette,bool collision)
    {
        if (assets == null || assets.Length == 0 || assets[index%assets.Length]==null) return;
        var g = Instantiate(assets[index%assets.Length],pos,Quaternion.Euler(0,yaw,0));
        g.transform.localScale*=size;
        var rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length==0) return;
        foreach(var renderer in rs) renderer.sharedMaterial=palette;
        var b=NormalizeFloor(g);
        if(collision)
        {
            var blocker = new GameObject(g.name+" collider");
            blocker.transform.position=b.center;
            blocker.AddComponent<BoxCollider>().size=b.size;
        }
    }
    static Bounds NormalizeFloor(GameObject g)
    {
        var rs=g.GetComponentsInChildren<Renderer>();
        if(rs.Length==0) return new Bounds(g.transform.position,Vector3.one);
        var b=rs[0].bounds;
        for(int i=1;i<rs.Length;i++) b.Encapsulate(rs[i].bounds);
        float y=g.transform.position.y-b.min.y;
        g.transform.position+=Vector3.up*y;
        b.center+=Vector3.up*y;
        return b;
    }
    void SyncStock()
    {
        foreach (var prev in stock) if (prev != null) { hits.Remove(prev); prev.gameObject.SetActive(false); Destroy(prev.gameObject); }
        stock.Clear();
        parked.Clear();
        for(int i=0;i<state.market.Count;i++) Park(state.market[i],new Vector3(3.16f+i*3.5f,.02f,9));
        for(int i=0;i<state.inventory.Count;i++) Park(state.inventory[i],new Vector3(3.16f+(i%5)*3.5f,.02f,18+(i/5)*5.8f));
        Physics.SyncTransforms();
    }
    void Park(DealerCar car,Vector3 pos)
    {
        Transform root=new GameObject(car.model).transform;
        root.SetPositionAndRotation(pos,Quaternion.Euler(0,0,0));
        stock.Add(root);hits[root]=car.id;parked[car.id]=root;
        var collider=root.gameObject.AddComponent<BoxCollider>();
        collider.center=new Vector3(0,.7f,0);
        collider.size=new Vector3(1.82f,1.32f,4.36f);
        if(catalog==null || catalog.cars==null || catalog.cars.Length==0) return;
        int idx=Mathf.Abs(car.assetIndex)%catalog.cars.Length;
        if(catalog.cars[idx]==null) return;
        var visual=Instantiate(catalog.cars[idx],root,false);
        if(idx==0 || idx==3)
        {
            visual.transform.localScale *= idx==0 ? 1.33f : .80f;
            Texture2D palette = idx==0 ? catalog.propPalette : catalog.sportPalette;
            if(palette!=null)
            {
                var m=Mat(Color.white,palette);
                if(m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness",.38f);
                foreach(var r in visual.GetComponentsInChildren<Renderer>()) r.sharedMaterial=m;
            }
        }
        var b=NormalizeFloor(visual);
        visual.transform.position+=new Vector3(pos.x-b.center.x,0,pos.z-b.center.z);
        collider.center=new Vector3(0,b.size.y*.52f,0);
        collider.size=new Vector3(b.size.x*.97f,Mathf.Max(.62f,b.size.y*.94f),b.size.z*.98f);
        foreach(var r in visual.GetComponentsInChildren<Renderer>())
        {
            if(r.name.IndexOf("body",StringComparison.OrdinalIgnoreCase)<0 || idx==0 || idx==3) continue;
            var block=new MaterialPropertyBlock();
            var colors=new []{new Color(.78f,.22f,.18f), new Color(.47f,.56f,.63f),new Color(.29f,.58f,.44f),new Color(.76f,.64f,.35f)};
            block.SetColor("_Color",colors[(car.id.Length+(car.id.Length == 0 ? 0 : car.id[car.id.Length-1]))%colors.Length]);
            var slots=r.sharedMaterials;
            for(int s=0;s<slots.Length;s++)
            {
                if(slots[s]!=null && (slots[s].name.IndexOf("paint",StringComparison.OrdinalIgnoreCase)>=0 || slots[s].name.IndexOf("body",StringComparison.OrdinalIgnoreCase)>=0))
                    r.SetPropertyBlock(block,s);
            }
        }
    }
}
