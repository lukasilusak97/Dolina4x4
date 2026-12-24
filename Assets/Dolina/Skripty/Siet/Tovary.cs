using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Dolina.Vozidla;
using Unity.Mathematics;

namespace Dolina.Siet
{
    /// Druh tovaru z obchodu. Diel: čo sa ním na aute dolieva alebo vymení, Litrov: obsah nádoby (0 je vec, ktorá sa mení celá).
    public class TypTovaru { public byte Cislo; public string Id; public Diel Diel; public int Cena; public double Litrov; }
    /// Jedna vec, ktorú si hráč kúpil. Je buď v ruke hráča (Drzi), v aute (Auto) alebo leží na zemi (P).
    public class Vec { public int Id; public TypTovaru Typ; public double Obsah = 1; public int Drzi = -1, Auto = -1; public double3 P; public double Yaw; }
    public enum Ukon : byte { Kup = 1, Poloz, Vezmi, DoAuta, Obsah, Zarob }

    /// Kúpené veci a spoločné peniaze. V spoločnej hre o nich rozhoduje hostiteľ: ostatní mu pošlú úkon a on všetkým rozošle celý zoznam.
    public class Tovary
    {
        public static readonly TypTovaru[] Typy =
        {
            new() { Id = "olej", Diel = Diel.Olej, Cena = 45, Litrov = 8 }, new() { Id = "chladiaca", Diel = Diel.Chladiaca, Cena = 28, Litrov = 10 }, new() { Id = "ostrekovac", Diel = Diel.Ostrekovac, Cena = 9, Litrov = 4 },
            new() { Id = "brzdova", Diel = Diel.Brzdova, Cena = 14, Litrov = 1 }, new() { Id = "bateria", Diel = Diel.Bateria, Cena = 130 }, new() { Id = "filter", Diel = Diel.Filter, Cena = 38 }
        };
        static Tovary() { for (int i = 0; i < Typy.Length; i++) Typy[i].Cislo = (byte)i; }
        public const int Zaklad = 300, VAute = 4, Najviac = 40, Bajtov = 23; const double Dosah = 7; // Zaklad: peniaze v novej hre, VAute: koľko vecí sa zmestí do jedného auta
        public readonly List<Vec> Veci = new(); public int Peniaze = Zaklad, Revizia; int dalsie = 1; public int Lejem = -1; // Lejem: z tejto nádoby práve ubúda u nás, správa zo siete ju neprepíše

        public Vec VRuke(int hrac) => Veci.Find(v => v.Drzi == hrac); public IEnumerable<Vec> Vo(int auto) => Veci.Where(v => v.Auto == auto);
        public void Vycisti() { Veci.Clear(); Peniaze = Zaklad; dalsie = 1; Lejem = -1; Revizia++; }
        /// Vykoná úkon hráča. kde: kde ten hráč stojí. Nemožné úkony sa len preskočia.
        public bool Vykonaj(int hrac, Ukon u, int id, double3 p, double cislo, double3 kde)
        {
            var v = Veci.Find(q => q.Id == id); var ma = VRuke(hrac); switch (u)
            {
                case Ukon.Kup: if (ma != null || id < 0 || id >= Typy.Length || Veci.Count >= Najviac) return false; Peniaze -= Typy[id].Cena; Veci.Add(new Vec { Id = Nove(), Typ = Typy[id], Drzi = hrac }); break; // chýbajúce peniaze obchodník zapíše na dlh, aby hráč nikdy neostal stáť
                case Ukon.Poloz: if (v == null || v != ma || math.length(p - kde) > Dosah) return false; v.Drzi = v.Auto = -1; v.P = p; v.Yaw = cislo; break;
                case Ukon.Vezmi: if (v == null || ma != null || v.Drzi >= 0) return false; v.Drzi = hrac; v.Auto = -1; break;
                case Ukon.DoAuta: { int a = (int)cislo; if (v == null || v != ma || a < 0 || a > 1 || Vo(a).Count() >= VAute) return false; v.Drzi = -1; v.Auto = a; break; }
                case Ukon.Obsah: if (v == null || v != ma || !(cislo <= v.Obsah + 1e-6)) return false; v.Obsah = Math.Max(0, cislo); if (v.Obsah < .01) Veci.Remove(v); break;
                case Ukon.Zarob: if (!(cislo > 0 && cislo <= 2000)) return false; Peniaze += (int)Math.Round(cislo); break;
                default: return false;
            }
            Revizia++; return true;
        }
        int Nove() { while (Veci.Any(v => v.Id == dalsie)) dalsie = dalsie % 60000 + 1; int n = dalsie; dalsie = dalsie % 60000 + 1; return n; }
        /// Kto odíde, tomu vec z ruky ostane ležať na mieste.
        public void Pusti(int hrac, double3 kde) { foreach (var v in Veci) if (v.Drzi == hrac) { v.Drzi = -1; v.P = kde; Revizia++; } }

        public static byte[] Ziadost(Ukon u, int id, double3 p, double cislo) { var b = new byte[Bajtov]; b[0] = (byte)u; BitConverter.TryWriteBytes(b.AsSpan(1), (ushort)Math.Max(0, id)); BitConverter.TryWriteBytes(b.AsSpan(3), (float)p.x); BitConverter.TryWriteBytes(b.AsSpan(7), (float)p.y); BitConverter.TryWriteBytes(b.AsSpan(11), (float)p.z); BitConverter.TryWriteBytes(b.AsSpan(15), cislo); return b; }
        public void Prijmi(int hrac, byte[] b, double3 kde)
        {
            if (b.Length != Bajtov) return; double3 p = new(BitConverter.ToSingle(b, 3), BitConverter.ToSingle(b, 7), BitConverter.ToSingle(b, 11)); double c = BitConverter.ToDouble(b, 15); if (!(math.cmax(math.abs(p)) < 1200) || !(Math.Abs(c) < 1e5)) return; Vykonaj(hrac, (Ukon)b[0], BitConverter.ToUInt16(b, 1), p, c, kde);
        }
        public byte[] Zbal()
        {
            using var m = new MemoryStream(); using var w = new BinaryWriter(m); w.Write(Peniaze); w.Write((byte)Veci.Count); foreach (var v in Veci) { w.Write((ushort)v.Id); w.Write(v.Typ.Cislo); w.Write((ushort)Math.Round(v.Obsah * 65535)); w.Write((sbyte)v.Drzi); w.Write((sbyte)v.Auto); w.Write((float)v.P.x); w.Write((float)v.P.y); w.Write((float)v.P.z); w.Write((float)v.Yaw); } w.Flush(); return m.ToArray();
        }
        /// Čo príde zo siete, tomu sa neverí: pokazený zoznam sa zahodí celý.
        public void Rozbal(byte[] b)
        {
            try
            {
                using var r = new BinaryReader(new MemoryStream(b)); int pen = r.ReadInt32(), n = r.ReadByte(); if (n > Najviac) return; var l = new List<Vec>(); for (int i = 0; i < n; i++)
                {
                    int id = r.ReadUInt16(), t = r.ReadByte(); double o = r.ReadUInt16() / 65535.0; int d = r.ReadSByte(), a = r.ReadSByte(); double3 p = new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); double yaw = r.ReadSingle(); if (t >= Typy.Length || d < -1 || d >= Relacia.Najviac || a < -1 || a > 1 || !(math.cmax(math.abs(p)) < 1200) || !(Math.Abs(yaw) < 100)) return; if (id == Lejem && Veci.Find(q => q.Id == id) is { } moja) o = Math.Min(o, moja.Obsah);
                    l.Add(new Vec { Id = id, Typ = Typy[t], Obsah = o, Drzi = d, Auto = a, P = p, Yaw = yaw });
                }
                if (r.BaseStream.Position != b.Length) return; Peniaze = pen; Veci.Clear(); Veci.AddRange(l); Revizia++;
            }
            catch (IOException) { }
        }
        // ---- uloženie ----
        static string C(double d) => d.ToString("0.###", CultureInfo.InvariantCulture);
        /// Vec, ktorú hráč drží, sa uloží ako položená tam, kde stojí.
        public string Text(double3 hrac) => string.Join("|", Veci.Select(v => { var p = v.Drzi >= 0 ? hrac : v.P; return $"{v.Typ.Id};{C(v.Obsah)};{v.Auto};{C(p.x)};{C(p.y)};{C(p.z)};{C(v.Yaw)}"; }));
        public void Nacitaj(string t, int peniaze)
        {
            Vycisti(); Peniaze = peniaze; foreach (var k in (t ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries)) { var p = k.Split(';'); var typ = Array.Find(Typy, q => q.Id == p[0]); if (typ == null || p.Length != 7 || Veci.Count >= Najviac) continue; var c = new double[6]; bool ok = true; for (int i = 0; i < 6; i++) ok &= double.TryParse(p[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out c[i]); if (!ok || c[1] < -1 || c[1] > 1) continue; Veci.Add(new Vec { Id = Nove(), Typ = typ, Obsah = V.Clamp(c[0], 0, 1), Auto = (int)c[1], P = new(c[2], c[3], c[4]), Yaw = c[5] }); }
        }
    }
}
