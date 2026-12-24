using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CUObject=UnityEngine.Object;
namespace CasualtiesWrapped{
    public sealed partial class Plugin{
        FieldInfo liquidNames,fromItem,localKey,skin,muscle,bleed,pain;
        MethodInfo locItem,locOther;PropertyInfo tradingBody;
        bool traderOK;long localGoreCue;
        void Bind32(Assembly ga,Type limb){
            try{
                var q=ga.GetType("LiquidType",true);liquidNames=Required(ga.GetType("Liquids",true).GetField("Registry",All),"Liquids.Registry");
                fromItem=Field(q,"localeFromItem",typeof(bool));localKey=Field(q,"localeName",typeof(string));
                var loc=ga.GetType("Locale",true);locItem=Required(loc.GetMethod("GetItem",All,null,new[]{typeof(string)},null),"Locale.GetItem");
                locOther=Required(loc.GetMethod("GetOther",All,null,new[]{typeof(string)},null),"Locale.GetOther");
            }catch(Exception){/* Exact liquid ID remains available when no display key exists. */}
            try{
                var trader=ga.GetType("TraderScript",true);tradingBody=Required(trader.GetProperty("body",All),"TraderScript.body");
                skin=Field(limb,"skinHealth",typeof(float));muscle=Field(limb,"muscleHealth",typeof(float));bleed=Field(limb,"bleedAmount",typeof(float));pain=Field(limb,"pain",typeof(float));
                Observe(ga.GetType("Body",true).GetMethod("DoGoreSound",All,null,Type.EmptyTypes,null),null,"MarkLocalCue");
                Observe(trader.GetMethod("TryHaggle",All,null,Type.EmptyTypes,null),"BeforeHaggle","AfterHaggle");traderOK=true;
            }catch(Exception e){Logger.LogWarning("Укусы торговца недоступны: "+e.Message);}
        }
        string LiquidDisplay(string id){
            if(string.IsNullOrEmpty(id)||id=="@mix"||locOther==null)return null;
            try{var registry=liquidNames.GetValue(null) as IDictionary;if(registry==null||!registry.Contains(id))return null;
                var def=registry[id];bool item=(bool)fromItem.GetValue(def);string key=item?id:localKey.GetValue(def) as string;
                if(String.IsNullOrWhiteSpace(key))return null;
                string label=Record.Clean((item?locItem:locOther).Invoke(null,new object[]{key}) as string);
                if(label.Length==0||label.IndexOf("MISSING",StringComparison.OrdinalIgnoreCase)>=0)return null;
                return label;
            }catch{return null;}
        }
        // Settlement occurs only when the same successful original call both issued the
        // local body's post-damage cue and altered the very same local limb by the
        // four verified bite-specific amounts. No sound is generated/recorded here.
        sealed class LimbRead {internal CUObject Limb;internal float Skin,Muscle,Bleed,Pain;}
        sealed class Haggle {internal Record Record;internal CUObject Body;internal long Cue;internal List<LimbRead> Limbs=new List<LimbRead>();}
        float Read(FieldInfo field,CUObject o){return (float)field.GetValue(o);}
        static void MarkLocalCue(object __instance,bool __runOriginal){
            try{if(__runOriginal&&self!=null&&self.traderOK&&Same(__instance as CUObject,self.body)&&self.Current())self.localGoreCue++;}
            catch{/* Missing cues must never affect gameplay. */}
        }
        static void BeforeHaggle(object __instance,out Haggle __state){
            __state=null;try{
                if(self==null||!self.traderOK||!self.Current()||!self.rec.TraderSensor||!Same(self.tradingBody.GetValue(__instance,null) as CUObject,self.body))return;
                var h=new Haggle{Record=self.rec,Body=self.body,Cue=self.localGoreCue};var all=self.limbs.GetValue(self.body) as Array;if(all==null)return;
                for(int i=3;i<all.Length;i++){var l=all.GetValue(i) as CUObject;if(!l||!Same(self.limbOwner.GetValue(l) as CUObject,self.body))continue;
                    h.Limbs.Add(new LimbRead{Limb=l,Skin=self.Read(self.skin,l),Muscle=self.Read(self.muscle,l),Pain=self.Read(self.pain,l),Bleed=self.Read(self.bleed,l)});}
                __state=h;
            }catch{/* Incomplete samples are not counted. */}
        }
        static bool Between(float x,float lo,float hi){return x>=lo-.002f&&x<=hi+.002f;}
        static void AfterHaggle(Haggle __state,bool __runOriginal){
            try{var h=__state;if(!__runOriginal||h==null||self==null||h.Record!=self.rec||h.Cue+1!=self.localGoreCue||!Same(h.Body,self.body)||!self.Current())return;
                foreach(var r in h.Limbs){var l=r.Limb;if(!l||!Same(self.limbOwner.GetValue(l) as CUObject,h.Body))continue;
                    if(Between(r.Skin-self.Read(self.skin,l),12,20)&&Between(r.Muscle-self.Read(self.muscle,l),25,40)&&
                       Between(self.Read(self.pain,l)-r.Pain,37,55)&&Between(self.Read(self.bleed,l)-r.Bleed,6,12)){
                        h.Record.TraderBites++;h.Record.Injury("Укус торговца");h.Record.Event("Укус торговца");break;}}
            }catch{/* No inferred damage outside the synchronous haggling call. */}
        }
    }
}
