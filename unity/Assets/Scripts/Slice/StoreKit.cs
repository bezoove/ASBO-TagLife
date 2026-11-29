using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ASBO.Slice
{
    /// <summary>
    /// The bought-in furniture and props (Asset Store packs), catalogued by what they are (sofa, armchair, dining chair,
    /// wardrobe, rug, laptop...) in Resources/StoreKit. The room builders ask for a kind of piece at a spot with a footprint;
    /// a piece is picked for the household and dropped in as a lightweight copy (shared meshes and materials, no scripts,
    /// no colliders of its own: the room builder already adds the solid and the spots to sit, rummage or nick).
    /// When the packs aren't in this build (the repo copy), nothing is placed and the builders draw their own pieces.
    /// </summary>
    [CreateAssetMenu(menuName = "ASBO/Store Kit")]
    public class StoreKit : ScriptableObject
    {
        [System.Serializable] public class Entry
        {
            public string cat; public GameObject prefab;
            /// <summary>Turn to make the piece face +z (its front out into the room).</summary>
            public float yaw;
            /// <summary>Which households: 0 any, 1 older (era 0-1), 2 newer (era 2+), 3 posh.</summary>
            public int style;
            [System.NonSerialized] public Bounds b; [System.NonSerialized] public bool measured;
        }
        public List<Entry> entries = new List<Entry>();

        static StoreKit kit; static bool looked;
        public static StoreKit I { get { if (!looked) { looked = true; kit = Resources.Load<StoreKit>("StoreKit"); } return kit; } }
        static readonly Dictionary<string, List<Entry>> byCat = new Dictionary<string, List<Entry>>();
        static List<Entry> Of(string cat)
        {
            if (I == null) return null;
            if (byCat.Count == 0) foreach (var e in I.entries) { if (e.prefab == null) continue; if (!byCat.TryGetValue(e.cat, out var l)) byCat[e.cat] = l = new List<Entry>(); l.Add(e); }
            return byCat.TryGetValue(cat, out var r) && r.Count > 0 ? r : null;
        }
        public static bool Has(string cat) => Of(cat) != null;

        /// <summary>The piece's bounds in its own frame after its yaw (renderers only).</summary>
        static Bounds Measure(Entry e)
        {
            if (e.measured) return e.b;
            var q = Quaternion.Euler(0f, e.yaw, 0f); bool first = true; var b = new Bounds();
            var root = e.prefab.transform;
            foreach (var r in e.prefab.GetComponentsInChildren<Renderer>(true))
            {
                Mesh m = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh; if (m == null) continue;
                var mat = Matrix4x4.Rotate(q) * root.worldToLocalMatrix * r.transform.localToWorldMatrix; var c = m.bounds.center; var x = m.bounds.extents;
                for (int i = 0; i < 8; i++)
                {
                    var p = mat.MultiplyPoint3x4(c + Vector3.Scale(x, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
                }
            }
            e.b = b; e.measured = true; return b;
        }

        /// <summary>
        /// Put a piece of the kind cat in the frame m (the room builder's kit frame: origin on the floor at the piece's centre,
        /// front towards +z), sized to fit inside fit (width x, height y, depth z; a zero means "don't care"), under parent.
        /// era picks older or newer pieces. Returns the placed object, or null if there's no such piece in this build.
        /// </summary>
        public static GameObject Place(Transform parent, string cat, Matrix4x4 m, Vector3 fit, System.Random rng, int era = -1, bool upToSize = false)
        {
            var all = Of(cat); if (all == null || parent == null) return null;
            var pick = new List<Entry>();
            foreach (var e in all) if (e.style == 0 || era < 0 || (e.style == 1 && era <= 1) || (e.style == 2 && era >= 2) || (e.style == 3 && era >= 2)) pick.Add(e);
            if (pick.Count == 0) pick = all;
            var en = pick[rng != null ? rng.Next(pick.Count) : Random.Range(0, pick.Count)];
            var b = Measure(en);
            float s = 1f;
            if (b.size.x > 0.01f && fit.x > 0f) s = Mathf.Min(s, fit.x / b.size.x);
            if (b.size.z > 0.01f && fit.z > 0f) s = Mathf.Min(s, fit.z / b.size.z);
            if (b.size.y > 0.01f && fit.y > 0f) s = Mathf.Min(s, fit.y / b.size.y);
            if (upToSize && fit.x > 0f && fit.z > 0f) s = Mathf.Min(fit.x / b.size.x, fit.z / b.size.z, fit.y > 0f ? fit.y / b.size.y : 99f); // rugs: stretch to the space
            s = Mathf.Clamp(s, 0.3f, 3f);
            // centre it on the spot, standing on the floor
            var off = new Vector3(-b.center.x, -b.min.y, -b.center.z) * s;
            var local = m * Matrix4x4.TRS(off, Quaternion.Euler(0f, en.yaw, 0f), Vector3.one * s);
            var go = Copy(en.prefab, parent);
            go.transform.localPosition = local.GetColumn(3);
            go.transform.localRotation = local.rotation;
            go.transform.localScale = local.lossyScale;
            return go;
        }

        /// <summary>Just the look of a prefab: renderers with shared meshes and materials, no scripts, colliders or physics.</summary>
        static GameObject Copy(GameObject src, Transform parent)
        {
            var root = new GameObject(src.name); root.transform.SetParent(parent, false); root.layer = Bld.DetailLayer;
            var sroot = src.transform;
            foreach (var r in src.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue;
                Mesh mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh; if (mesh == null) continue;
                // keep only the nearest LOD if the prefab has LOD groups
                var lodg = r.GetComponentInParent<LODGroup>(); if (lodg != null) { var lods = lodg.GetLODs(); if (lods.Length > 0 && System.Array.IndexOf(lods[0].renderers, r) < 0) continue; }
                var g = new GameObject(r.name); g.layer = Bld.DetailLayer; g.transform.SetParent(root.transform, false);
                var mat = sroot.worldToLocalMatrix * r.transform.localToWorldMatrix;
                g.transform.localPosition = mat.GetColumn(3); g.transform.localRotation = mat.rotation; g.transform.localScale = mat.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterials = r.sharedMaterials; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = true;
            }
            return root;
        }

        /// <summary>The container for a building's bought-in pieces (the Home culls it with the rest of the inside).</summary>
        public static Transform Holder(Transform root)
        {
            var t = root.Find("StoreFurniture"); if (t != null) return t;
            var g = new GameObject("StoreFurniture"); g.transform.SetParent(root, false); g.layer = Bld.DetailLayer; return g.transform;
        }
    }
}
