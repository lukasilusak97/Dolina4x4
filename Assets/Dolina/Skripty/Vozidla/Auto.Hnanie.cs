using System;
using Unity.Mathematics;

namespace Dolina.Vozidla
{
    public partial class Auto
    {
        public const double Rozvodovka = 37.0 / 9, PrevodRedukcie = 2.75; double integ;
        /// Koleso nemá predpísané otáčky: točí ho moment z hriadeľa a brzdí trenie na zemi.
        void Hnanie(Povely c, double dt)
        {
            double wt = tq * tau, je = 6 * tq * k, Tm = (c.Redukcia ? 11000 : 3400) * tq * n / 2, load = 0, sucet = 0; // mierky uhlového tlmenia a zotrvačnosti
            for (int i = 0; i < nw; i++) { var o = Telesa[Nosic(i)]; Otacky[i] = -math.dot(Telesa[hub0 + i].W - o.W, V.Rot(o.Q, new double3(0, 0, 1))); sucet += Otacky[i]; }
            for (int a = 0; a < n; a++)
            {
                int i = a * 2; double m = (Otacky[i] + Otacky[i + 1]) / 2, T = 0; var A = Telesa[1 + a]; bool pr = D.Osi[a].Predna;
                if (!pr || c.Vsetky) { skrut[a] += (OtackyMotora - m) * dt; T = 18000 * tq * skrut[a] + 240 * wt * (OtackyMotora - m); double l = Tm * 1.3; if (Math.Abs(T) > l) { T = V.Clamp(T, -l, l); skrut[a] = T / (18000 * tq); } } else skrut[a] = 0; // skrut hriadeľov
                load += T; double t0 = T / 2, t1 = T / 2;
                if (pr ? c.UzavPred : c.UzavZad) { double d = Otacky[i] - Otacky[i + 1], ll = 7000 * tq, kl = 8000 * tq; uzav[a] += d * dt; double l = kl * uzav[a] + 105 * wt * d; if (Math.Abs(l) > ll) { l = V.Clamp(l, -ll, ll); uzav[a] = l / kl; } t0 -= l; t1 += l; } else uzav[a] = 0; // uzávierka spojí hriadele
                for (int s = 0; s < 2; s++)
                {
                    int q = i + s; double br = 0; // brzda pri státí drží koleso na mieste
                    if (Drzi > 0) { double l = Drzi * 3000 * tq, kb = 16000 * tq; brzd[q] += Otacky[q] * dt; br = kb * brzd[q] + 220 * wt * Otacky[q]; if (Math.Abs(br) > l) { br = V.Clamp(br, -l, l); brzd[q] = V.Clamp(brzd[q], -l / kb, l / kb); } } else brzd[q] = 0;
                    double w = (s == 0 ? t0 : t1) - br - 1.5 * tq * V.Clamp(Otacky[q] * 5, -1, 1); var z = V.Rot(Telesa[Nosic(q)].Q, new double3(0, 0, 1)); Telesa[hub0 + q].Krut(z * -w); A.Krut(z * w);
                }
                var x = V.Rot(A.Q, new double3(1, 0, 0)); A.Krut(x * (T / Rozvodovka)); Ram.Krut(x * (-T / Rozvodovka)); // reakcia kardanu
            }
            double kot = Math.Abs(sucet) / nw * RR, red = c.Redukcia ? PrevodRedukcie : 1;
            if (c.Neutral)
            { // motor je odpojený, auto sa z kopca rozíde; stojí, len kým vodič brzdí (brzda pôsobí priamo na kolesá)
                Drzi = c.Brzda ? (kot < .5 ? Math.Min(1, Drzi + dt * 2.5) : Math.Min(.3, Drzi + dt * 1.5)) : 0; integ = 0; double b = -V.Clamp(OtackyMotora * 4 * wt * n / 2, -60 * tq * n / 2, 60 * tq * n / 2); OtackyMotora += (b - load) / je * dt; Kardan += OtackyMotora * Rozvodovka * dt; return;
            }
            if (Math.Abs(c.Rychlost) < .02 && (Drzi > 0 || kot < (c.Dobieha ? .15 : .5))) { Drzi = Math.Min(1, Drzi + dt * (c.Dobieha ? 6 : 2.5)); integ *= 1 - Math.Min(1, dt * 12); } else Drzi = 0; // pri státí drží brzda, nie motor
            if (c.Dobieha && Drzi == 0)
            { // pustený plyn: auto voľne dobieha, brzdí ho len valivý odpor a motor (v redukcii viac)
                double q = wt * n / 2, l = (c.Redukcia ? 2500 : 250) * tq * n / 2, wm = 32 / k; integ = 0; double b = -V.Clamp(OtackyMotora * (c.Redukcia ? 250 : 12) * q, -l, l) - Math.Sign(OtackyMotora) * Math.Max(0, Math.Abs(OtackyMotora) - wm) * 500 * q; OtackyMotora += (b - load) / je * dt; Zv.Motor += b / Tm * dt; Kardan += OtackyMotora * Rozvodovka * red * dt; return;
            }
            double kp = 5000 * wt * n / 2, chce = c.Rychlost / (RR - sadne / 3), e = chce - OtackyMotora, Th = c.Rychlost < 0 ? Tm : Tm * c.Tah, Td = c.Rychlost < 0 ? Tm * c.Tah : Tm; integ = V.Clamp(integ + e * 9000 * tq * n / 2 * dt, -Td, Th); // regulátor otáčok drží rýchlosť aj z kopca (brzdenie motorom)
            double Te = V.Clamp(kp * e / (1 + kp * dt / je) + integ, -Td, Th); OtackyMotora += (Te - load) / je * dt; Tah = Math.Abs(Te) / Tm; Zv.Motor += Te / Tm * dt; Kardan += OtackyMotora * Rozvodovka * red * dt;
        }
    }
}
