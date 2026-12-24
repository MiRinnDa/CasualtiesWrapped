using System;
using UnityEngine;

namespace CasualtiesWrapped
{
    public sealed partial class Plugin
    {
        static readonly Color graphite = new Color(.075f, .082f, .083f, 1), paper = new Color(.90f, .895f, .85f, 1), muted = new Color(.66f, .69f, .66f, 1), rule = new Color(.23f, .25f, .24f, 1), seal = new Color(.76f, .50f, .42f, 1);
        GUIStyle kicker, h1, sub, val, small, notes;
        GUIStyle Style(int px, Color c, FontStyle face, bool wrap = false)
        {
            var s = new GUIStyle(GUI.skin.label);
            s.fontSize = px;
            s.fontStyle = face;
            s.normal.textColor = c;
            s.richText = false;
            s.wordWrap = wrap;
            s.clipping = TextClipping.Clip;
            s.padding = new RectOffset(0, 0, 0, 0);
            s.margin = new RectOffset(0, 0, 0, 0);
            return s;
        }

        void Ink(float x, float y, float w, float h, Color c)
        {
            var old = GUI.color;
            try
            {
                GUI.color = c;
                GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            }
            finally
            {
                GUI.color = old;
            }
        }

        void Txt(float x, float y, float w, float h, string s, GUIStyle z)
        {
            GUI.Label(new Rect(x, y, w, h), s ?? "—", z);
        }

        void Row(int y, string left, string right)
        {
            Txt(20, y, 261, 21, left, sub);
            Txt(290, y, 127, 21, right, val);
            Ink(20, y + 25, 397, 1, rule);
        }

        partial void CycleMemory(){
            if(!archiveManual||nativeSurface||logPage)return;
            if(Input.GetKeyDown(KeyCode.LeftArrow))memoryPage=PaperLayout.Step(memoryPage,-1);
            if(Input.GetKeyDown(KeyCode.RightArrow))memoryPage=PaperLayout.Step(memoryPage,1);
        }

        void OnGUI()
        {
            if (!archiveManual || (dead&&!mpReport) || nativeSurface || !panel || shown == null || Event.current.type != EventType.Repaint)
                return;
            if (kicker == null)
            {
                kicker = Style(12, seal, FontStyle.Bold);
                h1 = Style(30, paper, FontStyle.Normal);
                sub = Style(15, muted, FontStyle.Normal);
                val = Style(16, paper, FontStyle.Normal);
                small = Style(12, muted, FontStyle.Normal);
                notes = Style(13, muted, FontStyle.Normal, true);
            }

            const float w = 438, h = 448;
            float scale = Mathf.Min(Mathf.Clamp(Screen.height / 850f, .85f, 1.45f), (Screen.width - 12f) / w, (Screen.height - 12f) / h);
            if (scale <= 0)
                return;
            var matrix = GUI.matrix;
            var col = GUI.color;
            var dep = GUI.depth;
            try
            {
                GUI.depth = -2140;
                GUI.color = Color.white;
                GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width - w * scale - 6, Mathf.Max(6, (Screen.height - h * scale) * .46f), 0), Quaternion.identity, new Vector3(scale, scale, 1));
                Ink(0, 0, w, h, graphite);
                Ink(0, 0, w, 2, rule);
                Ink(0, 0, 76, 2, seal);
                Txt(20, 17, 396, 19, "ЛАБОРАТОРИЯ  /  ПОСМЕРТНАЯ РЕГИСТРАЦИЯ", kicker);
                Txt(19, 40, 400, 42, logPage ? "Журнал наблюдений" : PaperLayout.Sections[memoryPage], h1);
                Txt(20, 86, 397, 18, shown.DisplayStamp() + "     /     " + (logPage ? "ЖУРНАЛ" : PaperLayout.Folio(memoryPage)), small);
                Ink(20, 111, 397, 1, rule);
                if (!logPage)
                {
                    var a=PaperLayout.Lines(shown,memoryPage);
                    int rows=(memoryPage==4 || a[12].Length>0)?5:4;for(int i=0;i<rows;i++){
                        int y=121+(rows==5?45:57)*i;
                        Txt(20,y,397,17,a[4+2*i],small);Txt(20,y+18,397,25,a[5+2*i],val);
                        Ink(20,y+(rows==5?41:46),397,1,rule);
                    }
                    Txt(20,353,397,30,memoryPage==4?"← / →  Разделы":"← / →  Разделы   ·   Ящики и обитатели — наблюдения мира",notes);
                }
                else
                {
                    Txt(20, 123, 396, 22, "Приёмов пищи: " + shown.Meals + "   /   Не опознано: " + shown.Unknown, sub);
                    var a = shown.Events;
                    int start = Math.Max(0, a.Length - 9);
                    for (int i = start; i < a.Length; i++)
                        Txt(20, 151 + (i - start) * 22, 397, 20, a[i], notes);
                    Txt(20, 363, 397, 22, "Запись начинается с подключения регистратора.", small);
                }

                Ink(20, 389, 397, 1, rule);
                Txt(20, 399, 397, 18, storageNote != "" ? storageNote : "F7  Сводка / журнал     PgUp / PgDn  Архив     F8  Закрыть", small);
                Txt(20, 422, 397, 16, "ПОЛЕВАЯ КАРТОТЕКА    /    " + (index >= 0 ? (index + 1) + " из " + files.Length : "последний протокол"), small);
            }
            finally
            {
                GUI.matrix = matrix;
                GUI.color = col;
                GUI.depth = dep;
            }
        }
    }
}
