using System;
using Dolina.Svet;
using UnityEngine;

namespace Dolina.Kreslenie
{
    /// Celý obraz sveta: slnko, terén, voda, les, tráva a stavby. Autá kreslí KresliAuto.
    public class Vykreslenie
    {
        public readonly Zdroje Zdroje; public readonly Transform Koren; public readonly Pohlad Pohlad = new(); readonly Krajina svet; public readonly KresliTeren Teren; public readonly Reflektory Reflektory = new(); public readonly Castice Castice; public readonly Vlnky Vlnky = new(); readonly Priroda priroda; readonly Porast porast; bool prvy = true; float cas;
        static readonly int CAS = Shader.PropertyToID("_Cas"), KAM = Shader.PropertyToID("_Kam");

        public Vykreslenie(Zdroje z, Krajina svet)
        {
            Zdroje = z; this.svet = svet; Koren = new GameObject("Svet").transform; var s = svet.Mapa.slnko; var smer = new Vector3((float)s[0], (float)s[1], (float)s[2]).normalized; Shader.SetGlobalVector("_Slnko", smer);
            var l = new GameObject("Slnko").AddComponent<Light>(); l.transform.SetParent(Koren, false); l.type = LightType.Directional; l.shadows = LightShadows.Hard; l.transform.rotation = Quaternion.LookRotation(-new Vector3(smer.x, smer.y, -smer.z)); RenderSettings.sun = l; RenderSettings.fog = false;
            var sum = new Texture2D(Sum.N, Sum.N, TextureFormat.R8, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear }; sum.SetPixelData(Sum.Data, 0); sum.Apply(true, true); Shader.SetGlobalTexture("_SumT", sum);
            var h = new ushort[Voda.N * Voda.N * 4]; for (int i = 0; i < h.Length; i++) h[i] = Mathf.FloatToHalf(svet.Voda.Mriezka[i]); var voda = new Texture2D(Voda.N, Voda.N, TextureFormat.RGBAHalf, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; voda.SetPixelData(h, 0); voda.Apply(false, true); Shader.SetGlobalTexture("_VodaT", voda);
            Castice = new Castice(z); Teren = new KresliTeren(z, svet); priroda = new Priroda(z, svet, Koren); porast = new Porast(z, svet, Koren); stavby = Okolie.Postav(z, svet, Koren); rampa = stavby.Uzol("rampa"); rampaY = rampa.localPosition.y; dvere = stavby.Uzol("dvere"); dvereP = dvere.localPosition; for (int i = 0; i < 4; i++) pistole[i] = Array.Find(stavby.Siete, s => s.Meno == "pistol" + i).Kresli.gameObject;
        }
        readonly Model stavby; readonly Transform rampa; readonly float rampaY; readonly Transform dvere; readonly Vector3 dvereP; readonly GameObject[] pistole = new GameObject[4];
        /// Dráhy zdvíhacej rampy v garáži: o koľko metrov sú nad podlahou.
        public void Rampa(double vyska) { var p = rampa.localPosition; p.y = rampaY + (float)vyska; if (p != rampa.localPosition) rampa.localPosition = p; }
        /// Dvere obchodu sa odsúvajú za okno. a: 0 zavreté, 1 otvorené
        public void Dvere(float a) { var p = dvereP + dvere.localRotation * new Vector3(1.24f * a, 0, 0); if (p != dvere.localPosition) dvere.localPosition = p; }
        /// Pištoľ na stojane je vidno, len kým ju nikto nedrží.
        public void Pistol(int i, bool visi) { if (pistole[i].activeSelf != visi) pistole[i].SetActive(visi); }
        public void Presun() => prvy = true; // po skoku na iné miesto sa všetko okolo pripraví naraz
        /// Najprv svet, potom autá a nakoniec Dokonci.
        public void Kresli(Camera c, float dt)
        {
            cas += dt; Castice.Zacni(cas); Reflektory.Zacni(); Pohlad.Nastav(c, svet); Shader.SetGlobalFloat(CAS, cas); Shader.SetGlobalVector(KAM, new Vector4((float)Pohlad.X, (float)Pohlad.Y, (float)Pohlad.Z, Pohlad.NadZemou)); Teren.Kresli(Pohlad); priroda.Kresli(Pohlad); porast.Kresli(Pohlad, prvy); prvy = false;
        }
        /// Skúšky krokujú viac snímok, než naozaj vykreslia; vtedy sa jednorazové siete do scény nepridávajú.
        public static bool Naprazdno;
        /// Vlny, častice a svetlá, ktoré pridali autá.
        public void Dokonci(float dt) { Vlnky.Krok(dt); Castice.Kresli(); Reflektory.Nastav(); }
    }
}