using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dolina.Zvuk
{
    /// Celá nahrávka v pamäti ako 16-bitové vzorky. Vlákno zvuku nesmie siahať na objekty Unity, preto kópia.
    public class Zaznam
    {
        public short[] D; public double Fs, Posun; // Posun: o koľko sekúnd je zvuk v súbore neskôr než v zvuky.json
        public float V(double p) { int i = (int)p; if (i < 1 || i + 2 >= D.Length) return 0; float f = (float)(p - i), a = D[i - 1], b = D[i], c = D[i + 1], d = D[i + 2]; return (b + .5f * f * (c - a + f * (2 * a - 5 * b + 4 * c - d + f * (3 * (b - c) + d - a)))) / 32768f; } // hladké čítanie medzi vzorkami
    }
    /// Úsek nahrávky v sekundách.
    public class Usek { public Zaznam Z; public double Od, D; }
    /// Súvislý kus motora: T sú začiatky cyklov (2 otáčky), Zataz 1 pod plynom alebo 0 naprázdno, Ot otáčky v cykle.
    public class Kus { public double[] T, Ot; public int[] Zataz; }
    public class MotorZvuk { public Zaznam Z; public Kus[] Kusy; }

    /// Nahrávky z Resources/zvuky. Motor sa načíta, až keď je v aute; ostatné zvuky ostávajú v pamäti stále.
    public class Nahravky
    {
        [Serializable] class Popis { public double znacka; public PMotor[] motory; public PUsek[] spolocne, podvozok; }
        [Serializable] class PMotor { public string id; public PKus[] kusy; public PUsek[] razy; }
        [Serializable] class PKus { public double[] t; public int[] z; }
        [Serializable] class PUsek { public string id; public double od, d; }
        readonly Popis popis = JsonUtility.FromJson<Popis>(Resources.Load<TextAsset>("zvuky/zvuky").text); readonly Dictionary<string, Usek> useky = new(); readonly Dictionary<string, WeakReference<MotorZvuk>> motory = new(); MotorZvuk posledny; // nahrávka motora ostane v pamäti, len kým ho niektoré auto používa
        public bool Pocut { get; private set; } = true; // false: niektorá nahrávka sa v zariadení nerozbalila
        public Nahravky() => Pridaj(Nacitaj("podvozok"), popis.podvozok, "");
        public Usek Podla(string id) => useky.TryGetValue(id, out var u) ? u : null;
        void Pridaj(Zaznam z, PUsek[] p, string koniec) { foreach (var u in p) useky[u.id + koniec] = new Usek { Z = z, Od = u.od + z.Posun, D = u.d }; }
        public MotorZvuk Motor(string id)
        {
            if (motory.TryGetValue(id, out var w) && w.TryGetTarget(out var motor)) return posledny = motor; var m = Array.Find(popis.motory, q => q.id == id) ?? throw new Exception("Motor nemá nahrávku: " + id); var z = Nacitaj(id); var kusy = new Kus[m.kusy.Length];
            for (int i = 0; i < kusy.Length; i++) { var p = m.kusy[i]; var k = kusy[i] = new Kus { T = new double[p.t.Length], Zataz = p.z, Ot = new double[p.z.Length] }; for (int j = 0; j < p.t.Length; j++) k.T[j] = p.t[j] + z.Posun; for (int j = 0; j < p.z.Length; j++) k.Ot[j] = 120 / (p.t[j + 1] - p.t[j]); }
            Pridaj(z, m.razy, "-" + id); motor = new MotorZvuk { Z = z, Kusy = kusy }; motory[id] = new(motor); return posledny = motor;
        }
        Zaznam Nacitaj(string m)
        {
            var c = Resources.Load<AudioClip>("zvuky/" + m); if (c.loadState != AudioDataLoadState.Loaded) c.LoadAudioData(); int n = c.samples, k = c.channels; var d = new short[n]; var kus = new float[65536 * k]; // po kúskoch, aby nahrávka nebola v pamäti raz navyše
            for (int o = 0; o < n; o += 65536) { c.GetData(kus, o); for (int i = 0, h = Math.Min(65536, n - o); i < h; i++) d[o + i] = (short)Mathf.Clamp(kus[i * k] * 32767, -32768, 32767); }
            int naj = 0; for (int i = 0, h = Math.Min(n, (int)(c.frequency * .19)); i < h; i++) if (Math.Abs((int)d[i]) > Math.Abs((int)d[naj])) naj = i; var z = new Zaznam { D = d, Fs = c.frequency, Posun = (double)naj / c.frequency - popis.znacka }; if (d[naj] == 0) { Pocut = false; Debug.LogError("Nahrávka je prázdna: " + m); } Resources.UnloadAsset(c); return z; // značka na začiatku povie, o koľko kódovanie zvuk posunulo
        }
    }
}