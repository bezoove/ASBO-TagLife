using System.Collections.Generic;
using UnityEngine;

namespace ASBO.Slice
{
    /// <summary>
    /// How the player looks, as they made themselves in the look editor: male or female, the face and body shape (UMA DNA),
    /// what they're wearing in each wardrobe slot, skin, hair and eye colours, garment colours and accessories. Saved on the phone.
    /// </summary>
    [System.Serializable]
    public class PlayerLook
    {
        public bool male = true, set;
        public List<string> dnaKeys = new List<string>(); public List<float> dnaVals = new List<float>();
        public List<string> slots = new List<string>(), recipes = new List<string>();
        public Color skin = new Color(0.953f, 0.824f, 0.741f), hair = new Color(0.18f, 0.13f, 0.1f), eyes = new Color(0.3f, 0.35f, 0.4f);
        public List<string> tintKeys = new List<string>(); public List<Color> tintCols = new List<Color>();
        public List<string> acc = new List<string>();
        public bool Has => set;

        const string Key = "asbo.look";
        static PlayerLook cur;
        public static PlayerLook Current
        {
            get
            {
                if (cur != null) return cur;
                var j = PlayerPrefs.GetString(Key, ""); cur = string.IsNullOrEmpty(j) ? new PlayerLook() : JsonUtility.FromJson<PlayerLook>(j) ?? new PlayerLook();
                return cur;
            }
        }
        public void Save() { set = true; PlayerPrefs.SetString(Key, JsonUtility.ToJson(this)); PlayerPrefs.Save(); }

        public float Dna(string k, float d = 0.5f) { int i = dnaKeys.IndexOf(k); return i >= 0 ? dnaVals[i] : d; }
        public void SetDna(string k, float v) { int i = dnaKeys.IndexOf(k); if (i >= 0) dnaVals[i] = v; else { dnaKeys.Add(k); dnaVals.Add(v); } }
        public string Wearing(string slot) { int i = slots.IndexOf(slot); return i >= 0 ? recipes[i] : null; }
        public void Wear(string slot, string recipe) { int i = slots.IndexOf(slot); if (i >= 0) recipes[i] = recipe ?? ""; else { slots.Add(slot); recipes.Add(recipe ?? ""); } }
        public void Tint(string key, Color? c)
        {
            int i = tintKeys.IndexOf(key);
            if (c == null) { if (i >= 0) { tintKeys.RemoveAt(i); tintCols.RemoveAt(i); } return; }
            if (i >= 0) tintCols[i] = c.Value; else { tintKeys.Add(key); tintCols.Add(c.Value); }
        }
        public Dictionary<string, Color> Tints() { var d = new Dictionary<string, Color>(); for (int i = 0; i < tintKeys.Count; i++) d[tintKeys[i]] = tintCols[i]; return d; }

        /// <summary>The overlay-name word a garment's colour is matched on (what UMA calls the garment's overlay).</summary>
        public static string TintKey(string recipe)
        {
            if (string.IsNullOrEmpty(recipe)) return null; string n = recipe.ToLowerInvariant();
            foreach (var k in new[] { "hoodie", "tshirt", "sweater", "jacket", "dress", "top", "sweatpants", "sportpants", "pants_granit", "pants", "shorts", "skirt", "shoe" }) if (n.Contains(k)) return k;
            return null;
        }
    }
}
