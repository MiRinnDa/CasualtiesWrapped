using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using CUObject=UnityEngine.Object;
namespace CasualtiesWrapped {
    public sealed partial class Plugin {
        FieldInfo foodCategory,calories,joint,limbOwner,stack,liquidId;
        PropertyInfo itemStats,amount;
        bool classify,biteOK,drinkOK;
        readonly Dictionary<int,bool> joints=new Dictionary<int,bool>();
        void Observe(MethodInfo target,string pre,string post){
            if(patches==null)patches=new Harmony(Id);
            patches.Patch(Required(target,"Цель наблюдения"),pre==null?null:new HarmonyMethod(GetType().GetMethod(pre,All)){priority=Priority.First},
                new HarmonyMethod(GetType().GetMethod(post,All)){priority=Priority.Last});
        }
        void BindSensors(Assembly ga,Type item,Type cam,Type limb){
            if(!verified)return;
            Bind32(ga,limb);
            BindGeo(item,ga.GetType("Body",true));
            try{itemStats=Required(item.GetProperty("Stats",All),"Item.Stats");foodCategory=Field(itemStats.PropertyType,"category",typeof(string));classify=true;}
            catch(Exception e){Logger.LogWarning("Категории рациона недоступны: "+e.Message);}
            try{calories=Field(cam,"caloriesConsumed",typeof(int));joint=Field(limb,"dislocated",typeof(bool));}
            catch(Exception e){Logger.LogWarning("Показатели тела недоступны: "+e.Message);}
            try{limbOwner=Field(limb,"body",ga.GetType("Body",true));
                foreach(string n in new[]{"SpiderHandler","SpiderHandlerTBE"})
                    Observe(ga.GetType(n,true).GetMethod("DamageLimb",All|BindingFlags.DeclaredOnly,null,new[]{limb},null),null,"Bitten");
                biteOK=true;
            }catch(Exception e){Logger.LogWarning("Укусы недоступны: "+e.Message);}
            try{Type container=ga.GetType("WaterContainerItem",true);
                amount=Required(container.GetProperty("CurrentTotal",All),"CurrentTotal"); if(amount.PropertyType!=typeof(float))throw new InvalidOperationException("CurrentTotal");
                stack=Required(container.GetField("stack",All),"stack");liquidId=Field(ga.GetType("LiquidStack",true),"liquidId",typeof(string));
                Observe(container.GetMethod("Drink",All,null,new[]{ga.GetType("Body",true),typeof(float),typeof(string)},null),"BeforeDrink","AfterDrink");drinkOK=true;
            }catch(Exception e){Logger.LogWarning("Питьё из ёмкостей недоступно: "+e.Message);}
        }
        static void Bitten(object __0,bool __runOriginal){
            try{if(__runOriginal && self!=null && self.biteOK && self.Current() && self.rec.BiteSensor && __0!=null && Same(self.limbOwner.GetValue(__0) as CUObject,self.body)){
                self.rec.Bites++;self.rec.Injury("Укус паукообразного");self.rec.Event("Укус паукообразного");}}
            catch(Exception e){if(self!=null)self.Logger.LogWarning("Пропущен укус: "+e.Message);}
        }
        sealed class Sip {internal Record R;internal string Liquid;internal float Start;}
        static void BeforeDrink(object __instance,object __0,out Sip __state){
            __state=null;
            try{if(self==null||!self.drinkOK||!self.Current()||!Same(__0 as CUObject,self.body))return;
                float before=(float)self.amount.GetValue(__instance,null);if(!(before>0))return;
                var list=self.stack.GetValue(__instance) as IList;
                string label=list!=null&&list.Count==1?self.liquidId.GetValue(list[0]) as string:list!=null && list.Count>1?"@mix":"";
                __state=new Sip{R=self.rec,Liquid=label,Start=before};
            }catch(Exception e){if(self!=null)self.Logger.LogWarning("Пропущен замер ёмкости: "+e.Message);}
        }
        static void AfterDrink(object __instance,Sip __state,bool __runOriginal){
            try{if(!__runOriginal||__state==null||self==null||__state.R!=self.rec||!self.Current())return;
                double loss=__state.Start-(float)self.amount.GetValue(__instance,null);
                self.rec.Drank(__instance,__state.Liquid,loss,UnityEngine.Time.unscaledTime,self.LiquidDisplay(__state.Liquid));}
            catch(Exception e){if(self!=null)self.Logger.LogWarning("Пропущено питьё: "+e.Message);}
        }
    }
}
