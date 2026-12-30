using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Deckline
{
    // Clima da cidade escolhida nas configuracoes, pela Open-Meteo (gratuita para uso nao comercial, sem cadastro; pede credito).
    // So vai a internet com o item ligado e uma cidade escolhida: uma consulta a cada 30 minutos, so com as coordenadas da cidade.
    public static class Weather
    {
        public class Place { public string Name, Detail; public double Lat, Lon; }
        public class Day { public DateTime Date; public int Code, Rain; public double Min, Max; }
        public class Report { public DateTime At; public double Temp, Feels, Wind; public int Humidity, Code; public bool IsDay; public List<Day> Days = new List<Day>(); }

        public const string Site = "https://open-meteo.com/";
        public static Action Changed = delegate { };        // chamado na thread da interface
        static Report last; static DateTime next; static bool busy; static int turn;

        public static bool On { get { return Config.Bool("ver.clima", false); } }
        public static string City { get { return Config.Get("clima.nome", ""); } }
        public static bool Failed { get; private set; }
        // Dado velho engana mais do que ajuda: depois de 3 horas sem resposta, some
        public static Report Now { get { return last != null && Math.Abs((DateTime.UtcNow - last.At).TotalHours) < 3 ? last : null; } }

        public static bool Fahrenheit { get { return Config.Get("clima.unidade", RegionInfo.CurrentRegion.IsMetric ? "c" : "f") == "f"; } }
        public static string Deg(double c) { return Math.Round(Fahrenheit ? c * 9 / 5 + 32 : c, MidpointRounding.AwayFromZero).ToString("0") + "°"; }
        public static string Speed(double kmh) { return Math.Round(Fahrenheit ? kmh / 1.609344 : kmh).ToString("0") + (Fahrenheit ? " mph" : " km/h"); }

        public static void Choose(Place p)
        {
            Config.Set("clima.nome", p.Name.Replace("\n", " "));
            Config.Set("clima.lat", p.Lat.ToString("0.##", CultureInfo.InvariantCulture)); Config.Set("clima.lon", p.Lon.ToString("0.##", CultureInfo.InvariantCulture));
            last = null; Failed = false; next = DateTime.MinValue; busy = false; turn++;       // a resposta da cidade anterior, se ainda vier, e descartada
        }

        // Chamado a cada segundo; quase sempre so olha a hora
        public static void Tick()
        {
            if (busy || !On || City.Length == 0) return;
            DateTime now = DateTime.UtcNow; if (now < next && next - now < TimeSpan.FromHours(1)) return;      // relogio do PC corrigido: nao espera demais
            busy = true; int mine = turn;
            string url = "https://api.open-meteo.com/v1/forecast?latitude=" + Config.Get("clima.lat", "0") + "&longitude=" + Config.Get("clima.lon", "0")
                + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,is_day,wind_speed_10m"
                + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=auto&forecast_days=4";
            Work(delegate { return Parse(Download(url)); }, delegate(Report r)
            {
                if (mine != turn) return;
                busy = false; Failed = r == null; if (r != null) last = r;
                next = DateTime.UtcNow.AddMinutes(r != null ? 30 : 5); Changed();
            });
        }

        // null = nao deu para procurar
        public static void Search(string text, Action<List<Place>> done)
        {
            string url = "https://geocoding-api.open-meteo.com/v1/search?count=6&format=json&language=" + Lang.Current + "&name=" + Uri.EscapeDataString(text);
            Work(delegate { return Places(Download(url)); }, done);
        }

        static void Work<T>(Func<T> get, Action<T> done) where T : class
        {
            System.Windows.Threading.Dispatcher ui = Application.Current.Dispatcher;
            var t = new Thread(delegate()
            {
                T r = null; try { r = get(); } catch (WebException) { } catch (Exception ex) { App.Log(ex); }
                ui.BeginInvoke(new Action(delegate { done(r); }));
            });
            t.IsBackground = true; t.Name = "Clima"; t.Start();
        }

        static Dictionary<string, object> Download(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var w = new WebClient { Encoding = Encoding.UTF8 })
            {
                w.Headers[HttpRequestHeader.UserAgent] = "Deckline";
                return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(w.DownloadString(url));
            }
        }

        static double Num(object o) { return o == null ? 0 : Convert.ToDouble(o, CultureInfo.InvariantCulture); }
        static string Str(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o is string ? (string)o : ""; }

        static List<Place> Places(Dictionary<string, object> d)
        {
            var l = new List<Place>(); object rs; if (!d.TryGetValue("results", out rs)) return l;
            foreach (object o in (object[])rs)
            {
                var p = (Dictionary<string, object>)o;
                l.Add(new Place { Name = Str(p, "name"), Lat = Num(p["latitude"]), Lon = Num(p["longitude"]), Detail = string.Join(", ", new[] { Str(p, "admin1"), Str(p, "country") }.Where(x => x.Length > 0).ToArray()) });
            }
            return l;
        }

        static Report Parse(Dictionary<string, object> d)
        {
            var c = (Dictionary<string, object>)d["current"]; var y = (Dictionary<string, object>)d["daily"];
            var r = new Report { At = DateTime.UtcNow, Temp = Num(c["temperature_2m"]), Feels = Num(c["apparent_temperature"]), Wind = Num(c["wind_speed_10m"]),
                Humidity = (int)Num(c["relative_humidity_2m"]), Code = (int)Num(c["weather_code"]), IsDay = Num(c["is_day"]) != 0 };
            object[] days = (object[])y["time"], code = (object[])y["weather_code"], max = (object[])y["temperature_2m_max"], min = (object[])y["temperature_2m_min"], rain = (object[])y["precipitation_probability_max"];
            for (int i = 0; i < days.Length; i++)
                r.Days.Add(new Day { Date = DateTime.ParseExact((string)days[i], "yyyy-MM-dd", CultureInfo.InvariantCulture), Code = (int)Num(code[i]), Max = Num(max[i]), Min = Num(min[i]), Rain = rain[i] == null ? -1 : (int)Num(rain[i]) });
            return r;
        }

        // ---------- Codigos da Organizacao Meteorologica Mundial ----------
        public static string Describe(int c)
        {
            if (c == 0) return Lang.T("Céu limpo", "Clear sky");
            if (c == 1) return Lang.T("Poucas nuvens", "Mostly clear");
            if (c == 2) return Lang.T("Parcialmente nublado", "Partly cloudy");
            if (c == 3) return Lang.T("Nublado", "Overcast");
            if (c <= 48) return Lang.T("Neblina", "Fog");
            if (c <= 57) return Lang.T("Garoa", "Drizzle");
            if (c <= 67) return Lang.T("Chuva", "Rain");
            if (c <= 77) return Lang.T("Neve", "Snow");
            if (c <= 82) return Lang.T("Pancadas de chuva", "Rain showers");
            if (c <= 86) return Lang.T("Pancadas de neve", "Snow showers");
            return Lang.T("Trovoadas", "Thunderstorms");
        }

        // Desenhados aqui: as fontes do Windows nao tem icones de clima. O sol e cheio, para nao parecer o do brilho
        const string High = "M4.6,10 A2.7,2.7 0 0 1 4.4,4.7 A3.9,3.9 0 0 1 11.9,4.3 A2.9,2.9 0 0 1 12,10 Z ";
        public static void Draw(Path p, int c, bool day)
        {
            string g, color = "Scr"; bool full = false;
            if (c <= 1 && day) { full = true; color = "Sun"; g = "M4.8,7.5 A3.2,3.2 0 1 1 11.2,7.5 A3.2,3.2 0 1 1 4.8,7.5 Z M8,0.8 L8,2.4 M8,12.6 L8,14.2 M1.3,7.5 L2.9,7.5 M13.1,7.5 L14.7,7.5 M3.3,2.8 L4.4,3.9 M11.6,11.1 L12.7,12.2 M12.7,2.8 L11.6,3.9 M4.4,11.1 L3.3,12.2"; }
            else if (c <= 1) { full = true; g = "M13,9.6 A5.8,5.8 0 1 1 6.4,1.8 A4.8,4.8 0 0 0 13,9.6 Z"; }
            else if (c == 2 && day) { color = "Sun"; g = "M5.6,13.2 A2.4,2.4 0 0 1 5.5,8.5 A3.3,3.3 0 0 1 11.9,8.1 A2.6,2.6 0 0 1 12.1,13.2 Z M2.9,6.9 A2.8,2.8 0 1 1 7.9,4.8 M5.4,0.4 L5.4,1.4 M0.6,5.2 L1.6,5.2 M1.9,1.8 L2.6,2.5 M8.9,1.8 L8.2,2.5"; }
            else if (c <= 3) g = "M4.4,12.3 A2.9,2.9 0 0 1 4.2,6.5 A4.1,4.1 0 0 1 12,6 A3.2,3.2 0 0 1 12.1,12.3 Z";
            else if (c <= 48) g = High + "M3,12.2 L13,12.2 M4.5,14.2 L11.5,14.2";
            else if (c <= 67 || (c >= 80 && c <= 82)) { color = "Snd"; g = High + "M5.4,11.8 L4.6,14.2 M8.6,11.8 L7.8,14.2 M11.8,11.8 L11,14.2"; }
            else if (c <= 86) g = High + "M4.6,12.8 L5.4,12.8 M7.8,12.2 L8.6,12.2 M11,12.8 L11.8,12.8 M6.2,14.4 L7,14.4 M9.4,14.4 L10.2,14.4";
            else { color = "Ram"; g = High + "M8.9,8.2 L6.8,11.6 L9.4,11.6 L7.4,14.8"; }
            string key = g.Length + color; if (Equals(p.Tag, key)) return;
            p.Tag = key; p.Data = Geometry.Parse(g); Ui.Paint(p, Shape.StrokeProperty, color);
            if (full) Ui.Paint(p, Shape.FillProperty, color); else { p.ClearValue(Shape.FillProperty); }
        }
        public static Path Icon(int c, bool day, double scale)
        {
            var p = new Path { StrokeThickness = 1.1, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 16, Height = 15, VerticalAlignment = VerticalAlignment.Center };
            if (scale != 1) p.LayoutTransform = new ScaleTransform(scale, scale);
            Draw(p, c, day); return p;
        }
    }
}
