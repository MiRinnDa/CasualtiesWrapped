// Optional, observation only. No packet handlers, sockets or RPCs are registered.
using System;
using System.Linq;
using System.Reflection;
using CUObject=UnityEngine.Object;
namespace CasualtiesWrapped {
    public sealed partial class Plugin {
        Assembly mpAssembly;
        PropertyInfo mpRunning,mpServer,mpIsLocal,mpId;
        FieldInfo mpLocal,mpBody,mpIdValue;
        EventInfo mpDeath;Delegate mpHandler;
        bool mpKnown,cooperative,sessionKnown,mpReport,awaitingPaper;
        float retryMp;
        CUObject owner,ownedBody;ushort ownerId;
        void BindTogether(Assembly a,bool schema){
            if(a==null)return;mpAssembly=a;
            try{
                mpRunning=Required(a.GetType("Together.Net",true).GetProperty("IsRunning",All),"Together.Net.IsRunning");
                if(!schema){Logger.LogWarning("Другой Together: в сетевой сессии запись отключена.");return;}
                var scav=a.GetType("Together.ScavPlayer",true);
                mpLocal=Field(scav,"LocalPlayer",scav);mpIsLocal=Required(scav.GetProperty("IsLocal",All),"IsLocal");
                mpBody=Field(scav,"body",actor.FieldType);mpId=Required(scav.GetProperty("playerId",All),"playerId");
                mpIdValue=Field(mpId.PropertyType,"id",typeof(ushort));mpServer=a.GetType("Together.Net").GetProperty("IsServer",All);
                mpDeath=Required(a.GetType("Together.NetBody",true).GetEvent("OnPlayerDeath",All),"OnPlayerDeath");
                if(mpDeath.EventHandlerType!=typeof(Action<>).MakeGenericType(scav))throw new MissingMemberException("OnPlayerDeath signature");
                mpHandler=Delegate.CreateDelegate(mpDeath.EventHandlerType,this,GetType().GetMethod("TogetherDeath",All));
                mpDeath.AddEventHandler(null,mpHandler);mpKnown=true;BindChat(a,scav);
                Logger.LogInfo("Together 5.5.8: доступно наблюдение за локальным владельцем и его смертью.");
            }catch(Exception e){Logger.LogWarning("Нет безопасного определения игрока Together: "+e.Message);}
        }
        void DiscoverTogether(float now){
            if(mpAssembly!=null||now<retryMp)return;retryMp=now+4;
            var a=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x=>x.GetName().Name=="CasualtiesMP");
            if(a!=null)BindTogether(a,a.GetName().Version==new Version(5,5,8,0)&&a.ManifestModule.ModuleVersionId==new Guid("a7ff0e26-0642-4ca2-92d6-660abe5130ce"));
        }
        bool MultiplayerNow(){return mpAssembly!=null&&(mpRunning==null||(bool)mpRunning.GetValue(null,null));}
        bool IsAuthority(){return mpServer!=null&&(bool)mpServer.GetValue(null,null);}
        bool ResolveOwner(out CUObject player,out CUObject physical,out ushort token){
            player=physical=null;token=0;
            if(!mpKnown)return false;
            player=mpLocal.GetValue(null) as CUObject;
            if(!player||!(bool)mpIsLocal.GetValue(player,null))return false;
            physical=mpBody.GetValue(player) as CUObject;
            if(!physical)return false;
            token=(ushort)mpIdValue.GetValue(mpId.GetValue(player,null));return true;
        }
        bool StillOwned(CUObject source){
            CUObject p,b;ushort idn;
            return ResolveOwner(out p,out b,out idn)&&Same(p,owner)&&Same(b,source)&&Same(b,ownedBody)&&idn==ownerId;
        }
        void ChangeSession(){
            rec=null;dead=false;awaitingPaper=false;mpReport=false;autoAt=-1;panel=false;
            owner=ownedBody=null;ResetStream();
        }
        void TogetherDeath(object candidate){
            try{
                if(!ok||rec==null||dead||!cooperative||!MultiplayerNow()||!Same(candidate as CUObject,owner)||
                   !Same(worldField.GetValue(null) as CUObject,world)||!StillOwned(body))return;
                if((bool)alive.GetValue(body,null))return;
                rec.Seconds=(float)totalTime.Invoke(null,null);
                rec.Blood((float)blood.GetValue(body));SampleBones(body);
                FileDeath(true); // No mutation of spectator, camera, vanilla finale, or game state.
            }catch(Exception e){Logger.LogWarning("Пропущено сетевое событие смерти: "+e.Message);}
        }
        void AteForBody(object source,object item){
            try{if(GeoOwnsSignal(source))return;if(Same(source as CUObject,body) && (!cooperative||StillOwned(body)))Ate(item);}
            catch(Exception e){Logger.LogWarning("Пропущено сетевое событие питания: "+e.Message);}
        }
        void DetachTogether(){ DropChat();
            if(mpHandler!=null&&mpDeath!=null)try{mpDeath.RemoveEventHandler(null,mpHandler);}catch{}
        }
    }
}
