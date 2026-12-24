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
    /// Spoločná hra v miestnej sieti z pohľadu hry: hľadanie, založenie, pripojenie a kreslenie, mená a zvuk ostatných áut.
    public class Spolu
    {
        public static readonly Color[] Farby = { new Color32(255, 176, 46, 255), new Color32(79, 195, 255, 255), new Color32(123, 224, 107, 255), new Color32(255, 134, 211, 255) }; // podľa miesta v hre
        class Cudzi { public KresliAuto Obraz; public ZvukDruheho Zvuk; public Repro Repro; }
        readonly Hra h; readonly Wifi wifi = new(); readonly Dictionary<Duch, Cudzi> auta = new(); Hladanie hladanie; Spolocna hra; double nastup = -1; int snimka;
        public string Sprava = ""; public IPAddress Len; // Len: skúška na jednom počítači
        public Spolu(Hra h) => this.h = h;
        static double Cas => Time.realtimeSinceStartupAsDouble;
        static string Meno { get { string m = SystemInfo.deviceName; return string.IsNullOrEmpty(m) || m == SystemInfo.unsupportedIdentifier ? SystemInfo.deviceModel : m; } }

        public bool Bezi => hra != null && hra.Siet.Ja >= 0; public bool Pripaja => hra != null && !Bezi; public int Ja => hra?.Siet.Ja ?? -1; public string MojeMeno => hra?.Siet.Meno ?? "";
        public IReadOnlyList<Hladanie.Najdena> Hry => hladanie != null ? hladanie.Hry : Array.Empty<Hladanie.Najdena>(); public IEnumerable<Hrac> Hraci => hra != null ? hra.Siet.Hraci.Values : Enumerable.Empty<Hrac>(); public IEnumerable<Duch> Duchovia => hra != null ? hra.Duchovia.Values : Enumerable.Empty<Duch>();

        public void Hladaj(bool a) { if (a == (hladanie != null)) return; if (a) try { hladanie = new Hladanie(Len); } catch (SocketException) { Sprava = "Sieť nie je dostupná. Zapni Wi-Fi."; } else { hladanie.Dispose(); hladanie = null; } }
        public void Zaloz() { Odid(); try { Zacni(new Relacia(Meno, Hrac.Text(h.Vodic.Zostava), h.Svet.Kolaje, Len)); } catch (SocketException e) { Debug.LogWarning(e.Message); Sprava = "Hru sa nepodarilo založiť. Skontroluj Wi-Fi."; } }
        public void Pripoj(IPEndPoint kam) { Odid(); try { Zacni(new Relacia(Meno, Hrac.Text(h.Vodic.Zostava), h.Svet.Kolaje, kam, Cas)); } catch (SocketException e) { Debug.LogWarning(e.Message); Sprava = "Pripojiť sa nepodarilo."; } }
        void Zacni(Relacia s) { Sprava = ""; h.Vodic.Auto.Lano = null; hra = new Spolocna(s, h.Svet, () => h.Vodic) { Zanikol = Zmaz }; s.Vnutri = () => nastup = Cas; }
        public void Odid() { Sprava = ""; Zrus(); }
        void Zrus() { if (hra == null) return; hra.Dispose(); hra = null; nastup = -1; foreach (var d in auta.Keys.ToArray()) Zmaz(d); h.Ovladanie.Mena(null); }
        void Zmaz(Duch d) { if (!auta.Remove(d, out var c)) return; c.Obraz.Dispose(); if (c.Repro != null) UnityEngine.Object.Destroy(c.Repro.gameObject); }
        /// Postaví naše auto na cestu k inému hráčovi.
        public void Ist(int miesto) { if (hra == null || !hra.Duchovia.TryGetValue(miesto, out var d) || !d.Vidno) return; var p = d.Druhy.P; h.NaCestu(p.x, p.z, null); h.DoHry(); }

        /// Pred krokom fyziky.
        public void Krok()
        {
            hladanie?.Krok(Cas); wifi.Drz(hladanie != null || hra != null); if (hra == null) return;
            var m = hra.Moje; var s = h.Spina; m.Svetla = h.Ovladanie.Svetla; m.Otacky = h.Zvuk != null ? h.Zvuk.Otacky / h.Vodic.Zostava.Motor.Max : 0; m.Zataz = h.Zvuk?.Zataz ?? 0; Array.Copy(s.Pasy, m.Pasy, 8); m.Kolesa = s.Kolesa; m.Mokro = s.Mokro; hra.Kotva = h.Kotva;
            hra.Krok(Cas); if (!hra.Siet.Bezi) { string preco = hra.Siet.Preco; Zrus(); Sprava = preco; return; }
            if (nastup >= 0 && (hra.Duchovia.Values.Any(d => d.Vidno) || Cas - nastup > 3)) { nastup = -1; var d = hra.Duchovia.Values.FirstOrDefault(q => q.Vidno); if (d != null) h.NaCestu(d.Druhy.P.x, d.Druhy.P.z, null); h.DoHry(); } // nováčik začne na ceste pri niekom, kto už jazdí
        }
        /// Zahákuje lano o auto iného hráča v smere kamery.
        public bool Zahakuj() { if (hra == null || !Navijak.NajdiAuto(h.Vodic.Auto, hra.Haky(), h.Sledovacia.Smer, out var hak, out bool vpredu)) return false; hra.Zahakuj(hak, vpredu); return true; }

        public void Kresli(float dt)
        {
            if (hra == null) return; snimka++; var oko = h.Kamera.transform.position; var mena = new List<(string, Color, Vector3)>(); foreach (var d in hra.Duchovia.Values)
            {
                var v = d.Vodic; if (!auta.TryGetValue(d, out var c)) { auta[d] = c = new Cudzi { Obraz = new KresliAuto(h.Obraz.Zdroje, v, h.Obraz.Koren) }; c.Obraz.Spina.Zvonka = true; if (h.Zvuk != null) { c.Zvuk = new ZvukDruheho(h.Zvuk, v); c.Repro = Repro.Novy(h.Kamera.transform, c.Zvuk.Miesac); } }
                var p = Prevod.P(d.Druhy.P); float l = Vector3.Distance(oko, p); bool vidno = d.Vidno && l < 700; c.Obraz.Ukaz(vidno); c.Zvuk?.Krok(dt, l, d.Teraz?.D.Otacky ?? 0, d.Teraz?.D.Zataz ?? 0, h.VMenu || h.Ovladanie.Ticho || !d.Vidno); if (!vidno) continue;
                if (l < 60) v.Auto.Povrch(); v.Auto.Daleko = l > 28; var s = c.Obraz.Spina; var D = d.Teraz.D; Array.Copy(D.Pasy, s.Pasy, 8); s.Kolesa = D.Kolesa; s.Mokro = D.Mokro; c.Obraz.Svetla = D.Svetla; if (l < 130 || snimka % 3 == 0) { v.Riadenie.Krok(0, 0, v.Auto); c.Obraz.Kresli(dt); }
                Lano(d); mena.Add((d.Hrac.Meno, Farby[d.Hrac.Miesto], p + Vector3.up * ((float)v.Auto.Obrys.Y1 + .9f)));
            }
            h.Ovladanie.Mena(h.VMenu ? null : mena);
        }
        void Lano(Duch d)
        {
            var l = d.Teraz.Lano; if (l == null) return; double3 od = d.Hak(l.Vpredu), k = l.Kotva; if (l.Hrac == hra.Siet.Ja) { var a = h.Vodic.Auto; a.Poloha(a.Ram, out var p, out var q); k = p + V.Rot(q, a.Hak(l.Kon)); } else if (l.Hrac >= 0) { if (!hra.Duchovia.TryGetValue(l.Hrac, out var t) || !t.Vidno) return; k = t.Hak(l.Kon); }
            if (math.length(k - od) < 60) h.KresliLano.Kresli(od, k, d.Vodic.Zostava.Podvozok.K, l.Hrac >= 0 ? 0 : d.Teraz.LanoPolomer, d.Teraz.LanoVyska);
        }
    }
}
