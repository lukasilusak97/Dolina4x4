using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace Dolina.Editor
{
    /// Doplní do manifestu Androidu oprávnenia pre hľadanie hier vo Wi-Fi. Android ich udelí sám, hráča sa nepýta.
    public class Manifest : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 1;
        public void OnPostGenerateGradleAndroidProject(string cesta)
        {
            const string A = "http://schemas.android.com/apk/res/android"; string f = Path.Combine(cesta, "src/main/AndroidManifest.xml"); var d = new XmlDocument(); d.Load(f); var ns = new XmlNamespaceManager(d.NameTable); ns.AddNamespace("android", A);
            foreach (var p in new[] { "INTERNET", "ACCESS_NETWORK_STATE", "ACCESS_WIFI_STATE", "CHANGE_WIFI_MULTICAST_STATE" }) { string m = "android.permission." + p; if (d.SelectSingleNode($"/manifest/uses-permission[@android:name='{m}']", ns) != null) continue; var e = d.CreateElement("uses-permission"); e.SetAttribute("name", A, m); d.DocumentElement.AppendChild(e); }
            d.Save(f);
        }
    }
}
