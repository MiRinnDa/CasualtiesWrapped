using System;
using System.IO;
using System.Reflection;
using CasualtiesWrapped;
using CUCoreLib.Helpers;
using UnityEngine;
internal static class CauseTest{
    const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static object M(Plugin p,string method,params object[] args){return typeof(Plugin).GetMethod(method,Flags).Invoke(p,args);}
    internal static void Run(string root){
        var me=new Body{alive=true};me.limbs[0].body=me;var remote=new Body{alive=true};remote.limbs[0].body=remote;
        PlayerCamera.main=new PlayerCamera{body=me};CUCoreUtils.Local=me;WorldGeneration.world=new WorldGeneration();
        BepInEx.Paths.ConfigPath=Path.Combine(root,"causes");var p=new Plugin();M(p,"Awake");
        typeof(Plugin).GetField("verified",Flags).SetValue(p,true);M(p,"BindCauses",typeof(Body).Assembly);
        for(int i=0;i<8;i++){
            me.alive=true;remote.alive=true;PlayerCamera.main.didDeathScreen=false;Time.unscaledTime+=2;M(p,"LateUpdate");
            var target=i==3?remote:me;bool stim=i==2||i==7;me.overdoseIndex=i==2?3:0;
            var args=new object[]{stim?(object)target.limbs[0]:target,null};M(null,stim?"StimBefore":"BodyLethalBefore",args);
            // 0 heat, 1 radiation, 2 overdose, 3 another body, 4 nonfatal method,
            // 5 skipped call, 6 restored life followed later by a different fatal event.
            if(i!=4)target.alive=false;
            M(null,i==1?"RadiantAfter":stim?"StimAfter":"HeatAfter",args[1],i!=5);
            if(i==6){me.alive=true;Time.unscaledTime+=1;M(p,"LateUpdate");}
            me.alive=false;PlayerCamera.main.didDeathScreen=true;Time.unscaledTime+=1;M(p,"LateUpdate");
            var s=(Sheet)typeof(Plugin).GetField("lastRecorded",Flags).GetValue(p);var expected=i==0?"Перегрев":i==1?"Лучевая болезнь":i==2?"Передозировка стимулятором":"Не установлена";
            if(s.Get("Причина смерти")!=expected)throw new Exception("Incorrect lethal attribution "+i);
        }M(p,"OnDestroy");Console.WriteLine("PASS: observed local thermal, radiation and stimulant fatal transitions; unrelated/dehydration, remote, nonfatal, skipped and recovery stay unknown.");
    }
}
