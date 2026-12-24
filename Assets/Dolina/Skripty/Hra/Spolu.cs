using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Dolina.Kreslenie;
using Dolina.Siet;
using Dolina.Vozidla;
using Dolina.Zvuk;
using Unity.Mathematics;
using UnityEngine;

namespace Dolina
{
    /// Spoločná hra v miestnej sieti z pohľadu hry: hľadanie, založenie, pripojenie, postavy a mená ostatných a zvuk áut, ktoré počítajú oni.
    public class Spolu
    {
        public static readonly Color[] Farby = { new Color32(255, 176, 46, 255), new Color32(79, 195, 255, 255), new Color32(123, 224, 107, 255), new Color32(255, 134, 211, 255) }; // podľa miesta v hre
        class ZvukAuta { public ZvukDruheho Zvuk; public Repro Repro; public int Revizia; }
        readonly Hra h; readonly Wifi wifi = new(); readonly Dictionary<int, KresliPostavu> postavy = new(); readonly ZvukAuta[] zvuky = new ZvukAuta[2]; Hladanie hladanie; Spolocna hra; double nastup = -1; bool vnutri;
        public string Sprava = ""; public IPAddress Len; // Len: skúška na jednom počítači
        public Spolu(Hra h) => this.h = h;
        static double Cas => Time.realtimeSinceStartupAsDouble;
        static string Meno { get { string m = SystemInfo.deviceName; return string.IsNullOrEmpty(m) || m == SystemInfo.unsupportedIdentifier ? SystemInfo.deviceModel : m; } }

        public bool Bezi => hra != null && hra.Siet.Ja >= 0; public bool Pripaja => hra != null && !Bezi; public bool Hostom => hra != null && !hra.Siet.Hostitel; public int Ja => hra?.Siet.Ja ?? -1; public string MojeMeno => hra?.Siet.Meno ?? "";
        public IReadOnlyList<Hladanie.Najdena> Hry => hladanie != null ? hladanie.Hry : Array.Empty<Hladanie.Najdena>(); public IEnumerable<Hrac> Hraci => hra != null ? hra.Siet.Hraci.Values : Enumerable.Empty<Hrac>(); public IEnumerable<Clovek> Ludia => hra != null ? hra.Ludia.Values : Enumerable.Empty<Clovek>();
        /// Vozidlo a miesto, na ktorom hráč sedí.
        Stroj Sedi(int hrac, out int miesto) { foreach (var s in h.Park.Stroje) for (miesto = 0; miesto < 2; miesto++) if (s.Sedi[miesto] == hrac) return s; miesto = 0; return null; }
        /// Kde je iný hráč, alebo nič, kým sa neozval.
        public double3? Kde(int hrac) { var s = Sedi(hrac, out _); if (s != null && s.Vidno) return s.Stred; return hra != null && hra.Ludia.TryGetValue(hrac, out var c) && c.Je ? c.P : null; }

        public void Hladaj(bool a) { if (a == (hladanie != null)) return; if (a) try { hladanie = new Hladanie(Len); } catch (SocketException) { Sprava = "Sieť nie je dostupná. Zapni Wi-Fi."; } else { hladanie.Dispose(); hladanie = null; } }
        public void Zaloz() { Odid(); try { Zacni(new Relacia(Meno, h.Svet.Kolaje, Len)); } catch (SocketException e) { Debug.LogWarning(e.Message); Sprava = "Hru sa nepodarilo založiť. Skontroluj Wi-Fi."; } }
        public void Pripoj(IPEndPoint kam) { Odid(); h.Uloz(); try { Zacni(new Relacia(Meno, h.Svet.Kolaje, kam, Cas)); } catch (SocketException e) { Debug.LogWarning(e.Message); Sprava = "Pripojiť sa nepodarilo."; } }
        void Zacni(Relacia s) { Sprava = ""; vnutri = false; hra = new Spolocna(s, h.Park, h.Ja) { Vstupil = () => { vnutri = true; nastup = Cas; } }; }
        public void Odid() { Sprava = ""; Zrus(); }
        void Zrus()
        {
            if (hra == null) return; bool host = vnutri; hra.Dispose(); hra = null; nastup = -1; vnutri = false; foreach (var p in postavy.Values) p.Dispose(); postavy.Clear(); for (int i = 0; i < 2; i++) Stis(i); h.Ovladanie.Mena(null); if (host) h.Naspat();
        }
        void Stis(int i) { if (zvuky[i] == null) return; if (zvuky[i].Repro != null) UnityEngine.Object.Destroy(zvuky[i].Repro.gameObject); zvuky[i] = null; }
        /// Prenesie nášho hráča k inému.
        public void Ist(int hrac) { var p = Kde(hrac); if (p == null) return; h.KHracovi(p.Value); h.DoHry(); }
        public void Chcem(int auto, int co) => hra?.Chcem(auto, co); public void Ziadaj(Ukon u, int id, double3 p, double cislo) => hra?.Ziadaj(u, id, p, cislo); public Clovek Clovek(int hrac) => hra != null && hra.Ludia.TryGetValue(hrac, out var c) && c.Je ? c : null;

        /// Pred krokom fyziky.
        public void Krok(float dt)
        {
            hladanie?.Krok(Cas); wifi.Drz(hladanie != null || hra != null); if (hra == null) return; hra.Krok(Cas, dt); if (!hra.Siet.Bezi) { string preco = hra.Siet.Preco; Zrus(); Sprava = preco; return; }
            if (nastup >= 0 && (hra.Ludia.TryGetValue(0, out var host) && host.Je || Cas - nastup > 3)) { nastup = -1; var p = host != null && host.Je ? host.P : Kde(0); if (p != null) h.KHracovi(p.Value); h.DoHry(); } // nováčik začne pešo pri hostiteľovi
        }
        public void Kresli(float dt)
        {
            foreach (int m in postavy.Keys.ToArray()) if (m != -1 && (hra == null || !hra.Ludia.ContainsKey(m))) { postavy[m].Dispose(); postavy.Remove(m); }
            KresliPostavu Postava(int m) { if (!postavy.TryGetValue(m, out var k)) postavy[m] = k = new KresliPostavu(h.Obraz, Farby[Mathf.Max(0, m)]); return k; }
            void Posad(KresliPostavu k, Stroj s, int miesto) { var a = s.Vodic.Auto; a.Poloha(a.Ram, out var p, out var q); var oko = h.Kreslene(s).Oko; if (miesto == 1) oko.z = -oko.z; k.Ukaz(true); k.Sed(p + V.Rot(q, oko), q, miesto == 0); }
            { bool vidno = h.Sedim != null && !(h.Sledovacia.Vnutri && !h.VMenu); if (vidno) Posad(Postava(-1), h.Sedim, h.Miesto); else if (postavy.TryGetValue(-1, out var ja)) ja.Ukaz(false); } // vlastná postava za volantom v pohľade zvonka
            if (hra == null) return; var mena = new List<(string, Color, Vector3)>(); foreach (var o in hra.Siet.Hraci.Values)
            {
                if (!hra.Ludia.TryGetValue(o.Miesto, out var c) || Kde(o.Miesto) is not { } kde) continue; var k = Postava(o.Miesto); var s = Sedi(o.Miesto, out int miesto); var nad = Prevod.P(kde); if (s != null) { Posad(k, s, miesto); nad += Vector3.up * ((float)s.Vodic.Auto.Obrys.Y1 + .7f + miesto * .5f); } else { k.Ukaz(Vector3.Distance(h.Kamera.transform.position, nad) < 300); k.Stoj(c.P, c.Yaw, c.Sklon, c.Ide, c.Prejdene, c.Pistol >= 0 && c.Tankuje < 0, h.Park.Tovary.VRuke(o.Miesto) != null); nad += Vector3.up * 2.05f; }
                if (s == null || s != h.Sedim) mena.Add((o.Meno, Farby[o.Miesto], nad));
            }
            h.Ovladanie.Mena(h.VMenu ? null : mena); if (h.Zvuk == null) return; foreach (var s in h.Park.Stroje)
            { // auto, ktoré počíta iný hráč, počuť podľa jeho správ
                var z = zvuky[s.Id]; if (z != null && (s.Moje || z.Revizia != s.Revizia)) { Stis(s.Id); z = null; } if (s.Moje) continue; if (z == null) { zvuky[s.Id] = z = new ZvukAuta { Zvuk = new ZvukDruheho(h.Zvuk, s.Vodic), Revizia = s.Revizia }; z.Repro = Repro.Novy(h.Kamera.transform, z.Zvuk.Miesac); }
                var D = s.Vidno ? s.Duch.Teraz.D : null; z.Zvuk.Krok(dt, Vector3.Distance(h.Kamera.transform.position, Prevod.P(s.Druhy.P)), D?.Otacky ?? 0, D?.Zataz ?? 0, h.VMenu || h.Ovladanie.Ticho || !s.Vidno);
            }
        }
    }
}
