using System;
using System.IO;
using Dolina.Svet;
using Dolina.Vozidla;
using Dolina.Zvuk;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace Dolina.Editor
{
    /// Zahrá krátku jazdu každým vozidlom a uloží zvuk do Build/zvuk/<id>.wav a priebeh otáčok do .csv: pwsh nastroje/unity.ps1 Dolina.Editor.Nahraj.Jazdu
    public static class Nahraj
    {
        public static void Jazdu()
        {
            try
            {
                const int fs = 48000; Directory.CreateDirectory("Build/zvuk"); var svet = Krajina.Nacitaj(); var sw = System.Diagnostics.Stopwatch.StartNew(); var o = new Ozvucenie(fs); Debug.Log($"SKUSKA spoločné zvuky {sw.ElapsedMilliseconds} ms");
                foreach (var typ in Katalog.Vozidla)
                {
                    using var v = new Vodic(new Zostava(typ.Id), svet); v.Postav(-670.8, 654.4, -.6260); sw.Restart(); o.Auto(v); long nac = sw.ElapsedMilliseconds; const int N = 30 * 60, B = fs / 60; var von = new float[N * B]; var blok = new float[B]; double mies = 0; var csv = new StreamWriter("Build/zvuk/" + typ.Id + ".csv"); csv.WriteLine("t,otacky,zataz,rychlost,stupen"); int pred = 0;
                    for (int i = 0; i < N; i++)
                    { // 0,5 s ticho, štart, voľnobeh do 5 s, plyn do 15 s, dobeh do 19 s, brzda do 22 s, voľnobeh, na 26 s zhasne
                        double t = i / 60.0; if (i == 30) v.Motor.Nastartuj(v.Zostava.Motor); if (i == 26 * 60) v.Motor.Zhasni(); v.Krok(1 / 60.0, new Vstup { Plyn = t > 5 && t < 15, Brzda = t > 19 && t < 22 && v.Auto.Rychlost > .5 }); o.Krok(1 / 60.0, 6); Array.Clear(blok, 0, B); sw.Restart(); o.Miesac.Hraj(blok, 1); mies += sw.Elapsed.TotalMilliseconds; blok.CopyTo(von, i * B);
                        csv.WriteLine(FormattableString.Invariant($"{t:0.000},{o.Miesac.Otacky:0.0},{o.Miesac.Zataz:0.000},{v.Auto.Rychlost:0.00},{v.Prevodovka.Stupen}"));
                    }
                    csv.Dispose(); pred = o.Miesac.Prechodov; double Rms(double a, double b) { double s = 0; int n = 0; for (int i = (int)(a * fs); i < b * fs; i++, n++) s += von[i] * von[i]; return 20 * Math.Log10(Math.Sqrt(s / n) + 1e-9); } double skok = 0, max = 0; for (int i = 1; i < von.Length; i++) { skok = Math.Max(skok, Math.Abs(von[i] - von[i - 1])); max = Math.Max(max, Math.Abs(von[i])); }
                    Debug.Log($"SKUSKA {typ.Id} ({v.Zostava.Motor.Id}): načítanie {nac} ms, miešanie {mies / 30:0.0} ms na sekundu, prechodov {pred}; dB ticho {Rms(0, .4):0} štart {Rms(.6, 1.6):0.0} voľnobeh {Rms(3.5, 5):0.0} rozjazd {Rms(5.5, 8):0.0} jazda {Rms(11, 15):0.0} dobeh {Rms(16, 19):0.0} zhasnutý {Rms(29, 30):0}; najviac {max:0.00}, najväčší skok {skok:0.00}");
                    using var w = new BinaryWriter(File.Create("Build/zvuk/" + typ.Id + ".wav")); int d = von.Length * 2; w.Write("RIFF".ToCharArray()); w.Write(36 + d); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(fs); w.Write(fs * 2); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(d); foreach (var x in von) w.Write((short)(x * 32767));
                }
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }
    }
}