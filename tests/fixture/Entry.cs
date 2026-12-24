using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CasualtiesWrapped;
using CUCoreLib.Helpers;
using UnityEngine;

class Entry
{
    static void Check(bool p, string t)
    {
        if (!p)
            throw new Exception(t);
    }

    static void Call(Plugin p, string name)
    {
        typeof(Plugin).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(p, null);
    }

    static object F(Plugin p, string name)
    {
        return typeof(Plugin).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(p);
    }

    static void Tick(Plugin p, float t)
    {
        Time.unscaledTime = t;
        Call(p, "LateUpdate");
    }

    static void Main()
    {
        var dir = Path.Combine(Path.GetTempPath(), "CW-fixture-" + Guid.NewGuid().ToString("N"));
        BepInEx.Paths.ConfigPath = dir;
        try
        {
            var a = new Body
            {
                alive = true
            };
            WorldGeneration.world = new WorldGeneration();
            PlayerCamera.main = new PlayerCamera
            {
                body = a
            };
            CUCoreUtils.Local = a;
            var p = new Plugin();
            Call(p, "Awake");
            Check((bool)F(p, "ok") && (bool)F(p, "eatOK"), "entry/bind OnEat");
            Tick(p, 0);
            var before = typeof(Plugin).GetMethod("CapsuleBefore", BindingFlags.Static | BindingFlags.NonPublic);
            var after = typeof(Plugin).GetMethod("CapsuleAfter", BindingFlags.Static | BindingFlags.NonPublic);
            foreach(var a0 in new[]{new object[]{"dropcapsule",false,false,false,null},new object[]{"dropcapsule",false,true,false,null},
                new object[]{"dropcapsule",true,false,false,null},new object[]{"lifepodchest",false,false,false,null},
                new object[]{"medcrate",false,false,false,null},new object[]{"spider",false,false,true,null},new object[]{"stone",false,false,false,null}}){
                before.Invoke(null,a0);after.Invoke(null,new object[]{a0[4],true});
            }
            var trial=(Record)F(p,"rec");
            Check(trial.Capsules==1 && trial.PodChests==1 && trial.MedBoxes==1 && trial.Creatures==1,"first destruction only / exact type / world animals");
            // Bind the extra hooks to mock metadata, without loosening the production assembly gate.
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;var statics=BindingFlags.Static|BindingFlags.NonPublic;
            typeof(Plugin).GetField("verified",flags).SetValue(p,true);
            typeof(Plugin).GetMethod("BindSensors",flags).Invoke(p,new object[]{typeof(Body).Assembly,typeof(Item),typeof(PlayerCamera),typeof(Limb)});
            Check((bool)F(p,"classify")&&(bool)F(p,"drinkOK")&&(bool)F(p,"biteOK"),"real plugin binds verified-style fixture");
            trial.DrinkSensor=trial.BiteSensor=trial.JointSensor=trial.FoodGroups=true; a.limbs[0].body=a;
            trial.TraderSensor=true;
            var testLimb=new Limb{body=a};a.limbs=new[]{a.limbs[0],new Limb{body=a},new Limb{body=a},testLimb};
            var beforeTrade=typeof(Plugin).GetMethod("BeforeHaggle",statics);var afterTrade=typeof(Plugin).GetMethod("AfterHaggle",statics);
            var cue=typeof(Plugin).GetMethod("MarkLocalCue",statics);var trader=new TraderScript{body=a};
            for(int mode=0;mode<5;mode++){
                object[] args={trader,null};beforeTrade.Invoke(null,args);
                if(mode!=2){testLimb.muscleHealth-=33;testLimb.skinHealth-=15;testLimb.bleedAmount+=8;testLimb.pain+=42;}
                if(mode!=1)cue.Invoke(null,new object[]{mode==4?new Body():a,true});
                afterTrade.Invoke(null,new object[]{args[1],mode!=3});
            }
            Check(trial.TraderBites==1,"only completed local trader bite; no dialogue, skipped, isolated damage or foreign cue");
            Liquids.Registry["soda"]=new LiquidType{localeName="soda"};Liquids.Registry["juice"]=new LiquidType{localeFromItem=true};
            var display=typeof(Plugin).GetMethod("LiquidDisplay",flags);
            Check((string)display.Invoke(p,new object[]{"soda"})=="LOCALE:soda"&&(string)display.Invoke(p,new object[]{"juice"})=="ITEM:juice"&&display.Invoke(p,new object[]{"absent"})==null,"both stock locale branches / no invented translation");
            Tick(p,.3f);a.limbs[0].dislocated=true;PlayerCamera.main.caloriesConsumed=840;
            var bite=typeof(Plugin).GetMethod("Bitten",statics);
            bite.Invoke(null,new object[]{a.limbs[0],true});bite.Invoke(null,new object[]{new Limb{body=new Body()},true});bite.Invoke(null,new object[]{a.limbs[0],false});
            var carton=new WaterContainerItem{CurrentTotal=1000};carton.stack.Add(new LiquidStack{liquidId="milk"});
            var milk=new Item{id="milk",Stats=new ItemInfo{category="water"},fullName="Коробка молока (<color=#AB0000>10%</color>)"};
            for(int i=0;i<10;i++){
                CUCoreUtils.Meal(milk);
                object[] args={carton,a,null};typeof(Plugin).GetMethod("BeforeDrink",statics).Invoke(null,args);
                carton.CurrentTotal-=100;typeof(Plugin).GetMethod("AfterDrink",statics).Invoke(null,new object[]{carton,args[2],true});
            }
            Check(trial.Drinks==1&&trial.Volume==1000&&trial.Meals==0&&trial.Bites==1,"liquid not food; skipped/remote bite rejected");
            CUCoreUtils.Meal(new Item { id = "dogfood" });
            a.bloodVolume = 90;
            a.limbs[0].broken = true;
            Tick(p, 1);
            var spectator = new Body
            {
                alive = true,
                bloodVolume = 20
            };
            PlayerCamera.main.body = spectator;
            Tick(p, 2);
            CUCoreUtils.Meal(new Item { id = "remote" });
            PlayerCamera.main.body = a;
            Tick(p, 3);
            a.alive = false;
            Tick(p, 4);
            Check(!Directory.Exists(dir), "unconscious/absent death screen filed");
            PlayerCamera.main.didDeathScreen = true;
            Tick(p, 5);
            Tick(p, 7);
            Check((bool)F(p, "panel"), "automatic report");
            var paths = Directory.GetFiles(dir, "CW-*.txt", SearchOption.AllDirectories);
            Check(paths.Length == 1, "duplicate death record");
            var r = Sheet.Load(paths[0]);
            Check(r.Food == "Собачий корм  × 1" && r.Meals == "1" && r.Fractures == "1" && r.Capsules == "нет датчика" && r.Blood == "10,00 игр. ед.", "wrong sensors or remote player");
            Check(r.Get("Новых вывихов")=="1"&&r.Get("Калории по игре")=="840"&&r.Get("Укусов паукообразных")=="1"&&r.Get("Выпито из ёмкостей")=="1000 мл","fixture sensors persist");
            Input.Press = KeyCode.F8;
            Tick(p, 8);
            Check(!(bool)F(p, "panel"), "hide");
            Input.Press = null;
            Call(p, "OnDestroy");
            var p2 = new Plugin();
            Call(p2, "Awake");
            Input.Press = KeyCode.F8;
            Tick(p2, 9);
            Check((bool)F(p2, "panel"), "reopen archived report after restart");
            Input.Press = null;
            WorldGeneration.world = new WorldGeneration();
            PlayerCamera.main.didDeathScreen = false;
            a.alive = true;
            a.bloodVolume = 100;
            a.limbs[0].broken = true;
            Tick(p2, 10);
            a.alive = false;
            PlayerCamera.main.didDeathScreen = true;
            Tick(p2, 11);
            paths = Directory.GetFiles(dir, "CW-*.txt", SearchOption.AllDirectories);
            Check(paths.Length == 2, "new world not recorded");
            Check(paths.Select(Sheet.Load).Any(s => s.Meals == "0" && s.Fractures == "0"), "counts leaked");
            Call(p2, "OnDestroy");
            CoopTest.Run(dir);SpeechTest.Run(dir);CauseTest.Run(dir);GeoTest.Run(dir);
            Console.WriteLine("PASS: fixture invoked actual Awake / local OnEat / LateUpdate / OnDestroy, including remote-body rejection, 2 deaths, F8 and archive after restart. Not a Unity runtime test.");
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }
}
