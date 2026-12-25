using System;
using System.Linq;
using Dolina.Siet;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEngine;

namespace Dolina
{
    /// Uložená hra: všetky vozidlá s časťami, naftou a miestom, kúpené veci a hráč. Začína sa vždy pešo.
    public partial class Hra
    {
        const float Zaciatok = .55f; bool rozohrana; // Zaciatok: podiel nádrže v novej hre
        static float F(string k, float inak = 0) => PlayerPrefs.GetFloat(k, inak); static void PisF(string k, double v) => PlayerPrefs.SetFloat(k, (float)v);
        Zostava Ulozena(int i) { var z = pamataj ? Stroj.Zo(PlayerPrefs.GetString("stroj" + i, "")) : null; return z != null && z.Podvozok.Id == Stroj.Vozidla[i] ? z : null; }
        static string TextZo(string k) => PlayerPrefs.GetString(k, "").Split('|')[0];
        /// Do verzie 0.16 sa na aute menil celý podvozok a autá boli dve. Terénne 6×6 a 8×8 z takej hry ostanú ako ďalšie vlastné autá na svojom mieste a pôvodné dve sa vrátia pred garáž.
        public void Preved()
        {
            if (!pamataj || PlayerPrefs.HasKey("auta") || !PlayerPrefs.HasKey("stroj0_x")) return; int auta = 0; for (int i = 0; i < Stroj.Pociatocnych; i++)
            {
                int n = Array.IndexOf(Stroj.Vozidla, TextZo("stroj" + i)); if (n < Stroj.Pociatocnych) continue; auta |= 1 << n; string a = "stroj" + i, b = "stroj" + n; foreach (var k in new[] { "", "_servis" }) { PlayerPrefs.SetString(b + k, PlayerPrefs.GetString(a + k, "")); PlayerPrefs.DeleteKey(a + k); } foreach (var k in new[] { "_x", "_z", "_yaw", "_nafta" }) { PisF(b + k, F(a + k)); PlayerPrefs.DeleteKey(a + k); }
                PlayerPrefs.SetString(a, Stroj.Text(new Zostava(Stroj.Vozidla[i]))); if (PlayerPrefs.GetInt("posledne", 0) == i) PlayerPrefs.SetInt("posledne", n);
            }
            var t = new Tovary(); t.Preved(auta); PlayerPrefs.SetString("auta", t.TextAut()); PlayerPrefs.Save();
        }
        /// Postaví vozidlá a hráča tam, kde boli pri uložení, alebo na začiatok.
        void Rozostav()
        {
            rozohrana = pamataj && PlayerPrefs.HasKey("auta"); if (rozohrana) Park.Tovary.Nacitaj(PlayerPrefs.GetString("veci", ""), PlayerPrefs.GetInt("peniaze", Tovary.Zaklad)); else Park.Tovary.Vycisti(); if (rozohrana) Park.Tovary.NacitajAuta(PlayerPrefs.GetString("auta")); foreach (var s in Park.Stroje) { string k = "stroj" + s.Id; bool ma = rozohrana && PlayerPrefs.HasKey(k + "_x"); s.Vlastne = Park.Tovary.MaAuto(s.Id); s.Kapota = false; s.Vodic.Servis.Prevezmi((ma ? Servis.Zo(PlayerPrefs.GetString(k + "_servis", "")) : null) ?? (s.Id < Stroj.Pociatocnych ? Servis.Stary(s.Id) : new Servis())); if (ma) { s.Postav(F(k + "_x"), F(k + "_z"), F(k + "_yaw")); s.Vodic.Palivo = Math.Min(s.Vodic.Zostava.Nadrz, F(k + "_nafta")); Park.Rampa.Zaciatok(s); } else { Park.NaZaciatok(s); s.Vodic.Palivo = s.Vodic.Zostava.Nadrz * Zaciatok; } s.Sedi[0] = s.Sedi[1] = -1; bolaFaza[s.Id] = s.Faza; }
            leje = null; cakaCo = null; Sedim = null; Ja.Pistol = Ja.Tankuje = -1; Auto = null; Vyber(Park.Stroje[pamataj ? Mathf.Clamp(PlayerPrefs.GetInt("posledne", 0), 0, Park.Stroje.Length - 1) : 0]); if (rozohrana && PlayerPrefs.HasKey("hrac_x")) Chodec.Postav(F("hrac_x"), F("hrac_z"), F("hrac_yaw"), F("hrac_y") + .3); else PredGaraz(); PrePristroje(); Ovladanie.Nastav(Rezim.Peso); Obraz.Presun();
        }
        void PredGaraz() { var g = Svet.Stavby.garaz; g.Von(Park.Pred.x, Park.Pred.z, out var x, out var z); Chodec.Postav(x, z, g.ry + 2.05); }
        /// Čistá dolina bez koľají, vozidlá sú znova pred garážou v pôvodnom stave.
        void NovaJazda()
        {
            Svet.Kolaje.Vycisti(); foreach (var s in Park.Stroje) s.Postav(0, 0, 0); foreach (var s in Park.Stroje) { s.Prestavaj(Stroj.Zaciatocna(s.Id)); PlayerPrefs.DeleteKey("stroj" + s.Id + "_x"); Array.Clear(kresli[s.Id].Spina.Pasy, 0, 8); kresli[s.Id].Spina.Kolesa = kresli[s.Id].Spina.Mokro = 0; } PlayerPrefs.DeleteKey("hrac_x"); PlayerPrefs.DeleteKey("auta"); PlayerPrefs.DeleteKey("posledne"); Rozostav(); DoHry();
        }
        /// Po odchode z cudzej hry sa vráti vlastná dolina.
        public void Naspat() { foreach (var s in Park.Stroje) s.Prestavaj(Ulozena(s.Id) ?? Stroj.Zaciatocna(s.Id)); Rozostav(); }
        public void Uloz()
        {
            if (Park == null || Auto == null || !pamataj || !rozohrana || Spolu != null && Spolu.Hostom) return; // v cudzej hre sa vlastná dolina neprepíše
            foreach (var s in Park.Stroje) { string k = "stroj" + s.Id; if (s.Faza == Faza.Prisun) continue; s.Kde(out var x, out _, out var z, out var yaw); PlayerPrefs.SetString(k, Stroj.Text(s.Vodic.Zostava)); PisF(k + "_x", x); PisF(k + "_z", z); PisF(k + "_yaw", yaw); PisF(k + "_nafta", s.Palivo); PlayerPrefs.SetString(k + "_servis", s.Vodic.Servis.Text()); }
            var p = Sedim != null ? Park.Vystup(Sedim, Miesto == 0 ? -1 : 1, OkoX(Sedim), Chodec) : Chodec.P; PisF("hrac_x", p.x); PisF("hrac_y", p.y); PisF("hrac_z", p.z); PisF("hrac_yaw", Ja.Yaw); PlayerPrefs.SetString("veci", Park.Tovary.Text(p)); PlayerPrefs.SetInt("peniaze", Park.Tovary.Peniaze); PlayerPrefs.SetString("auta", Park.Tovary.TextAut()); PlayerPrefs.SetInt("posledne", Auto.Id); PlayerPrefs.Save();
        }
        /// Pre skúšky: vozidlo tohto druhu dostane celú výbavu, postaví ho a posadí hráča za volant.
        public void NoveAuto(string id, double x, double z, double yaw, string korba = null)
        {
            int i = Array.IndexOf(Stroj.Vozidla, id); Park.Tovary.Auta |= 1 << i; var s = Park.Stroje[i]; if (Auto != null && Auto != s) Auto.Vodic.Motor.Zhasni(); var cela = new Zostava(id, korba: korba ?? s.Vodic.Zostava.KorbaId); if (korba != null || !cela.Moznosti.SequenceEqual(s.Vodic.Zostava.Moznosti)) { s.Prestavaj(cela); s.Vodic.Palivo = s.Vodic.Zostava.Nadrz; } foreach (var q in Park.Stroje) if (q != s && math.distance(q.Stred.xz, new double2(x, z)) < 14) Park.NaZaciatok(q); Array.Fill(s.Vodic.Servis.H, 1); s.Vodic.Servis.Teplota = 0; s.Kapota = false; s.Postav(x, z, yaw); s.Nabite = false; foreach (var q in Park.Stroje) q.Sedi[0] = q.Sedi[1] = -1; s.Sedi[0] = 0; Sedim = null; PrePristroje(); Sledovacia.Nove(Vodic); Obraz.Presun();
        }
    }
}
