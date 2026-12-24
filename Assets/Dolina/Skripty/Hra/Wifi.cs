using UnityEngine;

namespace Dolina
{
    /// Android bez tohto zámku všesmerové správy vo Wi-Fi zahadzuje, takže by sa hry navzájom nenašli. Drží sa len pri hľadaní a spoločnej hre.
    public class Wifi
    {
        bool drzi;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject zamok;
        public void Drz(bool a)
        {
            if (a == drzi) return; drzi = a; try
            {
                if (zamok == null) { using var hrac = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); using var okno = hrac.GetStatic<AndroidJavaObject>("currentActivity"); using var app = okno.Call<AndroidJavaObject>("getApplicationContext"); using var wifi = app.Call<AndroidJavaObject>("getSystemService", "wifi"); zamok = wifi.Call<AndroidJavaObject>("createMulticastLock", "dolina"); zamok.Call("setReferenceCounted", false); }
                zamok.Call(a ? "acquire" : "release");
            }
            catch (AndroidJavaException e) { Debug.LogWarning("Wi-Fi: " + e.Message); } // hra sa dá nájsť aj otázkou na každú adresu
        }
#else
        public void Drz(bool a) => drzi = a;
#endif
    }
}
