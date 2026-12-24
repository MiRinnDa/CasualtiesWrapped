using System;
using System.Globalization;
namespace CasualtiesWrapped {
    // All x coordinates are relative to the same unrotated EndScreen canvas parent.
    internal static class PaperLayout {
        internal static bool TryPlace(float min, float max, float nativeLeft, float nativeRight,
                                      out float center, out float scale) {
            center=0;scale=0;
            float w=nativeRight-nativeLeft, space=max-min;
            if (!(space>0 && w>0 && nativeLeft>=min && nativeRight<=max+1f)) return false;
            float margin=Math.Max(4f,Math.Min(w*.06f,space*.02f));
            float gap=Math.Max(margin,w*.05f);
            float avail=nativeLeft-gap-(min+margin);
            scale=Math.Min(1f,avail/w);
            if (!(scale>=.70f)) return false;
            float drawn=w*scale;
            float mirror=min+(max-nativeRight);
            float x=Math.Max(min+margin,Math.Min(nativeLeft-gap-drawn,mirror));
            center=x+drawn*.5f;
            return true;
        }
        internal const int Pages=5;
        // 0.3.2 crop: paper bottom ~934, note ink was centered at y779
        // on the preprinted rule. The clean row above is 746..776, centre 761.
        internal const float NoteCenterY=173f/918f, NoteHeight=22f;
        internal static float Reveal(float previous,float nativeAnchorY){
            if(previous>=1)return 1;
            float p=(nativeAnchorY+1000f)/66f;return Math.Max(previous,Math.Min(1,Math.Max(0,p)));
        }
        internal static int Step(int current,int delta){return (current+Pages+(delta<0?-1:1))%Pages;}
        internal static string Folio(int page){return "ЛИСТ "+(page+1).ToString("00")+" / "+Pages.ToString("00");}
        internal static readonly string[] Sections={"СВОДКА","ПИТАНИЕ","ТРАВМЫ","ВСКРЫТЫЕ КОНТЕЙНЕРЫ","ПОСЛЕДНИЕ СЛОВА"};
        internal struct Pose{internal float X,Y,Z,Scale;}
        // Margins in local sheet units, relative to the stationary rectangular page.
        // The previous turn retraces the physical path in reverse (back -> front).
        internal static Pose Flight(float t,float w,float h,float l,float r,float bottom,float top){
            double b=Math.Sin(Math.PI*Math.Min(1,Math.Max(0,t)));if(b<.00001||w<=0||h<=0)return new Pose{Scale=1};
            double k=1-.135*b, degrees=8.5*b;
            double ex,ey,rad;
            do{rad=degrees*Math.PI/180;ex=k*(w*Math.Cos(rad)+h*Math.Sin(rad))*.5-w*.5;
                ey=k*(h*Math.Cos(rad)+w*Math.Sin(rad))*.5-h*.5;
                if(ex<=Math.Min(l,r)&&ey<=Math.Min(bottom,top))break;
                degrees*=.5;
            }while(degrees>.00001);
            double dx=r>=l?Math.Min(w*.42*b,Math.Max(0,r-ex)):-Math.Min(w*.42*b,Math.Max(0,l-ex));
            double dy=Math.Min(h*.055*b,Math.Max(0,top-ey));
            return new Pose{X=(float)dx,Y=(float)dy,Z=(float)(r>=l?-degrees:degrees),Scale=(float)k};
        }
        static string FoodName(Sheet s){
            if(s.Meals=="0")return "НЕТ ЗАПИСЕЙ";string text=s.Food??"—";
            int cut=text.LastIndexOf("  × ",StringComparison.Ordinal);int n;
            return cut>=0&&int.TryParse(text.Substring(cut+4),out n)?text.Substring(0,cut):text;
        }
        static string Containers(Sheet s){int sum=0;foreach(string key in new[]{"Ящики: медицинские","Ящики: продовольственные","Ящики: грузовые","Сундуки капсул"}){
            int n;if(!int.TryParse(s.Get(key),out n)||n<0)return "—";sum+=n;}return sum.ToString();}
        internal static string[] Lines(Sheet s,int page,bool journal=false) {
            var a=new string[16];for(int i=0;i<a.Length;i++)a[i]="";
            a[0]="ДОПОЛНЕНИЕ К ОТЧЁТУ";a[1]=s.DisplayStamp();a[2]=journal?"ХРОНОЛОГИЯ":Sections[page];a[15]=journal?"ЖУРНАЛ":Folio(page);
            Action<int,string,string> row=(i,k,v)=>{a[4+2*i]=k;a[5+2*i]=v??"—";};
            if(journal){var e=s.Events??new string[0];int n=Math.Min(5,e.Length);for(int i=0;i<n;i++){
                var line=e[e.Length-n+i]??"";int k=line.IndexOf("  /  ",StringComparison.Ordinal);row(i,k<0?"СОБЫТИЕ":line.Substring(0,k),k<0?line:line.Substring(k+5));}}
            else if(page==0){row(0,"ПРИЧИНА СМЕРТИ",s.Get("Причина смерти")=="—"?"НЕТ ДАННЫХ В АРХИВЕ":s.Get("Причина смерти"));row(1,"ПЕРВАЯ ЗАМЕЧЕННАЯ ТРАВМА",s.Get("Первая замеченная травма"));
                row(2,"ВСКРЫТО ДЕСАНТНЫХ КАПСУЛ",s.Capsules);row(3,"ПОГИБЛО ОБИТАТЕЛЕЙ",s.Get("Погибло обитателей в мире"));a[14]="КОНТЕЙНЕРЫ И ОБИТАТЕЛИ — СОБЫТИЯ МИРА";}
            else if(page==1){row(0,"ЛЮБИМАЯ ЕДА",FoodName(s));row(1,s.Legacy||s.Get("Питание по сериям")!="да"?"СИГНАЛЫ ЕДЫ (АРХИВ)":"ПРИЁМЫ ПИЩИ",s.Meals);
                row(2,"ЛЮБИМЫЙ НАПИТОК",s.Get("Основной напиток"));row(3,"ВЫПИТО",s.Get("Выпито из ёмкостей"));
                a[14]="ПИТЬЁ УЧТЕНО ТОЛЬКО ИЗ ЁМКОСТЕЙ";}
            else if(page==2){row(0,"ПОЛУЧЕНО ПЕРЕЛОМОВ",s.Fractures);row(1,"ПОЛУЧЕНО ВЫВИХОВ",s.Get("Новых вывихов"));
                row(2,"ПОТЕРЯНО КРОВИ",s.Blood);row(3,"УКУСЫ ПАУКООБРАЗНЫХ",s.Get("Укусов паукообразных"));row(4,"УКУСЫ ТОРГОВЦА",s.Get("Укусов торговца"));}
            else if(page==3){row(0,"МЕДИЦИНСКИЕ ЯЩИКИ",s.Get("Ящики: медицинские"));row(1,"ПРОДОВОЛЬСТВЕННЫЕ ЯЩИКИ",s.Get("Ящики: продовольственные"));
                row(2,"ГРУЗОВЫЕ ЯЩИКИ",s.Get("Ящики: грузовые"));row(3,"СУНДУКИ СПАСАТЕЛЬНЫХ КАПСУЛ",s.Get("Сундуки капсул"));a[14]="ВСКРЫТИЯ В МИРЕ, НЕ ЛИЧНЫЙ СЧЁТ";}
            else{
                string value=s.Get("Последние слова");bool tracked=s.D.ContainsKey("Последние слова");bool any=tracked && !String.IsNullOrWhiteSpace(value);
                a[4]=any?s.Get("Источник слов").ToUpper(Record.Ru):"ЗАПИСЬ";
                var quote=Words.Wrap(any?value:tracked?"Не зафиксированы":"Нет данных в архиве");
                for(int i=0;i<quote.Length;i++)a[5+2*i]=quote[i];
            }
            for(int i=0;i<a.Length;i++)if(journal||page!=4||i<5||i>13||i%2==0)a[i]=Record.Clean(a[i]).ToUpper(Record.Ru);
            return a;
        }
    }
}
