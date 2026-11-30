using System.Collections.Generic;
using System.Linq;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;

namespace ASBO.Slice
{
    /// <summary>
    /// The look editor: change the player's body, face, hair, skin and eyes, clothes and colours, and accessories, live on the
    /// character with the camera brought round to the front. Opened at the barber's, the charity shop, at home and in the intro.
    /// </summary>
    public class LookEditor : MonoBehaviour
    {
        public static LookEditor I; public static bool Open => I != null;
        public System.Action onDone; public string title = "Your look";
        PlayerCtl pc; DynamicCharacterAvatar dca; PlayerLook L; int tab; Vector2 scroll; GUIStyle bt, btOn, lab, head, small, sw, sl, th; Texture2D panel; bool busy;
        static readonly string[] Tabs = { "You", "Face", "Hair", "Skin", "Top", "Bottoms", "Shoes", "Extras" };

        public static LookEditor Show(string title = "Your look", System.Action done = null)
        {
            if (I != null) return I;
            var g = new GameObject("LookEditor"); I = g.AddComponent<LookEditor>(); I.title = title; I.onDone = done; return I;
        }

        void Start()
        {
            pc = FindFirstObjectByType<PlayerCtl>(); if (pc == null) { Destroy(gameObject); return; }
            L = PlayerLook.Current; Grab();
            if (!L.Has) FromAvatar();
            PlayerCtl.TestInput = Vector2.zero; TouchControls.Show(false);
        }
        void OnDestroy()
        {
            if (I == this) I = null;
            if (!Intro.Running) { PlayerCtl.TestInput = null; TouchControls.Show(true); }
            if (pc != null) { pc.showYaw = float.NaN; pc.showPitch = float.NaN; pc.showRadius = -1f; }
        }
        void Grab() { dca = pc != null ? pc.GetComponentInChildren<DynamicCharacterAvatar>() : null; }
        UMAData D => dca != null ? dca.umaData : null;

        /// <summary>First time in: take what the character is wearing now as the starting point.</summary>
        void FromAvatar()
        {
            if (dca == null) return;
            L.male = dca.activeRace != null && dca.activeRace.name != null && !dca.activeRace.name.ToLowerInvariant().Contains("female");
            L.slots.Clear(); L.recipes.Clear();
            foreach (var kv in dca.WardrobeRecipes) if (kv.Value != null) L.Wear(kv.Key, kv.Value.name);
            var dna = dca.GetDNA(); foreach (var k in FaceKeys.Select(x => x.key)) if (dna.TryGetValue(k, out var s)) L.SetDna(k, Mathf.Clamp(s.Get(), PlayerLook.FaceMin, PlayerLook.FaceMax));
        }

        void Update()
        {
            if (pc == null) { Destroy(gameObject); return; }
            if (dca == null) Grab();
            // the camera round the front, close in for the face
            pc.showYaw = pc.transform.eulerAngles.y + 180f + 18f; pc.showPitch = tab == 1 || tab == 2 || tab == 3 ? 2f : 8f; pc.showRadius = tab == 1 || tab == 2 || tab == 3 ? 1.05f : 2.5f;
        }

        // ------------------------------------------------------------------ what's on offer
        static readonly (string key, string label)[] BodyKeys = { ("height", "Height"), ("upperWeight", "Build"), ("upperMuscle", "Muscle"), ("belly", "Belly"), ("lowerWeight", "Hips and legs") };
        static readonly (string key, string label)[] FaceKeys =
        {
            ("headSize", "Head size"), ("headWidth", "Head width"), ("foreheadSize", "Forehead"), ("eyeSize", "Eyes"), ("eyeSpacing", "Eye spacing"), ("noseSize", "Nose size"),
            ("noseWidth", "Nose width"), ("noseCurve", "Nose curve"), ("noseBroken", "Broken nose"), ("cheekSize", "Cheeks"), ("lipsSize", "Lips"), ("mouthSize", "Mouth"),
            ("jawsSize", "Jaw"), ("chinSize", "Chin"), ("earsSize", "Ears"), ("neckThickness", "Neck")
        };
        static readonly Color[] SkinCols = Hex("#f6dccb", "#f3d2bd", "#e9bfa0", "#e0b08c", "#d9a57f", "#c68a62", "#b57a54", "#a86d47", "#8a5432", "#6b3d22", "#55301b", "#3e2314");
        static readonly Color[] HairCols = Hex("#0f0c0a", "#1b1512", "#2e2119", "#4a3121", "#6b4a2e", "#8f6a3e", "#b89058", "#d6b37a", "#e8d3a2", "#a33a1c", "#c8c4bd", "#e8e6e1", "#c4194a", "#2a5bd1", "#7a2fbf", "#2f9e4f");
        static readonly Color[] EyeCols = Hex("#3b2414", "#5a3a1e", "#7a5a2e", "#4f6b3a", "#3c6f8a", "#5a7fa8", "#7a8a9a", "#2a2a2a");
        static readonly Color[] ClothCols = Hex("#0e0e10", "#2a2a2e", "#55565a", "#9a9a9e", "#e6e4de", "#1c2a4a", "#2a4a8a", "#4a7ab8", "#6a1a1e", "#a8282e", "#e05a1a", "#e8c43a", "#1e3a24", "#3a6a3a", "#5a3a6a", "#c86a9a", "#6a4a2e", "#b8946a");
        static Color[] Hex(params string[] h) => h.Select(x => { ColorUtility.TryParseHtmlString(x, out var c); return c; }).ToArray();

        List<UMAWardrobeRecipe> Options(string slot)
        {
            UmaBody.Init(); var race = L.male ? UmaBody.male : UmaBody.female; if (race == null) return new List<UMAWardrobeRecipe>();
            return UmaBody.Pool(race, slot).OrderBy(r => r.name).ToList();
        }
        static string Pretty(string n) => string.IsNullOrEmpty(n) ? "None" : System.Text.RegularExpressions.Regex.Replace(n.Replace("_Recipe", "").Replace("_Wardrobe", "").Replace("male_", "").Replace("Hair_", "").Replace("Beard_", "").Replace("Eyebrows_", "").Replace("Mustache_", "Tache ").Replace("_", " "), @"\.\d+", "").Trim();

        // ------------------------------------------------------------------ changing things on the character
        void Wear(string slot, UMAWardrobeRecipe r)
        {
            if (dca == null) return;
            L.Wear(slot, r != null ? r.name : "");
            if (slot == "Hair" && L.Hat) { World.Toast("Take the hat off to see the hair.", 1); return; }
            if (r == null) dca.ClearSlot(slot); else dca.SetSlot(r);
            // the garment's colour carries over to the new one (or goes, if the new one can't take it)
            dca.BuildCharacter(true); busy = true; Invoke(nameof(NotBusy), 0.6f);
        }
        void NotBusy() => busy = false;
        void Dna(string k, float v)
        {
            L.SetDna(k, v); if (dca == null) return; var dna = dca.GetDNA(); if (dna.TryGetValue(k, out var s)) { s.Set(v); dca.ForceUpdate(true, false, false); }
        }
        void Skin(Color c) { L.skin = c; if (dca != null) dca.SetColor("Skin", c, default, 0f, true); }
        void Eyes(Color c) { L.eyes = c; if (dca != null) dca.SetColor("Eyes", c, default, 0f, true); }
        void Hair(Color c) { L.hair = c; if (dca != null) { dca.SetColor("Hair", c, default, 0f, true); UmaBody.TintHair(D, c); } }
        void Tint(string slot, Color? c)
        {
            var key = PlayerLook.TintKey(L.Wearing(slot)); if (key == null) return;
            L.Tint(key, c);
            if (c.HasValue) UmaBody.TintOverlays(D, new Dictionary<string, Color> { { key, c.Value } }); else if (dca != null) dca.BuildCharacter(true);
        }
        void Acc(string id)
        {
            bool hatWas = L.Hat;
            int at = L.acc.FindIndex(x => x.Split(':')[0] == id);
            if (at >= 0)
            {
                // tap again: next colour; after the last colour it comes off
                var p = L.acc[at].Split(':'); int ci = p.Length > 1 && int.TryParse(p[1], out var v) ? v : 0;
                bool coloured = id == "cap" || id == "beanie" || id == "glasses" || id == "watch" || id == "headphones" || id == "bumbag";
                if (coloured && ci + 1 < Accessories.Colours.Length) L.acc[at] = id + ":" + (ci + 1); else L.acc.RemoveAt(at);
            }
            else { var clash = Accessories.Clash(id); if (clash != null) L.acc.RemoveAll(x => x.Split(':')[0] == clash); L.acc.Add(id + ":0"); }
            // a hat goes over the hair: the hair comes off while it's on, and back when it comes off
            if (hatWas != L.Hat && dca != null)
            {
                if (L.Hat) dca.ClearSlot("Hair"); else { var h = L.Wearing("Hair"); if (!string.IsNullOrEmpty(h)) dca.SetSlot("Hair", h); }
                dca.BuildCharacter(true); // the accessories go back on when it's rebuilt
            }
            else Accessories.Apply(D, L.acc);
        }
        void SetSex(bool male)
        {
            if (L.male == male) return;
            L.male = male; L.slots.Clear(); L.recipes.Clear(); L.tintKeys.Clear(); L.tintCols.Clear();
            // a starting outfit for the new body
            UmaBody.Init(); var race = male ? UmaBody.male : UmaBody.female;
            string[] pref = male ? new[] { "Chest:hoodie", "Legs:sweatpants", "Feet:shoe_low", "Hair:haircut" } : new[] { "Chest:sweater", "Legs:pants_granit", "Feet:shoe_low", "Hair:ponytail" };
            foreach (var pr in pref) { var s = pr.Split(':'); var r = UmaBody.Pool(race, s[0], s[1]).FirstOrDefault() ?? UmaBody.Pool(race, s[0]).FirstOrDefault(); if (r != null) L.Wear(s[0], r.name); }
            var eb = UmaBody.Pool(race, "Eyebrows").FirstOrDefault(); if (eb != null) L.Wear("Eyebrows", eb.name);
            L.Save();
            var person = pc.GetComponent<Person>(); if (person != null) { person.RebuildBody(); dca = null; Invoke(nameof(Grab), 0.5f); }
        }
        void Randomise()
        {
            var r = new System.Random(); float R() => (float)r.NextDouble();
            foreach (var k in FaceKeys) Dna(k.key, 0.38f + R() * 0.24f);
            Skin(SkinCols[r.Next(SkinCols.Length)]); Hair(HairCols[r.Next(10)]); Eyes(EyeCols[r.Next(EyeCols.Length)]);
            foreach (var slot in new[] { "Hair", "Chest", "Legs", "Feet" }) { var o = Options(slot); if (o.Count > 0) { var pick = o[r.Next(o.Count)]; if (dca != null && !(slot == "Hair" && L.Hat)) dca.SetSlot(pick); L.Wear(slot, pick.name); } }
            if (dca != null) dca.BuildCharacter(true);
        }

        // ------------------------------------------------------------------ the screen
        void Styles()
        {
            if (bt != null) return;
            Texture2D T(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }
            panel = T(new Color(0.03f, 0.035f, 0.05f, 0.82f)); sw = new GUIStyle(GUI.skin.button) { fontSize = 30, fontStyle = FontStyle.Bold }; sw.normal.background = T(Color.white); sw.hover.background = sw.normal.background; sw.active.background = sw.normal.background; sw.normal.textColor = Color.black; sw.hover.textColor = Color.black;
            sl = new GUIStyle(GUI.skin.horizontalSlider) { fixedHeight = 18f }; sl.normal.background = T(new Color(0.25f, 0.27f, 0.32f, 1f)); th = new GUIStyle(GUI.skin.horizontalSliderThumb) { fixedWidth = 44f, fixedHeight = 44f }; th.normal.background = T(new Color(0.95f, 0.7f, 0.15f, 1f)); th.hover.background = th.normal.background; th.active.background = T(new Color(1f, 0.85f, 0.3f, 1f));
            bt = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = true }; bt.normal.background = T(new Color(0.08f, 0.09f, 0.12f, 0.88f)); bt.normal.textColor = Color.white; bt.hover.background = bt.normal.background; bt.hover.textColor = Color.white; bt.active.background = T(new Color(0.25f, 0.3f, 0.4f, 0.95f));
            btOn = new GUIStyle(bt); btOn.normal.background = T(new Color(0.85f, 0.65f, 0.15f, 0.95f)); btOn.normal.textColor = Color.black; btOn.hover = btOn.normal;
            lab = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold }; lab.normal.textColor = Color.white;
            head = new GUIStyle(lab) { fontSize = 40 }; small = new GUIStyle(lab) { fontSize = 20, fontStyle = FontStyle.Normal };
        }

        void OnGUI()
        {
            if (L == null) return; Styles();
            float s = Screen.height / 1080f; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f)); float W = Screen.width / s;
            float px = W - 760f, pw = 730f;
            GUI.DrawTexture(new Rect(px - 10, 10, pw + 20, 1060), panel);
            GUI.Label(new Rect(px, 20, pw, 50), title, head);
            // tabs: two rows of four
            for (int i = 0; i < Tabs.Length; i++) if (GUI.Button(new Rect(px + (i % 4) * 182f, 80 + (i / 4) * 74f, 176, 66), Tabs[i], i == tab ? btOn : bt)) { tab = i; scroll = Vector2.zero; }
            var area = new Rect(px, 240, pw, 690); float y = 0f, rowH = 70f;
            GUILayout.BeginArea(area); scroll = GUILayout.BeginScrollView(scroll, false, true, GUILayout.Width(pw), GUILayout.Height(690));
            switch (tab)
            {
                case 0:
                    GUILayout.BeginHorizontal(); if (GUILayout.Button("Male", L.male ? btOn : bt, GUILayout.Height(rowH))) SetSex(true); if (GUILayout.Button("Female", !L.male ? btOn : bt, GUILayout.Height(rowH))) SetSex(false); GUILayout.EndHorizontal();
                    GUILayout.Space(20); GUILayout.Label("Pick who you are, then work through the tabs: face, hair, skin and eyes, clothes and extras.", small);
                    break;
                case 1:
                    foreach (var k in FaceKeys) { if (k.key == "noseBroken" && !L.male) continue; Slider(k.key, k.label); }
                    break;
                case 2:
                    GUILayout.Label("Hair", lab); List("Hair", true);
                    GUILayout.Label("Colour", lab); Swatches(HairCols, L.hair, Hair);
                    if (L.male) { GUILayout.Label("Beard and tache", lab); List("Beard", true); }
                    GUILayout.Label("Eyebrows", lab); List("Eyebrows", false);
                    break;
                case 3:
                    GUILayout.Label("Skin", lab); Swatches(SkinCols, L.skin, Skin);
                    GUILayout.Label("Eyes", lab); Swatches(EyeCols, L.eyes, Eyes);
                    GUILayout.Label("Face (age, freckles)", lab); List("Face", true);
                    break;
                case 4: Garment("Chest"); break;
                case 5: Garment("Legs"); break;
                case 6: Garment("Feet"); break;
                case 7:
                    GUILayout.Label("Tap to put on; tap again for the next colour, then it comes off", small);
                    for (int i = 0; i < Accessories.All.Length; i++)
                    {
                        string id = Accessories.All[i]; var on = L.acc.FirstOrDefault(x => x.Split(':')[0] == id);
                        if (GUILayout.Button(Accessories.Names[i] + (on != null ? "  (on)" : ""), on != null ? btOn : bt, GUILayout.Height(rowH))) Acc(id);
                    }
                    break;
            }
            GUILayout.EndScrollView(); GUILayout.EndArea();
            if (GUI.Button(new Rect(px, 950, 230, 96), "Random", bt)) Randomise();
            if (GUI.Button(new Rect(px + 250, 950, 480, 96), busy ? "..." : "Done", btOn)) { L.Save(); var d = onDone; Destroy(gameObject); d?.Invoke(); }
        }

        void Slider(string key, string label)
        {
            GUILayout.Label(label, lab);
            float v = L.Dna(key), nv = GUILayout.HorizontalSlider(v, PlayerLook.FaceMin, PlayerLook.FaceMax, sl, th, GUILayout.Height(44));
            if (Mathf.Abs(nv - v) > 0.004f) Dna(key, nv);
            GUILayout.Space(10);
        }
        void Swatches(Color[] cols, Color cur, System.Action<Color> set)
        {
            int per = 8; for (int i = 0; i < cols.Length; i += per)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(cols.Length, i + per); j++)
                {
                    var old = GUI.backgroundColor; GUI.backgroundColor = cols[j];
                    bool sel = (cols[j] - cur).maxColorComponent < 0.02f && (cur - cols[j]).maxColorComponent < 0.02f;
                    if (GUILayout.Button(sel ? "✓" : "", sw, GUILayout.Width(82), GUILayout.Height(64))) set(cols[j]);
                    GUI.backgroundColor = old;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(10);
        }
        void List(string slot, bool allowNone)
        {
            string cur = L.Wearing(slot); var opts = Options(slot);
            if (allowNone && GUILayout.Button(slot == "Hair" ? "Shaved" : slot == "Beard" ? "Clean shaven" : "None", string.IsNullOrEmpty(cur) ? btOn : bt, GUILayout.Height(60))) Wear(slot, null);
            for (int i = 0; i < opts.Count; i += 2)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(opts.Count, i + 2); j++) if (GUILayout.Button(Pretty(opts[j].name), opts[j].name == cur ? btOn : bt, GUILayout.Height(60), GUILayout.Width(345))) Wear(slot, opts[j]);
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(10);
        }
        void Garment(string slot)
        {
            GUILayout.Label(slot == "Chest" ? "Tops" : slot == "Legs" ? "Bottoms" : "Shoes", lab); List(slot, false);
            var key = PlayerLook.TintKey(L.Wearing(slot));
            if (key != null)
            {
                GUILayout.Label("Colour", lab);
                if (GUILayout.Button("As it comes", bt, GUILayout.Height(56))) Tint(slot, null);
                int ix = L.tintKeys.IndexOf(key); Swatches(ClothCols, ix >= 0 ? L.tintCols[ix] : Color.clear, c => Tint(slot, c));
            }
        }
    }
}
