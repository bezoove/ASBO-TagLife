using UnityEngine;

namespace ASBO.Slice
{
    /// <summary>
    /// The opening: release day at HMP Wend. Black cards, the property desk (where you get your gear back: the look editor),
    /// then the gate and the three crews everyone's talking about (or keep your head down). Runs once; Skip any time.
    /// </summary>
    public class Intro : MonoBehaviour
    {
        public static Intro I; public static bool Running => I != null;
        const string Key = "asbo.intro";
        int stage; float t, fade = 1f, fadeTo = 1f; string[] lines; string who; int line; GUIStyle big, sub, bt, say, name; readonly GUIStyle[] crewBt = new GUIStyle[3]; Texture2D black;
        PlayerCtl pc;

        /// <summary>From World once the player's in: first run on a phone (or forced from the editor with "asbo.intro.editor").</summary>
        public static void MaybeBegin()
        {
            if (PlayerPrefs.GetInt(Key, 0) == 1) return;
            if (Application.isEditor && PlayerPrefs.GetInt("asbo.intro.editor", 0) == 0) return;
            Begin();
        }
        public static void Begin() { if (I == null) I = new GameObject("Intro").AddComponent<Intro>(); }
        public static void Reset() { PlayerPrefs.DeleteKey(Key); }

        static readonly string[] Cards = { "HMP WEND", "Eighteen months.", "Release day." };
        static readonly string[] Desk =
        {
            "Name. Sign here. And here.",
            "One phone. Dead. One wallet: fifteen quid and a bus ticket.",
            "One set of clothes you went in wearing. Good luck getting into them.",
            "Changing room's behind you. Don't take all day."
        };
        static readonly string[] Gate =
        {
            "The gate shuts behind you. Same grey sky.",
            "Your cousin's text comes through the second the phone wakes up:",
            "\"Three lots running things now. Pick wrong and you'll know about it.\""
        };
        static readonly string[] CrewBlurb =
        {
            "Hawthorn Way. Old school, own the flats, own the stairwells.",
            "Kestrel Fields. Fast cars, faster mouths. Everyone's got a cousin in it.",
            "Thornbury. T-Bone's lot. Quiet money, loud dogs."
        };

        void Start()
        {
            pc = FindFirstObjectByType<PlayerCtl>();
            PlayerCtl.TestInput = Vector2.zero; TouchControls.Show(false);
            black = new Texture2D(1, 1); black.SetPixel(0, 0, Color.black); black.Apply();
        }
        void OnDestroy()
        {
            if (I == this) I = null;
            if (!LookEditor.Open) { PlayerCtl.TestInput = null; TouchControls.Show(true); }
            if (pc != null) { pc.showYaw = float.NaN; pc.showPitch = float.NaN; pc.showRadius = -1f; }
        }

        void Update()
        {
            t += Time.deltaTime; fade = Mathf.MoveTowards(fade, fadeTo, Time.deltaTime * 0.8f);
            if (pc != null && !LookEditor.Open) { pc.showYaw = pc.transform.eulerAngles.y + 180f - 25f; pc.showPitch = 4f; pc.showRadius = stage == 3 ? 3.2f : 1.7f; }
            switch (stage)
            {
                case 0: if (t > Cards.Length * 1.8f + 0.8f) Next(1, Desk, "Officer on the desk", 0.72f); break;
            }
        }
        void Next(int s, string[] l, string speaker, float dim) { stage = s; lines = l; who = speaker; line = 0; t = 0f; fadeTo = dim; }

        void Styles()
        {
            if (big != null) return;
            big = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; big.normal.textColor = Color.white;
            sub = new GUIStyle(big) { fontSize = 30, fontStyle = FontStyle.Normal }; sub.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            say = new GUIStyle(GUI.skin.label) { fontSize = 36, wordWrap = true, alignment = TextAnchor.UpperCenter }; say.normal.textColor = Color.white;
            name = new GUIStyle(say) { fontSize = 26, fontStyle = FontStyle.Bold }; name.normal.textColor = new Color(1f, 0.8f, 0.3f);
            bt = new GUIStyle(GUI.skin.button) { fontSize = 30, fontStyle = FontStyle.Bold, wordWrap = true };
            var bg = new Texture2D(1, 1); bg.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.1f, 0.9f)); bg.Apply(); bt.normal.background = bg; bt.normal.textColor = Color.white; bt.hover = bt.normal;
        }

        void OnGUI()
        {
            if (LookEditor.Open) return; Styles();
            float s = Screen.height / 1080f; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f)); float W = Screen.width / s, H = 1080f;
            var o = GUI.color; GUI.color = new Color(1, 1, 1, fade); GUI.DrawTexture(new Rect(0, 0, W, H), black); GUI.color = o;
            if (GUI.Button(new Rect(30, 30, 180, 70), "Skip", bt)) { Finish(-2); return; }
            switch (stage)
            {
                case 0:
                    for (int i = 0; i < Cards.Length; i++)
                    {
                        float a = Mathf.Clamp01((t - i * 1.8f) / 0.6f); if (a <= 0f) continue;
                        GUI.color = new Color(1, 1, 1, a); GUI.Label(new Rect(0, H * 0.32f + i * 110f, W, 100), Cards[i], i == 0 ? big : sub); GUI.color = o;
                    }
                    break;
                case 1:
                case 2:
                    Subtitle(W, H);
                    break;
                case 3:
                    GUI.Label(new Rect(0, 90, W, 80), "Who are you running with?", big);
                    for (int g = 0; g < 3; g++)
                    {
                        var tf = TownPlan.Turfs[g]; var r = new Rect(W * 0.5f - 560f, 230f + g * 190f, 1120f, 170f);
                        if (crewBt[g] == null) { crewBt[g] = new GUIStyle(bt); var tx = new Texture2D(1, 1); tx.SetPixel(0, 0, Color.Lerp(tf.colour, Color.black, 0.45f)); tx.Apply(); crewBt[g].normal.background = tx; crewBt[g].hover.background = tx; }
                        if (GUI.Button(r, Cap(tf.gang) + "  [" + tf.tag + "]\n" + CrewBlurb[g], crewBt[g])) Finish(g);
                    }
                    if (GUI.Button(new Rect(W * 0.5f - 560f, 810f, 1120f, 120f), "Nobody. Keep my head down.", bt)) Finish(-1);
                    break;
                case 4:
                    GUI.Label(new Rect(0, H * 0.4f, W, 100), "Home.", big);
                    if (t > 2.2f) Destroy(gameObject);
                    break;
            }
        }
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        void Subtitle(float W, float H)
        {
            var box = new Rect(W * 0.5f - 700f, H - 330f, 1400f, 300f);
            GUI.color = new Color(1, 1, 1, 0.75f); GUI.DrawTexture(box, black); GUI.color = Color.white;
            string full = lines[line]; int shown = Mathf.Min(full.Length, Mathf.FloorToInt(t * 45f));
            if (!string.IsNullOrEmpty(who)) GUI.Label(new Rect(box.x, box.y + 18, box.width, 40), who, name);
            GUI.Label(new Rect(box.x + 40, box.y + 64, box.width - 80, 150), full.Substring(0, shown), say);
            bool last = line == lines.Length - 1;
            string label = shown < full.Length ? "..." : !last ? "Next" : stage == 1 ? "Get changed" : "Choose";
            if (GUI.Button(new Rect(box.xMax - 300f, box.yMax - 90f, 280f, 76f), label, bt))
            {
                if (shown < full.Length) { t = 99f; return; }
                if (!last) { line++; t = 0f; return; }
                if (stage == 1) LookEditor.Show("Property desk: your gear back", () => Next(2, Gate, "", 0.5f));
                else { stage = 3; t = 0f; fadeTo = 0.6f; }
            }
        }

        void Finish(int crew)
        {
            if (crew >= 0) { Crews.Standing[crew] = Mathf.Max(Crews.Standing[crew], 20f); Crews.Join(crew); }
            else if (crew == -1) World.Toast("Head down, eyes open. Everyone's watching the new face.", 2);
            PlayerPrefs.SetInt(Key, 1); PlayerPrefs.Save();
            if (LookEditor.I != null) Destroy(LookEditor.I.gameObject);
            if (crew == -2) { Destroy(gameObject); return; }
            stage = 4; t = 0f; fade = 1f; fadeTo = 0f;
        }
    }
}
