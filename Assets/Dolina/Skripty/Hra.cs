using UnityEngine;

namespace Dolina
{
    public class Hra : MonoBehaviour
    {
        void Start()
        {
            Application.targetFrameRate = 60;
            var c = new GameObject("Kamera").AddComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.35f, .45f, .5f);
        }
    }
}
