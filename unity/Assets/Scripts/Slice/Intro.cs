using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ASBO.Slice
{
    /// <summary>
    /// Release day, the old game's opening rebuilt: HMP Marshfield in the rain, the property desk with Officer Platt (the freezer bag,
    /// the receipt, the tag going on, the curfew talk), getting changed into your own clothes (the look editor), out through the gate,
    /// the 42 bus, the ride back through the real town (Wend General, Kestrel Swings, Kestrel Fields, the river), off at the parade
    /// by the Golden Dragon, the fourteen stairs up to Mum's, then which lot you're running with. Once; Skip any time; tap to hurry a line.
    /// The prison and the stairs are sets built out past the edge of the map; the ride and the parade are the town itself.
    /// </summary>
    public class Intro : MonoBehaviour
    {
        public static Intro I; public static bool Running => I != null;
        const string Key = "asbo.intro.v2"; // v2: the rebuilt intro plays once more for anyone who saw the first
        static readonly Vector3 O = new Vector3(0f, 0f, -1400f);           // the sets, far out of sight of the town
        static readonly Vector3 Room = O + new Vector3(60f, 0f, 0f), Stair = O + new Vector3(120f, 0f, 0f);
        static readonly Vector3 Chippy = new Vector3(-80.5f, 0f, -22.4f);   // the Golden Dragon (north parade), front at z -22.4

        public static void MaybeBegin()
        {
            if (PlayerPrefs.GetInt(Key, 0) == 1) return;
            if (Application.isEditor && PlayerPrefs.GetInt("asbo.intro.editor", 0) == 0) return;
            Begin();
        }
        public static void Begin() { if (I == null) I = new GameObject("Intro").AddComponent<Intro>(); }
        public static void Reset() { PlayerPrefs.DeleteKey(Key); }
        public static void SkipNow() { if (I != null) I.Finish(-2); }

        PlayerCtl pc; Camera cam, main; Transform set, gate, bus, busFrame, pen, tag; Material ledM; ParticleSystem rain;
        string who, line, title, sub; float lineT, lineLen, titleT, fade = 1f, fadeTo = 0f; bool bars = true, choosing, hurry;
        GUIStyle sayS, whoS, titleS, subS, btS; Texture2D black; readonly GUIStyle[] crewBt = new GUIStyle[3];
        bool fogWas; Color fogColWas; float fogDenWas; FogMode fogModeWas;
        /// <summary>For the tests: which part it's on.</summary>
        public string Part = "";

        // ------------------------------------------------------------------ set up and tear down
        void Start()
        {
            pc = FindFirstObjectByType<PlayerCtl>(); main = Camera.main;
            if (pc == null || main == null) { Destroy(gameObject); return; }
            black = new Texture2D(1, 1); black.SetPixel(0, 0, Color.black); black.Apply();
            World.HideHud = true; TouchControls.Show(false); PlayerCtl.TestInput = Vector2.zero;
            var cg = new GameObject("IntroCam"); cg.transform.SetParent(transform, false); cam = cg.AddComponent<Camera>();
            cam.fieldOfView = 46f; cam.nearClipPlane = 0.03f; cam.farClipPlane = 450f; cam.depth = main.depth + 1;
            var src = main.GetComponent<UniversalAdditionalCameraData>(); var dst = cam.GetUniversalAdditionalCameraData();
            if (src != null) { dst.renderPostProcessing = src.renderPostProcessing; dst.antialiasing = src.antialiasing; dst.renderShadows = src.renderShadows; }
            fogWas = RenderSettings.fog; fogColWas = RenderSettings.fogColor; fogDenWas = RenderSettings.fogDensity; fogModeWas = RenderSettings.fogMode;
            Build();
            StartCoroutine(Run());
        }
        void OnDestroy()
        {
            if (I == this) I = null;
            World.HideHud = false; if (!LookEditor.Open) { PlayerCtl.TestInput = null; TouchControls.Show(true); }
            if (main != null) main.enabled = true;
            RenderSettings.fog = fogWas; RenderSettings.fogColor = fogColWas; RenderSettings.fogDensity = fogDenWas; RenderSettings.fogMode = fogModeWas;
            if (set != null) Destroy(set.gameObject);
            if (tag != null) Destroy(tag.gameObject);
            if (pc != null) { pc.showYaw = float.NaN; pc.showPitch = float.NaN; pc.showRadius = -1f; }
        }
        void Cine(bool on) { cam.enabled = on; main.enabled = !on; bars = on; }
        Light fill;
        void Fog(bool on)
        {
            if (fill == null) { var fg = new GameObject("IntroFill"); fg.transform.SetParent(transform, false); fg.transform.rotation = Quaternion.Euler(38f, 160f, 0f); fill = fg.AddComponent<Light>(); fill.type = LightType.Directional; fill.color = new Color(0.62f, 0.68f, 0.78f); fill.intensity = 0.55f; fill.shadows = LightShadows.None; }
            fill.enabled = on;
            if (on) { RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.022f; RenderSettings.fogColor = new Color(0.36f, 0.4f, 0.45f); }
            else { RenderSettings.fog = fogWas; RenderSettings.fogDensity = fogDenWas; RenderSettings.fogColor = fogColWas; RenderSettings.fogMode = fogModeWas; }
        }

        // ------------------------------------------------------------------ the running order
        IEnumerator Run()
        {
            // HMP Marshfield, in the rain
            Part = "gate"; Cine(true); Fog(true); Rain(true); fade = 1f; fadeTo = 0f;
            pc.Teleport(Room + new Vector3(0f, 0.05f, -0.6f), 0f, 8f); // you're inside, at the desk
            title = "HMP MARSHFIELD"; sub = "Secure Unit"; titleT = 0f;
            yield return Shot(O + V(-14f, 1.5f, -24f), O + V(-5f, 2.2f, -9f), O + V(0f, 3.2f, 10f), O + V(0f, 3.6f, 10f), 46f, 42f,
                (null, "Eighteen months. You'd think they'd do a cake."));
            title = null;
            // the property desk
            yield return Cut();
            Part = "desk"; Fog(false); Rain(false);
            yield return Shot(Room + V(2.3f, 1.85f, -2.15f), Room + V(1.9f, 1.8f, -1.9f), Room + V(0f, 1.3f, 0.9f), Room + V(0f, 1.35f, 0.9f), 48f, 46f,
                ("Officer Platt", "Property. Check it. Sign for it."));
            Part = "bag";
            yield return Shot(Room + V(0.35f, 1.42f, -0.45f), Room + V(0.25f, 1.36f, -0.3f), Room + V(0f, 1.02f, 0.42f), Room + V(-0.05f, 1.02f, 0.42f), 40f, 36f,
                (null, "Eighteen months, and it all fits in a freezer bag."), (null, "One phone. Cracked. Four per cent."), (null, "Fifteen quid. Keys to Mum's. A lighter that isn't mine."));
            Part = "sign"; penOn = true;
            yield return Shot(Room + V(-0.2f, 1.55f, -0.05f), Room + V(-0.3f, 1.5f, 0.0f), Room + V(-0.55f, 1.01f, 0.38f), Room + V(-0.5f, 1.01f, 0.38f), 42f, 40f,
                (null, "There. And there. And there."), ("Officer Platt", "And there. Full name."));
            penOn = false;
            Part = "tag"; TagOn();
            yield return Shot(Room + V(0.55f, 0.32f, -1.35f), Room + V(0.45f, 0.3f, -1.2f), Room + V(0.05f, 0.14f, -0.6f), Room + V(0.05f, 0.14f, -0.6f), 38f, 34f,
                (null, "Click. It blinks green, very pleased with itself."));
            Part = "curfew";
            yield return Shot(Room + V(-0.35f, 1.62f, -0.15f), Room + V(-0.3f, 1.62f, -0.05f), Room + V(0f, 1.62f, 1.45f), Room + V(0f, 1.62f, 1.45f), 40f, 38f,
                ("Officer Platt", "Curfew's seven at night till seven in the morning."), ("Officer Platt", "You stay inside the zone. The tag knows where you are."),
                ("Officer Platt", "Leave the zone, it tells us. We tell the police."), ("Officer Platt", "It'll beep if you wander. Don't wander."), ("Officer Platt", "Any questions?"));
            // getting changed: your own clothes back (the look editor, the normal camera)
            Part = "change"; Cine(false); bars = false;
            bool changed = false; LookEditor.Show("Your own clothes back", () => changed = true);
            while (!changed) yield return null;
            PlayerCtl.TestInput = Vector2.zero; TouchControls.Show(false);
            // out through the gate
            yield return Cut();
            Part = "out"; Cine(true); Fog(true); Rain(true);
            pc.Teleport(O + V(0f, 0.05f, 15f), 180f, 8f);
            StartCoroutine(OpenGate());
            PlayerCtl.TestInput = new Vector2(0f, 0.75f);
            yield return Shot(O + V(3.5f, 1.3f, 2.5f), O + V(3.2f, 1.35f, 1.5f), O + V(0f, 1.5f, 12f), O + V(0f, 1.3f, 6f), 44f, 40f,
                (null, "Nobody says goodbye. Nobody ever does."));
            PlayerCtl.TestInput = Vector2.zero;
            // the bus stop: the 42 turns up
            Part = "bus"; pc.Teleport(O + V(-14f, 0.15f, -2.4f), 180f, 8f);
            StartCoroutine(BusIn());
            yield return Shot(O + V(-23f, 1.4f, -16.5f), O + V(-22f, 1.5f, -16f), O + V(-14f, 1.4f, -6f), O + V(-15f, 1.6f, -6f), 44f, 42f,
                (null, "Some things you can rely on."), (null, ""));
            // the ride back: out of the window, through the town itself
            yield return Cut();
            Part = "ride"; Fog(false); Rain(false);
            pc.Teleport(new Vector3(-62f, 0.2f, -25.6f), -90f, 8f); // you'll get off at the parade
            BusFrame(true);
            yield return Ride(new Vector3(-85f, 2.7f, 118.5f), new Vector3(-28f, 2.7f, 118.5f), Vector3.forward, (null, "Wend General. Born there. Stitched up there. Twice."));
            yield return Ride(new Vector3(-155.5f, 2.7f, 74f), new Vector3(-155.5f, 2.7f, 104f), Vector3.left, (null, "Kestrel Swings. Same swings. Different kids. Same faces."));
            yield return Ride(new Vector3(-155.5f, 2.7f, 26f), new Vector3(-155.5f, 2.7f, 58f), Vector3.left, (null, "Kestrel Fields. Half my mates. All my problems."));
            yield return Ride(new Vector3(-157f, 2.7f, 186f), new Vector3(-157f, 2.7f, 204f), new Vector3(0.55f, 0f, 1f).normalized, (null, "The river. Still brown. Still got a trolley in it."));
            yield return Ride(new Vector3(-20f, 2.7f, -27.5f), new Vector3(-58f, 2.7f, -27.5f), Vector3.forward, (null, "Nothing's changed. Except me. Allegedly."));
            BusFrame(false);
            // off at the parade, the Golden Dragon
            Part = "parade";
            title = "ABBOTS WEND"; sub = "Day one, on tag"; titleT = 0f;
            PlayerCtl.TestInput = new Vector2(0f, 0.55f);
            yield return Shot(new Vector3(-73.5f, 1.75f, -28.2f), new Vector3(-74.5f, 1.7f, -28f), Chippy + V(0f, 2.4f, 0f), Chippy + V(-1f, 2.2f, 0f), 46f, 44f,
                (null, "Home. Or the bit of it I'm allowed."), (null, "The Golden Dragon. Salt, chilli and old chip fat."), (null, "Smells exactly like being eleven."));
            PlayerCtl.TestInput = Vector2.zero; title = null;
            yield return Shot(Chippy + V(4.5f, 1.6f, -4.5f), Chippy + V(4f, 1.6f, -4.2f), Chippy + V(-3.5f, 2.8f, 0f), Chippy + V(-3.5f, 3.2f, 0f), 46f, 44f,
                (null, "Mum'll have the kettle on. Or the locks changed."));
            // up the stairs to Mum's
            yield return Cut();
            Part = "stairs";
            yield return Climb();
            // who you're running with
            yield return Cut(true);
            Part = "crews"; choosing = true; bars = false;
            while (choosing) yield return null;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>One shot: the camera moves from a to b looking from la to lb (fov f0 to f1) while the lines are said, one after another.</summary>
        IEnumerator Shot(Vector3 a, Vector3 b, Vector3 la, Vector3 lb, float f0, float f1, params (string who, string text)[] lines)
        {
            float total = Sum(lines, lines.Length), t = 0f;
            for (int i = 0; i < lines.Length; i++)
            {
                who = lines[i].who; line = lines[i].text; lineT = 0f; lineLen = Len(line); hurry = false;
                while (lineT < lineLen && !hurry)
                {
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.1f, total)));
                    cam.transform.position = Vector3.Lerp(a, b, k); cam.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(la, lb, k) - cam.transform.position); cam.fieldOfView = Mathf.Lerp(f0, f1, k);
                    lineT += Time.deltaTime; t += Time.deltaTime; titleT += Time.deltaTime; yield return null;
                }
                t = Mathf.Max(t, Sum(lines, i + 1));
            }
            who = null; line = null;
        }
        static float Len(string s) => string.IsNullOrEmpty(s) ? 1.2f : 1.4f + s.Length * 0.055f;
        static float Sum((string who, string text)[] l, int n) { float s = 0f; for (int i = 0; i < n; i++) s += Len(l[i].text); return s; }

        /// <summary>A dip to black between scenes (or to dim, for a menu).</summary>
        IEnumerator Cut(bool stayDim = false)
        {
            fadeTo = 1f; while (fade < 0.99f) yield return null;
            yield return null; fadeTo = stayDim ? 0.6f : 0f;
        }

        /// <summary>Out of the bus window: the camera drifts from a to b looking out to one side, with a little bus jiggle.</summary>
        IEnumerator Ride(Vector3 a, Vector3 b, Vector3 look, params (string who, string text)[] lines)
        {
            yield return Cut();
            float total = Sum(lines, lines.Length) + 0.6f, t = 0f; var q = Quaternion.LookRotation(look);
            for (int i = 0; i < lines.Length; i++)
            {
                who = lines[i].who; line = lines[i].text; lineT = 0f; lineLen = Len(line) + (i == lines.Length - 1 ? 0.6f : 0f); hurry = false;
                while (lineT < lineLen && !hurry)
                {
                    float k = Mathf.Clamp01(t / total);
                    cam.transform.position = Vector3.Lerp(a, b, k) + Vector3.up * (Mathf.Sin(t * 7.3f) * 0.012f + Mathf.Sin(t * 2.1f) * 0.02f);
                    cam.transform.rotation = q * Quaternion.Euler(Mathf.Sin(t * 1.7f) * 0.6f, 0f, Mathf.Sin(t * 2.6f) * 0.5f); cam.fieldOfView = 52f;
                    lineT += Time.deltaTime; t += Time.deltaTime; yield return null;
                }
            }
            who = null; line = null;
        }

        /// <summary>The fourteen stairs, climbed (the camera's your eyes).</summary>
        IEnumerator Climb()
        {
            float t = 0f, dur = 9.5f; string[] said = { "Fourteen stairs. Used to count them coming in late.", "", "Still fourteen." }; int si = -1;
            while (t < dur)
            {
                float k = Mathf.Clamp01(t / dur), step = Mathf.Min(14f, k * 15f), bob = Mathf.Abs(Mathf.Sin(step * Mathf.PI)) * 0.04f;
                cam.transform.position = Stair + V(0f, 1.62f + step * 0.19f + bob, -1.0f + step * 0.25f);
                cam.transform.rotation = Quaternion.Euler(Mathf.Lerp(-18f, -4f, k), 0f, Mathf.Sin(step * Mathf.PI) * 0.6f); cam.fieldOfView = 58f;
                int want = k < 0.72f ? 0 : k < 0.8f ? 1 : 2;
                if (want != si) { si = want; who = null; line = said[si]; lineT = 0f; }
                lineT += Time.deltaTime; t += hurry ? dur : Time.deltaTime; hurry = false; yield return null;
            }
            line = null;
        }

        // ------------------------------------------------------------------ the sets
        Material atlas, steel, concrete, wet, glassM, glowM, wallM, floorM, panelM, red, cream, blackM, wood, plasticClear;
        static Rect Cell(int i) => new Rect((i % 2) * 0.5f, 1f - (i / 2 + 1) / 6f, 0.5f, 1f / 6f);
        static readonly Rect Receipt = new Rect(0f, 0f, 1f, 1f / 6f);
        static Material M2(Color c, float s, float m = 0f) => HomeBuilder.FlatMetal(c, s, m);

        void Build()
        {
            set = new GameObject("IntroSets").transform;
            var tex = Resources.Load<Texture2D>("Intro/intro_signs");
            atlas = Gfx.Mat(Color.white, tex, 0.25f); steel = M2(new Color(0.42f, 0.44f, 0.46f), 0.55f, 0.7f); concrete = M2(new Color(0.56f, 0.56f, 0.54f), 0.15f);
            wet = M2(new Color(0.12f, 0.12f, 0.13f), 0.82f); glassM = M2(new Color(0.08f, 0.1f, 0.12f), 0.95f, 0.2f); glowM = Gfx.Emissive(new Color(1f, 0.92f, 0.75f), 2.2f);
            wallM = M2(new Color(0.82f, 0.78f, 0.66f), 0.25f); floorM = M2(new Color(0.36f, 0.4f, 0.37f), 0.45f); panelM = M2(new Color(0.85f, 0.85f, 0.83f), 0.3f);
            red = M2(new Color(0.62f, 0.07f, 0.08f), 0.5f); cream = M2(new Color(0.9f, 0.86f, 0.74f), 0.4f); blackM = M2(new Color(0.03f, 0.03f, 0.035f), 0.4f); wood = M2(new Color(0.42f, 0.3f, 0.2f), 0.35f);
            plasticClear = CotMats.Transparent(new Color(0.85f, 0.9f, 0.95f, 0.12f), null, 0.9f);
            Prison(); PropertyRoom(); Stairs(); Officer();
        }

        void Sign(MeshKit k, int cell, Vector3 c, Vector3 n, float w, float h) => SignUV(k, Cell(cell), c, n, w, h);
        void SignUV(MeshKit k, Rect uv, Vector3 c, Vector3 n, float w, float h)
        {
            n = n.normalized; c += n * 0.012f;
            Vector3 r = Vector3.Cross(Vector3.up, n).normalized * w * 0.5f, u = Vector3.up * h * 0.5f;
            if (Mathf.Abs(n.y) > 0.9f) { r = Vector3.right * w * 0.5f; u = Vector3.forward * h * 0.5f; }
            k.QuadUV(atlas, c - r - u, c + r - u, c + r + u, c - r + u, n, new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMin, uv.yMax), new Vector2(uv.xMax, uv.yMax));
        }

        void Prison()
        {
            var root = new GameObject("Marshfield").transform; root.SetParent(set, false); root.position = O;
            var k = new MeshKit(); var dk = new MeshKit();
            k.Box(wet, V(-60f, -0.2f, -40f), V(60f, 0f, 40f));                                          // wet tarmac
            for (int i = 0; i < 9; i++) { float px = -20f + i * 5.3f, pz = -2f + (i * 7 % 11); dk.Box(glassM, V(px, 0.005f, pz), V(px + 1.2f + (i % 3) * 0.6f, 0.012f, pz + 0.8f)); } // puddles
            // the road outside, its lines, the kerb
            dk.Box(M2(new Color(0.18f, 0.18f, 0.19f), 0.7f), V(-60f, 0.001f, -14f), V(60f, 0.01f, -4f));
            for (int i = 0; i < 24; i++) dk.Box(panelM, V(-58f + i * 5f, 0.011f, -9.08f), V(-56f + i * 5f, 0.014f, -8.92f));
            k.Box(concrete, V(-60f, 0f, -4f), V(60f, 0.13f, -3.6f));
            // the wall: 5.5 m of concrete panels with the wire on top, the gate in it
            foreach (var (x0, x1) in new[] { (-40f, -4.2f), (4.2f, 40f) })
            {
                k.Box(concrete, V(x0, 0f, 10f), V(x1, 5.5f, 10.6f));
                for (float x = x0; x < x1 - 0.1f; x += 3f) dk.Box(M2(new Color(0.5f, 0.5f, 0.48f), 0.15f), V(x, 0f, 9.97f), V(x + 0.06f, 5.5f, 10f)); // panel joints
                for (float x = x0; x < x1; x += 0.5f) dk.CylX(steel, V(x + 0.25f, 5.75f, 10.3f), 0.22f, 0.04f, 8);                                 // razor wire coils
                dk.Box(steel, V(x0, 5.5f, 10.28f), V(x1, 5.54f, 10.32f));
            }
            k.Box(concrete, V(-4.2f, 5.0f, 10f), V(4.2f, 5.5f, 10.6f));                                    // the beam over the gate
            k.Box(concrete, V(-3.1f, 5.5f, 9.95f), V(3.1f, 7.4f, 10.0f));
            Sign(dk, 0, V(0f, 6.45f, 9.95f), Vector3.back, 6f, 1.5f);
            Sign(dk, 6, V(-14f, 3.4f, 9.97f), Vector3.back, 2.4f, 0.6f); Sign(dk, 6, V(16f, 3.4f, 9.97f), Vector3.back, 2.4f, 0.6f);
            // inside the wall: the yard you walk across, its far wall
            k.Box(concrete, V(-40f, 0f, 30f), V(40f, 5.5f, 30.6f));
            // the gatehouse: a squat block by the gate, a lit window, its door, the signs
            k.Box(M2(new Color(0.55f, 0.36f, 0.26f), 0.2f), V(5f, 0f, 3.5f), V(12f, 3.2f, 9.9f));
            k.Box(concrete, V(4.8f, 3.2f, 3.3f), V(12.2f, 3.45f, 10f));
            dk.Box(glowM, V(6f, 1.1f, 3.48f), V(8.6f, 2.3f, 3.5f)); dk.Box(steel, V(5.9f, 1.0f, 3.45f), V(8.7f, 1.08f, 3.5f));
            dk.Box(M2(new Color(0.2f, 0.25f, 0.32f), 0.4f), V(9.4f, 0f, 3.46f), V(10.5f, 2.15f, 3.5f));
            Sign(dk, 1, V(8.5f, 2.75f, 3.48f), Vector3.back, 3.6f, 0.9f);
            Sign(dk, 3, V(11.3f, 1.6f, 3.48f), Vector3.back, 1.4f, 0.35f);
            // the Probation Service board on its posts
            k.Box(steel, V(-9.6f, 0f, 2.9f), V(-9.5f, 2.6f, 3.0f)); k.Box(steel, V(-6.5f, 0f, 2.9f), V(-6.4f, 2.6f, 3.0f));
            k.Box(panelM, V(-9.8f, 1.6f, 2.88f), V(-6.2f, 2.6f, 2.92f)); Sign(dk, 2, V(-8f, 2.1f, 2.86f), Vector3.back, 3.5f, 0.88f);
            // floodlights and a camera
            foreach (float fx in new[] { -12f, 14f })
            {
                k.Cyl(steel, V(fx, 0f, 8.5f), 0.1f, 8f, 8);
                k.Box(blackM, V(fx - 0.4f, 7.8f, 8.1f), V(fx + 0.4f, 8.2f, 8.6f)); dk.Box(glowM, V(fx - 0.35f, 7.78f, 8.1f), V(fx + 0.35f, 7.8f, 8.55f));
                var l = new GameObject("Flood").AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.localPosition = V(fx, 7.5f, 7.5f); l.type = LightType.Point; l.range = 22f; l.intensity = 2.2f; l.color = new Color(1f, 0.9f, 0.72f); l.shadows = LightShadows.None;
            }
            k.Cyl(steel, V(4.6f, 5.5f, 9.9f), 0.05f, 0.8f, 6); dk.Box(panelM, V(4.4f, 6.2f, 9.3f), V(4.8f, 6.45f, 9.95f)); dk.Box(blackM, V(4.45f, 6.25f, 9.25f), V(4.75f, 6.4f, 9.3f));
            // the bus stop outside
            float sx = -14f;
            k.Box(steel, V(sx - 2f, 0.13f, -3.0f), V(sx - 1.94f, 2.5f, -2.94f)); k.Box(steel, V(sx + 1.94f, 0.13f, -3.0f), V(sx + 2f, 2.5f, -2.94f));
            k.Box(steel, V(sx - 2.1f, 2.5f, -3.4f), V(sx + 2.1f, 2.6f, -1.6f));
            dk.Box(plasticClear, V(sx - 1.94f, 0.3f, -1.62f), V(sx + 1.94f, 2.4f, -1.6f));
            k.Box(wood, V(sx - 1.3f, 0.55f, -2.0f), V(sx + 1.3f, 0.6f, -1.7f));
            k.Cyl(steel, V(sx + 3f, 0.13f, -3.3f), 0.04f, 2.9f, 6); Sign(dk, 8, V(sx + 3f, 2.7f, -3.35f), Vector3.back, 0.9f, 0.23f); Sign(dk, 8, V(sx + 3f, 2.7f, -3.25f), Vector3.forward, 0.9f, 0.23f);
            k.Build("Marshfield", root, true, ShadowCastingMode.On); dk.Build("MarshfieldDetail", root, false, ShadowCastingMode.Off);
            // the gate: steel bars on a frame, slides aside
            var gk = new MeshKit();
            gk.Box(steel, V(-4.1f, 0f, -0.06f), V(4.1f, 0.12f, 0.06f)); gk.Box(steel, V(-4.1f, 4.8f, -0.06f), V(4.1f, 4.9f, 0.06f)); gk.Box(steel, V(-4.1f, 2.4f, -0.05f), V(4.1f, 2.5f, 0.05f));
            for (float x = -4f; x <= 4.01f; x += 0.24f) gk.Box(steel, V(x - 0.03f, 0f, -0.03f), V(x + 0.03f, 4.9f, 0.03f));
            gate = gk.Build("Gate", root, true, ShadowCastingMode.On).transform; gate.localPosition = V(0f, 0f, 10.3f);
            // a staff car parked by the gatehouse
            CarKit.Scenery(root, "saloon90", CarKit.Wear.Dirty, O + V(14f, 0.05f, 0f), 90f, 4411);
            // the bus: the 42, red and cream, its blind lit
            var bk = new MeshKit();
            bk.Box(red, V(-5.5f, 0.35f, -1.25f), V(5.5f, 1.3f, 1.25f)); bk.Box(cream, V(-5.5f, 1.3f, -1.25f), V(5.5f, 1.45f, 1.25f));
            bk.Box(glassM, V(-5.45f, 1.45f, -1.27f), V(5.3f, 2.5f, 1.27f)); bk.Box(red, V(-5.5f, 2.5f, -1.25f), V(5.5f, 3.05f, 1.25f));
            bk.Box(glassM, V(5.5f, 0.9f, -1.15f), V(5.52f, 2.5f, 1.15f));
            for (int i = 0; i < 6; i++) bk.Box(red, V(-5.2f + i * 1.9f, 1.45f, -1.28f), V(-5.05f + i * 1.9f, 2.5f, 1.28f));
            foreach (float wx in new[] { -3.6f, 3.4f }) foreach (float wz in new[] { -1.12f, 1.12f }) bk.CylX(blackM, V(wx, 0.5f, wz), 0.5f, 0.3f, 14);
            SignUV(bk, Cell(7), V(5.53f, 2.75f, 0f), Vector3.right, 2.2f, 0.42f); SignUV(bk, Cell(7), V(1f, 2.78f, 1.26f), Vector3.forward, 2.2f, 0.42f);
            var bg = bk.Build("Bus", root, false, ShadowCastingMode.On); bus = bg.transform;
            bus.localPosition = V(-80f, 0f, -9f); bus.gameObject.SetActive(false);
        }

        void PropertyRoom()
        {
            var root = new GameObject("PropertyRoom").transform; root.SetParent(set, false); root.position = Room;
            var k = new MeshKit(); var dk = new MeshKit();
            k.Box(floorM, V(-3.2f, -0.2f, -2.8f), V(3.2f, 0f, 2.8f));
            k.Box(wallM, V(-3.2f, 0f, -2.8f), V(-3f, 2.7f, 2.8f)); k.Box(wallM, V(3f, 0f, -2.8f), V(3.2f, 2.7f, 2.8f));
            k.Box(wallM, V(-3.2f, 0f, 2.6f), V(3.2f, 2.7f, 2.8f)); k.Box(wallM, V(-3.2f, 0f, -2.8f), V(3.2f, 2.7f, -2.6f));
            k.Box(panelM, V(-3.2f, 2.7f, -2.8f), V(3.2f, 2.85f, 2.8f));
            var dado = M2(new Color(0.3f, 0.34f, 0.4f), 0.3f);
            dk.Box(dado, V(-3f, 0f, -2.6f), V(3f, 1.0f, -2.58f)); dk.Box(dado, V(-3f, 0f, 2.58f), V(3f, 1.0f, 2.6f));
            dk.Box(dado, V(-3f, 0f, -2.6f), V(-2.98f, 1.0f, 2.6f)); dk.Box(dado, V(2.98f, 0f, -2.6f), V(3f, 1.0f, 2.6f));
            // the counter with its screen, the officer's side
            k.Box(wood, V(-2.2f, 0f, 0.3f), V(2.2f, 1.0f, 0.75f)); k.Box(panelM, V(-2.25f, 1.0f, 0.25f), V(2.25f, 1.04f, 0.8f));
            dk.Box(plasticClear, V(-2.2f, 1.25f, 0.6f), V(2.2f, 2.3f, 0.62f)); dk.Box(steel, V(-2.2f, 2.3f, 0.56f), V(2.2f, 2.34f, 0.66f));
            k.Box(panelM, V(-2.8f, 0f, 2.0f), V(-1.4f, 1.9f, 2.55f));                                     // filing cabinet
            for (int i = 0; i < 4; i++) dk.Box(steel, V(-2.25f, 0.3f + i * 0.42f, 1.99f), V(-1.95f, 0.33f + i * 0.42f, 2.0f));
            Sign(dk, 5, V(0f, 0.65f, 0.29f), Vector3.back, 1.6f, 0.4f);
            Sign(dk, 3, V(-1.6f, 1.75f, -2.58f), Vector3.forward, 1.3f, 0.33f);
            Sign(dk, 4, V(2.98f, 1.6f, -0.8f), Vector3.left, 1.3f, 0.33f);
            Sign(dk, 9, V(1.6f, 2.1f, -2.58f), Vector3.forward, 1.3f, 0.33f);
            Sign(dk, 2, V(1.2f, 1.75f, 2.58f), Vector3.back, 1.4f, 0.35f);
            // strip lights, one real light
            dk.Box(glowM, V(-1.2f, 2.64f, -0.6f), V(1.2f, 2.7f, -0.45f)); dk.Box(glowM, V(-1.2f, 2.64f, 1.4f), V(1.2f, 2.7f, 1.55f));
            var l = new GameObject("Strip").AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.localPosition = V(0f, 2.4f, 0.2f); l.type = LightType.Point; l.range = 7f; l.intensity = 1.8f; l.color = new Color(0.95f, 1f, 0.95f); l.shadows = LightShadows.None;
            // the freezer bag on the counter: phone, keys, lighter, the cash
            dk.Box(plasticClear, V(-0.2f, 1.04f, 0.32f), V(0.2f, 1.1f, 0.58f));
            dk.Box(blackM, V(-0.15f, 1.045f, 0.36f), V(-0.07f, 1.055f, 0.52f)); dk.Box(M2(new Color(0.3f, 0.35f, 0.45f), 0.95f), V(-0.145f, 1.0555f, 0.37f), V(-0.075f, 1.056f, 0.51f)); // phone
            dk.Box(steel, V(0.0f, 1.045f, 0.4f), V(0.07f, 1.05f, 0.46f)); dk.Box(red, V(0.1f, 1.045f, 0.42f), V(0.13f, 1.06f, 0.5f));                                           // keys, lighter
            dk.Cyl(M2(new Color(0.8f, 0.65f, 0.3f), 0.8f, 1f), V(0.05f, 1.045f, 0.52f), 0.012f, 0.004f, 10); dk.Box(M2(new Color(0.55f, 0.4f, 0.7f), 0.2f), V(-0.04f, 1.045f, 0.5f), V(0.04f, 1.048f, 0.55f)); // coin, note
            // the receipt
            SignUV(dk, Receipt, V(-0.55f, 1.042f, 0.4f), Vector3.up, 0.6f, 0.075f);
            k.Build("Room", root, true, ShadowCastingMode.On); dk.Build("RoomDetail", root, false, ShadowCastingMode.Off);
            var pk = new MeshKit(); pk.Box(blackM, V(-0.004f, 0f, -0.07f), V(0.004f, 0.008f, 0.07f)); pk.Box(steel, V(-0.003f, 0f, 0.07f), V(0.003f, 0.006f, 0.08f));
            pen = pk.Build("Pen", root, false, ShadowCastingMode.Off).transform; pen.localPosition = V(-0.4f, 1.046f, 0.38f); pen.localRotation = Quaternion.Euler(0f, 35f, 0f);
        }
        bool penOn;

        void Stairs()
        {
            var root = new GameObject("Stairs").transform; root.SetParent(set, false); root.position = Stair;
            var k = new MeshKit(); var carpet = M2(new Color(0.45f, 0.12f, 0.12f), 0.08f); var woodchip = M2(new Color(0.86f, 0.83f, 0.74f), 0.1f);
            for (int i = 0; i < 14; i++) k.Box(carpet, V(-0.5f, 0f, i * 0.25f), V(0.5f, (i + 1) * 0.19f, 3.6f));
            k.Box(carpet, V(-0.5f, 0f, 3.5f), V(0.5f, 14 * 0.19f, 5f));
            k.Box(woodchip, V(-0.62f, -0.2f, -1.5f), V(-0.5f, 6.2f, 5f)); k.Box(woodchip, V(0.5f, -0.2f, -1.5f), V(0.62f, 6.2f, 5f));
            k.Box(woodchip, V(-0.6f, 2.66f, -1.5f), V(0.6f, 2.8f, 0.5f)); k.Box(woodchip, V(-0.6f, 5.4f, -1.5f), V(0.6f, 5.5f, 5f));
            k.Box(M2(new Color(0.3f, 0.2f, 0.12f), 0.3f), V(-0.45f, 2.66f, 4.98f), V(0.45f, 4.75f, 5.02f));    // Mum's door at the top
            k.Box(woodchip, V(-0.6f, 2.66f, 5.02f), V(-0.45f, 5.5f, 5.2f)); k.Box(woodchip, V(0.45f, 2.66f, 5.02f), V(0.6f, 5.5f, 5.2f)); k.Box(woodchip, V(-0.6f, 4.75f, 5.02f), V(0.6f, 5.5f, 5.2f));
            k.Box(woodchip, V(-0.6f, -0.2f, -1.6f), V(0.6f, 2.66f, -1.5f));
            var skirt = M2(new Color(0.92f, 0.9f, 0.84f), 0.4f); for (int i = 0; i < 14; i++) { k.Box(skirt, V(-0.5f, i * 0.19f, i * 0.25f), V(-0.48f, i * 0.19f + 0.3f, i * 0.25f + 0.25f)); k.Box(skirt, V(0.48f, i * 0.19f, i * 0.25f), V(0.5f, i * 0.19f + 0.3f, i * 0.25f + 0.25f)); }
            k.Box(M2(new Color(0.8f, 0.65f, 0.3f), 0.8f, 1f), V(0.3f, 3.6f, 4.94f), V(0.36f, 3.65f, 4.98f));
            k.Box(wood, V(0.42f, 0.9f, 0f), V(0.47f, 0.95f, 3.6f)); // handrail
            k.Build("Stairs", root, true, ShadowCastingMode.On);
            var bulb = new GameObject("Bulb").AddComponent<Light>(); bulb.transform.SetParent(root, false); bulb.transform.localPosition = V(0f, 5.1f, 3.4f); bulb.type = LightType.Point; bulb.range = 7f; bulb.intensity = 1.6f; bulb.color = new Color(1f, 0.82f, 0.6f);
            var bk = new MeshKit(); bk.Sphere(glowM, V(0f, 5.15f, 3.4f), new Vector3(0.05f, 0.07f, 0.05f), 8, 5); bk.Build("BulbGlow", root, false, ShadowCastingMode.Off);
        }

        void Officer()
        {
            var p = World.MakePerson(Room + V(0f, 0.05f, 1.45f), new Color(0.9f, 0.92f, 0.94f), new Color(0.06f, 0.06f, 0.07f), "Officer Platt");
            p.transform.SetParent(set, true); p.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }

        // ------------------------------------------------------------------ moving parts
        IEnumerator OpenGate()
        {
            float t = 0f; while (t < 3f && gate != null) { t += Time.deltaTime; gate.localPosition = V(Mathf.SmoothStep(0f, 8.4f, t / 3f), 0f, 10.3f); yield return null; }
        }
        IEnumerator BusIn()
        {
            bus.gameObject.SetActive(true); float t = 0f;
            while (t < 4.5f && bus != null) { t += Time.deltaTime; float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 4.5f), 2.2f); bus.localPosition = V(Mathf.Lerp(-80f, -16.5f, k), 0f, -9f); yield return null; }
        }
        void TagOn()
        {
            var a = pc.GetComponentInChildren<Animator>(); if (a == null || !a.isHuman) return;
            var shin = a.GetBoneTransform(HumanBodyBones.LeftLowerLeg); var foot = a.GetBoneTransform(HumanBodyBones.LeftFoot); if (shin == null || foot == null) return;
            var k = new MeshKit(); k.Box(blackM, V(-0.035f, -0.025f, 0.045f), V(0.035f, 0.025f, 0.085f)); k.Box(blackM, V(-0.055f, -0.012f, -0.055f), V(0.055f, 0.012f, 0.06f));
            var g = k.Build("Tag", null, false, ShadowCastingMode.Off); tag = g.transform;
            tag.position = Vector3.Lerp(shin.position, foot.position, 0.86f); tag.rotation = pc.transform.rotation; tag.SetParent(shin, true);
            ledM = Gfx.Emissive(new Color(0.2f, 1f, 0.3f), 3f); var lk = new MeshKit(); lk.Box(ledM, V(-0.006f, 0.018f, 0.084f), V(0.006f, 0.03f, 0.087f)); lk.Build("Led", tag, false, ShadowCastingMode.Off);
        }
        void BusFrame(bool on)
        {
            if (!on) { if (busFrame != null) Destroy(busFrame.gameObject); return; }
            var k = new MeshKit(); var pillar = M2(new Color(0.22f, 0.22f, 0.24f), 0.4f); var trim = M2(new Color(0.85f, 0.8f, 0.68f), 0.3f); var seat = M2(new Color(0.35f, 0.08f, 0.12f), 0.15f);
            float z = 1.1f, wx = 0.74f, wy = 0.36f;
            k.Box(trim, V(-4f, -3f, z), V(-wx - 0.08f, 3f, z + 0.03f)); k.Box(trim, V(wx + 0.08f, -3f, z), V(4f, 3f, z + 0.03f));     // the bus side either side of the window
            k.Box(trim, V(-4f, wy + 0.06f, z), V(4f, 3f, z + 0.03f)); k.Box(trim, V(-4f, -3f, z), V(4f, -wy - 0.06f, z + 0.03f));
            k.Box(pillar, V(-wx - 0.1f, -wy - 0.08f, z - 0.04f), V(-wx, wy + 0.08f, z)); k.Box(pillar, V(wx, -wy - 0.08f, z - 0.04f), V(wx + 0.1f, wy + 0.08f, z));
            k.Box(pillar, V(-wx - 0.1f, wy, z - 0.04f), V(wx + 0.1f, wy + 0.08f, z)); k.Box(pillar, V(-wx - 0.1f, -wy - 0.08f, z - 0.12f), V(wx + 0.1f, -wy, z)); // seal, sill
            k.Box(seat, V(-0.9f, -0.7f, 0.55f), V(-0.12f, -0.26f, 0.68f)); k.Box(M2(new Color(0.6f, 0.6f, 0.62f), 0.6f, 0.8f), V(-0.9f, -0.27f, 0.55f), V(-0.12f, -0.24f, 0.7f)); // the seat in front and its grab rail
            k.Box(M2(new Color(0.85f, 0.8f, 0.2f), 0.6f, 0.4f), V(0.42f, -3f, 0.72f), V(0.46f, 3f, 0.76f));                    // grab pole
            var g = k.Build("BusFrame", cam.transform, false, ShadowCastingMode.Off); busFrame = g.transform;
            var smear = new MeshKit(); smear.Box(CotMats.Transparent(new Color(0.75f, 0.8f, 0.85f, 0.08f), null, 0.9f), V(-wx, -wy, z + 0.01f), V(wx, wy, z + 0.013f)); smear.Build("Glass", busFrame, false, ShadowCastingMode.Off);
            var lamp = new GameObject("BusLight").AddComponent<Light>(); lamp.transform.SetParent(busFrame, false); lamp.transform.localPosition = V(0f, 0.6f, 0.2f); lamp.type = LightType.Point; lamp.range = 2.5f; lamp.intensity = 0.8f; lamp.shadows = LightShadows.None;
        }
        void Rain(bool on)
        {
            if (rain == null)
            {
                var g = new GameObject("Rain"); g.transform.SetParent(cam.transform, false); g.transform.localPosition = V(0f, 6f, 6f);
                rain = g.AddComponent<ParticleSystem>(); rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var m = rain.main; m.startLifetime = 0.9f; m.startSpeed = 0f; m.startSize3D = true; m.startSizeX = 0.012f; m.startSizeY = 0.5f; m.startSizeZ = 0.012f; m.maxParticles = 2500; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = 0f;
                var vel = rain.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = new ParticleSystem.MinMaxCurve(-0.6f); vel.y = new ParticleSystem.MinMaxCurve(-13f); vel.z = new ParticleSystem.MinMaxCurve(0f);
                var em = rain.emission; em.rateOverTime = 1800f;
                var sh = rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = V(22f, 0.5f, 18f);
                var r = g.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.03f; r.lengthScale = 2f;
                r.sharedMaterial = CotMats.Transparent(new Color(0.75f, 0.8f, 0.86f, 0.35f), null, 0.6f); r.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (on) rain.Play(); else rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void Update()
        {
            fade = Mathf.MoveTowards(fade, fadeTo, Time.deltaTime * 1.6f);
            if (penOn && pen != null) { float t = Time.time * 3.2f; pen.localPosition = V(-0.62f + Mathf.PingPong(t * 0.35f, 0.3f), 1.046f + Mathf.Abs(Mathf.Sin(t * 4f)) * 0.004f, 0.37f + Mathf.Sin(t * 5f) * 0.008f); }
            if (ledM != null) ledM.SetColor("_EmissionColor", Mathf.Repeat(Time.time, 1.2f) < 0.25f ? new Color(0.2f, 1f, 0.3f) * 3f : new Color(0.02f, 0.1f, 0.03f));
        }

        // ------------------------------------------------------------------ the screen
        void Styles()
        {
            if (sayS != null) return;
            sayS = new GUIStyle(GUI.skin.label) { fontSize = 40, wordWrap = true, alignment = TextAnchor.UpperCenter }; sayS.normal.textColor = Color.white;
            whoS = new GUIStyle(sayS) { fontSize = 28, fontStyle = FontStyle.Bold }; whoS.normal.textColor = new Color(1f, 0.82f, 0.32f);
            titleS = new GUIStyle(GUI.skin.label) { fontSize = 78, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; titleS.normal.textColor = Color.white;
            subS = new GUIStyle(titleS) { fontSize = 34, fontStyle = FontStyle.Normal }; subS.normal.textColor = new Color(0.88f, 0.88f, 0.88f);
            btS = new GUIStyle(GUI.skin.button) { fontSize = 30, fontStyle = FontStyle.Bold, wordWrap = true };
            var bg = new Texture2D(1, 1); bg.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.1f, 0.9f)); bg.Apply(); btS.normal.background = bg; btS.normal.textColor = Color.white; btS.hover = btS.normal;
        }

        void OnGUI()
        {
            if (LookEditor.Open) return; Styles();
            float s = Screen.height / 1080f; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f)); float W = Screen.width / s, H = 1080f;
            var o = GUI.color;
            if (bars) { GUI.DrawTexture(new Rect(0, 0, W, 95), black); GUI.DrawTexture(new Rect(0, H - 95, W, 95), black); }
            if (fade > 0.001f) { GUI.color = new Color(1, 1, 1, fade); GUI.DrawTexture(new Rect(0, 0, W, H), black); GUI.color = o; }
            var skip = new Rect(W - 210, 18, 180, 60);
            if (GUI.Button(skip, "Skip", btS)) { Finish(-2); return; }
            if (!choosing && Event.current.type == EventType.MouseDown && !skip.Contains(Event.current.mousePosition)) { hurry = true; Event.current.Use(); }
            if (!string.IsNullOrEmpty(title))
            {
                float a = Mathf.Clamp01(titleT / 1.2f) * Mathf.Clamp01((7f - titleT) / 1.2f);
                GUI.color = new Color(1, 1, 1, a); GUI.Label(new Rect(0, H * 0.36f, W, 100), title, titleS); GUI.Label(new Rect(0, H * 0.36f + 95, W, 50), sub, subS); GUI.color = o;
            }
            if (!string.IsNullOrEmpty(line))
            {
                int shown = Mathf.Min(line.Length, Mathf.FloorToInt(lineT * 60f));
                var box = new Rect(W * 0.5f - 760f, H - 300f, 1520f, 190f);
                if (!string.IsNullOrEmpty(who)) GUI.Label(new Rect(box.x, box.y, box.width, 40), who, whoS);
                GUI.color = new Color(0, 0, 0, 0.8f); GUI.Label(new Rect(box.x + 2, box.y + 46, box.width, 140), line.Substring(0, shown), sayS); GUI.color = o;
                GUI.Label(new Rect(box.x, box.y + 44, box.width, 140), line.Substring(0, shown), sayS);
            }
            if (choosing)
            {
                GUI.Label(new Rect(0, 70, W, 90), "Who are you running with?", titleS);
                for (int g = 0; g < 3; g++)
                {
                    var tf = TownPlan.Turfs[g]; var r = new Rect(W * 0.5f - 560f, 220f + g * 190f, 1120f, 170f);
                    if (crewBt[g] == null) { crewBt[g] = new GUIStyle(btS); var tx = new Texture2D(1, 1); tx.SetPixel(0, 0, Color.Lerp(tf.colour, Color.black, 0.45f)); tx.Apply(); crewBt[g].normal.background = tx; crewBt[g].hover.background = tx; }
                    if (GUI.Button(r, Cap(tf.gang) + "  [" + tf.tag + "]\n" + CrewBlurb[g], crewBt[g])) Finish(g);
                }
                if (GUI.Button(new Rect(W * 0.5f - 560f, 800f, 1120f, 120f), "Nobody. Keep my head down.", btS)) Finish(-1);
            }
        }
        static readonly string[] CrewBlurb =
        {
            "Hawthorn Way. Old school, own the flats, own the stairwells.",
            "Kestrel Fields. Fast cars, faster mouths. Everyone's got a cousin in it.",
            "Thornbury. T-Bone's lot. Quiet money, loud dogs."
        };
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        void Finish(int crew)
        {
            StopAllCoroutines(); choosing = false;
            if (crew >= 0) { Crews.Standing[crew] = Mathf.Max(Crews.Standing[crew], 20f); Crews.Join(crew); }
            PlayerPrefs.SetInt(Key, 1); PlayerPrefs.Save();
            if (LookEditor.I != null) Destroy(LookEditor.I.gameObject);
            // you come out at the parade, outside the Golden Dragon (Mum's out: a note on the door)
            if (pc != null) pc.Teleport(Chippy + V(1.6f, 0.2f, -2.4f), 200f, 10f);
            World.Toast("Mum's out. Note on the door: back at six, don't touch the biscuits.", 2);
            World.Toast("Tag fitted. Stay inside the zone: the phone buzzes when you near the edge.", 0);
            World.Toast(Application.isMobilePlatform ? "Left thumb walks: push it right out to sprint." : "WASD to walk, E to talk, drag to look.", 0);
            if (crew == -1) World.Toast("Head down, eyes open. Everyone's watching the new face.", 2);
            Destroy(gameObject);
        }
    }
}
