using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CasualtiesWrapped;
using CUCoreLib.Helpers;
using UnityEngine;
// Test-only doubles of the small read-only Together contract. Not shipped.
namespace Together {
    public static class Net {public static bool IsRunning{get;set;}public static bool IsServer{get;set;}}
    public struct NetToken{public ushort id;}
    public sealed class ScavPlayer:MonoBehaviour{
        public static ScavPlayer LocalPlayer;public Body body;public bool IsLocal{get;set;} public NetToken playerId{get;set;}
    }
    public static class NetBody{public static event Action<ScavPlayer> OnPlayerDeath;public static void Signal(ScavPlayer p){OnPlayerDeath?.Invoke(p);}}
}
internal static class CoopTest{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic;
    static object Call(Plugin p,string name,params object[] args){return typeof(Plugin).GetMethod(name,F).Invoke(p,args);}
    static void Check(bool ok,string what){if(!ok)throw new Exception("MP: "+what);}
    static void Tick(Plugin p,float time){Time.unscaledTime=time;Call(p,"LateUpdate");}
    static Together.ScavPlayer Player(ushort id){var b=new Body{alive=true}; b.limbs[0].body=b;
        return new Together.ScavPlayer{playerId=new Together.NetToken{id=id},body=b};}
    internal static void Run(string root){
        string[] ids=new string[2];int peer=0;
        foreach(int mine in new[]{3,5}){
            var host=mine==3;string side=host?"host":"client";
            string dir=Path.Combine(root,"peer-"+side);BepInEx.Paths.ConfigPath=dir;
            var me=Player((ushort)(host?1:2));var other=Player((ushort)(host?2:1));
            me.IsLocal=true;Together.ScavPlayer.LocalPlayer=me;Together.Net.IsRunning=true;Together.Net.IsServer=host;
            Input.Press=null;CUCoreUtils.Local=other.body; // Simulate camera fallback returning the teammate.
            PlayerCamera.main=new PlayerCamera{body=other.body,caloriesConsumed=999};WorldGeneration.world=new WorldGeneration();
            var plug=new Plugin();Call(plug,"Awake");Call(plug,"BindTogether",typeof(Together.ScavPlayer).Assembly,true);
            typeof(Plugin).GetField("verified",F).SetValue(plug,true);
            Call(plug,"BindCauses",typeof(Body).Assembly);
            Call(plug,"BindSensors",typeof(Body).Assembly,typeof(Item),typeof(PlayerCamera),typeof(Limb));
            typeof(Plugin).GetField("capsOK",F).SetValue(plug,true);
            Tick(plug,1);float time=2;
            for(int i=0;i<5;i++){
                me.body.limbs[0].dislocated=i<mine;other.body.limbs[0].dislocated=i<(8-mine);Tick(plug,time++);
                me.body.limbs[0].dislocated=false;other.body.limbs[0].dislocated=false;Tick(plug,time++);
            }
            // No fallback to camera or remembered body while ownership is unconfirmed.
            Together.ScavPlayer.LocalPlayer=null;other.body.limbs[0].dislocated=true;Tick(plug,time++);
            CUCoreUtils.Signal(other.body,new Item{id="remote"});Together.NetBody.Signal(other);
            Together.ScavPlayer.LocalPlayer=me;Tick(plug,time++);
            CUCoreUtils.Signal(me.body,new Item{id="dogfood"});CUCoreUtils.Signal(other.body,new Item{id="remote"});
            var beforeDrink=typeof(Plugin).GetMethod("BeforeDrink",BindingFlags.NonPublic|BindingFlags.Static);
            var afterDrink=typeof(Plugin).GetMethod("AfterDrink",BindingFlags.NonPublic|BindingFlags.Static);
            var container=new WaterContainerItem{CurrentTotal=1000};container.stack.Add(new LiquidStack{liquidId="milk"});
            foreach(var person in new[]{other.body,me.body}){
               object[] args={container,person,null};beforeDrink.Invoke(null,args);container.CurrentTotal-=100;
               afterDrink.Invoke(null,new object[]{container,args[2],true});
            }
            var cap=typeof(Plugin).GetMethod("CapsuleAfter",BindingFlags.Static|BindingFlags.NonPublic);cap.Invoke(null,new object[]{"medcrate",true});
            var bite=typeof(Plugin).GetMethod("Bitten",BindingFlags.Static|BindingFlags.NonPublic);bite.Invoke(null,new object[]{other.body.limbs[0],true});bite.Invoke(null,new object[]{me.body.limbs[0],true});
            var preCause=typeof(Plugin).GetMethod("BodyLethalBefore",BindingFlags.NonPublic|BindingFlags.Static);
            var radCause=typeof(Plugin).GetMethod("RadiantAfter",BindingFlags.NonPublic|BindingFlags.Static);
            object[] foreignCause={other.body,null};preCause.Invoke(null,foreignCause);other.body.alive=false;radCause.Invoke(null,new[]{foreignCause[1],(object)true});
            PlayerCamera.main.didDeathScreen=true;other.body.alive=false;Together.NetBody.Signal(other);Tick(plug,time++);
            Check(!Directory.Exists(dir),"death of peer committed local record");
            PlayerCamera.main.didDeathScreen=false;
            object[] ownCause={me.body,null};if(host)preCause.Invoke(null,ownCause);me.body.alive=false;if(host)radCause.Invoke(null,new[]{ownCause[1],(object)true});Together.NetBody.Signal(me);Together.NetBody.Signal(me);Tick(plug,time++);
            var files=Directory.GetFiles(dir,"CW-*.txt",SearchOption.AllDirectories);
            Check(files.Length==1,"local-only death without team finale, no duplicates");
            var r=Sheet.Load(files[0]);Check(r.Get("Новых вывихов")==mine.ToString()&&r.Meals=="1"&&r.Food.Contains("Собачий корм"),"mixed local/remote nutrition or joints");
            Check(r.Get("Выпито из ёмкостей")=="100 мл"&&r.Get("Серий питья")=="1","remote liquid leaked");
            Check(r.Get("Ящики: медицинские")==(host?"1":"—")&&r.Get("Укусов паукообразных")==(host?"1":"—"),"unavailable not zero / world scope");
            Check(r.Get("Причина смерти")==(host?"Лучевая болезнь":"Не установлена"),"spectator/peer fatal mechanism leak");
            Check(r.Get("Калории по игре")=="—","global calorie counter leaked");ids[peer++]=r.Get("Номер наблюдения");
            Check(r.Events.Last().Contains("локального персонажа"),"fabricated vanilla screen");
            Input.Press=KeyCode.F8;Tick(plug,time++);Input.Press=null;
            Check((bool)typeof(Plugin).GetField("archiveManual",F).GetValue(plug),"spectator F8");
            // Same owner revives; new life must not inherit old injuries. New body without a confirmed
            // death must also not inherit the unfinished predecessor's record.
            me.body.alive=true;Tick(plug,time++);me.body.limbs[0].dislocated=true;Tick(plug,time++);
            me.body=Player(9).body;Tick(plug,time++);me.body.alive=false;Together.NetBody.Signal(me);
            files=Directory.GetFiles(dir,"CW-*.txt",SearchOption.AllDirectories);
            Check(files.Length==2 && files.Select(Sheet.Load).Any(v=>v.Get("Новых вывихов")=="0"&&v.Get("Номер наблюдения")!=ids[peer-1]),"respawn/reset run identity");
            Call(plug,"OnDestroy");Together.Net.IsRunning=false;Together.ScavPlayer.LocalPlayer=null;
            Console.WriteLine("PASS MP "+side+": own joints="+r.Get("Новых вывихов")+" (not 8), remote death ignored; local event archived without a camera finale.");
        }
        Check(ids.All(x=>x.Length==32)&&ids[0]!=ids[1],"same run identity");
    }
}
