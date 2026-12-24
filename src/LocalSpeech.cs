using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using CUObject=UnityEngine.Object;
namespace CasualtiesWrapped {
    public sealed partial class Plugin {
        FieldInfo speakerBody,actorTalk,spoken,caption,clockTalk;PropertyInfo captionText;
        object talkCandidate;string utterance;int visibleLen;long serial,speechOrder;
        bool speechReady,chatReady;
        EventInfo chatEvent;Delegate chatDelegate;
        [ThreadStatic]static bool entering,command;
        sealed class Pending {internal Record life;internal byte[] digest;internal long order;internal float time;}
        readonly List<Pending> sent=new List<Pending>(4);
        static byte[] Digest(string s){using(var h=SHA256.Create())return h.ComputeHash(Encoding.UTF8.GetBytes(s));}
        HarmonyMethod WH(string name,int priority){return new HarmonyMethod(typeof(Plugin).GetMethod(name,All)){priority=priority};}
        void BindSpeech(Assembly game){
            if(!verified)return;
            try{
                var t=game.GetType("Talker",true);var b=actor.FieldType;actorTalk=Field(b,"talker",t);speakerBody=Field(t,"body",b);
                spoken=Field(t,"currentString",typeof(string));clockTalk=Field(t,"timeSinceTalked",typeof(float));caption=Required(t.GetField("text",All),"Talker.text");
                captionText=Required(caption.FieldType.GetProperty("text",All),"TMP text");if(captionText.PropertyType!=typeof(string))throw new MissingMemberException("text");
                var talk=Required(t.GetMethod("Talk",All,null,new[]{typeof(List<string>),game.GetType("Limb",true),typeof(bool),typeof(bool)},null),"Talk(list)");
                var draw=Required(t.GetMethod("Update",All,null,Type.EmptyTypes,null),"Talker.Update");patches=patches??new Harmony(Id);
                patches.Patch(talk,WH("TalkBefore",Priority.First),WH("TalkAfter",Priority.Last));patches.Patch(draw,null,WH("TalkDrawn",Priority.Last));speechReady=true;
            }catch(Exception e){Logger.LogWarning("Датчик реплик недоступен: "+e.GetType().Name);}
        }
        bool WordCurrent(){return Current() && (bool)alive.GetValue(body,null);}
        bool MyTalk(object t){return t!=null&&WordCurrent()&&Same(t as CUObject,actorTalk.GetValue(body) as CUObject)&&Same(speakerBody.GetValue(t) as CUObject,body);}
        sealed class BeforeWord{internal Record life;internal string previous;}
        static void TalkBefore(object __instance,out BeforeWord __state){__state=null;try{if(self!=null&&self.speechReady&&self.MyTalk(__instance))__state=new BeforeWord{life=self.rec,previous=(string)self.spoken.GetValue(__instance)};}catch{}}
        static void TalkAfter(object __instance,BeforeWord __state,bool __runOriginal){
            try{if(!__runOriginal||__state==null||self==null||!ReferenceEquals(__state.life,self.rec)||!self.MyTalk(__instance))return;
                var s=(string)self.spoken.GetValue(__instance);
                // The accepted branch creates a new string after final localization/distortion and resets its reveal clock.
                if(String.IsNullOrEmpty(s)||ReferenceEquals(s,__state.previous)||(float)self.clockTalk.GetValue(__instance)!=0)return;
                self.ForgetSpeech();if(s[0]=='('||s[0]=='*')return; // stock stage direction, not a spoken line
                self.talkCandidate=__instance;self.utterance=s;
            }catch{}}
        static void TalkDrawn(object __instance,bool __runOriginal){
            try{var p=self;if(!__runOriginal||p==null||!ReferenceEquals(__instance,p.talkCandidate))return;
                if(!p.MyTalk(__instance)||!ReferenceEquals(p.utterance,p.spoken.GetValue(__instance))){p.ForgetSpeech();return;}
                var text=p.caption.GetValue(__instance);if(text==null)return;var shown=(string)p.captionText.GetValue(text,null);
                if(String.IsNullOrEmpty(shown)||shown.Length<=p.visibleLen||!p.utterance.StartsWith(shown,StringComparison.Ordinal))return;
                p.visibleLen=shown.Length;
                int open=shown.LastIndexOf('<');if(open>=0&&shown.IndexOf('>',open)<0 && p.utterance.IndexOf('>',open)>=0)shown=shown.Substring(0,open);
                if(String.IsNullOrWhiteSpace(Words.Plain(shown)))return;
                if(p.speechOrder==0)p.speechOrder=++p.serial;
                p.rec.Word(p.speechOrder,shown,false);if(p.visibleLen==p.utterance.Length)p.ForgetSpeech();
            }catch{}}
        void ForgetSpeech(){talkCandidate=null;utterance=null;visibleLen=0;speechOrder=0;}
        void ClearWords(){ForgetSpeech();sent.Clear();}
        void ExpireSends(float now){for(int i=sent.Count-1;i>=0;i--)if(sent[i].life!=rec||now<sent[i].time||now-sent[i].time>30f)sent.RemoveAt(i);}
        // Ignore Together-forced bubbles, including chat echoes. Never examine their string argument.
        static void ForcedBubble(object __0){try{if(self!=null&&ReferenceEquals(__0,self.talkCandidate))self.ForgetSpeech();}catch{}}
        struct EnterState{internal bool entered,wasCommand;}
        static void ChatEnter(out EnterState __state){__state=new EnterState{entered=entering,wasCommand=command};entering=true;command=false;}
        static void ChatExit(EnterState __state){entering=__state.entered;command=__state.wasCommand;}
        static void ChatCommand(){if(entering)command=true;}
        static void Outgoing(ref string __0,bool __1,bool __2,ushort __3){
            try{var p=self;if(!entering||command||__1||__2||__3!=0||p==null||!p.chatReady||!p.cooperative||!p.WordCurrent()||String.IsNullOrWhiteSpace(__0)||__0.Length>8192||__0.TrimStart().StartsWith("/",StringComparison.Ordinal))return;
                p.sent.RemoveAll(x=>x.life!=p.rec||UnityEngine.Time.unscaledTime-x.time>30f);
                if(p.sent.Count>=16)p.sent.RemoveAt(0);
                // Keep only a short-lived fingerprint and causal order; not drafts or a chat log.
                p.sent.Add(new Pending{digest=Digest(__0),life=p.rec,time=UnityEngine.Time.unscaledTime,order=++p.serial});
            }catch{}}
        void AcceptedChat(object who,string payload){
            try{
                // Check sender/life before reading the string: no handling of remote chat or packets.
                if(!chatReady||!cooperative||!Same(who as CUObject,owner)||!WordCurrent()||sent.Count==0)return;
                var now=UnityEngine.Time.unscaledTime;sent.RemoveAll(x=>x.life!=rec||now<x.time||now-x.time>30f);
                if(sent.Count==0||String.IsNullOrEmpty(payload)||payload.Length>8192)return;
                var h=Digest(payload);int i=sent.FindIndex(x=>x.digest.SequenceEqual(h));if(i<0)return;
                if(sent.FindIndex(i+1,x=>x.digest.SequenceEqual(h))>=0){sent.RemoveAll(x=>x.digest.SequenceEqual(h));return;}
                var q=sent[i];sent.RemoveAt(i);rec.Word(q.order,payload,true);
            }catch{}}
        void BindChat(Assembly a,Type scav){
            try{var t=a.GetType("Together.Chat",true);var patch=a.GetType("Together.Talker_Talk_MultiplayerPatch",true);
                var chat=Required(t.GetEvent("OnPlayerChatMessage",All),"OnPlayerChatMessage");
                if(chat.EventHandlerType!=typeof(Action<,>).MakeGenericType(scav,typeof(string)))throw new MissingMemberException("event");
                var enter=Required(t.GetMethod("OnEnteredUserMessage",All,null,Type.EmptyTypes,null),"OnEnteredUserMessage");
                var check=Required(t.GetMethod("CheckForCommandInMessageInput",All,null,Type.EmptyTypes,null),"command");
                var send=Required(t.GetMethod("Client_SendChatMessage",All,null,new[]{typeof(string).MakeByRefType(),typeof(bool),typeof(bool),typeof(ushort)},null),"local send");
                var forced=Required(patch.GetMethod("ForceNoSpeechImpairment",All,null,new[]{actor.FieldType.Assembly.GetType("Talker",true),typeof(string),typeof(bool)},null),"forced bubble");
                patches=patches??new Harmony(Id);patches.Patch(forced,WH("ForcedBubble",Priority.First),null);
                patches.Patch(enter,WH("ChatEnter",Priority.First),null,null,WH("ChatExit",Priority.Last),null);
                patches.Patch(check,WH("ChatCommand",Priority.First),null);patches.Patch(send,WH("Outgoing",Priority.Last),null);
                chatDelegate=Delegate.CreateDelegate(chat.EventHandlerType,this,GetType().GetMethod("AcceptedChat",All));chatEvent=chat;
                chat.AddEventHandler(null,chatDelegate);chatReady=true;Logger.LogInfo("Слова: доступно подтверждение собственного публичного чата Together.");
            }catch(Exception e){Logger.LogWarning("Датчик своего чата недоступен: "+e.GetType().Name);}
        }
        void DropChat(){if(chatDelegate!=null&&chatEvent!=null)try{chatEvent.RemoveEventHandler(null,chatDelegate);}catch{}ClearWords();}
    }
}
