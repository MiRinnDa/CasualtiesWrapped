using System;
using System.Reflection;
using UnityEngine;
namespace CasualtiesWrapped {
    public sealed partial class Plugin {
        // Read the stock layout; create only presentation components, not a cloned
        // PlayerCamera, Canvas, animator, localization behaviour, or buttons.
        static readonly string[] slots={"StatusReport","SystemTime","MissionObjective","ID","PhysicalStatus","PhysicalStatusResult",
            "MentalStatus","MentalStatusResult","Depth","DepthRes","Calories","CaloriesRes","Casualties","Unknown"};
        static readonly string[] imageStyle={"sprite","overrideSprite","type","useSpriteMesh","preserveAspect","fillCenter","fillMethod",
            "fillAmount","fillClockwise","fillOrigin","pixelsPerUnitMultiplier","material","color"};
        static readonly string[] textStyle={"font","fontSharedMaterial","fontSize","fontStyle","fontWeight","alignment","color",
            "margin","characterSpacing","wordSpacing","lineSpacing","paragraphSpacing","extraPadding","isRightToLeftText","horizontalMapping","verticalMapping"};
        sealed class Face {internal RectTransform root;internal Component[] rows;internal Component image;internal readonly Component[] clicks=new Component[3];}
        RectTransform originalPaper,supplement;Face front,other;RectTransform[] edges; Type buttonType;
        FieldInfo nativeRect;PropertyInfo textProperty;Sheet printed;bool printedJournal,nativeSurface,paperFailed,layoutLogged,warnedSpace,opened;
        readonly Vector3[] corners=new Vector3[4];
        int page,next,dir;float turn=-1,openFraction,entry;Component nativeTimeText;Sheet enteredFor;float retryPaper;
        static PropertyInfo Prop(Component c,string name){return c.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public);}
        static void CopyProps(Component from,Component to,string[] list) {
            foreach(string k in list){var p=Prop(from,k);if(p!=null&&p.CanRead&&p.CanWrite)p.SetValue(to,p.GetValue(from,null),null);}
        }
        static void SetProp(Component c,string key,object v){var p=Prop(c,key);if(p!=null&&p.CanWrite)p.SetValue(c,v,null);}
        static void RectLike(RectTransform a,RectTransform b) {
            b.anchorMin=a.anchorMin;b.anchorMax=a.anchorMax;b.pivot=a.pivot;
            b.sizeDelta=a.sizeDelta;b.anchoredPosition3D=a.anchoredPosition3D;
            b.localRotation=a.localRotation;b.localScale=a.localScale;
        }
        static RectTransform Child(string name,Transform parent){
            var g=new GameObject(name,typeof(RectTransform));g.layer=parent.gameObject.layer;
            var rt=(RectTransform)g.transform;rt.SetParent(parent,false);return rt;
        }
        static Component Graphic(Transform node,string expected) {
            if(!node)throw new InvalidOperationException("Нет визуального узла "+expected);
            foreach(var c in node.GetComponents<Component>())if(c && c.GetType().FullName==expected)return c;
            throw new InvalidOperationException("Не найден "+expected+" в "+node.name);
        }
        static void EnumProp(Component c,string key,string value){var p=Prop(c,key);if(p!=null)p.SetValue(c,Enum.Parse(p.PropertyType,value),null);}
        Component MakeImage(RectTransform rt,Component source,bool hit){
            var q=rt.gameObject.AddComponent(source.GetType());CopyProps(source,q,imageStyle);SetProp(q,"raycastTarget",hit);return q;
        }
        void Button(RectTransform rt,Component hit,UnityEngine.Events.UnityAction callback){
            var b=rt.gameObject.AddComponent(buttonType);SetProp(b,"targetGraphic",hit);EnumProp(b,"transition","None");
            var n=Prop(b,"navigation");if(n!=null){var nav=n.GetValue(b,null);var m=nav.GetType().GetProperty("mode");
                if(m!=null){m.SetValue(nav,Enum.Parse(m.PropertyType,"None"),null);n.SetValue(b,nav,null);}}
            var evt=(UnityEngine.Events.UnityEvent)Prop(b,"onClick").GetValue(b,null);evt.AddListener(callback);
        }
        static void Fit(RectTransform rt){rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;}
        void ToggleSheet(){if(turn<0 && entry>=.9999f)opened=!opened;}
        void Turn(int direction){
            if(!opened||openFraction<.95f||turn>=0||logPage||shown==null)return;
            dir=direction;next=PaperLayout.Step(page,dir);Paint(other,next,false);other.root.gameObject.SetActive(true);
            other.root.SetAsLastSibling();front.root.SetAsLastSibling();Hits(front,false);Hits(other,false);turn=0;
        }
        static Component Label(RectTransform dest,Component original) {
            var txt=dest.gameObject.AddComponent(original.GetType());CopyProps(original,txt,textStyle);
            SetProp(txt,"richText",false);SetProp(txt,"raycastTarget",false);SetProp(txt,"enableWordWrapping",false);
            float size=Convert.ToSingle(Prop(original,"fontSize").GetValue(original,null));
            SetProp(txt,"fontSizeMin",size*.73f);SetProp(txt,"fontSizeMax",size);SetProp(txt,"enableAutoSizing",true);
            EnumProp(txt,"overflowMode","Ellipsis");return txt;
        }
        void Nav(Face f,Component tmpl,Component srcImage,float anchor,int direction){
            var rt=Child(direction<0?"Назад":"Вперёд",f.root);rt.anchorMin=rt.anchorMax=new Vector2(anchor,0);
            rt.pivot=new Vector2(.5f,0);rt.anchoredPosition=new Vector2(0,32);rt.sizeDelta=new Vector2(98,62);
            var hit=rt.gameObject.AddComponent(srcImage.GetType());f.clicks[direction<0?1:2]=hit;SetProp(hit,"color",new Color(0,0,0,0));SetProp(hit,"raycastTarget",true);
            var inner=Child("Знак",rt);Fit(inner);var tk=Label(inner,tmpl);EnumProp(tk,"alignment","Center");
            SetProp(tk,"margin",Vector4.zero);SetProp(tk,"enableAutoSizing",false);SetProp(tk,"fontSize",38f);SetProp(tk,"text",direction<0?"<":">");
            Button(rt,hit,()=>{if(logPage){logPage=false;return;}Turn(direction);});
        }
        Face MakeFace(RectTransform src,Component srcImage){
            var f=new Face{root=Child("Бумага",supplement),rows=new Component[16]};Fit(f.root);
            f.image=MakeImage(f.root,srcImage,true);f.clicks[0]=f.image;Button(f.root,f.image,ToggleSheet);
            for(int i=0;i<12;i++){
                var row=src.Find(slots[i]) as RectTransform;var original=Graphic(row,"TMPro.TextMeshProUGUI");
                var dest=Child("Строка "+(i+1),f.root);RectLike(row,dest);f.rows[i]=Label(dest,original);
            }
            var head=f.rows[2];SetProp(head,"enableAutoSizing",true);SetProp(head,"fontSizeMax",42f);SetProp(head,"fontSizeMin",30f);
            // Extend the native form's 3-line rhythm onto existing empty ruled lines.
            for(int i=0;i<2;i++){
                var srcRt=(RectTransform)f.rows[10+i].transform;
                var dest=Child("Дополнительная строка "+i,f.root);RectLike(srcRt,dest);
                // Compute the row spacing in the shared parent space (works with different anchors).
                var prior=(RectTransform)f.rows[8+i].transform;dest.localPosition=srcRt.localPosition+(srcRt.localPosition-prior.localPosition);
                f.rows[12+i]=Label(dest,f.rows[10+i]);
            }
            var note=Child("Примечание",f.root);note.anchorMin=note.anchorMax=new Vector2(.5f,PaperLayout.NoteCenterY);
            note.sizeDelta=new Vector2(600,PaperLayout.NoteHeight);note.pivot=new Vector2(.5f,.5f);note.anchoredPosition=Vector2.zero;
            f.rows[14]=Label(note,f.rows[1]);EnumProp(f.rows[14],"alignment","Left");SetProp(f.rows[14],"margin",Vector4.zero);
            SetProp(f.rows[14],"fontSizeMax",19f);SetProp(f.rows[14],"fontSizeMin",17f);
            Nav(f,f.rows[2],srcImage,.24f,-1);Nav(f,f.rows[2],srcImage,.76f,1);
            var footer=Child("Номер страницы",f.root);footer.anchorMin=footer.anchorMax=new Vector2(.5f,0);footer.pivot=new Vector2(.5f,0);
            footer.anchoredPosition=new Vector2(0,35);footer.sizeDelta=new Vector2(205,54);
            // Reuse an otherwise unused footer slot for the folio number.
            var no=Label(footer,f.rows[2]);EnumProp(no,"alignment","Center");SetProp(no,"margin",Vector4.zero);
            SetProp(no,"fontSizeMax",27f);SetProp(no,"fontSizeMin",22f);f.rows[15]=no;return f;
        }
        void Paint(Face f,int p,bool journal){
            var lines=PaperLayout.Lines(shown,p,journal);
            for(int i=0;i<lines.Length;i++)textProperty.SetValue(f.rows[i],lines[i],null);
        }
        void BuildPaper(RectTransform src,RectTransform parent){
            nativeTimeText=Graphic(src.Find("SystemTime"),"TMPro.TextMeshProUGUI");var img=Graphic(src,"UnityEngine.UI.Image");buttonType=img.GetType().Assembly.GetType("UnityEngine.UI.Button",true);
            if(Prop(img,"sprite").GetValue(img,null)==null&&Prop(img,"overrideSprite").GetValue(img,null)==null)throw new InvalidOperationException("Нет спрайта бумаги");
            supplement=Child("CW • картотека",parent);supplement.gameObject.SetActive(false);
            supplement.anchorMin=supplement.anchorMax=parent.pivot;supplement.pivot=new Vector2(.5f,.5f);
            supplement.sizeDelta=src.rect.size;
            // Stationary transparent hit shield: in-flight paper and its travelling
            // arrows never take clicks outside the resting footprint.
            var shield=supplement.gameObject.AddComponent(img.GetType());SetProp(shield,"color",new Color(0,0,0,0));SetProp(shield,"raycastTarget",true);
            edges=new RectTransform[2];for(int i=0;i<2;i++){
                edges[i]=Child("Край "+i,supplement);Fit(edges[i]);edges[i].anchoredPosition=new Vector2(2*(2-i),-4*(2-i));
                var q=MakeImage(edges[i],img,false);Color c=(Color)Prop(q,"color").GetValue(q,null);float v=i==0?.80f:.90f;SetProp(q,"color",new Color(c.r*v,c.g*v,c.b*v,c.a));
            }
            front=MakeFace(src,img);other=MakeFace(src,img);textProperty=Prop(front.rows[0],"text");other.root.gameObject.SetActive(false);printed=null;
        }
        void HidePaper(){if(supplement&&supplement.gameObject.activeSelf)supplement.gameObject.SetActive(false);}
        partial void ReleasePaper(){
            if(supplement){supplement.gameObject.SetActive(false);UnityEngine.Object.Destroy(supplement.gameObject);}
            supplement=null;front=other=null;edges=null;printed=null;layoutLogged=false;turn=-1;openFraction=0;entry=0;enteredFor=null;nativeTimeText=null;opened=false;
        }
        static void Hits(Face f,bool yes){foreach(var c in f.clicks)if(c)SetProp(c,"raycastTarget",yes);}
        static void Rest(Face f){Hits(f,true);f.root.anchoredPosition=Vector2.zero;f.root.localRotation=Quaternion.identity;f.root.localScale=Vector3.one;}
        void Motion(float dt,float left,float right,float down,float up){
            if(turn<0)return;turn=Mathf.Min(1,turn+dt/.35f);
            // Next: old sheet arcs behind the stack. Previous: incoming back sheet
            // retraces that path and lands on top. Do not move the stock paper.
            Face moving=dir>0?front:other;
            float phase=dir>0?turn:1-turn;
            var p=PaperLayout.Flight(phase,supplement.rect.width,supplement.rect.height,left,right,down,up);
            if(turn>=.5f)other.root.SetAsLastSibling();else front.root.SetAsLastSibling();
            moving.root.anchoredPosition=new Vector2(p.X,p.Y);moving.root.localRotation=Quaternion.Euler(0,0,p.Z);moving.root.localScale=Vector3.one*p.Scale;
            if(turn>=1){Rest(front);Rest(other);front.root.gameObject.SetActive(false);var old=front;front=other;other=old;page=next;turn=-1;}
        }
        partial void SyncPaper(){
            nativeSurface=false;
            try{
                if(!panel||shown==null||mainField==null){HidePaper();return;}
                var cam=mainField.GetValue(null) as Component;if(!cam){HidePaper();return;}
                if(cooperative && (!dead||!mpReport||!Same(actor.GetValue(cam) as UnityEngine.Object,ownedBody)||!(bool)death.GetValue(cam))){HidePaper();return;}
                if(nativeRect==null)nativeRect=cam.GetType().GetField("deathStats",All);
                var src=nativeRect==null?null:nativeRect.GetValue(cam) as RectTransform;if(!src||!src.gameObject.activeInHierarchy){HidePaper();return;}
                nativeSurface=true;
                if(originalPaper!=src){ReleasePaper();originalPaper=src;paperFailed=false;warnedSpace=false;retryPaper=0;}
                var parent=src.parent as RectTransform;if(!parent||paperFailed)return;
                var r=parent.rect;src.GetWorldCorners(corners);var bl=parent.InverseTransformPoint(corners[0]);var tr=parent.InverseTransformPoint(corners[2]);
                float w=tr.x-bl.x;if(w<=0)return;
                // Native open stop on the inspected build is 64/672 in from the right edge.
                // Reserve its open footprint even while the other sheet is folded.
                float right=Mathf.Min(tr.x,r.xMax-w*(64f/672f)),x,k;
                if(!PaperLayout.TryPlace(r.xMin,r.xMax,right-w,right,out x,out k)){HidePaper();if(!warnedSpace){Logger.LogInfo("Нет места для картотеки.");warnedSpace=true;}return;}
                if(!supplement){if(Time.unscaledTime<retryPaper)return;retryPaper=Time.unscaledTime+.5f;BuildPaper(src,parent);}
                if(!ReferenceEquals(enteredFor,lastRecorded)){enteredFor=lastRecorded;entry=0;}
                entry=verified?PaperLayout.Reveal(entry,src.anchoredPosition.y):Mathf.MoveTowards(entry,1,1.5f*Time.unscaledDeltaTime);
                // The running game fills SystemTime before starting the receipt animation.
                // Only use that text for its *own* record, never paste it into another date in the archive.
                bool stampChanged=false;
                if(nativeTimeText && ReferenceEquals(shown,lastRecorded) && entry>0 && shown.NativeStamp==null){
                    var text=textProperty.GetValue(nativeTimeText,null) as string;
                    if(Sheet.ValidNativeStamp(text)){shown.NativeStamp=text;stampChanged=true;}
                }
                if(printed!=shown||printedJournal!=logPage||stampChanged){
                    if(printed!=shown){page=0;opened=false;openFraction=0;}
                    turn=-1;Rest(other);Rest(front);other.root.gameObject.SetActive(false);
                    Paint(front,page,logPage);printed=shown;printedJournal=logPage;
                }
                supplement.sizeDelta=src.rect.size;supplement.localScale=new Vector3(src.localScale.x*k,src.localScale.y*k,src.localScale.z);
                float dt=Time.unscaledDeltaTime, h=(tr.y-bl.y)*k;
                openFraction=Mathf.MoveTowards(openFraction,opened?1:0,dt/.28f);
                float eased=openFraction*openFraction*(3-2*openFraction);
                float hidden=r.yMin-h*.5f-2,folded=r.yMin-h*.5f+Mathf.Min(h*.14f,106*k);
                float baseY=Mathf.Lerp(hidden,folded,entry);
                supplement.localPosition=new Vector3(x,Mathf.Lerp(baseY,r.center.y,eased),src.localPosition.z);
                if(!supplement.gameObject.activeSelf)supplement.gameObject.SetActive(true);
                if(turn>=0) {
                    float sx=Mathf.Max(.01f,supplement.localScale.x),sy=Mathf.Max(.01f,supplement.localScale.y);
                    float y=supplement.localPosition.y,half=w*k*.5f;
                    float side=Mathf.Min(right-w-8,Mathf.Max(r.center.x,x+half));
                    Motion(dt,Mathf.Max(0,(x-half-r.xMin-5)/sx),Mathf.Max(0,(side-x-half-5)/sx),
                        Mathf.Max(0,(y-h*.5f-r.yMin-3)/sy),Mathf.Max(0,(r.yMax-y-h*.5f-3)/sy));
                }
                if(!layoutLogged){layoutLogged=true;Logger.LogInfo("Картотека: 5 независимых листов, кнопки и образцы шрифта готовы.");}
            }catch(Exception e){ReleasePaper();paperFailed=true;Logger.LogWarning("Картотека не показана; ванильная бумага не изменена: "+e);}
        }
    }
}
