using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace CasualtiesWrapped {
    internal sealed partial class Record {
        // Both Unity tags and old archives with the brackets already discarded.
        static readonly Regex wrappers=new Regex(@"[\(\[]\s*(?:<color=[^<>]*>[^<>]*</color>|color=#[0-9a-f]+(?:[0-9.,]+)?%\s*/color|[0-9]+(?:[.,][0-9]+)?%)\s*[\)\]]",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly Regex tags=new Regex(@"</?[a-zA-Z#][^<>\r\n]*>");
        internal static string Scrub(string s){s=s??"";if(s.Length>4096)s=s.Substring(0,4096);return tags.Replace(wrappers.Replace(s,""),"").Trim();}
        internal bool TraderSensor;internal int TraderBites;string firstInjury;
        internal void Injury(string what){if(firstInjury==null)firstInjury=TimeText(Seconds)+" · "+what;}
        internal bool FoodGroups,DrinkSensor,BiteSensor,JointSensor,WorldSensor;
        internal int Bites,Joints,Creatures,MedBoxes,FoodBoxes,CargoBoxes,PodChests,Drinks;
        internal int? Calories;
        object previousFoodObject,previousLiquidObject;
        double lastFood,lastDrink;
        internal double Volume;
        readonly Dictionary<string,double> liquids=new Dictionary<string,double>(StringComparer.Ordinal);
        static bool Start(object old,object obj,double last,double stamp){return obj==null||!ReferenceEquals(old,obj)||stamp<last||stamp-last>1;}
        internal void FoodPulse(object obj,string key,string name,double now){
            bool first=Start(previousFoodObject,obj,lastFood,now);previousFoodObject=obj;lastFood=now;previousLiquidObject=null;
            if(first)Eat(key,name);
        }
        readonly Dictionary<string,string> liquidLabels=new Dictionary<string,string>(StringComparer.Ordinal);
        internal void Drank(object obj,string identity,double ml,double now,string localized=null){
            if(!Finite(ml)||ml<=0)return;
            bool first=Start(previousLiquidObject,obj,lastDrink,now);previousLiquidObject=obj;lastDrink=now;previousFoodObject=null;
            string label=!String.IsNullOrWhiteSpace(localized)?Clean(localized):identity=="milk"?"Молоко":identity=="water"?"Вода":identity=="@mix"?"Смесь":Clean(identity);
            if(label.Length==0)label="Состав не определён";
            if(first){Drinks++;Event("Питьё: "+label);}
            string key=identity??"";liquidLabels[key]=label;
            double v;liquids.TryGetValue(key,out v);liquids[key]=v+ml;Volume+=ml;
        }
        internal void Destroyed(string kind){
            switch(kind){case "dropcapsule":Capsules++;Event("Вскрыта десантная капсула");break;
              case "medcrate":MedBoxes++;Event("Вскрыт медицинский ящик");break;
              case "foodbox":FoodBoxes++;Event("Вскрыт ящик с продовольствием");break;
              case "containercrate":CargoBoxes++;Event("Вскрыт грузовой ящик");break;
              case "lifepodchest":PodChests++;Event("Вскрыт сундук спасательной капсулы");break;
              case "@animal":Creatures++;Event("В мире погиб обитатель");break;}
        }
        void AddExtras(Sheet s){
            s.Legacy=false;s.D["Последние слова"]=LastWords??"";s.D["Источник слов"]=WordSource??"";s.D["Причина смерти"]=DeathCause??"Не установлена";s.D["Местный штамп"]=Sheet.LocalStamp(s.Stamp,TimeZoneInfo.Local);if(!String.IsNullOrEmpty(RunId))s.D["Номер наблюдения"]=RunId;if(Coop)s.D["Режим"]="Together · локальный персонаж";s.D["Питание по сериям"]=FoodGroups?"да":"нет";
            if(DrinkSensor){s.D["Выпито из ёмкостей"]=Volume.ToString("0.#",Ru)+" мл";s.D["Серий питья"]=Drinks.ToString();
                s.D["Основной напиток"]=liquids.Count==0?"Не зарегистрирован":String.Join(" / ",liquids.Where(x=>Math.Abs(x.Value-liquids.Values.Max())<.001).OrderBy(x=>x.Key,StringComparer.Ordinal).Take(2).Select(x=>liquidLabels[x.Key]).ToArray());}
            if(firstInjury!=null)s.D["Первая замеченная травма"]=firstInjury;
            if(TraderSensor)s.D["Укусов торговца"]=TraderBites.ToString();
            if(BiteSensor)s.D["Укусов паукообразных"]=Bites.ToString();
            if(JointSensor)s.D["Новых вывихов"]=Joints.ToString();
            if(Calories.HasValue)s.D["Калории по игре"]=Calories.ToString();
            if(WorldSensor){s.D["Погибло обитателей в мире"]=Creatures.ToString();s.D["Ящики: медицинские"]=MedBoxes.ToString();
              s.D["Ящики: продовольственные"]=FoodBoxes.ToString();s.D["Ящики: грузовые"]=CargoBoxes.ToString();s.D["Сундуки капсул"]=PodChests.ToString();}
        }
    }
    internal sealed partial class Sheet {
        internal bool Legacy=true;
        internal readonly SortedDictionary<string,string> D=new SortedDictionary<string,string>(StringComparer.Ordinal);
        internal string Get(string k){string v;return D.TryGetValue(k,out v)?v:"—";}
        IEnumerable<string> ExtraLines(){return Legacy?new string[0]:new[]{"[Наблюдения 03]"}.Concat(D.Select(x=>x.Key+" = "+x.Value));}
        void ReadExtras(IEnumerable<string> lines){foreach(string s in lines){if(s=="[Наблюдения 03]"){Legacy=false;continue;}if(Legacy)continue;var k=s.IndexOf(" = ",StringComparison.Ordinal);if(k>0 && D.Count<40){string key=Record.Clean(s.Substring(0,k));D[key]=key=="Последние слова"?Words.Plain(s.Substring(k+3)):Record.Clean(s.Substring(k+3));}}}
    }
}
