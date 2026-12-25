using System;
using System.Collections.Generic;
using System.Linq;
using Dolina.Siet;
using Dolina.Vozidla;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dolina
{
    /// Skúška výkonu: pickup sám jazdí po cestách doliny a hra si meria snímky. Uložená hra sa pri tom nemení. Ťuknutie skúšku skončí a výsledok ostane v menu.
    public partial class Hra
    {
        public const float DlzkaSkusky = 15 * 60; static readonly int[] Trasy = { 0, 3, 2, 8 }; // hlavná cesta, močiar, les a lesná skratka
        readonly List<float> snimky = new(); float skusaT, stojiT, naposledy; int trasa, bodTrasy; bool pamatalo; public bool Skusa { get; private set; } public string Vysledok { get; private set; } = "";
        public void ZacniSkusku()
        {
            if (Skusa || Spolu != null && Spolu.Bezi) return; Uloz(); pamatalo = pamataj; pamataj = false; foreach (var s in Park.Stroje) s.Prestavaj(new Zostava(Stroj.Vozidla[s.Id])); Rozostav(); DoHry(); snimky.Clear(); skusaT = stojiT = naposledy = 0; trasa = 0; Skusa = true; var p = Park.Stroje[Park.Pickup]; p.Sedi[0] = Cislo; PrePristroje(); NaTrasu(4); Vodic.Nastartuj(); Vodic.Vsetky = true; Ovladanie.Meranie("");
        }
        double[] Trasa => Svet.Mapa.cesty[Trasy[trasa]].p;
        void NaTrasu(int i) { var c = Trasa; bodTrasy = i; Presun(c[i * 3], c[i * 3 + 1], Math.Atan2(-(c[i * 3 + 4] - c[i * 3 + 1]), c[i * 3 + 3] - c[i * 3])); stojiT = 0; }
        /// Volant a pedále podľa bodov cesty pred autom.
        Vstup Riadi(float dt)
        {
            var c = Trasa; int n = c.Length / 3; Auto.Kde(out var x, out _, out var z, out var yaw); double Od(int i) => Math.Sqrt((c[i * 3] - x) * (c[i * 3] - x) + (c[i * 3 + 1] - z) * (c[i * 3 + 1] - z)); while (bodTrasy < n - 2 && Od(bodTrasy + 1) < Od(bodTrasy) + .5) bodTrasy++;
            double v = Vodic.Auto.Rychlost; int k = bodTrasy; while (k < n - 1 && Od(k) < 7 + v) k++; if (k >= n - 2) { trasa = (trasa + 1) % Trasy.Length; NaTrasu(4); return default; }
            double a = V.Wrap(Math.Atan2(-(c[k * 3 + 1] - z), c[k * 3] - x) - yaw); stojiT = Math.Abs(v) < .5 ? stojiT + dt : 0; if (stojiT > 6 || Vodic.Prevrateny > 1.5) { NaTrasu(Math.Min(bodTrasy + 3, n - 8)); return default; } Vodic.Palivo = Vodic.Zostava.Nadrz; Vodic.Servis.Teplota = Math.Min(Vodic.Servis.Teplota, .6); if (Vodic.Motor.Stav == StavMotora.Zhasnuty) Vodic.Nastartuj();
            double ciel = Math.Abs(a) > .35 ? 5 : 10; return new Vstup { Volant = V.Clamp(-a * 2.2, -1, 1), Plyn = v < ciel, SilaPlynu = 1, Brzda = v > ciel + 2.5, SilaBrzdy = .5 };
        }
        void Meraj()
        {
            float dt = Time.unscaledDeltaTime; if ((skusaT += dt) > 3) snimky.Add(dt); if (skusaT - naposledy > .5f) { naposledy = skusaT; int m = Mathf.Min(30, snimky.Count); float s = 0; for (int i = snimky.Count - m; i < snimky.Count; i++) s += snimky[i]; Ovladanie.Meranie($"{Cas(skusaT)} / {Cas(DlzkaSkusky)}    {(s > 0 ? m / s : 0):0} fps"); }
            if (skusaT > DlzkaSkusky || skusaT > 1 && Ovladanie.Tuknute()) SkonciSkusku();
        }
        static string Cas(float t) => $"{(int)t / 60}:{(int)t % 60:00}";
        public void SkonciSkusku()
        {
            if (!Skusa) return; Skusa = false; Ovladanie.Meranie(null); Vysledok = Zhrn(snimky, skusaT); Debug.Log("VYKON " + Vysledok.Replace("\n", " | ")); foreach (var s in Park.Stroje) s.Sedi[0] = s.Sedi[1] = -1; pamataj = pamatalo; Naspat(); DoMenu(); Menu.Otvor("vykon");
        }
        static float Priemer(List<float> s, float od, float po) { float t = 0, c = 0; int n = 0; foreach (float d in s) { if (t >= od && t < po) { c += d; n++; } t += d; } return c > 0 ? n / c : 0; }
        static string Zhrn(List<float> s, float cas)
        {
            if (s.Count < 30) return "Skúška bola príliš krátka."; float t = s.Sum(), minuta = Mathf.Min(60, t / 2); var u = s.OrderByDescending(q => q).ToList(); int sto = Math.Max(1, u.Count / 100); float r = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a ? a.renderScale : 1;
            return $"Trvanie {Cas(cas)}, verzia {Application.version}\nPriemer {s.Count / t:0} fps\nZačiatok {Priemer(s, 0, minuta):0}, koniec {Priemer(s, t - minuta, t + 1):0} fps\nNajhoršie 1 % {sto / u.Take(sto).Sum():0} fps\nNajdlhšia snímka {u[0] * 1000:0} ms\nObraz {Screen.width}×{Screen.height} × {r:0.00}\n{SystemInfo.deviceModel}\n{SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}";
        }
    }
}
