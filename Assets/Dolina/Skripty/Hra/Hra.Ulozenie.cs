using System;
using Dolina.Siet;
using Dolina.Vozidla;
using UnityEngine;

namespace Dolina
{
    /// Uložená hra: obe vozidlá s časťami, naftou a miestom, a hráč. Začína sa vždy pešo.
    public partial class Hra
    {
        const float Zaciatok = .55f; bool rozohrana; // Zaciatok: podiel nádrže v novej hre
        static float F(string k, float inak = 0) => PlayerPrefs.GetFloat(k, inak); static void F(string k, double v) => PlayerPrefs.SetFloat(k, (float)v);
        Zostava Ulozena(int i) { var z = pamataj ? Stroj.Zo(PlayerPrefs.GetString("stroj" + i, "")) : null; return z != null && Array.IndexOf(Stroj.Podvozky[i], z.Podvozok.Id) >= 0 ? z : null; }
        /// Postaví vozidlá a hráča tam, kde boli pri uložení, alebo na začiatok.
        void Rozostav()
        {
            rozohrana = pamataj && PlayerPrefs.HasKey("stroj0_x"); foreach (var s in Park.Stroje) { string k = "stroj" + s.Id; s.Kapota = false; s.Vodic.Servis.Prevezmi((rozohrana ? Servis.Zo(PlayerPrefs.GetString(k + "_servis", "")) : null) ?? Servis.Stary(s.Id)); if (rozohrana) { s.Postav(F(k + "_x"), F(k + "_z"), F(k + "_yaw")); s.Vodic.Palivo = Math.Min(s.Vodic.Zostava.Typ.Nadrz, F(k + "_nafta")); Park.Rampa.Zaciatok(s); } else { Park.NaZaciatok(s); s.Vodic.Palivo = s.Vodic.Zostava.Typ.Nadrz * Zaciatok; } s.Sedi[0] = s.Sedi[1] = -1; bolaFaza[s.Id] = s.Faza; }
            if (rozohrana) Park.Tovary.Nacitaj(PlayerPrefs.GetString("veci", ""), PlayerPrefs.GetInt("peniaze", Tovary.Zaklad)); else Park.Tovary.Vycisti(); leje = null; cakaCo = null; Sedim = null; Ja.Pistol = Ja.Tankuje = -1; Auto = null; Vyber(Park.Stroje[pamataj ? Mathf.Clamp(PlayerPrefs.GetInt("posledne", 0), 0, 1) : 0]); if (rozohrana && PlayerPrefs.HasKey("hrac_x")) Chodec.Postav(F("hrac_x"), F("hrac_z"), F("hrac_yaw"), F("hrac_y") + .3); else PredGaraz(); PrePristroje(); Ovladanie.Nastav(Rezim.Peso); Obraz.Presun();
        }
        void PredGaraz() { var g = Svet.Stavby.garaz; g.Von(Park.Pred.x, Park.Pred.z, out var x, out var z); Chodec.Postav(x, z, g.ry + 2.05); }
        /// Čistá dolina bez koľají, vozidlá sú znova pred garážou v pôvodnom stave.
        void NovaJazda()
        {
            Svet.Kolaje.Vycisti(); foreach (var s in Park.Stroje) s.Postav(0, 0, 0); foreach (var s in Park.Stroje) { s.Prestavaj(new Zostava(Stroj.Zaklad(s.Id))); PlayerPrefs.DeleteKey("stroj" + s.Id + "_x"); Array.Clear(kresli[s.Id].Spina.Pasy, 0, 8); kresli[s.Id].Spina.Kolesa = kresli[s.Id].Spina.Mokro = 0; } PlayerPrefs.DeleteKey("hrac_x"); PlayerPrefs.DeleteKey("posledne"); Rozostav(); DoHry();
        }
        /// Po odchode z cudzej hry sa vráti vlastná dolina.
        public void Naspat() { foreach (var s in Park.Stroje) s.Prestavaj(Ulozena(s.Id) ?? new Zostava(Stroj.Zaklad(s.Id))); Rozostav(); }
        public void Uloz()
        {
            if (Park == null || Auto == null || !pamataj || !rozohrana || Spolu != null && Spolu.Hostom) return; // v cudzej hre sa vlastná dolina neprepíše
            foreach (var s in Park.Stroje) { string k = "stroj" + s.Id; if (s.Faza == Faza.Prisun) continue; s.Kde(out var x, out _, out var z, out var yaw); PlayerPrefs.SetString(k, Stroj.Text(s.Vodic.Zostava)); F(k + "_x", x); F(k + "_z", z); F(k + "_yaw", yaw); F(k + "_nafta", s.Palivo); PlayerPrefs.SetString(k + "_servis", s.Vodic.Servis.Text()); }
            var p = Sedim != null ? Park.Vystup(Sedim, Miesto == 0 ? -1 : 1, OkoX(Sedim), Chodec) : Chodec.P; F("hrac_x", p.x); F("hrac_y", p.y); F("hrac_z", p.z); F("hrac_yaw", Ja.Yaw); PlayerPrefs.SetString("veci", Park.Tovary.Text(p)); PlayerPrefs.SetInt("peniaze", Park.Tovary.Peniaze); PlayerPrefs.SetInt("posledne", Auto.Id); PlayerPrefs.Save();
        }
        /// Pre skúšky: do vozidla tohto druhu dá daný podvozok, postaví ho a posadí hráča za volant.
        public void NoveAuto(string id, double x, double z, double yaw, string korba = null)
        {
            int i = Array.FindIndex(Stroj.Podvozky, p => Array.IndexOf(p, id) >= 0); var s = Park.Stroje[i]; if (Auto != null && Auto != s) Auto.Vodic.Motor.Zhasni(); if (s.Vodic.Zostava.Podvozok.Id != id || korba != null) { s.Prestavaj(new Zostava(id, korba: korba)); s.Vodic.Palivo = s.Vodic.Zostava.Typ.Nadrz; } Array.Fill(s.Vodic.Servis.H, 1); s.Vodic.Servis.Teplota = 0; s.Kapota = false; s.Postav(x, z, yaw); s.Nabite = false; foreach (var q in Park.Stroje) q.Sedi[0] = q.Sedi[1] = -1; s.Sedi[0] = 0; Sedim = null; PrePristroje(); Sledovacia.Nove(Vodic); Obraz.Presun();
        }
    }
}
