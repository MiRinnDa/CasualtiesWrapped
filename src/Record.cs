using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CasualtiesWrapped
{
    internal sealed partial class Record
    {
        internal static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
        internal string DeathCause {get;set;}
        internal bool Coop; internal string RunId;
        internal int Capsules, Fractures, Meals, Unidentified, Layer;
        internal bool CapsuleSensor, EatSensor, Litres;
        internal double Seconds = -1, Drop;
        internal int BloodPairs;
        float? lastBlood;
        internal readonly Dictionary<string, int> Count = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.Ordinal);
        internal readonly List<string> Events = new List<string>();
        internal static bool Finite(double x)
        {
            return !double.IsNaN(x) && !double.IsInfinity(x);
        }

        internal static string Clean(string s)
        {
            return new string (Scrub(s).Where(c => !char.IsControl(c) && c != '<' && c != '>').Take(75).ToArray()).Trim();
        }

        internal static string TimeText(double t)
        {
            if (!Finite(t) || t < 0 || t > TimeSpan.MaxValue.TotalSeconds - 1)
                return "нет данных";
            var v = TimeSpan.FromSeconds(t);
            return String.Format("{0:00}:{1:00}:{2:00}", (long)v.TotalHours, v.Minutes, v.Seconds);
        }

        internal void Event(string s)
        {
            if (Events.Count == 12)
                Events.RemoveAt(0);
            Events.Add(TimeText(Seconds) + "  /  " + Clean(s));
        }

        internal void LayerAt(int n)
        {
            if (n > Layer && n > 0 && n < 10000)
            {
                Layer = n;
                Event("Достигнут слой " + n);
            }
        }

        internal void Gap()
        {
            lastBlood = null;
            previousFoodObject = previousLiquidObject = null;
        }

        internal void Blood(float n)
        {
            if (!Finite(n))
            {
                Gap();
                return;
            }

            if (lastBlood.HasValue)
            {
                BloodPairs++;
                Drop += Math.Max(0d, (double)lastBlood.Value - n);
            }

            lastBlood = n;
        }

        internal void Eat(string id, string name)
        {
            Meals++;
            id = Clean(id);
            if (id.Length == 0)
            {
                Unidentified++;
                Event("Приём пищи: предмет не опознан");
                return;
            }

            int prev;
            Count.TryGetValue(id, out prev);
            Count[id] = prev + 1;
            var label = Clean(name);
            names[id] = id == "dogfood" ? "Собачий корм" : label.Length > 0 ? label : id;
            Event("Рацион: " + names[id]);
        }

        internal string Favorite()
        {
            if (!EatSensor)
                return "нет датчика";
            if (Count.Count == 0)
                return Meals == 0 ? "не зарегистрирована" : "нет опознанных блюд";
            int best = Count.Values.Max();
            var top = Count.Where(p => p.Value == best).OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => names[p.Key]).ToArray();
            return String.Join(" / ", top.Take(2).ToArray()) + (top.Length > 2 ? " и др." : "") + "  × " + best;
        }

        internal Sheet Close(DateTime utc)
        {
            Event(Coop?"Together: смерть локального персонажа":"Зафиксирован экран смерти");
            var result = new Sheet
            {
                Stamp = utc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
                Time = TimeText(Seconds),
                Layer = Layer == 0 ? "нет данных" : Layer.ToString(),
                Food = Favorite(),
                Meals = EatSensor ? Meals.ToString() : "—",
                Capsules = CapsuleSensor ? Capsules.ToString() : "нет датчика",
                Fractures = Fractures.ToString(),
                Unknown = EatSensor ? Unidentified.ToString() : "—",
                Blood = BloodPairs == 0 ? "нет данных" : Litres ? (Drop * .025).ToString("0.000", Ru) + " л" : Drop.ToString("0.00", Ru) + " игр. ед.",
                Events = Events.ToArray()
            };
            AddExtras(result); return result;
        }
    }

    internal sealed partial class Sheet
    {
        internal string Stamp, Time, Layer, Food, Meals, Capsules, Fractures, Unknown, Blood;
        // Never persisted in place of Stamp (the archive's immutable UTC timestamp).
        internal string NativeStamp { get; set; }
        internal static string LocalStamp(string stamp,TimeZoneInfo zone){
            DateTime utc;
            if(!DateTime.TryParseExact(stamp,"yyyy-MM-dd HH:mm:ss 'UTC'",CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out utc))return "—";
            return "2XXX-"+TimeZoneInfo.ConvertTimeFromUtc(utc,zone).ToString("MM-dd-HH-mm-ss",CultureInfo.InvariantCulture);
        }
        internal static bool ValidNativeStamp(string s){
            DateTime parsed;return s!=null && s.Length==19 && s.StartsWith("2XXX-",StringComparison.Ordinal) &&
                DateTime.TryParseExact("2000-"+s.Substring(5),"yyyy-MM-dd-HH-mm-ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed);
        }
        internal string DisplayStamp(){if(ValidNativeStamp(NativeStamp))return NativeStamp;var atDeath=Get("Местный штамп");return ValidNativeStamp(atDeath)?atDeath:LocalStamp(Stamp,TimeZoneInfo.Local);}
        internal string[] Events = new string[0];
        internal const string Magic = "ЧЁРНЫЙ ЯЩИК  /  ПОЛЕВОЙ ПРОТОКОЛ 01";
        internal string[] Lines()
        {
            return new[]
            {
                Magic,
                Stamp,
                "Время забега: " + Time,
                "Макс. наблюдавшийся слой: " + Layer,
                "Наблюдаемая убыль крови: " + Blood,
                "Чаще всего среди опознанного: " + Food,
                (Legacy || Get("Питание по сериям")!="да" ? "Сигналов питания: " : "Серий питания: ") + Meals,
                "Десантных капсул вскрыто в мире: " + Capsules,
                "Новых переломов замечено: " + Fractures,
                "Событий без опознанного блюда: " + Unknown,
                "События (последние 12):"
            }.Concat(Events).Concat(new[] { "---", "Время сообщает игра; остальные показатели — за наблюдаемую сессию, не за прежние загрузки.", "Убыль — сумма снижений между отсчётами. Кровотечение, забор и другие причины не разделяются; восстановление между отсчётами может скрыть потери.", "Капсулы: только dropcapsule; разбитые в мире, а не обязательно лично игроком. Ничья в рационе указана через /." }).Concat(ExtraLines()).ToArray();
        }

        internal static Sheet Load(string path)
        {
            if (new FileInfo(path).Length > 16384)
                throw new InvalidDataException();
            var s = File.ReadAllLines(path, Encoding.UTF8);
            if (s.Length < 12 || s[0] != Magic || s[10] != "События (последние 12):")
                throw new InvalidDataException();
            Func<int, string> val = i =>
            {
                int k = s[i].IndexOf(": ", StringComparison.Ordinal);
                if (k < 0)
                    throw new InvalidDataException();
                return Record.Clean(s[i].Substring(k + 2));
            };
            var result = new Sheet
            {
                Stamp = Record.Clean(s[1]),
                Time = val(2),
                Layer = val(3),
                Blood = val(4),
                Food = val(5),
                Meals = val(6),
                Capsules = val(7),
                Fractures = val(8),
                Unknown = val(9),
                Events = s.Skip(11).TakeWhile(x => x != "---").Take(12).Select(Record.Clean).ToArray()
            };
            result.ReadExtras(s.SkipWhile(x => x != "---").Skip(1)); return result;
        }

        internal string Save(string dir)
        {
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "CW-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".txt");
            string temp = path + ".part";
            using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var w = new StreamWriter(fs, new UTF8Encoding(true)))
            {
                foreach (var s in Lines())
                    w.WriteLine(s);
            }

            File.Move(temp, path);
            return path;
        }
    }
}
