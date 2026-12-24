using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
namespace CasualtiesWrapped {
    internal static class Words {
        // Recognize TMP formatting, not arbitrary angle-bracket text written by a player.
        static readonly Regex tag=new Regex(@"</?(?:color|alpha|b|i|u|s|size|font(?:-weight)?|material|align|cspace|mspace|mark|nobr|noparse|voffset|sub|sup|sprite|link|lowercase|uppercase|smallcaps|style|space|indent|margin|line-height|line-indent|width|rotate|pos|quad|br)(?=[\s=/>])[^<>\r\n]*>|<#[0-9a-f]{3,8}>",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        internal static string Plain(string s){
            if(String.IsNullOrEmpty(s))return "";
            if(s.Length>8192)s=s.Substring(0,8192);
            s=tag.Replace(s,m=>m.Value.StartsWith("<br",StringComparison.OrdinalIgnoreCase)?" ":"");
            var b=new StringBuilder();bool space=false;
            var e=StringInfo.GetTextElementEnumerator(s);int count=0;
            while(e.MoveNext()){
                var t=e.GetTextElement();char c=t[0];if(Char.IsWhiteSpace(c)||Char.IsControl(c)||c=='\u2028'||c=='\u2029'){space=b.Length>0;continue;}
                if((c>='\u202a'&&c<='\u202e')||(c>='\u2066'&&c<='\u2069')||c=='\u200e'||c=='\u200f'||(t.Length==1&&char.IsSurrogate(c)))continue;
                if(count++>=500||b.Length+t.Length>1500){b.Append("…");break;}if(space){b.Append(' ');space=false;}b.Append(t);
            }return b.ToString();
        }
        internal static string[] Wrap(string text,int max=25,int rows=5){
            var els=new List<string>();var e=StringInfo.GetTextElementEnumerator(text??"");while(e.MoveNext())els.Add(e.GetTextElement());
            var a=new List<string>();int pos=0;while(pos<els.Count && a.Count<rows){
                int end=Math.Min(els.Count,pos+max);if(end<els.Count){int split=els.LastIndexOf(" ",end,end-pos);if(split>pos){end=split;if(end-2>pos&&els[end-2]==" ")end-=2;}}
                string line=String.Concat(els.GetRange(pos,end-pos)).TrimEnd();pos=end;while(pos<els.Count && els[pos]==" ")pos++;
                if(a.Count==rows-1&&pos<els.Count)line+="…";a.Add(line);
            }return a.ToArray();
        }
    }
    internal sealed partial class Record{
        internal string LastWords,WordSource;long lastOrder;
        internal void Word(long order,string s,bool chat){
            if(order<=0||order<lastOrder)return;s=Words.Plain(s);if(s.Length==0)return;
            lastOrder=order;LastWords=s;WordSource=chat?"Чат Together":"Реплика персонажа";
        }
    }
}
