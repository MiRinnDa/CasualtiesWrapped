using System;
using System.IO;
using System.Linq;
using CasualtiesWrapped;

class Tests
{
    static void Verify(bool y, string n)
    {
        if (!y)
            throw new Exception(n);
    }

    static int Main()
    {
        PaperTests.Run();
        string d = Path.Combine(Path.GetTempPath(), "CW-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        try
        {
            var a = new Record
            {
                EatSensor = true,
                CapsuleSensor = true,
                Litres = true,
                Seconds = 3670
            };
            a.Blood(100);
            a.Blood(96);
            a.Blood(98);
            a.Blood(97);
            a.Gap();
            a.Blood(30);
            a.Blood(float.NaN);
            a.Blood(20);
            a.Eat("dogfood", "");
            a.Eat("other", "Сухарь");
            a.Eat("dogfood", "");
            a.Eat(null, null);
            a.LayerAt(1);
            a.LayerAt(4);
            a.LayerAt(1);
            var r = a.Close(new DateTime(2026, 1, 1));
            Verify(r.Blood == "0,125 л", "drop calibration / gaps");
            Verify(r.Food == "Собачий корм  × 2" && r.Unknown == "1" && r.Meals == "4", "food");
            Verify(r.Layer == "4" && r.Time == "01:01:10" && r.Capsules == "0", "counts");
            a.Eat("other", "Сухарь");
            Verify(a.Favorite().Contains(" / "), "tie");
            var b = new Record();
            Verify(b.Close(DateTime.UtcNow).Blood == "нет данных" && b.Favorite() == "нет датчика", "missing sensors");
            a.Litres = false;
            Verify(a.Close(DateTime.UtcNow).Blood == "5,00 игр. ед.", "unverified units");
            for (int i = 0; i < 25; i++)
                a.Event("x");
            Verify(a.Events.Count == 12, "ring");
            string p = r.Save(d);
            var rr = Sheet.Load(p);
            Verify(rr.Lines().SequenceEqual(r.Lines()), "archive round trip");
            r.Save(d);
            Verify(Directory.GetFiles(d, "*.txt").Length == 2, "non-overwrite");
            Console.WriteLine("PASS: drops including positive recovery and stream gaps; calibration gate; null meals, favorites/ties; layer/time; archive round trip; bounded history.");
            return 0;
        }
        finally
        {
            foreach (var f in Directory.GetFiles(d))
                File.Delete(f);
            Directory.Delete(d);
        }
    }
}
