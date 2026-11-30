using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ASBO.Slice
{
    /// <summary>How your motor's been done up: paint and finish, tint, wheels, ride height, spoiler, body kit, underglow. Saved.</summary>
    [System.Serializable]
    public class CarLook
    {
        public bool hasPaint; public Color paint = new Color(0.1f, 0.2f, 0.42f);
        public int finish;           // 0 gloss, 1 metallic, 2 matte, 3 pearl
        public int tint;             // 0 none .. 3 limo
        public int wheelCol = -1;    // -1 as it came
        public int wheelSize;        // 0 standard, 1 +1in, 2 +2in
        public int drop;             // 0 standard .. 3 slammed
        public int spoiler;          // 0 none, 1 lip, 2 wing
        public int kit;              // 0 none, 1 skirts and splitter
        public int glow = -1;        // -1 off, else colour index
        public string plate = "";   // a private plate, or empty for the one it came with

        static CarLook cur;
        public static CarLook Current
        {
            get
            {
                if (cur != null) return cur;
                try { var j = PlayerPrefs.GetString("asbo.car", ""); cur = string.IsNullOrEmpty(j) ? new CarLook() : JsonUtility.FromJson<CarLook>(j); } catch { cur = new CarLook(); }
                return cur ??= new CarLook();
            }
        }
        public void Save() { PlayerPrefs.SetString("asbo.car", JsonUtility.ToJson(this)); PlayerPrefs.Save(); }
        public CarLook Copy() => JsonUtility.FromJson<CarLook>(JsonUtility.ToJson(this));

        public static readonly Color[] Paints = Hex("#0b0b0d", "#f2f2ee", "#9aa0a6", "#4a4e54", "#b0121a", "#e8461c", "#f2c21a", "#1f6b2e", "#7fd13b", "#123a8c", "#2aa7e8", "#5a1f8c", "#e83c9a", "#6a3a1e", "#c9a46a", "#0f3d3a");
        public static readonly string[] Finishes = { "Gloss", "Metallic", "Matte", "Pearl" };
        public static readonly string[] Tints = { "None", "Light", "Dark", "Limo" };
        public static readonly Color[] WheelCols = Hex("#c8ccd0", "#1a1a1c", "#d9b04a", "#e8e8ea", "#b0121a", "#2aa7e8");
        public static readonly string[] WheelNames = { "Silver", "Black", "Gold", "White", "Red", "Blue" };
        public static readonly Color[] Glows = Hex("#ff2a9a", "#2a9aff", "#3aff6a", "#a03aff", "#ff3a2a", "#ffffff");
        public static readonly string[] GlowNames = { "Pink", "Blue", "Green", "Purple", "Red", "White" };
        static Color[] Hex(params string[] h) => h.Select(x => { ColorUtility.TryParseHtmlString(x, out var c); return c; }).ToArray();

        /// <summary>What a job costs at the garage.</summary>
        public static int Price(CarLook a, CarLook b)
        {
            int p = 0;
            if (a.hasPaint != b.hasPaint || a.paint != b.paint || a.finish != b.finish) p += 250 + (b.finish == 3 ? 200 : b.finish == 1 ? 80 : 0);
            if (a.tint != b.tint) p += 90; if (a.wheelCol != b.wheelCol) p += 120; if (a.wheelSize != b.wheelSize) p += 300 * b.wheelSize;
            if (a.drop != b.drop) p += 150; if (a.spoiler != b.spoiler) p += 140 + 80 * b.spoiler; if (a.kit != b.kit) p += 400; if (a.glow != b.glow) p += 160; if ((a.plate ?? "") != (b.plate ?? "")) p += 250;
            return p;
        }
    }

    /// <summary>Puts a CarLook on a car's visuals. Keeps its own copies of materials so other cars are untouched.</summary>
    public class CarMods : MonoBehaviour
    {
        Transform vis; Transform[] wheels;
        readonly Dictionary<Material, Material> own = new Dictionary<Material, Material>();
        readonly Dictionary<Transform, Vector3> basePos = new Dictionary<Transform, Vector3>();
        readonly Dictionary<Transform, Vector3> baseScale = new Dictionary<Transform, Vector3>(), wheelPos = new Dictionary<Transform, Vector3>();
        readonly Dictionary<Material, Color> baseCol = new Dictionary<Material, Color>();
        GameObject extras; Material glowM; public CarLook last;
        readonly Dictionary<Material, Texture> basePlate = new Dictionary<Material, Texture>();
        static readonly Dictionary<string, Texture2D> plates = new Dictionary<string, Texture2D>();
        static Texture2D PlateTex(string reg) { if (!plates.TryGetValue(reg, out var t) || t == null) plates[reg] = t = CarBody.PlateAtlasFor(reg); return t; }
        /// <summary>Plate text tidied: capitals, digits and one space, at most 7 characters.</summary>
        public static string CleanPlate(string s)
        {
            var sb = new System.Text.StringBuilder(); bool sp = false;
            foreach (char ch0 in (s ?? "").ToUpperInvariant()) { char ch = ch0; if (ch == ' ') { if (!sp && sb.Length > 0) { sb.Append(' '); sp = true; } continue; } if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) sb.Append(ch); }
            var r = sb.ToString().Trim(); int letters = r.Replace(" ", "").Length; while (letters > 7) { r = r.Substring(0, r.Length - 1).TrimEnd(); letters = r.Replace(" ", "").Length; }
            return r;
        }

        public static void Apply(PlayerCar car, CarLook l)
        {
            if (car == null || car.Vis == null || l == null) return;
            var m = car.GetComponent<CarMods>() ?? car.gameObject.AddComponent<CarMods>();
            m.vis = car.Vis; m.wheels = car.Wheels ?? new Transform[0]; m.last = l.Copy(); m.Do(l);
        }

        bool IsWheel(Transform t) { foreach (var w in wheels) if (w != null && (t == w || t.IsChildOf(w))) return true; return false; }
        bool HoldsWheel(Transform t) { foreach (var w in wheels) if (w != null && w.IsChildOf(t)) return true; return false; }

        Material Own(Material m)
        {
            if (m == null) return null; if (own.ContainsValue(m)) return m;
            if (!own.TryGetValue(m, out var c)) { c = new Material(m) { name = m.name + " (mod)" }; own[m] = c; baseCol[c] = c.HasProperty("_BaseColor") ? c.GetColor("_BaseColor") : Color.white; }
            return c;
        }
        static bool IsPaint(Material m) => m != null && m.name.ToLowerInvariant().Contains("paint");
        static bool IsGlass(Material m) => m != null && m.name.ToLowerInvariant().Contains("glass");
        static bool IsTyre(Material m) { var n = m != null ? m.name.ToLowerInvariant() : ""; return n.Contains("tyre") || n.Contains("tire") || n.Contains("rubber"); }

        void Do(CarLook l)
        {
            Material paintM = null; Renderer body = null; float bodyVol = 0f;
            var rs = new List<MeshRenderer>(vis.GetComponentsInChildren<MeshRenderer>(true));
            foreach (var w in wheels) if (w != null && !w.IsChildOf(vis)) rs.AddRange(w.GetComponentsInChildren<MeshRenderer>(true));
            foreach (var r in rs)
            {
                if (r.name.Contains("Shadow") || r.name == "Underglow" || (extras != null && r.transform.IsChildOf(extras.transform))) continue;
                var mats = r.sharedMaterials; bool changed = false, wheel = IsWheel(r.transform);
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i]; if (src == null) continue;
                    var orig = own.FirstOrDefault(kv => kv.Value == src).Key ?? src;
                    if (!wheel && IsPaint(orig))
                    {
                        var c = Own(orig); mats[i] = c; changed = true; paintM = c;
                        if (l.hasPaint) c.SetColor("_BaseColor", l.paint); else c.SetColor("_BaseColor", baseCol[c]);
                        c.SetFloat("_Metallic", l.finish == 1 ? 0.6f : l.finish == 3 ? 0.35f : l.finish == 2 ? 0f : 0.08f);
                        c.SetFloat("_Smoothness", l.finish == 2 ? 0.18f : l.finish == 3 ? 0.88f : 0.78f);
                        if (l.finish == 3) { c.EnableKeyword("_EMISSION"); c.SetColor("_EmissionColor", (l.hasPaint ? l.paint : baseCol[c]) * 0.06f); } else c.SetColor("_EmissionColor", Color.black);
                        var b = r.bounds.size; float vol = b.x * b.y * b.z; if (vol > bodyVol) { bodyVol = vol; body = r; }
                    }
                    else if (!wheel && orig.name.StartsWith("Plates"))
                    {
                        var c = Own(orig); mats[i] = c; changed = true;
                        if (!basePlate.ContainsKey(c)) basePlate[c] = c.GetTexture("_BaseMap");
                        var tex = string.IsNullOrEmpty(l.plate) ? basePlate[c] : PlateTex(l.plate);
                        c.SetTexture("_BaseMap", tex); c.mainTexture = tex;
                    }
                    else if (!wheel && (IsGlass(orig) || (mats.Length >= 6 && i == 3 && !IsPaint(orig))))
                    {
                        var c = Own(orig); mats[i] = c; changed = true;
                        var b0 = baseCol[c]; float k = new[] { 0f, 0.55f, 0.82f, 0.97f }[Mathf.Clamp(l.tint, 0, 3)];
                        c.SetColor("_BaseColor", Color.Lerp(b0, new Color(0.004f, 0.004f, 0.006f, Mathf.Max(b0.a, 0.97f)), k));
                        if (!baseCol.ContainsKey(orig)) baseCol[orig] = new Color(orig.HasProperty("_Smoothness") ? orig.GetFloat("_Smoothness") : 0.9f, 0, 0);
                        if (c.HasProperty("_Smoothness")) c.SetFloat("_Smoothness", Mathf.Lerp(baseCol[orig].r, 0.5f, k)); if (c.HasProperty("_Metallic")) c.SetFloat("_Metallic", Mathf.Lerp(0f, 0.25f, k));
                    }
                    else if (wheel && !IsTyre(orig))
                    {
                        var c = Own(orig); mats[i] = c; changed = true;
                        if (l.wheelCol < 0) { c.SetColor("_BaseColor", baseCol[c]); }
                        else { c.SetColor("_BaseColor", CarLook.WheelCols[l.wheelCol]); c.SetFloat("_Metallic", l.wheelCol == 1 || l.wheelCol == 3 ? 0.3f : 0.85f); c.SetFloat("_Smoothness", 0.75f); }
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
            // wheels: a touch bigger
            foreach (var w in wheels) if (w != null)
            {
                if (!baseScale.ContainsKey(w)) baseScale[w] = w.localScale;
                float s = 1f + 0.055f * l.wheelSize; w.localScale = Vector3.Scale(baseScale[w], new Vector3(1f + 0.08f * l.wheelSize, s, s));
            }
            // ride height: everything in the body down, the wheels put back where they were (so they tuck up into the arches)
            float d = 0.035f * l.drop;
            foreach (Transform t in vis)
            {
                if (t.name == "Underglow") continue;
                if (!basePos.ContainsKey(t)) basePos[t] = t.localPosition;
                t.localPosition = basePos[t] + Vector3.down * d;
            }
            foreach (var w in wheels) if (w != null && w.IsChildOf(vis))
            {
                if (!wheelPos.ContainsKey(w)) wheelPos[w] = w.localPosition;
                w.localPosition = wheelPos[w] + (w.parent != null ? w.parent.InverseTransformVector(vis.up * d) : Vector3.up * d);
            }
            // spoiler, kit, glow
            if (extras != null) Destroy(extras);
            if (body != null && (l.spoiler > 0 || l.kit > 0)) Extras(body, paintM, l);
            Glow(l);
        }

        void Extras(Renderer body, Material paintM, CarLook l)
        {
            extras = new GameObject("Mods"); extras.transform.SetParent(body.transform, false);
            var b = body.localBounds; Vector3 mn = b.min, mx = b.max; float w = mx.x - mn.x, L = mx.z - mn.z, H = mx.y - mn.y;
            // the height at the back: highest point in the last quarter metre, if we can read the mesh
            float lip = mn.y + H * 0.62f;
            var mf = body.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable)
            {
                float best = float.MinValue; foreach (var v in mf.sharedMesh.vertices) if (v.z < mn.z + 0.3f && v.y > best) best = v.y;
                if (best > mn.y) lip = best;
            }
            var k = new MeshKit(); var black = HomeBuilder.FlatMetal(new Color(0.03f, 0.03f, 0.035f), 0.5f, 0f); var pm = paintM ?? black;
            float zb = mn.z + 0.12f;
            if (l.spoiler == 1) k.Box(pm, new Vector3(-w * 0.42f, lip, zb), new Vector3(w * 0.42f, lip + 0.05f, zb + 0.16f));
            if (l.spoiler == 2)
            {
                float y = lip + 0.24f;
                foreach (float sx in new[] { -w * 0.3f, w * 0.3f }) k.Box(black, new Vector3(sx - 0.025f, lip - 0.01f, zb + 0.06f), new Vector3(sx + 0.025f, y, zb + 0.16f));
                k.Box(pm, new Vector3(-w * 0.47f, y, zb - 0.04f), new Vector3(w * 0.47f, y + 0.035f, zb + 0.24f));
                foreach (float sx in new[] { -1f, 1f }) k.Box(black, new Vector3(sx * w * 0.47f - 0.012f, y - 0.06f, zb - 0.06f), new Vector3(sx * w * 0.47f + 0.012f, y + 0.07f, zb + 0.26f));
            }
            if (l.kit > 0)
            {
                float y0 = mn.y + 0.07f;
                foreach (float sx in new[] { -1f, 1f }) { float x = sx * (w * 0.5f - 0.02f); k.Box(pm, new Vector3(Mathf.Min(x, x + sx * 0.05f), y0, mn.z + L * 0.22f), new Vector3(Mathf.Max(x, x + sx * 0.05f), y0 + 0.11f, mx.z - L * 0.22f)); }
                k.Box(black, new Vector3(-w * 0.45f, mn.y + 0.04f, mx.z - 0.1f), new Vector3(w * 0.45f, mn.y + 0.07f, mx.z + 0.05f));      // splitter
                k.Box(black, new Vector3(-w * 0.43f, mn.y + 0.06f, mn.z - 0.04f), new Vector3(w * 0.43f, mn.y + 0.16f, mn.z + 0.08f));     // rear diffuser
                foreach (float sx in new[] { -0.28f, 0.28f }) k.Box(HomeBuilder.FlatMetal(new Color(0.75f, 0.75f, 0.78f), 0.9f, 1f), new Vector3(sx * w - 0.05f, mn.y + 0.1f, mn.z - 0.08f), new Vector3(sx * w + 0.05f, mn.y + 0.18f, mn.z + 0.05f)); // twin pipes
            }
            k.Build("ModKit", extras.transform, false, UnityEngine.Rendering.ShadowCastingMode.On);
            foreach (var t in extras.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Person.VehicleLayer;
        }

        void Glow(CarLook l)
        {
            var old = vis.Find("Underglow"); if (old != null) Destroy(old.gameObject);
            if (l.glow < 0) return;
            if (glowM == null)
            {
                const int S = 64; var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Underglow" };
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float dx = Mathf.Abs(x - S * 0.5f + 0.5f) / (S * 0.5f), dy = Mathf.Abs(y - S * 0.5f + 0.5f) / (S * 0.5f);
                    float d = Mathf.Max(Mathf.Pow(dx, 3f) + Mathf.Pow(dy, 3f), 0f); tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - d) * 0.85f));
                }
                tex.Apply();
                glowM = CotMats.Transparent(Color.white, tex, 0f); glowM.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One); glowM.EnableKeyword("_EMISSION");
            }
            var c = CarLook.Glows[l.glow]; glowM.SetColor("_BaseColor", c); glowM.SetColor("_EmissionColor", c * 1.6f);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "Underglow"; Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(vis, false); q.transform.localPosition = new Vector3(0f, 0.04f, 0f); q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(2.6f, 5.4f, 1f);
            var mr = q.GetComponent<MeshRenderer>(); mr.sharedMaterial = glowM; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }
    }

    /// <summary>Spray &amp; Slam: drive in, pick your mods, pay, drive out. Hooks: a trigger box in front of the shutter.</summary>
    public class SprayShop : MonoBehaviour
    {
        public static SprayShop Near; public Vector3 bay; public float yaw;
        GUIStyle bt; float check;

        void Update()
        {
            if ((check -= Time.deltaTime) > 0f) return; check = 0.25f;
            var car = PlayerCar.I; bool near = car != null && car.driven && (car.transform.position - bay).sqrMagnitude < 36f && car.Speed < 3f && !GarageEditor.Open;
            Near = near ? this : (Near == this ? null : Near);
        }
        void OnGUI()
        {
            if (Near != this || GarageEditor.Open) return;
            float s = Screen.height / 1080f; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f)); float W = Screen.width / s;
            if (bt == null) { bt = new GUIStyle(GUI.skin.button) { fontSize = 34, fontStyle = FontStyle.Bold }; var t = new Texture2D(1, 1); t.SetPixel(0, 0, new Color(0.9f, 0.2f, 0.6f, 0.92f)); t.Apply(); bt.normal.background = t; bt.normal.textColor = Color.white; bt.hover = bt.normal; }
            if (GUI.Button(new Rect(W * 0.5f - 260f, 150f, 520f, 110f), "SPRAY & SLAM: do the motor up", bt)) Go();
        }
        void LateUpdate() { if (Near == this && ((UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.enterKey.wasPressedThisFrame) || (UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.buttonNorth.wasPressedThisFrame))) Go(); } // Enter (E gets you out of the car)
        void Go()
        {
            var car = PlayerCar.I; if (car == null) return;
            car.transform.SetPositionAndRotation(new Vector3(bay.x, car.transform.position.y, bay.z), Quaternion.Euler(0f, yaw, 0f));
            var rb = car.GetComponent<Rigidbody>(); if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            GarageEditor.Show(car);
        }
    }

    /// <summary>The garage screen: tabs down the side, the car on a slow turn in front of the camera.</summary>
    public class GarageEditor : MonoBehaviour
    {
        public static GarageEditor I; public static bool Open => I != null;
        PlayerCar car; CarLook was, now; int tab; GUIStyle bt, btOn, lab, head, sw, sl, th; Texture2D panel; float spin;
        static readonly string[] Tabs = { "Paint", "Wheels", "Stance", "Body", "Glass", "Neon", "Plates" };
        string plateEdit;

        public static void Show(PlayerCar car)
        {
            if (I != null || car == null) return;
            var g = new GameObject("GarageEditor"); I = g.AddComponent<GarageEditor>(); I.car = car;
            I.was = car.mine ? CarLook.Current.Copy() : car.GetComponent<CarMods>()?.last?.Copy() ?? new CarLook();
            I.now = I.was.Copy(); TouchControls.Show(false); PlayerCtl.TestInput = Vector2.zero;
        }
        void OnDestroy()
        {
            if (I == this) I = null; TouchControls.Show(true); PlayerCtl.TestInput = null;
            var pc = FindFirstObjectByType<PlayerCtl>(); if (pc != null) { pc.showYaw = float.NaN; pc.showPitch = float.NaN; pc.showRadius = -1f; }
        }
        void Update()
        {
            if (car == null) { Destroy(gameObject); return; }
            spin += Time.deltaTime * 14f;
            var pc = FindFirstObjectByType<PlayerCtl>(); if (pc != null) { pc.showYaw = car.transform.eulerAngles.y + 150f + spin; pc.showPitch = 12f; pc.showRadius = 6.2f; }
        }
        void Styles()
        {
            if (bt != null) return;
            Texture2D T(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }
            panel = T(new Color(0.03f, 0.035f, 0.05f, 0.82f)); sw = new GUIStyle(GUI.skin.button) { fontSize = 30, fontStyle = FontStyle.Bold }; sw.normal.background = T(Color.white); sw.hover.background = sw.normal.background; sw.active.background = sw.normal.background; sw.normal.textColor = Color.black; sw.hover.textColor = Color.black;
            sl = new GUIStyle(GUI.skin.horizontalSlider) { fixedHeight = 18f }; sl.normal.background = T(new Color(0.25f, 0.27f, 0.32f, 1f)); th = new GUIStyle(GUI.skin.horizontalSliderThumb) { fixedWidth = 44f, fixedHeight = 44f }; th.normal.background = T(new Color(0.95f, 0.7f, 0.15f, 1f)); th.hover.background = th.normal.background; th.active.background = T(new Color(1f, 0.85f, 0.3f, 1f));
            bt = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = true }; bt.normal.background = T(new Color(0.07f, 0.07f, 0.09f, 0.9f)); bt.normal.textColor = Color.white; bt.hover = bt.normal;
            btOn = new GUIStyle(bt); btOn.normal.background = T(new Color(0.95f, 0.25f, 0.65f, 0.95f)); btOn.hover = btOn.normal;
            lab = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold }; lab.normal.textColor = Color.white; head = new GUIStyle(lab) { fontSize = 40 };
        }
        void Set(System.Action<CarLook> f) { f(now); CarMods.Apply(car, now); }
        static readonly Dictionary<Color, Texture2D> plain = new Dictionary<Color, Texture2D>();
        static Texture2D Plain(Color c) { if (!plain.TryGetValue(c, out var t) || t == null) { t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); plain[c] = t; } return t; }
        void Row(string[] names, int cur, System.Action<int> pick, int per = 2)
        {
            for (int i = 0; i < names.Length; i += per)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(names.Length, i + per); j++) if (GUILayout.Button(names[j], j == cur ? btOn : bt, GUILayout.Height(66))) pick(j);
                GUILayout.EndHorizontal();
            }
        }
        void Swatch(Color[] cols, int cur, System.Action<int> pick)
        {
            for (int i = 0; i < cols.Length; i += 6)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(cols.Length, i + 6); j++) { var o = GUI.backgroundColor; GUI.backgroundColor = cols[j]; if (GUILayout.Button(j == cur ? "✓" : "", sw, GUILayout.Width(104), GUILayout.Height(72))) pick(j); GUI.backgroundColor = o; }
                GUILayout.EndHorizontal();
            }
        }
        void OnGUI()
        {
            Styles(); float s = Screen.height / 1080f; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f)); float W = Screen.width / s;
            float px = W - 720f, pw = 690f;
            GUI.DrawTexture(new Rect(px - 10, 10, pw + 20, 1060), panel);
            GUI.Label(new Rect(px, 20, pw, 50), "Spray & Slam", head);
            for (int i = 0; i < Tabs.Length; i++) if (GUI.Button(new Rect(px + (i % 4) * 172f, 80 + (i / 4) * 74f, 166, 66), Tabs[i], i == tab ? btOn : bt)) tab = i;
            GUILayout.BeginArea(new Rect(px, 240, pw, 660));
            switch (tab)
            {
                case 0:
                    GUILayout.Label("Colour", lab); int pi = now.hasPaint ? System.Array.FindIndex(CarLook.Paints, c => (c - now.paint).maxColorComponent < 0.02f && (now.paint - c).maxColorComponent < 0.02f) : -1;
                    Swatch(CarLook.Paints, pi, j => Set(l => { l.hasPaint = true; l.paint = CarLook.Paints[j]; }));
                    if (GUILayout.Button("Factory colour", !now.hasPaint ? btOn : bt, GUILayout.Height(60))) Set(l => l.hasPaint = false);
                    GUILayout.Label("Finish", lab); Row(CarLook.Finishes, now.finish, j => Set(l => l.finish = j));
                    break;
                case 1:
                    GUILayout.Label("Rims", lab); Row(new[] { "As they came" }.Concat(CarLook.WheelNames).ToArray(), now.wheelCol + 1, j => Set(l => l.wheelCol = j - 1));
                    GUILayout.Label("Size", lab); Row(new[] { "Standard", "+1 inch", "+2 inch" }, now.wheelSize, j => Set(l => l.wheelSize = j), 3);
                    break;
                case 2: GUILayout.Label("Ride height", lab); Row(new[] { "Standard", "Lowered", "Low", "Slammed" }, now.drop, j => Set(l => l.drop = j)); break;
                case 3:
                    GUILayout.Label("Spoiler", lab); Row(new[] { "None", "Boot lip", "Big wing" }, now.spoiler, j => Set(l => l.spoiler = j), 3);
                    GUILayout.Label("Body kit", lab); Row(new[] { "None", "Skirts, splitter, twin pipes" }, now.kit, j => Set(l => l.kit = j));
                    break;
                case 4: GUILayout.Label("Window tint", lab); Row(CarLook.Tints, now.tint, j => Set(l => l.tint = j)); break;
                case 6:
                    GUILayout.Label("Private plate (up to 7 letters and numbers)", lab);
                    plateEdit ??= now.plate ?? "";
                    var pf = new GUIStyle(GUI.skin.textField) { fontSize = 44, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; pf.normal.textColor = Color.black; pf.focused.textColor = Color.black; pf.normal.background = Plain(new Color(0.98f, 0.82f, 0.1f)); pf.focused.background = pf.normal.background;
                    var ne = GUILayout.TextField(plateEdit, 9, pf, GUILayout.Height(90)); if (ne != plateEdit) plateEdit = ne;
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Put it on", btOn, GUILayout.Height(66))) { var cp = CarMods.CleanPlate(plateEdit); plateEdit = cp; Set(l => l.plate = cp); }
                    if (GUILayout.Button("Random", bt, GUILayout.Height(66))) { var rp = CarBody.RandomReg(new System.Random()); plateEdit = rp; Set(l => l.plate = rp); }
                    if (GUILayout.Button("Original", bt, GUILayout.Height(66))) { plateEdit = ""; Set(l => l.plate = ""); }
                    GUILayout.EndHorizontal();
                    GUILayout.Label("Ideas", lab);
                    Row(new[] { "B16 ASB", "N0 TAG", "M4 NDEM", "W3ND B0Y", "R4T 80Y", "C4SH 1" }, -1, j => { var v = CarMods.CleanPlate(new[] { "B16 ASB", "N0 TAG", "M4 NDEM", "W3ND B0Y", "R4T 80Y", "C4SH 1" }[j]); plateEdit = v; Set(l => l.plate = v); }, 3);
                    break;
                case 5: GUILayout.Label("Underglow", lab); Row(new[] { "Off" }.Concat(CarLook.GlowNames).ToArray(), now.glow + 1, j => Set(l => l.glow = j - 1)); break;
            }
            GUILayout.EndArea();
            int price = CarLook.Price(was, now); int cash = Mathf.FloorToInt(Econ.Cash);
            GUI.Label(new Rect(px, 905, pw, 40), price > 0 ? $"That'll be £{price}   (you've got £{cash})" : "Nothing changed yet", lab);
            if (GUI.Button(new Rect(px, 950, 230, 96), "Leave it", bt)) { CarMods.Apply(car, was); Destroy(gameObject); }
            bool can = price == 0 || cash >= price;
            if (GUI.Button(new Rect(px + 250, 950, 440, 96), price == 0 ? "Done" : can ? $"Pay £{price}" : "Can't afford it", can ? btOn : bt) && can)
            {
                if (price > 0) { Econ.Spend(price, "mods"); World.Toast($"Motor done up: £{price}"); }
                if (car.mine) { var c = CarLook.Current; JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(now), c); c.Save(); }
                Destroy(gameObject);
            }
        }
    }
}
