using System;
using System.Reflection;
using HarmonyLib;
using CUObject=UnityEngine.Object;
namespace CasualtiesWrapped {
    public sealed partial class Plugin{
        struct Crossing{internal Record life;internal CUObject subject;}
        FieldInfo causeLimb,overdoseCause;
        // The state lives only across one original call. Never infer a cause from the last attack,
        // a debuff, thirst level or a lethal-looking value on the final frame.
        Crossing CauseBefore(CUObject victim){
            if(!Same(victim,body)||!WordCurrent())return default(Crossing);
            return new Crossing{life=rec,subject=victim};
        }
        void CauseAfter(Crossing x,bool ran,string label){
            if(!ran||x.life==null||!ReferenceEquals(x.life,rec)||!Same(x.subject,body)||!Current()||(bool)alive.GetValue(body,null))return;
            rec.DeathCause=label;
        }
        static void BodyLethalBefore(object __instance,out Crossing __state){__state=default(Crossing);try{if(self!=null)__state=self.CauseBefore(__instance as CUObject);}catch{}}
        static void StimBefore(object __0,out Crossing __state){__state=default(Crossing);try{if(self!=null&&__0!=null&&self.causeLimb!=null)__state=self.CauseBefore(self.causeLimb.GetValue(__0) as CUObject);}catch{}}
        static void HeatAfter(Crossing __state,bool __runOriginal){try{if(self!=null)self.CauseAfter(__state,__runOriginal,"Перегрев");}catch{}}
        static void RadiantAfter(Crossing __state,bool __runOriginal){try{if(self!=null)self.CauseAfter(__state,__runOriginal,"Лучевая болезнь");}catch{}}
        static void StimAfter(Crossing __state,bool __runOriginal){try{if(self!=null&&__state.life!=null&&self.overdoseCause!=null&&(int)self.overdoseCause.GetValue(__state.subject)==3)self.CauseAfter(__state,__runOriginal,"Передозировка стимулятором");}catch{}}
        bool BindLethal(MethodInfo target,string pre,string post){
            if(target==null||target.ReturnType!=typeof(void))return false;
            try{patches=patches??new Harmony(Id);patches.Patch(target,WH(pre,Priority.Last),WH(post,Priority.First));return true;}
            catch{return false;}
        }
        void BindCauses(Assembly g){
            if(!verified)return;
            try{var b=actor.FieldType;var l=g.GetType("Limb",true);causeLimb=Field(l,"body",b);
                var pk=g.GetType("Painkillers");bool heat=pk!=null&&BindLethal(b.GetMethod("HandleBodyTemperature",All,null,new[]{pk},null),"BodyLethalBefore","HeatAfter");
                bool rad=BindLethal(b.GetMethod("HandleRadiationSickness",All,null,Type.EmptyTypes,null),"BodyLethalBefore","RadiantAfter");
                var liq=g.GetType("Liquids");overdoseCause=b.GetField("overdoseIndex",All);bool stim=liq!=null&&overdoseCause!=null&&overdoseCause.FieldType==typeof(int)&&BindLethal(liq.GetMethod("LowGradeStimulantStep",All,null,new[]{l},null),"StimBefore","StimAfter");
                Logger.LogInfo("Причины: перегрев="+heat+"; облучение="+rad+"; стимулятор="+stim);
            }catch(Exception e){Logger.LogWarning("Датчики причин недоступны: "+e.GetType().Name);}
        }
    }
}
