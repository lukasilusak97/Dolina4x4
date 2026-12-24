using System;
using System.Linq;
using Dolina.Svet;
using Dolina.Vozidla;
using Unity.Mathematics;

namespace Dolina.Siet
{
    /// Čo sa s vozidlom deje na rampe v garáži.
    public enum Faza : byte { Volne, Prisun, Zdvih, Hore, Dole }

    /// Vozidlo, ktoré stojí alebo jazdí v doline. Buď ho počíta táto hra (Vodic s fyzikou), alebo iný hráč a my ho len ukazujeme podľa správ (Duch).
    public class Stroj : IDisposable
    {
        public readonly int Id; readonly Krajina svet; Vodic vodic; public Duch Duch { get; private set; } public Vodic Vodic => Duch?.Vodic ?? vodic; public bool Moje => Duch == null; public bool Vidno => Duch == null || Duch.Vidno; public Druhy Druhy { get; private set; }
        public readonly int[] Sedi = { -1, -1 }; public int Vlastnik; public int Revizia; public Faza Faza; public double Zdvih; public bool Kapota; /* otvorená */ public bool Nabite; /* bolo mimo garáže, takže ho rampa smie prevziať */
        public readonly Doplnky Doplnky = new(); public Kotva Kotva; internal readonly Lano Taha = new(); internal double Pokoj;
        public Stroj(int id, Zostava z, Krajina svet) { Id = id; this.svet = svet; vodic = new Vodic(z, svet) { VedieKolaje = false }; Druhe(); }
        public void Dispose() { vodic?.Dispose(); vodic = null; }

        /// Vozidlo, motor, korba a náklad ako text: chodí po sieti a tak sa aj ukladá.
        public static string Text(Zostava z) => $"{z.Podvozok.Id}|{z.Motor.Id}|{z.KorbaId}|{string.Join(",", z.Naklad.Veci.Select(k => k.Odkial == "" ? k.Typ.Id : k.Typ.Id + "@" + k.Odkial))}";
        /// Čo príde zo siete alebo z uloženej hry, tomu sa neverí: neznáme vozidlo znamená null, neznámy náklad sa vynechá.
        public static Zostava Zo(string s)
        {
            var p = (s ?? "").Split('|'); if (p.Length != 4 || !Katalog.Vozidla.Any(v => v.Id == p[0])) return null; var z = new Zostava(p[0], Katalog.Motory.Any(m => m.Id == p[1]) ? p[1] : null, p[2]); z.Naklad.Uloz(p[3].Split(',').Take(6).Select(q => q.Split('@')).Select(q => new Kus { Typ = Array.Find(Naklad.Typy, t => t.Id == q[0]), Odkial = q.Length == 2 && q[1].Length < 24 ? q[1] : "" }).Where(k => k.Typ != null)); return z;
        }
        /// Vymeniteľné podvozky: starý pickup má dva, starý nákladiak tiež.
        public static readonly string[][] Podvozky = { new[] { "4x4", "6x6g" }, new[] { "6x6", "8x8" } }; public static string Zaklad(int id) => Podvozky[id][0];
        public bool Hodi(Zostava z) => z != null && Podvozky[Id].Contains(z.Podvozok.Id);

        public Lano Lano => Moje ? vodic.Auto.Lano : Duch.Teraz?.Lano; public double Palivo { get => Vodic.Palivo; set => Vodic.Palivo = value; }
        public void Kde(out double x, out double y, out double z, out double yaw) { var a = Vodic.Auto; a.Poloha(a.Ram, out var p, out var q); var f = V.Rot(q, new double3(1, 0, 0)); x = p.x; y = p.y; z = p.z; yaw = Math.Atan2(-f.z, f.x); }
        /// Stred medzi krajnými nápravami.
        public double3 Stred { get { Kde(out var x, out var y, out var z, out var yaw); double m = Vodic.Auto.D.Stred * Vodic.Auto.D.K; return new(x + Math.Cos(yaw) * m, y, z - Math.Sin(yaw) * m); } }
        public void Postav(double x, double z, double yaw) { vodic.Auto.Pust(); vodic.Postav(x, z, yaw); Faza = Faza.Volne; Zdvih = Pokoj = 0; Obnov(); }
        void Druhe() { var v = Vodic; Druhy = new Druhy { Id = Id, Kg = v.Zostava.Hmotnost, Obrys = v.Auto.Obrys }; Obnov(); }
        /// Kde je auto pre ostatné autá.
        public void Obnov() { var v = Vodic; var r = v.Auto.Ram; if (r == null) return; Druhy.P = v.Auto.VoSvete(r.P); Druhy.Q = r.Q; Druhy.Rych = r.Rych; Druhy.Kg = v.Zostava.Hmotnost; Druhy.Obrys = v.Auto.Obrys; }
        public void Naloz() { vodic.Naloz(); Pokoj = 0; }

        /// Vymení časti: vznikne nové auto na tom istom mieste, aj keď je práve na rampe.
        public void Prestavaj(Zostava z)
        {
            if (!Moje) { double nafta = Palivo; var servis = Vodic.Servis; Duch = new Duch(Id, z, svet, z.Podvozok.Id == Duch.Vodic.Zostava.Podvozok.Id ? Duch.Teraz : null); Palivo = nafta; Vodic.Servis.Prevezmi(servis); Revizia++; Druhe(); return; }
            var s = Stred; Kde(out _, out _, out _, out var yaw); var stary = vodic; Novy(z, stary, s, yaw, Faza); vodic.Svetla = stary.Svetla; stary.Dispose();
        }
        void Novy(Zostava z, Vodic stary, double3 stred, double yaw, Faza faza)
        {
            double zdvih = Zdvih; vodic = new Vodic(z, svet) { VedieKolaje = false }; vodic.Palivo = Math.Min(stary.Palivo, z.Typ.Nadrz); vodic.Servis.Prevezmi(stary.Servis); double m = z.Podvozok.Stred * z.Podvozok.K; Postav(stred.x - Math.Cos(yaw) * m, stred.z + Math.Sin(yaw) * m, yaw); if (faza != Faza.Volne) { Uchop(); Faza = faza == Faza.Prisun ? Faza.Zdvih : faza; Zdvih = zdvih; Zdvihni(); } Revizia++; Druhe();
        }
        /// Auto na rampe stojí tak, ako sadlo na zem, len vyššie.
        internal void Zdvihni() { var a = vodic.Auto; if (!a.Drzane) return; a.Drz(new double3(zem.x, zem.y + Zdvih, zem.z), zemQ); Obnov(); }
        double3 zem; double4 zemQ; internal void Uchop() { var a = vodic.Auto; a.Uchop(); zem = a.VoSvete(a.Ram.P); zemQ = a.Ram.Q; }
        internal double3 Zem => zem; internal double4 ZemQ => zemQ;

        // ---- spoločná hra: auto počíta vždy len jeden hráč ----
        /// Začneme ho počítať my, od miesta, kde sme ho naposledy videli.
        public void Prevezmi() { if (Moje) return; var d = Duch; Kde(out _, out _, out _, out var yaw); double3 s; if (d.Vidno) s = Stred; else { svet.Stavby.garaz.Von(16, 0, out var gx, out var gz); s = new(gx, 0, gz); } var f = Faza; var z = Zo(Text(d.Vodic.Zostava)); Duch = null; Novy(z, d.Vodic, s, yaw, f); vodic.Svetla = d.Vodic.Svetla; if (d.Vodic.Motor.Stav != StavMotora.Zhasnuty || d.Teraz?.Bezi == true) vodic.Motor.Stav = StavMotora.Bezi; }
        /// Počítať ho bude iný hráč. Kým od neho nepríde správa, stojí tam, kde bolo.
        public void Odovzdaj(double cas) { if (!Moje) return; double nafta = vodic.Palivo; var servis = vodic.Servis; var st = Stav.Rozbal(Stav.Zbal(vodic, Doplnky, cas, Kotva), vodic.Auto.D); var z = Zo(Text(vodic.Zostava)); vodic.Dispose(); vodic = null; Duch = new Duch(Id, z, svet, st); Palivo = nafta; Vodic.Servis.Prevezmi(servis); Revizia++; Druhe(); }
    }
}
