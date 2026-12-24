using System;
using System.Linq;
using CasualtiesWrapped;
internal static class PaperTests {
    static void Must(bool condition,string desc){if(!condition)throw new Exception(desc);}
    internal static void Run(){
        float center,k; Must(PaperLayout.TryPlace(0,1920,1190,1850,out center,out k),"actual report layout");
        Must(Math.Abs(center-400)<.01 && k==1,"660px and matching left inset of 70px");
        Must(PaperLayout.TryPlace(-960,960,230,890,out center,out k)&&Math.Abs(center+560)<.01,"parent pivot");
        for(int width=320;width<=3840;width+=13)for(int page=100;page<width;page+=19){
            float left=width-20-page;
            if(PaperLayout.TryPlace(0,width,left,left+page,out center,out k)){
                Must(k>=.70 && k<=1, "legible scale");
                Must(center-page*k*.5f>=0 && center+page*k*.5f<left,"no overlap");
            }
        }
        Must(!PaperLayout.TryPlace(0,800,110,770,out center,out k),"narrow case stays hidden");
        var sh=new Sheet{Stamp="2025-02-01 11:12:13 UTC",Time="00:09:17",Layer="2",Blood="0,456 л",
              Meals="0",Food="не зарегистрирована",Capsules="3",Fractures="2",Events=new[]{"00:00:05  /  Вскрыта десантная капсула"}};
        var east=TimeZoneInfo.CreateCustomTimeZone("test+10",TimeSpan.FromHours(10),"test","test");
        Must(Sheet.LocalStamp("2026-12-24 10:36:24 UTC",east)=="2XXX-12-24-20-36-24","player observed UTC+10 to in-world timestamp");
        Must(Sheet.LocalStamp("2026-12-31 19:15:00 UTC",east)=="2XXX-01-01-05-15-00","UTC day / year rollover");
        Must(Sheet.ValidNativeStamp("2XXX-12-24-20-36-25")&&!Sheet.ValidNativeStamp("2XXX-13-01-90-00-00")&&!Sheet.ValidNativeStamp("UTC"),"native timestamp validation");
        sh.NativeStamp="2XXX-12-24-20-36-25";Must(PaperLayout.Lines(sh,1)[1]==sh.NativeStamp&&sh.Lines()[1]==sh.Stamp,"exact native seconds on screen only");
        float e0=0;foreach(float y in new[]{-1000f,-980,-967,-950,-934,-900,-1000}){float next=PaperLayout.Reveal(e0,y);Must(next>=e0&&next<=1,"initial intro never retriggers");if(y==-967)Must(next==.5f,"midpoint follows vanilla");e0=next;}
        Must(e0==1&&PaperLayout.Reveal(0,-1001)==0,"does not flash at entry");
        // From the 0.3.2 cropped screenshot: bottom 934, black rules at 743 and 779.
        float cy=934-918*PaperLayout.NoteCenterY;
        Must(cy-PaperLayout.NoteHeight/2>746 && cy+PaperLayout.NoteHeight/2<776,"note fits the clean paper band at 1x");
        var v=PaperLayout.Lines(sh,0);
        Must(v.Length==16 && v[5]=="НЕТ ДАННЫХ В АРХИВЕ"&&v[7]=="—"&&v[9]=="3"&&v[11]=="—","old record no fake creatures");
        Must(PaperLayout.Lines(sh,1)[5]=="НЕТ ЗАПИСЕЙ"&&PaperLayout.Lines(sh,1)[9]=="—","old nutrition");
        Must(PaperLayout.Lines(sh,2)[5]=="2" && PaperLayout.Lines(sh,2)[7]=="—","legacy trauma");
        var j=PaperLayout.Lines(sh,0,true);Must(j[4]=="00:00:05"&& j[5]=="ВСКРЫТА ДЕСАНТНАЯ КАПСУЛА","journal");
        Must(PaperLayout.Step(0,-1)==4&&PaperLayout.Step(4,1)==0&&PaperLayout.Lines(sh,4)[15]=="ЛИСТ 05 / 05"&&PaperLayout.Lines(sh,0)[15]=="ЛИСТ 01 / 05"&&PaperLayout.Lines(sh,4)[5]=="Нет данных в архиве","folio order");
        foreach(var k0 in new[]{0,6,70,190})foreach(var r0 in new[]{0,7,220,450})foreach(var h0 in new[]{0,12,80})
            for(int frame=0;frame<=70;frame++){
                var q=PaperLayout.Flight(frame/70f,660,906,k0,r0,h0,h0);double rad=Math.Abs(q.Z*Math.PI/180);
                double wx=q.Scale*(660*Math.Cos(rad)+906*Math.Sin(rad))/2,hy=q.Scale*(906*Math.Cos(rad)+660*Math.Sin(rad))/2;
                Must(q.X-wx>=-330-k0-.01&&q.X+wx<=330+r0+.01&&q.Y-hy>=-453-h0-.01&&q.Y+hy<=453+h0+.01,"moving corners escaped");
            }
        var peak=PaperLayout.Flight(.5f,660,906,65,225,80,80);
        Must(peak.X>190&&Math.Abs(peak.Z)>7,"visible arc at 1920 instead of ~45px");
        var food=PaperLayout.Lines(sh,1);Must(!food.Any(x=>x.Contains("КАЛОРИИ"))&&food[2]=="ПИТАНИЕ"&&food[3]=="","section and spacing");
        sh.Legacy=false;sh.D["Питание по сериям"]="да";sh.Food="Корм  × 2";sh.Meals="2";sh.D["Выпито из ёмкостей"]="1800 мл";
        food=PaperLayout.Lines(sh,1);Must(food[5]=="КОРМ"&&food[6]=="ПРИЁМЫ ПИЩИ"&&food[7]=="2"&&food[10]=="ВЫПИТО"&&food[11]=="1800 МЛ","one label per value");
        sh.D["Последние слова"]="Тише, тут кто-то есть. Я проверю левую дверь.";sh.D["Источник слов"]="Реплика персонажа";
        var w=PaperLayout.Lines(sh,4);Must(w[4]=="РЕПЛИКА ПЕРСОНАЖА"&&w[5]=="Тише, тут кто-то есть."&&w[7]=="Я проверю левую дверь.","case, word wrap, no premature clipping");
        var longWord=String.Concat(Enumerable.Repeat("ю",300));Must(Words.Wrap(longWord).Length==5&&Words.Wrap(longWord)[4].EndsWith("…"),"bounded fifth sheet");
        Must(Words.Plain("<b>Раз</b>  <x>  1 < 2")=="Раз <x> 1 < 2"&&Words.Plain("1\r\n2\0")=="1 2","preserve literal angle brackets and digits; remove real controls/tags");
        var a=new Record{EatSensor=true,FoodGroups=true,DrinkSensor=true,JointSensor=true,BiteSensor=true,WorldSensor=true,TraderSensor=true,TraderBites=0,Coop=false,RunId="synthetic",Calories=840,Joints=2,Bites=1,Fractures=4};
        var obj=new object();for(int i=0;i<10;i++)a.Drank(obj,"milk",100,2+i*.2);
        a.Drank(obj,"milk",0,90);a.Drank(obj,"water",80,7);
        a.FoodPulse(obj,"dogfood","Корм",10);a.FoodPulse(obj,"dogfood","Корм",10.2);a.FoodPulse(obj,"dogfood","Корм",12);
        a.FoodPulse(new object(),"dogfood","Корм",12.1);
        var outp=a.Close(DateTime.UtcNow);
        Must(outp.Get("Основной напиток")=="Молоко"&&outp.Get("Серий питья")=="2"&&outp.Get("Выпито из ёмкостей")=="1080 мл","10 sips from one container; gap/zero");
        Must(outp.Meals=="3" && outp.Food=="Собачий корм  × 3","group only same physical food");
        Must(Record.Clean("Коробка молока (<color=#abcd12>10%</color>)")=="Коробка молока","native rich tag");
        Must(Record.Clean("Коробка молока (color=#E4150110%/color)  × 10")=="Коробка молока   × 10","legacy mangled colour");
        Console.WriteLine("PASS: actual screen example, pivot, widths to 3840, narrow-window guard, paper values and journal.");
    }
}
