using System;
using System.IO;
using Dolina.Vozidla;
using Unity.Mathematics;

namespace Dolina.Siet
{
    /// Čo o jazde nevie fyzika: zvuk motora a blato na aute.
    public class Doplnky { public double Otacky, Zataz, Kolesa, Mokro; public double[] Pasy = new double[8]; } // Otacky: podiel najvyšších

    /// Poloha jedného auta v jednom okamihu, tak ako chodí po sieti: okolo 200 bajtov.
    public class Stav
    {
        const double Pod = 4000; public uint Cas; public double3 P; public double4[] Q; public double3[] Osi; public double[] Natoc, Preklz; public double Kardan, Volant; public int NaZemi; public bool Brzdi, Spiatocka, Bezi; public Svetlo Svetla; public int Stierace; public readonly Doplnky D = new(); public Lano Lano; public double LanoPolomer, LanoVyska;

        public static byte[] Zbal(Vodic v, Doplnky d, double cas, Kotva kotva)
        {
            using var m = new MemoryStream(256); using var w = new BinaryWriter(m); var a = v.Auto; var D = a.D; var r = a.Ram; var spat = V.Inv(r.Q);
            void I16(double x) => w.Write((short)V.Clamp(Math.Round(x), -32767, 32767)); void U8(double x) => w.Write((byte)V.Clamp(Math.Round(x), 0, 255)); void I8(double x) => w.Write((sbyte)V.Clamp(Math.Round(x), -127, 127));
            void Kv(double4 q) { for (int i = 0; i < 4; i++) I16(q[i] * 32767); } void Bod(double3 p) { w.Write((float)p.x); w.Write((float)p.y); w.Write((float)p.z); }
            w.Write((uint)(cas * 1000)); Bod(a.VoSvete(r.P)); Kv(r.Q); for (int i = 0; i < D.N; i++) { var o = V.Rot(spat, a.TelOs(i).P - r.P) * Pod; I16(o.x); I16(o.y); I16(o.z); Kv(a.TelOs(i).Q); } for (int i = 0; i < D.Capov; i++) Kv(a.TelCap(i).Q);
            for (int i = 0; i < D.Kolies; i++) w.Write((float)a.Natoc[i]); w.Write((float)a.Kardan); int zem = 0; for (int i = 0; i < D.Kolies; i++) { I8(a.Preklz[i] * 10); if (a.Zataz[i] > .07 * D.N0) zem |= 1 << i; }
            U8(zem); I8(v.Riadenie.Volant * 127); U8(d.Otacky * 200); U8(d.Zataz * 255); U8((int)v.Svetla | v.Stierace << 5); U8((v.Brzdi ? 2 : 0) | (v.Prevodovka.Volba == Volic.R ? 4 : 0) | (v.Jazdi ? 8 : 0)); foreach (var b in d.Pasy) U8(b * 255); U8(d.Kolesa * 255); U8(d.Mokro * 255);
            var l = a.Lano; w.Write(l != null); if (l != null) { w.Write((sbyte)l.Stroj); w.Write(l.Kon); w.Write(l.Vpredu); w.Write((float)l.Dlzka); Bod(l.Kotva); w.Write((float)kotva.Polomer); w.Write((float)kotva.Vyska); }
            w.Flush(); return m.ToArray();
        }
        /// Čo príde zo siete, tomu sa neverí: zlá dĺžka alebo číslo mimo mapy znamená null.
        public static Stav Rozbal(byte[] b, Podvozok D)
        {
            try
            {
                using var r = new BinaryReader(new MemoryStream(b)); bool zle = false; double F(double naj) { double x = r.ReadSingle(); if (!(Math.Abs(x) < naj)) { zle = true; x = 0; } return x; }
                double3 Bod() { double x = F(1200), y = F(900), z = F(1200); return new(x, y, z); } double4 Kv() { double x = r.ReadInt16(), y = r.ReadInt16(), z = r.ReadInt16(), w = r.ReadInt16(); var q = new double4(x, y, z, w); double l = math.length(q); if (l < 1000) zle = true; return q / Math.Max(1, l); }
                var s = new Stav { Cas = r.ReadUInt32(), P = Bod(), Q = new double4[1 + D.N + D.Capov], Osi = new double3[D.N], Natoc = new double[D.Kolies], Preklz = new double[D.Kolies] }; s.Q[0] = Kv();
                for (int i = 0; i < D.N; i++) { double x = r.ReadInt16(), y = r.ReadInt16(), z = r.ReadInt16(); s.Osi[i] = new double3(x, y, z) / Pod; s.Q[1 + i] = Kv(); } for (int i = 0; i < D.Capov; i++) s.Q[1 + D.N + i] = Kv();
                for (int i = 0; i < D.Kolies; i++) s.Natoc[i] = F(1e7); s.Kardan = F(1e8); for (int i = 0; i < D.Kolies; i++) s.Preklz[i] = r.ReadSByte() / 10.0; s.NaZemi = r.ReadByte(); s.Volant = r.ReadSByte() / 127.0; s.D.Otacky = r.ReadByte() / 200.0; s.D.Zataz = r.ReadByte() / 255.0;
                int p = r.ReadByte(); s.Svetla = (Svetlo)(p & 31); s.Stierace = Math.Min(2, p >> 5); p = r.ReadByte(); s.Brzdi = (p & 2) != 0; s.Spiatocka = (p & 4) != 0; s.Bezi = (p & 8) != 0; for (int i = 0; i < 8; i++) s.D.Pasy[i] = r.ReadByte() / 255.0; s.D.Kolesa = r.ReadByte() / 255.0; s.D.Mokro = r.ReadByte() / 255.0;
                if (r.ReadBoolean()) { s.Lano = new Lano { Stroj = r.ReadSByte(), Kon = r.ReadBoolean(), Vpredu = r.ReadBoolean(), Dlzka = V.Clamp(F(1e3), 1, 80), Kotva = Bod() }; s.LanoPolomer = V.Clamp(F(1e3), 0, 5); s.LanoVyska = V.Clamp(F(1e3), 0, 3); }
                if (s.Lano != null && s.Lano.Stroj >= Stroj.Vozidla.Length) zle = true; return zle || r.BaseStream.Position != b.Length ? null : s;
            }
            catch (IOException) { return null; }
        }
    }
}
