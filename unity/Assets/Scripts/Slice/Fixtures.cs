using System.Collections.Generic;
using UnityEngine;

namespace ASBO.Slice
{
    /// <summary>
    /// The modelled fittings and furniture (toilets, basins, baths, sofas, beds, tellies, appliances, chairs, lamps...): made in
    /// Blender by tools/art/interior/fixforge.py and kept as tiny meshes in Resources/Fixtures. Drawn into a MeshKit like any box,
    /// so a whole house still costs one draw per material; each part is a named slot the caller gives a material for.
    /// </summary>
    public static class Fixtures
    {
        class Fix { public Vector3[] v, n; public List<(string slot, int[] tris)> subs = new List<(string, int[])>(); }
        static readonly Dictionary<string, Fix> cache = new Dictionary<string, Fix>();

        static Fix Get(string name)
        {
            if (cache.TryGetValue(name, out var f)) return f;
            f = null; var ta = Resources.Load<TextAsset>("Fixtures/" + name);
            if (ta != null)
            {
                try
                {
                    var b = ta.bytes; int o = 0;
                    if (b[0] == 'F' && b[1] == 'I' && b[2] == 'X')
                    {
                        o = 4; int nv = (int)System.BitConverter.ToUInt32(b, o); o += 4;
                        f = new Fix { v = new Vector3[nv], n = new Vector3[nv] };
                        for (int i = 0; i < nv; i++) { f.v[i] = new Vector3(System.BitConverter.ToSingle(b, o), System.BitConverter.ToSingle(b, o + 4), System.BitConverter.ToSingle(b, o + 8)); o += 12; }
                        for (int i = 0; i < nv; i++) { f.n[i] = new Vector3(System.BitConverter.ToSingle(b, o), System.BitConverter.ToSingle(b, o + 4), System.BitConverter.ToSingle(b, o + 8)); o += 12; }
                        int ns = (int)System.BitConverter.ToUInt32(b, o); o += 4; bool wide = nv >= 65535;
                        for (int k = 0; k < ns; k++)
                        {
                            int len = b[o]; o++; string slot = System.Text.Encoding.ASCII.GetString(b, o, len); o += len;
                            int ni = (int)System.BitConverter.ToUInt32(b, o); o += 4; var t = new int[ni];
                            for (int i = 0; i < ni; i++) { if (wide) { t[i] = (int)System.BitConverter.ToUInt32(b, o); o += 4; } else { t[i] = System.BitConverter.ToUInt16(b, o); o += 2; } }
                            f.subs.Add((slot, t));
                        }
                    }
                }
                catch (System.Exception e) { Debug.LogWarning("[ASBO] fixture " + name + ": " + e.Message); f = null; }
            }
            cache[name] = f; return f;
        }

        public static bool Has(string name) => Get(name) != null;

        /// <summary>Draw a fixture at (x, y, z) in the kit's current frame (front towards +z), scaled, optionally mirrored left-right.
        /// mat gives each slot's material (null: leave that part out). False if the model isn't in this build.</summary>
        public static bool Draw(MeshKit k, string name, System.Func<string, Material> mat, Vector3 at, Vector3 scale, float yaw = 0f, bool mirror = false)
        {
            var f = Get(name); if (f == null) return false;
            var local = Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), new Vector3(mirror ? -scale.x : scale.x, scale.y, scale.z));
            foreach (var (slot, tris) in f.subs) k.AddTris(mat(slot), f.v, f.n, tris, local);
            return true;
        }
        public static bool Draw(MeshKit k, string name, System.Func<string, Material> mat, float x = 0f, float y = 0f, float z = 0f, float yaw = 0f)
            => Draw(k, name, mat, new Vector3(x, y, z), Vector3.one, yaw);
    }
}
