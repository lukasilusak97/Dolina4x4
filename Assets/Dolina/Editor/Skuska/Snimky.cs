using System;
using System.IO;
using Dolina.Vozidla;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dolina.Editor
{
    /// Odfotí hru bez okna: pwsh nastroje/unity.ps1 Dolina.Editor.Snimky.Odfot -Grafika. Obrázky sú v Build/snimky.
    public static class Snimky
    {
        const int W = 1600, H = 900;
        static void Uloz(Camera c, string meno)
        {
            var rt = c.targetTexture; c.Render(); RenderTexture.active = rt; var t = new Texture2D(W, H, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply(); File.WriteAllBytes("Build/snimky/" + meno + ".jpg", t.EncodeToJPG(88)); RenderTexture.active = null; UnityEngine.Object.DestroyImmediate(t); Debug.Log("SKUSKA snímka " + meno);
        }
        public static void Odfot()
        {
            try
            {
                Directory.CreateDirectory("Build/snimky"); ShaderUtil.allowAsyncCompilation = false; EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var h = new GameObject("Hra").AddComponent<Hra>(); var cas = System.Diagnostics.Stopwatch.StartNew(); h.Priprav("4x4", skuska: true); Debug.Log($"SKUSKA svet pripravený za {cas.ElapsedMilliseconds} ms");
                var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 }; h.Kamera.targetTexture = rt; h.Zapoj(h.Kamera); string len = null; // -len zaciatok: len snímky, ktorých meno tak začína
                void Foto(string meno, string id, double x, double z, double yaw, double bok = .6, double sklon = .3, int krokov = 60, bool plyn = false, double dialka = 0, string korba = null, string veci = "")
                {
                    if (len != null && !meno.StartsWith(len)) return; h.NoveAuto(id, x, z, yaw); if (korba != null) { h.Vodic.Zostava.NasadKorbu(korba); foreach (var q in veci.Split(',', StringSplitOptions.RemoveEmptyEntries)) if (!h.Vodic.Zostava.Naklad.Pridaj(Naklad.Typ(q))) Debug.Log("SKUSKA nezmestilo sa " + q); h.Naloz(); } if (plyn) h.Vodic.Motor.Stav = StavMotora.Bezi; h.Sledovacia.Bok = bok; h.Sledovacia.Sklon = sklon; if (dialka > 0) h.Sledovacia.Dialka = dialka; var v = new Vstup { Plyn = plyn }; for (int i = 0; i < krokov; i++) { h.Vodic.Krok(1 / 60.0, v); if (plyn) h.Sledovacia.Bok = bok; h.Sledovacia.Krok(1 / 60.0, h.Vodic, h.Svet, h.Kamera.transform); }
                    h.Obraz.Presun(); h.Ovladanie.Ukaz(v, 1); Canvas.ForceUpdateCanvases(); cas.Restart(); h.Krok(1 / 60f, v); Debug.Log($"SKUSKA {meno}: rýchlosť {h.Vodic.Auto.Rychlost:0.0} m/s, štvorcov terénu {h.Obraz.Teren.Stvorcov}, príprava snímky {cas.ElapsedMilliseconds} ms"); Uloz(h.Kamera, meno);
                }
                var ar = Environment.GetCommandLineArgs(); int li = Array.IndexOf(ar, "-len"); if (li > 0) len = ar[li + 1]; const double X = -670.8, Z = 654.4, Y = -.6260;
                Foto("prva", "4x4", X, Z, Y); Foto("start", "4x4", X, Z, Y); Foto("zblizka", "4x4", X, Z, Y, 1.5, .1, dialka: 4); Foto("jazda", "4x4", X, Z, Y, .3, .25, 300, true); Foto("6x6", "6x6", X, Z, Y, .8); Foto("8x8", "8x8", X, Z, Y, -.9); Foto("6x6g", "6x6g", X, Z, Y, 2.4);
                void Cesta(string meno, string nazov, double kde, string id = "4x4", double bok = .5, double sklon = .3, int krokov = 60, bool plyn = false, double dialka = 0) { var c = Array.Find(h.Svet.Mapa.cesty, q => q.nazov == nazov).p; int i = (int)(c.Length / 3 * kde) * 3; Foto(meno, id, c[i], c[i + 1], Math.Atan2(-(c[i + 4] - c[i + 1]), c[i + 3] - c[i]), bok, sklon, krokov, plyn, dialka); }
                Cesta("mociar", "Močiar", .5, krokov: 400, plyn: true); Cesta("mociar2", "Močiar", .35, "6x6", 1.1, .2, 300, true); Cesta("jazero", "Brehom jazera", .5, bok: 1.2, dialka: 12); Cesta("jazero2", "Brehom jazera", .5, bok: -1.4, dialka: 12); Cesta("kamene", "Kamenistá skratka", .5); Cesta("luka", "Lúčna cesta", .5, bok: 0, sklon: .15); Cesta("vyhlad", "K rozhľadni Stred", .85, sklon: .1, bok: 2);
                if (len == null || "blato".StartsWith(len)) foreach (var (id, bok, sek) in new[] { ("4x4", 1.0, 10), ("4x4", 1.0, 30), ("4x4", 2.5, 90), ("6x6", 2.4, 91) })
                { // rozbahní auto v močiari a odfotí ho zblízka
                    Cesta("blato-", "Močiar", .5, id, krokov: 30); var sp = h.Spina; var c = Array.Find(h.Svet.Mapa.cesty, q => q.nazov == "Močiar").p; h.Vodic.Motor.Stav = StavMotora.Bezi; double Tel() { double s = 0; foreach (var q in sp.Pasy) s += q / 8; return s; }
                    for (int i = 0; i < sek * 60; i++) { if (i % 300 == 0) { int k = c.Length / 6 * 3; h.Vodic.Postav(c[k], c[k + 1], Math.Atan2(-(c[k + 4] - c[k + 1]), c[k + 3] - c[k])); } h.Vodic.Krok(1 / 60.0, new Vstup { Plyn = true }); sp.Krok(1 / 60.0, h.Vodic.Auto); }
                    Debug.Log($"SKUSKA blato {id} po {sek} s v močiari: karoséria {Tel():0.00}, pri oknách {sp.Pasy[7]:0.00}, kolesá {sp.Kolesa:0.00}"); h.Sledovacia.Bok = bok; h.Sledovacia.Sklon = .15; h.Sledovacia.Dialka = 4.5; for (int i = 0; i < 60; i++) { h.Vodic.Krok(1 / 60.0, default); h.Sledovacia.Bok = bok; h.Sledovacia.Krok(1 / 60.0, h.Vodic, h.Svet, h.Kamera.transform); } h.Obraz.Presun(); h.Krok(1 / 60f, default); Uloz(h.Kamera, $"blato-{id}-{sek}");
                }
                Foto("naklad1", "6x6", X, Z, Y, 1.5, .35, korba: "plosina", veci: "kontajner,tehly"); Foto("naklad2", "8x8", X, Z, Y, -1.2, .35, korba: "klanice", veci: "gulatina,dosky"); Foto("naklad3", "8x8", X, Z, Y, 1.5, .35, korba: "plosina", veci: "rury,panely"); Foto("naklad4", "8x8", X, Z, Y, 1.5, .4, korba: "valnik", veci: "sudy,cement,diely,tehly"); Foto("naklad5", "6x6", X, Z, Y, 1.2, .35, korba: "klanice", veci: "nosniky"); Foto("naklad6", "4x4", X, Z, Y, 2.3, .35, dialka: 4, korba: "zakladna", veci: "sudy,tehly"); Foto("naklad7", "6x6g", X, Z, Y, 2.3, .35, dialka: 5, korba: "valnik", veci: "diely,dosky"); Foto("naklad8", "6x6", X, Z, Y, 1.5, .3, korba: "bez");
                if (len == null || "panel".StartsWith(len)) { var s0 = h.Svet.Stavby.sklady[1]; h.NoveAuto("6x6", s0.x + 4, s0.z + 4, Y); h.Vodic.Zostava.NasadKorbu("plosina"); h.Vodic.Zostava.Naklad.Pridaj(Naklad.Typ("dosky")); h.Naloz(); for (int i = 0; i < 60; i++) h.Krok(1 / 60f, default); h.Ovladanie.Ukaz(default, 1); h.Ovladanie.Naklad(true); for (int i = 0; i < 90; i++) h.Krok(1 / 60f, default); h.Obraz.Presun(); h.Ovladanie.Ukaz(default, 1); Canvas.ForceUpdateCanvases(); h.Krok(1 / 60f, default); Uloz(h.Kamera, "panel"); h.Ovladanie.Naklad(false); h.Ovladanie.Otvor(true); for (int i = 0; i < 60; i++) h.Krok(1 / 60f, default); h.Ovladanie.Ukaz(default, 1); Canvas.ForceUpdateCanvases(); h.Krok(1 / 60f, default); Uloz(h.Kamera, "panel-korby"); h.Ovladanie.Otvor(false); }
                if (len == null || "menu".StartsWith(len)) foreach (var (st, id) in new[] { ("hlavne", "4x4"), ("hlavne", "4x4"), ("vozidlo", "6x6"), ("nastavenia", "8x8") }) { h.NoveAuto(id, X, Z, Y); h.DoMenu(); h.Menu.Otvor(st); for (int i = 0; i < 60; i++) h.Krok(1 / 60f); h.Obraz.Presun(); Canvas.ForceUpdateCanvases(); h.Krok(1 / 60f); Uloz(h.Kamera, "menu-" + st); h.DoHry(); }
                if (len == null || "lano".StartsWith(len)) { h.NoveAuto("4x4", X, Z, Y); for (int i = 0; i < 24 && h.Vodic.Auto.Lano == null; i++) { h.Sledovacia.Bok = i * Math.PI / 12; h.Zahakuj(); } var l = h.Vodic.Auto.Lano; for (int i = 0; i < 3; i++) h.Krok(1 / 60f, default); h.Svet.Stromy.Okolo(l.Kotva.x, l.Kotva.z, 4, (i, d) => Debug.Log($"SKUSKA pri kotve {h.Svet.Stromy.Druh[i]} výška {h.Svet.Stromy.H[i]} vo vzdialenosti {d:0.00}, y {h.Svet.Stromy.Y[i]:0.0}")); foreach (var (meno, dx, dz) in new[] { ("lano", -7.0, -5.0), ("lano2", 6.0, -3.0) }) { h.Kamera.transform.position = Dolina.Kreslenie.Prevod.P(l.Kotva.x + dx, l.Kotva.y + 1.5, l.Kotva.z + dz); h.Kamera.transform.LookAt(Dolina.Kreslenie.Prevod.P(l.Kotva)); h.Obraz.Presun(); h.Obraz.Kresli(h.Kamera, 0); h.Lano(); Uloz(h.Kamera, meno); } }
                // dianie okolo auta: beží naozajstná snímka hry, aby vznikol dym, vlny a kvapky
                void Zive(string meno, string id, double x, double z, double yaw, double bok, double sklon, double dialka, double sek, Action<Hra> priprav = null, Vstup vstup = default, double y = 0)
                {
                    if (len != null && !meno.StartsWith(len)) return; h.NoveAuto(id, x, z, yaw); h.Vodic.Motor.Stav = StavMotora.Bezi; h.Umely = vstup; h.Sledovacia.Vnutri = false; priprav?.Invoke(h); Kreslenie.Vykreslenie.Naprazdno = true; for (int i = 0; i < sek * 60; i++) { h.Sledovacia.Bok = bok; h.Sledovacia.Sklon = sklon; h.Sledovacia.Dialka = dialka; h.Krok(1 / 60f, vstup); } h.Kamera.Render(); Kreslenie.Vykreslenie.Naprazdno = false;
                    h.Obraz.Presun(); h.Ovladanie.Ukaz(vstup, 1 / 60f); Canvas.ForceUpdateCanvases(); h.Krok(1 / 60f, vstup); Debug.Log($"SKUSKA {meno}: {h.Vodic.Auto.Rychlost * 3.6:0} km/h, vlny {h.Obraz.Vlnky.Vyska:0.00}, ponor {h.Vodic.Auto.Pod[0].Ponor:0.00}, nafta {h.Vodic.Palivo:0.0}"); Uloz(h.Kamera, meno); h.Sledovacia.Vnutri = false; h.Ovladanie.Mapa(false); h.Umely = null;
                }
                const Svetlo Vsetky = Svetlo.Stretavacie | Svetlo.Dialkove | Svetlo.Rampa | Svetlo.Majak; foreach (var id in new[] { "4x4", "6x6g", "6x6", "8x8" }) { double d = id[0] == '4' ? 6 : id == "6x6g" ? 8 : 11; Zive("svetla-" + id, id, X, Z, Y, 2.6, .12, d, .6, q => q.Vodic.Svetla = Vsetky); Zive("kabina-" + id, id, X, Z, Y, 0, 0, d, .5, q => q.Sledovacia.Vnutri = true); Zive("dym-" + id, id, X, Z, Y, id == "6x6g" ? -.9 : id == "4x4" ? -.9 : -.7, .2, d + 1, 1.1, vstup: new Vstup { Plyn = true }); }
                Zive("noc-stret", "4x4", X, Z, Y, .25, .35, 9, .6, q => q.Vodic.Svetla = Svetlo.Stretavacie); Zive("noc-dialk", "4x4", X, Z, Y, .25, .35, 9, .6, q => q.Vodic.Svetla = Svetlo.Stretavacie | Svetlo.Dialkove); Zive("noc-rampa", "6x6", X, Z, Y, .25, .35, 14, .6, q => q.Vodic.Svetla = Svetlo.Rampa); Zive("noc-majak", "8x8", X, Z, Y, .5, .35, 15, .6, q => q.Vodic.Svetla = Svetlo.Majak | Svetlo.Vystrazne);
                Zive("stierace", "6x6", X, Z, Y, 0, 0, 8, 1.45, q => { q.Sledovacia.Vnutri = true; for (int i = 0; i < 8; i++) q.Spina.Pasy[i] = .75; q.Vodic.Stierace = 2; }); Zive("stierace-von", "4x4", X, Z, Y, 2.9, .15, 4.5, 1.45, q => { for (int i = 0; i < 8; i++) q.Spina.Pasy[i] = .75; q.Vodic.Stierace = 2; });
                { var r = Array.Find(h.Svet.Mapa.cesty, q => q.nazov == "Západná cesta").p; int best = 0; double naj = 1e9; for (int i = 0; i < r.Length; i += 3) { double d = Math.Pow(r[i] + 520, 2) + Math.Pow(r[i + 1] + 230, 2); if (d < naj) { naj = d; best = i; } } double tx = r[best + 3] - r[best - 3], tz = r[best + 4] - r[best - 2], l = Math.Sqrt(tx * tx + tz * tz); tx /= l; tz /= l; double by = Math.Atan2(-tz, tx);
                    foreach (var (n, id, bok, sek, po) in new[] { ("voda-1", "4x4", .7, 4.0, 13.0), ("voda-2", "6x6", 2.5, 4.5, 13.0), ("voda-3", "4x4", -2.4, 4.6, 16.0) }) Zive(n, id, r[best] - tx * po, r[best + 1] - tz * po, by, bok, .3, id == "4x4" ? 7 : 11, sek, q => q.Vodic.Vsetky = true, new Vstup { Plyn = true }); }
                { var b = h.Svet.Stavby.benzinka; var p = h.Svet.Stavby.pumpy[0]; double s = Math.Sin(b.ry), c = Math.Cos(b.ry); Zive("pumpa", "6x6", p.x - s * 2.95, p.z - c * 2.95, b.ry, 1.0, .22, 15, 1, q => q.Vodic.Palivo = 20); Zive("pumpa-2", "4x4", p.x - s * 9 - c * 14, p.z - c * 9 + s * 14, b.ry, -.45, .12, 7, .5); Zive("mapa", "4x4", p.x, p.z + 60, .7, 0, .3, 8, .3, q => q.Ovladanie.Mapa(true)); }
                var sk = h.Svet.Stavby.sklady[0]; Foto("garaz", "4x4", sk.x + 9, sk.z, Y, 3.4, .3, dialka: 12);
                Foto("zhora", "4x4", X, Z, Y, .6, 1.1, dialka: 26); var m = h.Svet.Mapa; foreach (var c in m.cesty) Debug.Log($"SKUSKA cesta {c.nazov} {c.druh} {c.p.Length / 3}");
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }
    }
}