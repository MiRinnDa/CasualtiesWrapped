using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CUCoreLib.Helpers;
using UnityEngine;
using CasualtiesWrapped;
namespace Together {
    public static class Chat{
        public static event Action<ScavPlayer,string> OnPlayerChatMessage;
        public static void Emit(ScavPlayer p,string s){OnPlayerChatMessage?.Invoke(p,s);}
        public static void OnEnteredUserMessage(){}public static bool CheckForCommandInMessageInput(){return true;}
        public static void Client_SendChatMessage(ref string s,bool team,bool whisper,ushort id){}
    }
    public static class Talker_Talk_MultiplayerPatch{public static void ForceNoSpeechImpairment(Talker t,string s,bool reset){}}
}
internal static class SpeechTest{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Static;
    static object P(Plugin p,string m,params object[] a){return typeof(Plugin).GetMethod(m,F).Invoke(p,a);}
    static void Check(bool b,string t){if(!b)throw new Exception("Words: "+t);}
    static void Tick(Plugin p,float t){Time.unscaledTime=t;P(p,"LateUpdate");}
    static void Line(Talker t,string text,string shown,bool ran=true){
        object[] a={t,null};P(null,"TalkBefore",a);if(ran){t.currentString=new string(text.ToCharArray());t.text.text="";t.timeSinceTalked=0;}
        P(null,"TalkAfter",t,a[1],ran);t.text.text=shown;P(null,"TalkDrawn",t,true);
    }
    static void Dispatch(string s,bool cmd=false,bool privateChat=false){
        object[] state={null};P(null,"ChatEnter",state);try{if(cmd)P(null,"ChatCommand");P(null,"Outgoing",s,false,privateChat,(ushort)0);}finally{P(null,"ChatExit",state[0]);}
    }
    static Record R(Plugin p){return (Record)typeof(Plugin).GetField("rec",F).GetValue(p);}
    static Body Spawn(){var b=new Body{alive=true};b.talker=new Talker{body=b};return b;}
    internal static void Run(string root){
        foreach(bool mp in new[]{false,true}){
            var dir=Path.Combine(root,mp?"chat-local":"speech-local");BepInEx.Paths.ConfigPath=dir;Input.Press=null;
            var b=Spawn();var other=Spawn();CUCoreUtils.Local=b;PlayerCamera.main=new PlayerCamera{body=mp?other:b};WorldGeneration.world=new WorldGeneration();
            var me=new Together.ScavPlayer{body=b,IsLocal=true,playerId=new Together.NetToken{id=3}};
            var peer=new Together.ScavPlayer{body=other,playerId=new Together.NetToken{id=5}};
            var p=new Plugin();P(p,"Awake");typeof(Plugin).GetField("verified",F).SetValue(p,true);
            P(p,"BindSpeech",typeof(Body).Assembly);if(mp){Together.ScavPlayer.LocalPlayer=me;Together.Net.IsRunning=true;P(p,"BindTogether",typeof(Together.ScavPlayer).Assembly,true);}
            Tick(p,4);var r=R(p);Line(other.talker,"not mine","not mine");Check(r.LastWords==null,"remote NPC");
            Line(b.talker,"(stage direction)","(stage direction)");Check(r.LastWords==null,"not a spoken line");
            Line(b.talker,"Осторожно!","");Check(r.LastWords==null,"not displayed yet");
            b.talker.text.text="Осто";P(null,"TalkDrawn",b.talker,true);Check(r.LastWords=="Осто","only actual revealed prefix");
            Line(b.talker,"Rejected","Rejected",false);Check(r.LastWords=="Осто","suppression does not record");
            b.talker.text.text="Осторожно!";P(null,"TalkDrawn",b.talker,true);Check(r.LastWords=="Осторожно!","native actual line");
            if(mp){
                Dispatch("В чате");Together.Chat.Emit(peer,"В чате");Check(r.LastWords=="Осторожно!","other sender can't confirm");
                Together.Chat.Emit(me,"В чате");Check(r.LastWords=="В чате"&&r.WordSource=="Чат Together","confirmed sent local message");
                Dispatch("искажение при передаче");Together.Chat.Emit(me,"не совпало");Dispatch("не отправлено");Check(r.LastWords=="В чате","zero effect without ack");
                Dispatch("раньше");Line(b.talker,"Персонаж позже","Персонаж позже");Together.Chat.Emit(me,"раньше");
                Check(r.LastWords=="Персонаж позже","delayed acknowledgment must not reorder character and chat");
                Dispatch("not a command transcript",true);Together.Chat.Emit(me,"not a command transcript");
                Dispatch("личное",false,true);Together.Chat.Emit(me,"личное");Together.Chat.Emit(me,"незапрошено");
                Check(r.LastWords=="Персонаж позже","command, private and unsolicited");
                Dispatch("<color=red>Жди</color>\nздесь <x>");Together.Chat.Emit(me,"<color=red>Жди</color>\nздесь <x>");
                P(null,"ForcedBubble",b.talker);b.talker.currentString=b.talker.text.text="Не переигрывать эхо";P(null,"TalkDrawn",b.talker,true);
                Together.Chat.Emit(peer,"чужое");other.alive=false;Together.NetBody.Signal(peer);
                Check(r.LastWords=="Жди здесь <x>"&&R(p)==r,"echo, privacy, control chars and foreign death");
            }
            string expected=r.LastWords;b.alive=false;
            if(mp){Together.Chat.Emit(me,"не отправлено");Together.NetBody.Signal(me);}else{PlayerCamera.main.didDeathScreen=true;Tick(p,8);}
            var path=Directory.GetFiles(dir,"CW-*.txt",SearchOption.AllDirectories).Single();var sheet=Sheet.Load(path);
            Check(sheet.Get("Последние слова")==expected,"freeze/roundtrip");var raw=File.ReadAllText(path);
            Check(!raw.Contains("not mine")&&!raw.Contains("не отправлено")&&!raw.Contains("личное"),"no chat transcript");
            b.alive=true;PlayerCamera.main.didDeathScreen=false;Tick(p,10);Check(R(p).LastWords==null,"new life resets");P(p,"OnDestroy");Together.Net.IsRunning=false;Together.ScavPlayer.LocalPlayer=null;
        }
        Console.WriteLine("PASS: actual rendered local speech, pending/accepted chat order, local-only sender, rejected/remote/commands ignored, archive freeze/reset.");
    }
}
