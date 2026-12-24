using System;
using Dolina.Vozidla;
using UnityEngine;

namespace Dolina.Kreslenie
{
    /// Blato na aute: osem pásov podľa výšky. Z blata sa lepí pomaly (celé auto je špinavé asi po minúte v hlbokom blate), vo vode sa zmyje.
    public class Spina
    {
        public readonly double[] Pasy = new double[8]; public double Kolesa, Mokro; public bool Zvonka; readonly double k; public Spina(Podvozok d) => k = Math.Max(1, d.K);
        public void Krok(double dt, Auto a)
        {
            if (Zvonka) return; // blato iného hráča príde zo siete
            int nw = a.Pod.Length; double mud = 0, wa = 0, lvl = -99, sp = Math.Abs(a.Rychlost), y0 = a.Ram.P.y; for (int i = 0; i < nw; i++) { var t = a.Pod[i]; if (a.Zataz[i] > 300) mud += t.Blato * (Math.Min(8, Math.Abs(a.Preklz[i])) * .10 + Math.Min(9, sp) * .05 + Math.Min(1, sp) * t.Hlbka * .8) / nw; if (t.Ponor > .05) { wa += t.Ponor / nw; lvl = Math.Max(lvl, t.Hladina - y0); } }
            for (int i = 0; i < 8; i++) { double h = i * .2 * k; Pasy[i] = V.Clamp(Pasy[i] + mud * dt * .05 * Math.Exp(-Math.Max(0, h / k - .35) * 1.7) * (1 - Pasy[i]) - (h < lvl + .05 ? .9 : h < lvl + .15 + sp * .05 ? .25 * Math.Min(1, sp * .3) : 0) * dt, 0, 1); }
            Kolesa = V.Clamp(Kolesa + mud * dt * .16 * (1 - Kolesa) - wa * dt * 1.1 * (.3 + Math.Min(1, sp * .4)), 0, 1); Mokro = V.Clamp(Mokro + (mud * 1.2 + wa * 3) * dt - dt * .03, 0, 1);
        }
        /// Koľko blata je v danej výške nad stredom auta.
        public double Pri(double vyska) { double f = V.Clamp(vyska / (1.4 * k), 0, .999) * 7; int i = (int)f; return Pasy[i] + (Pasy[Math.Min(i + 1, 7)] - Pasy[i]) * (f - i); }
        static readonly int A = Shader.PropertyToID("_BlatoA"), B = Shader.PropertyToID("_BlatoB"), P = Shader.PropertyToID("_BlatoP");
        public void Nastav(Material m, float zem) { m.SetVector(A, new Vector4((float)Pasy[0], (float)Pasy[1], (float)Pasy[2], (float)Pasy[3])); m.SetVector(B, new Vector4((float)Pasy[4], (float)Pasy[5], (float)Pasy[6], (float)Pasy[7])); m.SetVector(P, new Vector4(1.4f * (float)k, (float)Kolesa, (float)Mokro, zem)); }
    }
}