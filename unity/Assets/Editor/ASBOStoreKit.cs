#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ASBO.EditorTools
{
    /// <summary>
    /// The furniture and props from the Asset Store packs, made ready for the interiors: a survey of what each pack holds,
    /// then a catalogue (Resources/StoreKit) of the chosen pieces by what they are (toilet, sofa, bed...), with their real size,
    /// so the room builders can drop them in where they used to draw their own. Phone settings on the way: textures capped,
    /// meshes readable (merged into each building's mesh, one draw per material), materials on URP Lit.
    /// The packs themselves stay on this machine only (never in the repo).
    /// </summary>
    public static class ASBOStoreKit
    {
        /// <summary>Every prefab under the given folders (';' separated, '_' for spaces): size, triangles, materials, shaders.</summary>
        public static void Survey(string folders)
        {
            var sb = new StringBuilder();
            foreach (var f0 in folders.Split(';'))
            {
                string f = "Assets/" + f0.Replace('_', ' ');
                if (!AssetDatabase.IsValidFolder(f)) f = "Assets/" + f0;
                if (!AssetDatabase.IsValidFolder(f)) { sb.Append("# missing ").Append(f).Append('\n'); continue; }
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { f }).Concat(AssetDatabase.FindAssets("t:Model", new[] { f })))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (go == null) continue;
                    var rs = go.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
                    var b = new Bounds(); bool first = true; int tris = 0; var mats = new HashSet<Material>(); var shaders = new HashSet<string>();
                    foreach (var r in rs)
                    {
                        var mf = r.GetComponent<MeshFilter>(); Mesh m = mf != null ? mf.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
                        if (m == null) continue;
                        tris += m.triangles.Length / 3;
                        var wb = TransformBounds(r.transform, go.transform, m.bounds);
                        if (first) { b = wb; first = false; } else b.Encapsulate(wb);
                        foreach (var mt in r.sharedMaterials) if (mt != null) { mats.Add(mt); shaders.Add(mt.shader != null ? mt.shader.name : "?"); }
                    }
                    sb.Append($"{path}\t{b.size.x:0.00}x{b.size.y:0.00}x{b.size.z:0.00}\tmin({b.min.x:0.00},{b.min.y:0.00},{b.min.z:0.00})\t{tris}t\t{mats.Count}m\t{string.Join(",", shaders)}\n");
                }
            }
            File.WriteAllText("Temp/asbo_storekit_survey2.txt", sb.ToString());
            Debug.Log("[ASBO] storekit survey written: " + sb.ToString().Split('\n').Length + " lines");
        }

        /// <summary>A picture of each prefab listed in Temp/asbo_thumbs.txt (one asset path a line), seen from the front-right
        /// (+x, +z): Temp/thumbs/NNN.png, to choose pieces and see which way they face.</summary>
        public static void Thumbs()
        {
            var list = File.ReadAllLines("Temp/asbo_thumbs.txt").Where(l => l.Trim().Length > 0).ToList();
            Directory.CreateDirectory("Temp/thumbs");
            var camGo = new GameObject("ThumbCam") { hideFlags = HideFlags.HideAndDontSave }; var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.32f, 0.33f, 0.35f); cam.fieldOfView = 30f; cam.cullingMask = 1 << 31;
            var lg = new GameObject("ThumbLight") { hideFlags = HideFlags.HideAndDontSave }; var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.3f; lg.transform.rotation = Quaternion.Euler(40, 30, 0); l.cullingMask = 1 << 31;
            var rt = new RenderTexture(256, 256, 24); cam.targetTexture = rt; var tex = new Texture2D(256, 256, TextureFormat.RGB24, false);
            for (int i = 0; i < list.Count; i++)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(list[i].Trim()); if (pf == null) continue;
                var go = Object.Instantiate(pf); go.hideFlags = HideFlags.HideAndDontSave; go.transform.position = new Vector3(0, -500, 0);
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
                var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) { Object.DestroyImmediate(go); continue; }
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float rad = Mathf.Max(0.15f, b.extents.magnitude);
                cam.transform.position = b.center + new Vector3(0.65f, 0.45f, 1f).normalized * rad * 3.6f; cam.transform.LookAt(b.center);
                cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); tex.Apply(); RenderTexture.active = null;
                File.WriteAllBytes($"Temp/thumbs/{i:000}.png", tex.EncodeToPNG());
                Object.DestroyImmediate(go);
            }
            Object.DestroyImmediate(camGo); Object.DestroyImmediate(lg); rt.Release();
            Debug.Log("[ASBO] storekit thumbs: " + list.Count);
        }

        /// <summary>Phone-ready the listed pack folders (';' separated, '_' for spaces): built-in materials onto URP Lit (keeping
        /// their maps), textures capped at 1024 (512 for small props) on Android, meshes readable for merging into buildings.</summary>
        public static void Prepare(string folders)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit"); int mats = 0, texs = 0, models = 0;
            foreach (var f0 in folders.Split(';'))
            {
                string f = "Assets/" + f0.Replace('_', ' '); if (!AssetDatabase.IsValidFolder(f)) f = "Assets/" + f0; if (!AssetDatabase.IsValidFolder(f)) continue;
                foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { f }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); if (m == null || m.shader == null) continue;
                    string sn = m.shader.name; if (sn.StartsWith("Universal Render Pipeline")) continue;
                    Texture T(params string[] names) { foreach (var nm in names) if (m.HasProperty(nm) && m.GetTexture(nm) != null) return m.GetTexture(nm); return null; }
                    Color C(string nm, Color d) => m.HasProperty(nm) ? m.GetColor(nm) : d;
                    float F(string nm, float d) => m.HasProperty(nm) ? m.GetFloat(nm) : d;
                    var albedo = T("_MainTex", "_BaseMap", "_Albedo", "_Diffuse"); var normal = T("_BumpMap", "_NormalMap", "_Normal"); var metal = T("_MetallicGlossMap", "_MetallicMap");
                    var occ = T("_OcclusionMap"); var emis = T("_EmissionMap"); Color col = C("_Color", Color.white); Color ecol = C("_EmissionColor", Color.black);
                    float smooth = F("_Glossiness", F("_Smoothness", F("_Shininess", 0.4f))); float metallic = F("_Metallic", 0f); float bump = F("_BumpScale", 1f);
                    bool cut = F("_Mode", 0f) == 1f || sn.Contains("Cutout"); bool fade = F("_Mode", 0f) >= 2f || sn.Contains("Transparent");
                    var tiling = m.mainTextureScale; var offset = m.mainTextureOffset;
                    m.shader = lit;
                    if (albedo != null) m.SetTexture("_BaseMap", albedo); m.SetColor("_BaseColor", col); m.mainTextureScale = tiling; m.mainTextureOffset = offset;
                    if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
                    if (metal != null) { m.SetTexture("_MetallicGlossMap", metal); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", Mathf.Clamp01(F("_GlossMapScale", 1f))); }
                    else { m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", Mathf.Clamp01(smooth)); }
                    if (occ != null) { m.SetTexture("_OcclusionMap", occ); m.EnableKeyword("_OCCLUSIONMAP"); }
                    if (emis != null || ecol.maxColorComponent > 0.01f) { if (emis != null) m.SetTexture("_EmissionMap", emis); m.SetColor("_EmissionColor", ecol); m.EnableKeyword("_EMISSION"); }
                    if (cut) { m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cutoff", F("_Cutoff", 0.5f)); }
                    if (fade) { m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent"); m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0); }
                    EditorUtility.SetDirty(m); mats++;
                }
                foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { f }))
                {
                    var tp = AssetDatabase.GUIDToAssetPath(g); var ti = AssetImporter.GetAtPath(tp) as TextureImporter; if (ti == null) continue;
                    var a = ti.GetPlatformTextureSettings("Android"); int want = 1024;
                    if (a.overridden && a.maxTextureSize <= want) continue;
                    a.overridden = true; a.maxTextureSize = want; a.format = TextureImporterFormat.ASTC_6x6; ti.SetPlatformTextureSettings(a);
                    ti.SaveAndReimport(); texs++;
                }
                foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { f }))
                {
                    var mp = AssetDatabase.GUIDToAssetPath(g); var mi = AssetImporter.GetAtPath(mp) as ModelImporter; if (mi == null || mi.isReadable) continue;
                    mi.isReadable = true; mi.SaveAndReimport(); models++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ASBO] storekit prepare: {mats} materials onto URP Lit, {texs} textures capped, {models} models readable");
        }

        // what each chosen piece is (category, asset path, turn to face +z, style: 0 any, 1 older homes, 2 newer, 3 posh)
        static readonly (string cat, string path, float yaw, int style)[] Pieces =
        {
            ("armchair", "Modular Sofa FREE/Prefabs/Armchair.prefab", 0, 2), ("armchair", "Furniture/Prefabs/Fotel3.prefab", 0, 1),
            ("armchair", "NextGen Furniture Pack/Prefabs/chair_2.prefab", 0, 2), ("armchair", "NextGen Furniture Pack/Prefabs/chair_5.prefab", 0, 1),
            ("armchair", "Chair/ch8.fbx", 0, 1), ("armchair", "NextGen Furniture Pack/Prefabs/chair_3.prefab", 0, 3), ("armchair", "NextGen Furniture Pack/Prefabs/chair_1.prefab", 0, 3),
            ("sofa", "NextGen Furniture Pack/Prefabs/sofa_1.prefab", 0, 1), ("sofa", "NextGen Furniture Pack/Prefabs/sofa_2.prefab", 0, 2),
            ("sofa", "Furniture/Prefabs/3Seat.prefab", 180, 1), ("sofa", "Furniture/Prefabs/DoubleSeat.prefab", 0, 1),
            ("sofa", "Diapant95/Couch_vintage/Prefab/couchLP.prefab", 0, 1), ("sofa", "GeniusCrate_Games/Chair_sofa_set(interior)/Prefab/Chair_sofa_set/Sofa_05.prefab", 0, 2),
            ("dining_chair", "Tables and Chairs/Prefabs/Chair1.prefab", 0, 0), ("dining_chair", "Tables and Chairs/Prefabs/Chair3.prefab", 0, 2),
            ("dining_chair", "Diapant95/Antique chair/Prefab/chair1.prefab", 0, 1), ("dining_chair", "Wooden Chairs/Models/Prefabs/Chair_01.prefab", 0, 1),
            ("dining_chair", "NextGen Furniture Pack/Prefabs/chair_4.prefab", 0, 3), ("dining_chair", "GeniusCrate_Games/Chair_sofa_set(interior)/Prefab/Chair_sofa_set/Chair_05.prefab", 0, 2),
            ("dining_table", "Tables and Chairs/Prefabs/Table1.prefab", 0, 0), ("dining_table", "Tables and Chairs/Prefabs/Table3.prefab", 0, 1),
            ("dining_table", "Tables and Chairs/Prefabs/Table4.prefab", 0, 1), ("dining_table", "NextGen Furniture Pack/Prefabs/table_2.prefab", 90, 3),
            ("coffee_table", "Furniture/Prefabs/MetalTable.prefab", 0, 2), ("coffee_table", "NextGen Furniture Pack/Prefabs/table_1.prefab", 0, 1),
            ("desk", "NextGen Furniture Pack/Prefabs/table_4.prefab", 0, 3), ("desk", "Simple Garage/Prefabs/Table.prefab", 0, 2),
            ("sideboard", "NextGen Furniture Pack/Prefabs/commode_1.prefab", 0, 1), ("sideboard", "JustPlay/Furniture used set/Prefabs/Сommode_A.prefab", 0, 1),
            ("sideboard", "JustPlay/Furniture used set/Prefabs/Сommode_B.prefab", 0, 1),
            ("drawers", "NextGen Furniture Pack/Prefabs/commode_2.prefab", 0, 2), ("drawers", "Furniture/Prefabs/closet2.prefab", 0, 1), ("drawers", "Furniture/Prefabs/Closet3.prefab", 0, 1),
            ("display_cabinet", "JustPlay/Furniture used set/Prefabs/Cupboard_A.prefab", 0, 1), ("display_cabinet", "JustPlay/Furniture used set/Prefabs/Cupboard_C.prefab", 0, 1),
            ("wardrobe", "Furniture/Prefabs/BigCloset.prefab", 0, 1), ("wardrobe", "JustPlay/Furniture used set/Prefabs/Cupboard_B.prefab", 0, 1),
            ("bedside", "Three_Drawer_Nightstand/Prefabs/Three_Drawer_Nightstand.prefab", 0, 2), ("bedside", "JustPlay/Furniture used set/Prefabs/Nightstand_A.prefab", 0, 1),
            ("bedside", "JustPlay/Furniture used set/Prefabs/Nightstand_B.prefab", 0, 1),
            ("rug", "Azerilo/Free Rug Pack/Prefab/Rug1.prefab", 0, 0), ("rug", "Azerilo/Free Rug Pack/Prefab/Rug2.prefab", 0, 0), ("rug", "Azerilo/Free Rug Pack/Prefab/Rug3.prefab", 0, 0),
            ("dish_rack", "kitchen props/prefabs/dish-rack-full.prefab", 0, 0),
            ("laptop", "Laptop/laptop.prefab", 0, 0), ("console", "Black_Gaming_console/Prefabs/Consolegaming.prefab", 0, 0), ("console", "White_Gaming_console/Prefabs/White_gaming_console.prefab", 0, 0),
            ("guitar", "Classic Acoustic Guitar/Prefabs/Guitar_01.prefab", 0, 0),
            ("extinguisher", "AK STUDIO ART/Fire Extinguisher/Prefabs/Fire Extinguisher.prefab", 0, 0),
            ("gun_locker", "Police_Props/Prefabs/Gun_Locker.prefab", 90, 0), ("riot_shield", "Police_Props/Prefabs/Police_Shield.prefab", 90, 0), ("donuts", "Police_Props/Prefabs/Donuts_Cap.prefab", 0, 0),
            ("arcade", "danthaigames/DS Arcade Pack 01/Prefabs/ArcadeCabinet_01.prefab", 0, 0), ("arcade", "danthaigames/DS Arcade Pack 01/Prefabs/ArcadeCabinet_02.prefab", 0, 0),
            ("arcade", "danthaigames/DS Arcade Pack 01/Prefabs/ArcadeCabinet_03.prefab", 0, 0),
            ("parking_machine", "Parking mahine/prefabs/parking_machine_prefab.prefab", 0, 0),
            ("workbench", "Simple Garage/Prefabs/Table.prefab", 0, 0), ("drill_press", "Simple Garage/Prefabs/Drilling machine.prefab", 0, 0), ("tool_locker", "Simple Garage/Prefabs/Opened locker.prefab", 0, 0),
            ("garden_chair", "Summer Open-Air Table And Chair v1.1/Prefabs/Summer Open-Air Chair Plastic.prefab", 0, 0),
            ("garden_table", "Summer Open-Air Table And Chair v1.1/Prefabs/Summer Open-Air Table Round Plastic.prefab", 0, 0),
            ("picture", "Pictures/Prefab/Picture(1).prefab", 0, 0), ("picture", "Pictures/Prefab/Picture(2).prefab", 0, 0), ("piano", "Piano/piano.prefab", 0, 0),
            ("door_leaf", "JJ_InteriorDoorPack_V1/Prefabs/jj_door_1_white.prefab", 0, 0), ("door_leaf", "JJ_InteriorDoorPack_V1/Prefabs/jj_door_2_white.prefab", 0, 0),
            ("door_leaf", "JJ_InteriorDoorPack_V1/Prefabs/jj_door_3_white.prefab", 0, 0), ("door_leaf", "JJ_InteriorDoorPack_V1/Prefabs/jj_door_4_white.prefab", 0, 0),
            ("door_leaf", "JJ_InteriorDoorPack_V1/Prefabs/jj_door_1_white_weathered.prefab", 0, 0), ("door_leaf", "JJ_InteriorDoorPack_V1/Prefabs/jj_door_2_white_weathered.prefab", 0, 0),
            ("barrel", "Barrels/Barrel1_LOD.prefab", 0, 0), ("box", "Cardboard Box (Rigged)/Prefabs/Cardboard Box (Opened).prefab", 0, 0), ("bread", "Baked Bread and Pastry/Prefabs/SM_Bread_03.prefab", 0, 0),
        };

        /// <summary>Write Resources/StoreKit.asset from the list above (pieces whose pack isn't here are left out).</summary>
        public static void BuildKit()
        {
            const string path = "Assets/Resources/StoreKit.asset";
            var kit = AssetDatabase.LoadAssetAtPath<ASBO.Slice.StoreKit>(path); bool fresh = kit == null;
            if (fresh) kit = ScriptableObject.CreateInstance<ASBO.Slice.StoreKit>();
            kit.entries.Clear(); int missing = 0;
            foreach (var (cat, p, yaw, style) in Pieces)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/" + p); if (go == null) { missing++; Debug.LogWarning("[ASBO] storekit: missing " + p); continue; }
                kit.entries.Add(new ASBO.Slice.StoreKit.Entry { cat = cat, prefab = go, yaw = yaw, style = style });
            }
            if (fresh) AssetDatabase.CreateAsset(kit, path); else EditorUtility.SetDirty(kit);
            // the pieces' textures at phone size: 512 (they're seen up close indoors, but small; the download stays sane)
            int capped = 0;
            foreach (var dep in AssetDatabase.GetDependencies(kit.entries.Select(e => AssetDatabase.GetAssetPath(e.prefab)).ToArray(), true))
            {
                if (!(AssetImporter.GetAtPath(dep) is TextureImporter ti)) continue;
                var a = ti.GetPlatformTextureSettings("Android"); if (a.overridden && a.maxTextureSize <= 512) continue;
                a.overridden = true; a.maxTextureSize = 512; a.format = TextureImporterFormat.ASTC_6x6; ti.SetPlatformTextureSettings(a); ti.SaveAndReimport(); capped++;
            }
            Debug.Log("[ASBO] storekit: " + capped + " textures set to 512 on Android");
            AssetDatabase.SaveAssets();
            Debug.Log($"[ASBO] storekit: {kit.entries.Count} pieces in {kit.entries.Select(e => e.cat).Distinct().Count()} kinds, {missing} missing");
        }

        static Bounds TransformBounds(Transform t, Transform root, Bounds lb)
        {
            var m = root.worldToLocalMatrix * t.localToWorldMatrix; var c = lb.center; var e = lb.extents; var b = new Bounds(m.MultiplyPoint3x4(c), Vector3.zero);
            for (int i = 0; i < 8; i++) b.Encapsulate(m.MultiplyPoint3x4(c + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return b;
        }
    }
}
#endif
