using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CasualtiesWrapped;
using CUCoreLib.Helpers;
using UnityEngine;

static class GeoTest{
    const BindingFlags inst=BindingFlags.Instance|BindingFlags.NonPublic,stat=BindingFlags.Static|BindingFlags.NonPublic;
    static object Call(Plugin p,string method,params object[] args){return typeof(Plugin).GetMethod(method,inst).Invoke(p,args);}
    static void Tick(Plugin p,float t){Time.unscaledTime=t;Call(p,"LateUpdate");}
    static void Check(bool ok,string what){if(!ok)throw new Exception("geofruit: "+what);}
    // Fixture drives the actual observer prefix, the same Eat event raised by CUCoreLib,
    // original-nutrition confirmation, action postfix and finalizer in game order.
    static void Use(Body b,Item i,bool orig=true,bool nutrition=true,bool spend=true,bool nullSignal=false,bool destroy=false,bool staleSignal=false){
        var before=typeof(Plugin).GetMethod("GeoBefore",stat); object[] args={b,i,null};before.Invoke(null,args);
        try{
            if(orig && nutrition){
                CUCoreUtils.Signal(b,nullSignal?null:staleSignal?new Item{id="dogfood",Stats=new ItemInfo{category="food"}}:i);
                typeof(Plugin).GetMethod("GeoBodyAte",stat).Invoke(null,new object[]{b,true});
            }
            if(orig && spend)i.condition-=.5f;
            if(destroy)i.DestroyedForFixture=true;
            typeof(Plugin).GetMethod("GeoAfter",stat).Invoke(null,new object[]{args[2],orig});
        }finally{typeof(Plugin).GetMethod("GeoFinally",stat).Invoke(null,new object[]{args[2]});}
    }
    static Item Fruit(){return new Item{id="geofruit",fullName="Геофрукт (<color=#AB0000>100%</color>)",Stats=new ItemInfo{category="custom"}};}
    internal static void Run(string root){
        string dir=Path.Combine(root,"geofruit-test");BepInEx.Paths.ConfigPath=dir;var actor=new Body{alive=true};actor.limbs[0].body=actor;
        var remote=new Body{alive=true};var me=new Together.ScavPlayer{body=actor,IsLocal=true,playerId=new Together.NetToken{id=1}};
        Together.ScavPlayer.LocalPlayer=me;Together.Net.IsRunning=true;Together.Net.IsServer=false;PlayerCamera.main=new PlayerCamera{body=remote,caloriesConsumed=252};
        WorldGeneration.world=new WorldGeneration();CUCoreUtils.Local=remote;Input.Press=null;
        var p=new Plugin();Call(p,"Awake");Call(p,"BindTogether",typeof(Together.ScavPlayer).Assembly,true);
        typeof(Plugin).GetField("verified",inst).SetValue(p,true);
        Call(p,"BindSensors",typeof(Body).Assembly,typeof(Item),typeof(PlayerCamera),typeof(Limb));
        Call(p,"BindGeoMethods",typeof(Item),typeof(Body),typeof(Item).GetMethod("GeofruitFixtureUse"));
        Tick(p,0);
        var first=Fruit();Use(actor,first,nullSignal:true);Time.unscaledTime=.25f;Use(actor,first,destroy:true,staleSignal:true);
        var second=Fruit();Time.unscaledTime=.5f;Use(actor,second); // New fruit despite a short gap.
        Time.unscaledTime=2;Use(actor,second); // Later bite of the same fruit starts a new meal.
        Use(remote,Fruit());Use(actor,Fruit(),orig:false);Use(actor,Fruit(),nutrition:false);Use(actor,Fruit(),spend:false);
        var aborted=Fruit();object[] bad={actor,aborted,null};typeof(Plugin).GetMethod("GeoBefore",stat).Invoke(null,bad);
        typeof(Plugin).GetMethod("GeoFinally",stat).Invoke(null,new object[]{bad[2]}); // original threw before consuming
        var ordinary=new Item{id="dogfood",fullName="Собачий корм",Stats=new ItemInfo{category="food"}};CUCoreUtils.Signal(actor,ordinary);
        actor.alive=false;Together.NetBody.Signal(me);Call(p,"OnDestroy");Together.Net.IsRunning=false;Together.ScavPlayer.LocalPlayer=null;
        var sh=Sheet.Load(Directory.GetFiles(dir,"CW-*.txt",SearchOption.AllDirectories).Single());
        Check(sh.Food=="Геофрукт  × 3"&&sh.Meals=="4"&&sh.Unknown=="0","groups, final destroyed wrapper, null source, duplicates, scope leaks, remote body or false positive");
        Console.WriteLine("PASS: geofruit (custom category): 2 quick half-bites -> 1 meal; new fruit + delayed second half -> 2 more. No duplicates, discarded/cancelled or peer use, unknown item, or calorie attribution.");
    }
}
