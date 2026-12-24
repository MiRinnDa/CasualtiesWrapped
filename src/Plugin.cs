using BepInEx;
using CUObject = UnityEngine.Object;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEngine;

namespace CasualtiesWrapped
{
    [BepInPlugin(Id, "Casualties Wrapped — Чёрный ящик", "0.4.0")]
    [BepInDependency("net.cucorelib", BepInDependency.DependencyFlags.HardDependency)]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        public const string Id = "org.casualtieswrapped.blackbox";
        const string Verified = "5f6c7bb747cd1f7d65756caf41eca3ac9162f8cf956ddf8dcb59a09464911773";
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        static Plugin self;
        Harmony patches;
        bool ok, eatOK, capsOK, verified, dead, wasAlive;
        FieldInfo worldField, mainField, actor, death, layer, blood, id, limbs, broken;
        PropertyInfo alive, foodName;
        MethodInfo totalTime, tryLocal;
        EventInfo eatEvent;
        Delegate eatDelegate;
        CUObject world, body, local;
        float checkAt = -1, autoAt = -1;
        Record rec;
        readonly object[] outBody = new object[1];
        readonly Dictionary<int, bool> bones = new Dictionary<int, bool>();
        string archive;
        Sheet shown, lastRecorded;
        bool panel, logPage, archiveManual;
        int memoryPage=0;
        internal int MemoryPage { get {return memoryPage;} }
        partial void CycleMemory();
        partial void SyncPaper();
        partial void ReleasePaper();
        string[] files = new string[0];
        int index = -1;
        string storageNote = "";
        static T Required<T>(T x, string name)
            where T : class
        {
            if (x == null)
                throw new MissingMemberException(name);
            return x;
        }

        static FieldInfo Field(Type t, string name, Type expected)
        {
            var f = Required(t.GetField(name, All), name);
            if (f.FieldType != expected)
                throw new MissingFieldException(t.Name, name);
            return f;
        }

        static bool Same(CUObject a, CUObject b)
        {
            return a && b && a == b;
        }

        void Awake()
        {
            self = this;
            archive = Path.Combine(Paths.ConfigPath, "CasualtiesWrapped", "reports");
            try
            {
                var ga = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "Assembly-CSharp");
                var core = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "CUCoreLib");
                Type w = ga.GetType("WorldGeneration", true), cam = ga.GetType("PlayerCamera", true), b = ga.GetType("Body", true), item = ga.GetType("Item", true), limb = ga.GetType("Limb", true), util = core.GetType("CUCoreLib.Helpers.CUCoreUtils", true);
                worldField = Field(w, "world", w);
                mainField = Field(cam, "main", cam);
                actor = Field(cam, "body", b);
                death = Field(cam, "didDeathScreen", typeof(bool));
                blood = Field(b, "bloodVolume", typeof(float));
                alive = Required(b.GetProperty("alive", All), "Body.alive");
                limbs = Field(b, "limbs", limb.MakeArrayType());
                broken = Field(limb, "broken", typeof(bool));
                layer = Field(w, "biomeDepth", typeof(int));
                totalTime = Required(w.GetMethod("TotalRunTime", All, null, Type.EmptyTypes, null), "TotalRunTime");
                tryLocal = Required(util.GetMethod("TryGetBody", All, null, new[] { b.MakeByRefType() }, null), "TryGetBody");
                try
                {
                    var image = ga.Location;
                    if (String.IsNullOrEmpty(image))
                        image = Path.Combine(Paths.ManagedPath, "Assembly-CSharp.dll");
                    using (var f = File.OpenRead(image))
                    using (var h = SHA256.Create())
                        verified = (ga.ManifestModule.ModuleVersionId == new Guid("1de1ef9f-129f-431d-804c-ab476ddc1def")) && String.Equals(BitConverter.ToString(h.ComputeHash(f)).Replace("-", ""), Verified, StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception e)
                {
                    Logger.LogWarning("Версия игры не сверена: " + e.Message);
                }

                try
                {
                    id = Field(item, "id", typeof(string));
                    foodName = Required(item.GetProperty("fullName", All), "Item.fullName");
                    eatEvent = Required(util.GetEvent("OnEatPlayer", All), "OnEatPlayer");
                    if (eatEvent.EventHandlerType != typeof(Action<,>).MakeGenericType(b,item))
                        throw new MissingMemberException("OnEat signature");
                    eatDelegate = Delegate.CreateDelegate(eatEvent.EventHandlerType, this, GetType().GetMethod("AteForBody", All));
                    eatEvent.AddEventHandler(null, eatDelegate);
                    eatOK = true;
                }
                catch (Exception e)
                {
                    Logger.LogWarning("Рацион недоступен: " + e.Message);
                }

                if (verified)
                    try
                    {
                        var t = ga.GetType("BuildingEntity", true);
                        Field(t, "didDestroyRoutine", typeof(bool));
                        Field(t, "indestructible", typeof(bool));
                        Field(t, "animal", typeof(bool));
                        Field(t, "id", typeof(string));
                        var target = Required(t.GetMethod("CheckDamage", All, null, Type.EmptyTypes, null), "CheckDamage");
                        patches = new Harmony(Id);
                        var pre = new HarmonyMethod(GetType().GetMethod("CapsuleBefore", All))
                        {
                            priority = Priority.First
                        };
                        var post = new HarmonyMethod(GetType().GetMethod("CapsuleAfter", All))
                        {
                            priority = Priority.Last
                        };
                        patches.Patch(target, pre, post);
                        capsOK = true;
                    }
                    catch (Exception e)
                    {
                        Logger.LogWarning("Капсулы недоступны: " + e.Message);
                    }

                BindSensors(ga, item, cam, limb);BindSpeech(ga);BindCauses(ga);Logger.LogInfo("Слова: реплика локального персонажа="+speechReady);
                DiscoverTogether(Time.unscaledTime);
                ok = true;
                Logger.LogInfo("Датчики 03: геофрукт="+geoOK+"; категории еды="+classify+"; питьё из ёмкостей="+drinkOK+"; укусы="+biteOK+"; вывихи="+(joint!=null)+"; ящики и обитатели="+capsOK+"; калории="+(calories!=null));
                Logger.LogInfo("Чёрный ящик готов. Сборка игры сверена: " + verified + "; OnEat: " + eatOK + "; dropcapsule: " + capsOK + ". F8 — архив.");
            }
            catch (Exception e)
            {
                Logger.LogWarning("Эта сборка игры не поддерживается. Измерения остановлены: " + e.Message);
            }
        }

        static void CapsuleBefore(string ___id, bool ___indestructible, bool ___didDestroyRoutine, bool ___animal, out string __state)
        {
            __state = null;
            if (___didDestroyRoutine || ___indestructible || self == null || self.rec == null || !self.wasAlive) return;
            if (___animal) __state = "@animal";
            else switch (___id) { case "dropcapsule":case "lifepodchest":case "foodbox":case "containercrate":case "medcrate": __state=___id;break; }
        }
        static void CapsuleAfter(string __state, bool ___didDestroyRoutine)
        {
            if (__state==null || !___didDestroyRoutine || self==null) return;
            try { if(self.Current() && (!self.cooperative||self.IsAuthority()))self.rec.Destroyed(__state); }
            catch(Exception e){self.Logger.LogWarning("Пропущено наблюдение объекта: "+e.Message);}
        }

        bool Current()
        {
            if (!ok || rec == null || !wasAlive || dead || !body || !world || !Same(local, body))
                return false;
            if(!Same(worldField.GetValue(null) as CUObject,world)||MultiplayerNow()!=cooperative)return false;
            if(cooperative)return StillOwned(body);
            var c=mainField.GetValue(null) as CUObject;
            return c&&Same(actor.GetValue(c) as CUObject,body);
        }

        void Ate(object item)
        {
            try
            {
                if (!Current())
                    return;
                string key = null, name = null;
                if (item is CUObject && (CUObject)item)
                {
                    key = id.GetValue(item) as string;
                    try
                    {
                        name = foodName.GetValue(item, null) as string;
                    }
                    catch
                    {
                    }
                }

                if(geoOK && key=="geofruit")return; // This verified action owns its food signal.
                if (classify) {
                    if (item == null) {rec.Unidentified++;return;}
                    var info=itemStats.GetValue(item,null);
                    var cat=info==null?null:foodCategory.GetValue(info) as string;
                    // Liquid use can also raise OnEat. Never count its calories as a food portion.
                    if (cat!="food" && !(verified && key=="geofruit")){ if(cat!="water")rec.Unidentified++;return;}
                    rec.FoodPulse(item,key,name,Time.unscaledTime);
                } else rec.Eat(key, name);
            }
            catch (Exception e)
            {
                Logger.LogWarning("Пропущено наблюдение рациона: " + e.Message);
            }
        }

        void ResetStream()
        {
            if (rec != null)
                rec.Gap();
            ClearWords();if(rec!=null){rec.LastWords=null;rec.WordSource=null;rec.DeathCause=null;}
            bones.Clear(); joints.Clear();
            body = null;
            local = null;
            wasAlive = false;
            checkAt = -1;
        }

        void LateUpdate()
        {
            try
            {
                if (Input.GetKeyDown(KeyCode.F8))
                {
                    autoAt = -1;
                    if (panel)
                        panel = false;
                    else
                    {
                        if (shown == null)
                            Browse(0);
                        panel = shown != null;
                        archiveManual = panel;
                    }
                }

                if (panel)
                {
                    if (Input.GetKeyDown(KeyCode.F7))
                        logPage = !logPage;
                    CycleMemory();
                    if (Input.GetKeyDown(KeyCode.PageUp))
                        Browse(index + 1);
                    if (Input.GetKeyDown(KeyCode.PageDown))
                        Browse(index - 1);
                }

                if (autoAt >= 0 && Time.unscaledTime >= autoAt)
                {
                    autoAt = -1;
                    panel = true;
                }

                if (!ok)
                    return;
                var w = worldField.GetValue(null) as CUObject;
                if (!w)
                {
                    if (rec != null || body || !ReferenceEquals(world, null))
                    {
                        rec = null;
                        world = null;
                        dead = false;
                        ResetStream();
                    }

                    return;
                }

                if (!Same(w, world))
                {
                    bool hadWorld=world || rec!=null;world=w;if(hadWorld)ChangeSession();else{dead=false;owner=ownedBody=null;ResetStream();}
                }

                DiscoverTogether(Time.unscaledTime);
                bool mp=MultiplayerNow();
                if(!sessionKnown||mp!=cooperative){if(sessionKnown)ChangeSession();sessionKnown=true;cooperative=mp;}
                var c=mainField.GetValue(null) as CUObject;
                var cameraBody=c?actor.GetValue(c) as CUObject:null;
                CUObject a=cameraBody;
                if(mp){
                    CUObject p;ushort token;
                    if(!ResolveOwner(out p,out a,out token)){if(body||wasAlive)ResetStream();return;}
                    if(!Same(owner,p)||!Same(ownedBody,a)||ownerId!=token){ChangeSession();owner=p;ownedBody=a;ownerId=token;}
                }
                if (!a)
                {
                    if (body || wasAlive)
                        ResetStream();
                    return;
                }

                bool replaced = !Same(body, a);
                if (replaced)
                {
                    ResetStream();
                    body = a;
                }

                float now = Time.unscaledTime;if(sent.Count!=0)ExpireSends(now);
                bool inspect = now >= checkAt || replaced;
                if (inspect)
                {
                    outBody[0] = null;
                    local = mp ? a : (bool)tryLocal.Invoke(null, outBody) ? outBody[0] as CUObject : null;
                    outBody[0] = null;
                    checkAt = now + .20f;
                }

                if (!Same(local, body))
                {
                    if (rec != null)
                        rec.Gap();
                    bones.Clear(); joints.Clear();
                    wasAlive = false;
                    return;
                }

                bool living = (bool)alive.GetValue(a, null), deathScreen = c && Same(cameraBody,a) && (bool)death.GetValue(c);
                if (dead)
                {
                    if(mp && awaitingPaper && deathScreen){autoAt=now;awaitingPaper=false;}
                    if (!living || deathScreen)
                        return;
                    dead = false;
                    rec = null;
                    autoAt = -1;
                    panel = false;
                }

                if (rec == null)
                {
                    if(mp && awaitingPaper && deathScreen){autoAt=now;awaitingPaper=false;}
                    if (!living || (!mp && deathScreen))
                        return;
                    rec = new Record
                    {
                        EatSensor = eatOK || geoOK,
                        CapsuleSensor = capsOK && (!mp || IsAuthority()),
                        TraderSensor=traderOK && (!mp||IsAuthority()), FoodGroups=classify, JointSensor=joint!=null, WorldSensor=capsOK && (!mp||IsAuthority()), BiteSensor=biteOK && (!mp||IsAuthority()), DrinkSensor=drinkOK,
                        Coop=mp, RunId=Guid.NewGuid().ToString("N"), Litres = verified
                    };
                    rec.Seconds = (float)totalTime.Invoke(null, null);
                    rec.Event("Регистратор подключён");
                }

                if(living)rec.DeathCause=null; // observed recovery cancels an earlier lethal crossing
                if (inspect || !living)
                    rec.Seconds = (float)totalTime.Invoke(null, null);
                if (living || wasAlive)
                {
                    rec.Blood((float)blood.GetValue(a));
                    if (inspect || !living)
                    {
                        rec.LayerAt((int)layer.GetValue(w) + 1);
                        SampleBones(a);
                        if(!mp && calories!=null){int kcal=(int)calories.GetValue(c);if(kcal>=0)rec.Calories=kcal;}
                    }
                }

                wasAlive = living;
                if (!mp && !living && deathScreen) FileDeath(false);
            }
            catch (Exception e)
            {
                ok = false;
                rec = null;
                Logger.LogWarning("Измерения остановлены; игра не изменена. " + e);
            }
            finally { SyncPaper(); }
        }

        void FileDeath(bool net){
            ClearWords();dead=true;wasAlive=false;mpReport=net;awaitingPaper=net;
            lastRecorded=shown=rec.Close(DateTime.UtcNow);rec=null;index=-1;memoryPage=0;logPage=false;panel=false;
            try {shown.Save(archive);Index();index=0;storageNote="";}
            catch(Exception e){storageNote="Архив недоступен · отчёт в памяти";Logger.LogWarning(storageNote+": "+e.Message);}
            archiveManual=false;autoAt=net?-1:Time.unscaledTime;
            if(net)Logger.LogInfo("Личный отчёт Together записан в память; F8 — открыть. Смерть другого игрока его не завершает.");
        }

        void SampleBones(CUObject a)
        {
            var ls = limbs.GetValue(a) as Array;
            if (ls == null)
                return;
            foreach (CUObject l in ls)
            {
                if (!l || (cooperative && (limbOwner==null || !Same(limbOwner.GetValue(l) as CUObject,a))))
                    continue;
                var k = l.GetInstanceID();
                bool cur = (bool)broken.GetValue(l), old;
                if (bones.TryGetValue(k, out old) && !old && cur)
                {
                    rec.Fractures++;rec.Injury("Перелом");
                    rec.Event("Зарегистрирован новый перелом");
                }

                bones[k] = cur;
                if(joint!=null){bool state=(bool)joint.GetValue(l), prior;
                    if(joints.TryGetValue(k,out prior)&&!prior&&state){rec.Joints++;rec.Injury("Вывих");rec.Event("Зарегистрирован вывих");} joints[k]=state;}
            }
        }

        void Index()
        {
            files = Directory.Exists(archive) ? Directory.GetFiles(archive, "CW-*.txt").OrderByDescending(s => s, StringComparer.Ordinal).Take(100).ToArray() : new string[0];
        }

        void Browse(int target)
        {
            try
            {
                Index();
                if (files.Length == 0)
                    return;
                int to = Math.Min(files.Length - 1, Math.Max(0, target));
                var s = Sheet.Load(files[to]);
                string rawDrink=s.Get("Основной напиток");string translated=LiquidDisplay(rawDrink);if(!String.IsNullOrEmpty(translated))s.D["Основной напиток"]=translated;
                shown = s;
                memoryPage=0;index = to;
                logPage = false;
            }
            catch (Exception e)
            {
                Logger.LogWarning("Не прочитан отчёт: " + e.Message);
            }
        }

        void OnDestroy()
        {
            ReleasePaper();DetachTogether();
            if (eatEvent != null && eatDelegate != null)
                try
                {
                    eatEvent.RemoveEventHandler(null, eatDelegate);
                }
                catch
                {
                }

            if (patches != null)
                try
                {
                    patches.UnpatchSelf();
                }
                catch
                {
                }

            if (self == this)
                self = null;
        }
    }
}
