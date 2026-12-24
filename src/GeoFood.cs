using System;
using System.Reflection;
using HarmonyLib;
using UO=UnityEngine.Object;
namespace CasualtiesWrapped {
    public sealed partial class Plugin {
        bool geoOK;FieldInfo itemCondition;
        sealed class GeoSample{internal Record Run;internal object Item;internal UO Actor;internal float Before;internal string Label;internal bool Ate;internal GeoSample Previous;}
        [ThreadStatic] static GeoSample activeGeo;
        void BindGeo(Type item,Type b){
            try{
                // Symbol and signature from Item.SetupItems on the pinned game MVID.
                var factory=Required(item.GetNestedType("<>c",BindingFlags.Public|BindingFlags.NonPublic),"Item factory");
                BindGeoMethods(item,b,Required(factory.GetMethod("<SetupItems>b__44_96",All,null,new[]{b,item},null),"geofruit use"));
            }catch(Exception e){Logger.LogWarning("Геофрукт: отдельный датчик недоступен: "+e.Message);}
        }
        void BindGeoMethods(Type item,Type b,MethodInfo use){
            itemCondition=Field(item,"condition",typeof(float));
            var nutrition=Required(b.GetMethod("Eat",All,null,new[]{typeof(float),typeof(float),typeof(int)},null),"Body.Eat(3)");
            Observe(nutrition,null,"GeoBodyAte");
            var flags=BindingFlags.Static|BindingFlags.NonPublic;
            var pre=new HarmonyMethod(typeof(Plugin).GetMethod("GeoBefore",flags)){priority=Priority.First};
            var post=new HarmonyMethod(typeof(Plugin).GetMethod("GeoAfter",flags)){priority=Priority.Last};
            var finalizer=new HarmonyMethod(typeof(Plugin).GetMethod("GeoFinally",flags)){priority=Priority.Last};
            patches.Patch(use,pre,post,null,finalizer,null);
            geoOK=true;
        }
        static void GeoBefore(object __0,object __1,out GeoSample __state){
            __state=null;
            try{
                if(self==null||!self.geoOK||!self.Current()||!Same(__0 as UO,self.body)||__1==null||
                   !( __1 is UO )||!(UO)__1|| (self.id.GetValue(__1) as string)!="geofruit")return;
                var c=(float)self.itemCondition.GetValue(__1);if(!Record.Finite(c)||c<=0)return;
                string name=null;
                try{name=Record.Clean(self.foodName.GetValue(__1,null) as string);}catch{}
                if(String.IsNullOrWhiteSpace(name)&&self.locItem!=null)try{name=Record.Clean(self.locItem.Invoke(null,new object[]{"geofruit"}) as string);}catch{}
                __state=new GeoSample{Run=self.rec,Actor=self.body,Item=__1,Before=c,Label=String.IsNullOrWhiteSpace(name)?"geofruit":name,Previous=activeGeo};
                activeGeo=__state;
            }catch{/* Unconfirmed calls must not alter the game or register a meal. */}
        }
        static void GeoBodyAte(object __instance,bool __runOriginal){
            var g=activeGeo;if(g!=null && __runOriginal && Same(__instance as UO,g.Actor))g.Ate=true;
        }
        static bool GeoOwnsSignal(object who){
            // CUCoreLib forwards a shared usingItem pointer. During this action the actual source is the captured fruit, not that pointer.
            var g=activeGeo;return g!=null&&Same(who as UO,g.Actor);
        }
        static void GeoAfter(GeoSample __state,bool __runOriginal){
            try{
                var g=__state;if(g==null||!g.Ate||!__runOriginal||self==null||!ReferenceEquals(g.Run,self.rec)||!self.Current()||!Same(self.body,g.Actor))return;
                // Read a managed field on the captured Item, not a Unity getter after item destruction.
                float leftover=(float)self.itemCondition.GetValue(g.Item),delta=g.Before-leftover;
                if(!Record.Finite(delta)||Math.Abs(delta-.5f)>.0005f)return;
                g.Run.FoodPulse(g.Item,"geofruit",g.Label,UnityEngine.Time.unscaledTime);
            }catch{/* No inference from calories or inventory disappearance. */}
        }
        // Void finalizer leaves any original exception unchanged; restore nested scope.
        static void GeoFinally(GeoSample __state){if(__state!=null&&ReferenceEquals(activeGeo,__state))activeGeo=__state.Previous;}
    }
}
