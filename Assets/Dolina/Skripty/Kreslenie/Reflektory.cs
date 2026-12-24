using Unity.Mathematics;
using UnityEngine;

namespace Dolina.Kreslenie
{
    /// Svetlá áut, ktoré osvetľujú okolie. Každú snímku sa zoznam poskladá znova, prvé je vlastné auto; výpočet je v Spolocne.hlsl.
    public class Reflektory
    {
        public enum Druh { Stretavacie, Dialkove, Rampa, Zadne, Majak }
        const int Najviac = 10; readonly Vector4[] p = new Vector4[Najviac], s = new Vector4[Najviac], f = new Vector4[Najviac]; int n;
        static readonly int N = Shader.PropertyToID("_SvetN"), P = Shader.PropertyToID("_SvetP"), S = Shader.PropertyToID("_SvetS"), F = Shader.PropertyToID("_SvetF");
        public void Zacni() => n = 0;
        public void Pridaj(Druh druh, double3 kde, double dosah, double3 smer, Color farba, float sila) { if (n == Najviac) return; p[n] = Prevod.Web(kde, dosah); s[n] = Prevod.Web(smer, (double)druh); f[n++] = new Vector4(farba.r, farba.g, farba.b) * sila; }
        public void Nastav() { Shader.SetGlobalFloat(N, n); Shader.SetGlobalVectorArray(P, p); Shader.SetGlobalVectorArray(S, s); Shader.SetGlobalVectorArray(F, f); }
    }
}
