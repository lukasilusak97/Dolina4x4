using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Dolina.Kreslenie;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dolina.Editor
{
    /// Číta .dmodel, ktorý vyváža nastroje/blender/vyvoz.py. Formát je opísaný tam.
    [ScriptedImporter(5, "dmodel")]
    public class DmodelImporter : ScriptedImporter
    {
        [Serializable] class Subor { public int vrcholov, indexov; public Uzol[] uzly; public Siet[] siete; }
        [Serializable] class Uzol { public string meno; public int rodic; public float[] p, q; }
        [Serializable] class Siet { public string nazov, typ, obr, meno; public int uzol, drobne, priehladne, v0, nv, i0, ni, v1, nv1, i1, ni1; }
        static readonly VertexAttributeDescriptor[] Popis = { new(VertexAttribute.Position), new(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4), new(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2) };

        public override void OnImportAsset(AssetImportContext ctx)
        {
            var d = File.ReadAllBytes(ctx.assetPath); int n = BitConverter.ToInt32(d, 0), zv = 4 + n; var s = JsonUtility.FromJson<Subor>(Encoding.UTF8.GetString(d, 4, n)); int zi = zv + s.vrcholov * 32; var koren = new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath)); var model = koren.AddComponent<Model>(); var uzly = new Transform[s.uzly.Length]; var siete = new List<Model.Siet>();
            for (int i = 0; i < uzly.Length; i++) { var u = s.uzly[i]; var t = uzly[i] = new GameObject(u.meno).transform; t.SetParent(u.rodic < 0 ? koren.transform : uzly[u.rodic], false); t.localPosition = new Vector3(u.p[0], u.p[1], u.p[2]); t.localRotation = new Quaternion(u.q[0], u.q[1], u.q[2], u.q[3]).normalized; }
            var hotove = new Dictionary<(int, int), Mesh>(); // rovnaké kolesá majú jednu sieť
            foreach (var x in s.siete)
            {
                Mesh Tvar(string nazov, int v0, int nv, int i0, int ni) { if (hotove.TryGetValue((v0, i0), out var q)) return q; q = hotove[(v0, i0)] = new Mesh { name = nazov }; q.SetVertexBufferParams(nv, Popis); q.SetVertexBufferData(d, zv + v0 * 32, 0, nv * 32); var ix = new int[ni]; Buffer.BlockCopy(d, zi + i0 * 4, ix, 0, ni * 4); q.indexFormat = nv > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16; q.SetIndices(ix, MeshTopology.Triangles, 0); q.RecalculateBounds(); q.Optimize(); ctx.AddObjectToAsset(nazov, q); return q; }
                var m = Tvar(x.nazov, x.v0, x.nv, x.i0, x.ni); var lahky = x.ni1 > 0 ? Tvar(x.nazov + ".dalej", x.v1, x.nv1, x.i1, x.ni1) : null;
                var g = new GameObject(x.nazov); g.transform.SetParent(x.uzol < 0 ? koren.transform : uzly[x.uzol], false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; siete.Add(new Model.Siet { Kresli = r, Tvar = m, Lahky = lahky, Typ = x.typ, Obr = x.obr, Meno = x.meno, Drobne = x.drobne != 0, Priehladne = x.priehladne != 0 });
            }
            model.Siete = siete.ToArray(); model.Uzly = uzly; ctx.AddObjectToAsset("koren", koren); ctx.SetMainObject(koren);
        }
    }
}