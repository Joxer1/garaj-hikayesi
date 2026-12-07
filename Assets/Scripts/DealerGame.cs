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
    readonly Vector3 start = new Vector3(-6, .03f, 1);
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
        QualitySettings.shadowDistance = 46;
        QualitySettings.antiAliasing = 2;
        if (catalog == null) catalog = Resources.Load<DealerCatalog>("DealerCatalog");
        MakeLocation();
        player = new GameObject("Oyuncu").transform;
        player.SetPositionAndRotation(start, Quaternion.Euler(0, 62, 0));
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
        motion.Teleport(start, Quaternion.Euler(0, 62, 0));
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
        motion.Teleport(start, Quaternion.Euler(0, 62, 0));
        ui.ShowTitle();
    }
    void OnEnterGame()
    {
        motion.Teleport(start, Quaternion.Euler(0,62,0));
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
            Vector3 a = new Vector3(-5.8f, 0, 7), b = new Vector3(-5.8f, 0, 1.6f);
            bool moving = customerPhase < .92f || (customerPhase > 2f && customerPhase < 2.92f);
            float pos = customerPhase < 1f ? customerPhase : customerPhase < 2f ? 1f : 3f - customerPhase;
            if (moving) clientRoot.position = Vector3.Lerp(a, b, Mathf.Clamp01(pos));
            clientRoot.rotation = Quaternion.Slerp(clientRoot.rotation, Quaternion.Euler(0, moving ? (customerPhase < 1f ? 180 : 0) : 90, 0), Time.deltaTime * 5);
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
        RenderSettings.ambientSkyColor = new Color(.66f,.73f,.76f);
        RenderSettings.ambientEquatorColor = new Color(.48f,.49f,.47f);
        RenderSettings.ambientGroundColor = new Color(.29f,.27f,.22f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 75;
        RenderSettings.fogEndDistance = 174;
        RenderSettings.fogColor = new Color(.65f,.73f,.75f);
        if (catalog != null && catalog.sky != null)
        {
            Shader s = catalog.skyShader != null ? catalog.skyShader : Shader.Find("Skybox/Panoramic");
            if (s != null)
            {
                var sky = new Material(s);
                sky.SetTexture("_MainTex", catalog.sky);
                sky.SetFloat("_Exposure", .84f);
                sky.SetFloat("_Rotation", 28);
                RenderSettings.skybox = sky;
            }
        }
        var sun = new GameObject("İkindi güneşi").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(47, -132, 0);
        sun.intensity = 1.08f;
        sun.color = new Color(1,.92f,.82f);
        sun.shadows = LightShadows.Soft;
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
        AddPiece(catalog?.props,2,new Vector3(-12.6f,0,4.6f),124,1.3f,pmat,false);
        AddPiece(catalog?.industrial,5,new Vector3(-13.4f,0,23.5f),0,5.5f,imat,true);
        AddPiece(catalog?.props,3,new Vector3(-8.9f,0,4.9f),22,2.5f,pmat,false);
        var desk = Floor("Galeri masası", new Vector3(-8.2f,.42f,3.9f),new Vector3(2.4f,.84f,.94f),trim);
        hits[desk.transform] = "$desk";
        Label("GARAJ HİKÂYESİ",new Vector3(-8.2f,1.35f,3.40f),0,.12f);
        Label("GALERİ MASASI",new Vector3(-8.2f,.83f,3.39f),0,.077f);
        Label("İKİNCİ EL  /  PAZAR",new Vector3(6,2.12f,4.65f),0,.13f);
        Label("GALERİ STOKU",new Vector3(6,2.12f,13.45f),0,.13f);
        clerk = CreateNpc(0,"Galeri çalışanı",new Vector3(-8.2f,0,4.72f),180,"$desk",out _);
        client = CreateNpc(1,"Alıcı",new Vector3(-5.8f,0,7),180,"$client",out clientRoot);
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
