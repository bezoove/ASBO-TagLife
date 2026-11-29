using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ASBO.Slice
{
    /// <summary>Furnishing: places pieces against the walls and in the open, avoiding doors, windows, stairs and each other, then adds what the household's habits leave lying about.</summary>
    public partial class HomeBuilder
    {
        readonly List<Rect>[] clear = { new List<Rect>(), new List<Rect>(), new List<Rect>() };
        readonly List<Rect>[] hard = { new List<Rect>(), new List<Rect>(), new List<Rect>() };
        MeshKit deco = new MeshKit(); readonly HashSet<Room> skip = new HashSet<Room>();
        public static bool PinchCheck = true;
        /// <summary>A solid's yaw slot set to this marks it as furniture (its collider goes on the furniture layer the camera ignores).</summary>
        public const float FurnMark = 999f;
        void HardRect(int lv, Rect fp) { hard[lv].Add(fp); cutBase[lv] = -1; }
        Material wood, wood2, metal, black, ceramic, worktop, fabric, lino;
        public float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        bool Chance(double p) => rng.NextDouble() < p;

        static Material FlatM(Color c, float smooth, float metal)
        {
            string key = "fm|" + c.ToString() + smooth + metal; if (mats.TryGetValue(key, out var m) && m != null) return m; // (a rebuild can destroy cached materials)
            m = Gfx.Mat(c, null, smooth, metal); MeshKit.Tile[m] = 1f; mats[key] = m; return m;
        }
        Material Fab(Color c) => Surf("fabric_wool", 0.6f, c, 0.1f);
        // ---- for the modelled pieces (Fixtures): the common slots
        static Material Chrome => FlatM(new Color(0.78f, 0.8f, 0.83f), 0.92f, 1f);
        static Material Gloss(Color c) => FlatM(c, 0.85f, 0f);
        static Material ScreenM => FlatM(new Color(0.015f, 0.018f, 0.025f), 0.95f, 0f);
        static Material GlassM => FlatM(new Color(0.55f, 0.66f, 0.7f), 0.95f, 0.2f);
        bool Fx(string name, System.Func<string, Material> m, float x = 0f, float y = 0f, float z = 0f, float sx = 1f, float sy = 1f, float sz = 1f, bool mirror = false)
            => Fixtures.Draw(furn, name, m, new Vector3(x, y, z), new Vector3(sx, sy, sz), 0f, mirror);
        Material Common(string slot)
        {
            switch (slot)
            {
                case "ceramic": return ceramic; case "chrome": return Chrome; case "glass": return GlassM; case "screen": return ScreenM;
                case "seat": case "panel": case "white": return Gloss(new Color(0.94f, 0.94f, 0.93f));
                case "trim": return FlatM(new Color(0.45f, 0.46f, 0.48f), 0.5f, 0.3f); case "hob": return Gloss(new Color(0.03f, 0.03f, 0.035f));
                case "plastic": return Gloss(new Color(0.06f, 0.06f, 0.07f)); case "wood": case "frame": return wood; case "leg": return H.era >= 3 ? black : wood2;
                case "metal": return black; case "shade": return Fab(new Color(0.92f, 0.87f, 0.74f)); case "pot": return CotMats.terracotta; case "leaf": return CotMats.leaf;
                case "sheet": case "pillow": return Fab(new Color(0.95f, 0.95f, 0.92f));
                default: return wood;
            }
        }

        void InitClear()
        {
            foreach (var w in walls)
                foreach (var g in w.gaps)
                {
                    // room to step through and turn: deep enough that pieces either side can't pinch the way in shut
                    Rect q = w.axis == 'u' ? new Rect(g.c - g.w / 2 - 0.05f, w.at - 1.35f, g.w + 0.1f, 2.7f) : new Rect(w.at - 1.35f, g.c - g.w / 2 - 0.05f, 2.7f, g.w + 0.1f);
                    clear[w.lv].Add(q);
                }
            if (!flat) clear[0].Add(new Rect(2.15f, D1 - 0.95f, 1.0f, 0.95f));        // back door swing
            foreach (var v in voids) clear[v.lv].Add(new Rect(v.r.x - 0.2f, v.r.y - 0.2f, v.r.width + 0.4f, v.r.height + 0.4f));
            for (int l = 0; l < 3; l++) foreach (var b in blocks[l]) clear[l].Add(new Rect(b.x - 0.05f, b.y - 0.05f, b.width + 0.1f, b.height + 0.1f));
            // the stairs' landings need room to move
            if (!flat) { clear[0].Add(new Rect(4.3f, 3.4f, 0.9f, 1.1f)); clear[1].Add(new Rect(U0, D0, 1.4f, 1.4f)); clear[1].Add(new Rect(3.3f, D0, 1.9f, 1.0f)); clear[2].Add(new Rect(U0, 4.0f, 1.2f, 1.0f)); }
        }

        Rect Inner(Room r)
        {
            float a = Mathf.Abs(r.u0 - U0) < 0.01f ? 0f : 0.09f, b = Mathf.Abs(r.u1 - U1) < 0.01f ? 0f : 0.09f, c = Mathf.Abs(r.d0 - D0) < 0.01f ? 0f : 0.09f, d = Mathf.Abs(r.d1 - D1) < 0.01f ? 0f : 0.09f;
            return Rect.MinMaxRect(r.u0 + a, r.d0 + c, r.u1 - b, r.d1 - d);
        }

        bool Ok(Room r, Rect fp, float h, char wall, float pad)
        {
            var inn = Inner(r);
            if (fp.xMin < inn.xMin - 0.005f || fp.xMax > inn.xMax + 0.005f || fp.yMin < inn.yMin - 0.005f || fp.yMax > inn.yMax + 0.005f) return false;
            var big = new Rect(fp.x - pad, fp.y - pad, fp.width + pad * 2, fp.height + pad * 2);
            foreach (var t in r.taken) if (t.Overlaps(big)) return false;
            foreach (var c in clear[r.lv]) if (c.Overlaps(fp)) return false;
            foreach (var w in wins) if (w.lv == r.lv && wall == w.Side && h > w.sill - 0.02f && ((wall == 'F' || wall == 'B') ? fp.xMax > w.u0 && fp.xMin < w.u1 : fp.yMax > w.u0 && fp.yMin < w.u1)) return false;
            if (wall == 'x') foreach (var w in wins) if (w.lv == r.lv) { }
            return true;
        }

        struct Cand { public Rect fp; public float cu, cd, fu, fd; public char wall; }

        /// <summary>Put a piece with its back to a wall (walls: F front, B back, L left, R right; tried in the order given). Returns true if it fitted.</summary>
        public bool Put(Room r, float w, float dep, float h, string sides, System.Action draw, string kind = null, string label = null, string tag = null, bool hidden = false, float pad = 0.03f, bool corner = false, bool collide = true, float seat = 0f)
        {
            var inn = Inner(r); var list = new List<Cand>();
            foreach (char ch in sides)
            {
                var mine = new List<Cand>();
                if (ch == 'F' || ch == 'B')
                    for (float c = inn.xMin + w / 2; c <= inn.xMax - w / 2 + 0.001f; c += 0.1f)
                    {
                        float cd = ch == 'F' ? inn.yMin + dep / 2 : inn.yMax - dep / 2;
                        mine.Add(new Cand { fp = new Rect(c - w / 2, cd - dep / 2, w, dep), cu = c, cd = cd, fu = 0f, fd = ch == 'F' ? 1f : -1f, wall = ch });
                    }
                else
                    for (float c = inn.yMin + w / 2; c <= inn.yMax - w / 2 + 0.001f; c += 0.1f)
                    {
                        float cu = ch == 'L' ? inn.xMin + dep / 2 : inn.xMax - dep / 2;
                        mine.Add(new Cand { fp = new Rect(cu - dep / 2, c - w / 2, dep, w), cu = cu, cd = c, fu = ch == 'L' ? 1f : -1f, fd = 0f, wall = ch });
                    }
                mine.RemoveAll(q => !Ok(r, q.fp, h, q.wall, pad));
                if (mine.Count > 0) { list.AddRange(mine); if (!(sides.Length > 1 && Chance(0.35))) break; }
            }
            for (int tries = 0; tries < 10 && list.Count > 0; tries++)
            {
                int ix = corner ? (Chance(0.5) ? 0 : list.Count - 1) : rng.Next(list.Count); var pick = list[ix]; list.RemoveAt(ix);
                if (Commit(r, pick, w, dep, h, draw, kind, label, tag, hidden, collide, seat)) return true;
            }
            return false;
        }

        bool Commit(Room r, Cand c, float w, float dep, float h, System.Action draw, string kind, string label, string tag, bool hidden, bool collide, float seat)
        {
            if (collide && h > 0.35f)
            {
                if (PinchCheck && cutBase[r.lv] < 0) { Connected(out _, r.lv); cutBase[r.lv] = cutCells[r.lv]; }
                hard[r.lv].Add(c.fp);
                // the piece must leave every room enterable and not wall off more than a hand's width of floor
                if (!Connected(out _, r.lv) || PinchCheck && cutCells[r.lv] - cutBase[r.lv] > 8) { hard[r.lv].RemoveAt(hard[r.lv].Count - 1); return false; }
                cutBase[r.lv] = cutCells[r.lv];
            }
            lastCand = c; lastWall = c.wall; r.taken.Add(c.fp);
            curRoom = r; furn.Push(P(c.cu, Y[r.lv], c.cd), WorldYaw(c.fu, c.fd)); draw(); furn.Pop(); curRoom = null;
            if (collide && h > 0.05f) solids.Add((P(c.cu, Y[r.lv] + h / 2, c.cd), new Vector3(c.fp.width, h, c.fp.height), FurnMark)); // furniture: stops you, not the camera
            if (kind != null) AddSpot(r, kind, label, tag, c.cu, c.cd, Y[r.lv], c.fu, c.fd, hidden, seat);
            return true;
        }

        /// <summary>A piece in the open (tables, beds in the middle): near the wanted point, as close as it fits.</summary>
        public bool PutAt(Room r, float pu, float pd, float w, float dep, float h, bool alongU, System.Action draw, string kind = null, string label = null, string tag = null, bool hidden = false, float pad = 0.05f, float seat = 0f)
        {
            var inn = Inner(r); var cands = new List<(float dist, Cand c)>();
            for (float u = inn.xMin; u <= inn.xMax; u += 0.1f)
                for (float d = inn.yMin; d <= inn.yMax; d += 0.1f)
                {
                    float ex = alongU ? w : dep, ez = alongU ? dep : w; var fp = new Rect(u - ex / 2, d - ez / 2, ex, ez);
                    if (!Ok(r, fp, h, 'x', pad)) continue;
                    var cd = new Cand { fp = fp, cu = u, cd = d, fu = alongU ? 0f : 1f, fd = alongU ? 1f : 0f, wall = 'x' };
                    cands.Add(((u - pu) * (u - pu) + (d - pd) * (d - pd), cd));
                }
            cands.Sort((a, b) => a.dist.CompareTo(b.dist));
            for (int i = 0, tries = 0; i < cands.Count && tries < 6; i += 3, tries++) if (Commit(r, cands[i].c, w, dep, h, draw, kind, label, tag, hidden, true, seat)) return true;
            return false;
        }

        /// <summary>Small stuff on the floor: anywhere free, any way round.</summary>
        // ------------------------------------------------------------------ bought-in pieces (StoreKit): dropped in where the boxes used to be drawn
        Room curRoom; int storeN;
        /// <summary>A bought-in piece of kind cat at (x, y, z) in the current item frame, fitted inside fit; false if none in this build.</summary>
        GameObject StoreGo(string cat, Vector3 fit, float x = 0f, float y = 0f, float z = 0f, float yaw = 0f, bool upToSize = false)
        {
            if (!StoreKit.Has(cat)) return null;
            var go = StoreKit.Place(StoreKit.Holder(root), cat, furn.M * Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one), fit, rng, H != null ? H.era : -1, upToSize);
            if (go != null) go.name = cat + "_" + (storeN++);
            return go;
        }
        bool Store(string cat, Vector3 fit, float x = 0f, float y = 0f, float z = 0f, float yaw = 0f) => StoreGo(cat, fit, x, y, z, yaw) != null;
        /// <summary>A valuable you can see and nick (laptop, console, guitar): placed, with a "nick" spot on it worth about value.</summary>
        void Valuable(string cat, string what, float value, Vector3 fit, float x, float y, float z, float yaw = 0f)
        {
            var go = StoreGo(cat, fit, x, y, z, yaw); if (go == null || curRoom == null) return;
            Vector3 at = furn.M.MultiplyPoint3x4(new Vector3(x, 0f, z)); at.y = Y[curRoom.lv];
            home.spots.Add(new Home.SpotRec { kind = "nick", label = "Nick the " + what, tag = "nick:" + what + ":" + value.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + go.name, pos = at, yaw = 0f, room = curRoom.idx, lv = curRoom.lv, hidden = false });
        }

        void Scatter(Room r, float w, float dep, float h, System.Action<float> draw, int tries = 14)
        {
            var inn = Inner(r);
            for (int t = 0; t < tries; t++)
            {
                float u = R(inn.xMin + w / 2, inn.xMax - w / 2), d = R(inn.yMin + dep / 2, inn.yMax - dep / 2); float yaw = R(0f, 360f);
                var fp = new Rect(u - w / 2, d - dep / 2, w, dep);
                if (!Ok(r, fp, h, 'x', 0.02f)) continue;
                r.taken.Add(fp);
                curRoom = r; furn.Push(P(u, Y[r.lv], d), yaw); draw(yaw); furn.Pop(); curRoom = null;
                return;
            }
        }

        public void AddSpot(Room r, string kind, string label, string tag, float u, float d, float y, float fu, float fd, bool hidden = false, float seat = 0f)
        {
            home.spots.Add(new Home.SpotRec { kind = kind, label = label, tag = tag, pos = P(u, y, d), yaw = WorldYaw(fu, fd), room = r.idx, lv = r.lv, hidden = hidden, h = seat });
        }

        // ------------------------------------------------------------------ small drawing helpers (item frame: origin floor centre, front towards +z)
        void B(Material m, float x, float y, float z, float w, float h, float d) { furn.BoxB(m, new Vector3(x, y, z), new Vector3(w, h, d)); }
        void Cy(Material m, float x, float y, float z, float rad, float h, int seg = 10) { furn.Cyl(m, new Vector3(x, y, z), rad, h, seg); }

        // ------------------------------------------------------------------ furniture
        void Sofa(float w, Material m, bool corner = false)
        {
            if (w >= 1.3f ? Store("sofa", new Vector3(w, 1.05f, 0.98f)) : Store("armchair", new Vector3(w, 1.15f, 0.98f))) return;
            var cush = Fab(Shade(H.sofa, 1.08f)); var leg = H.era >= 3 ? black : wood2;
            System.Func<string, Material> mm = sl => sl == "fabric" ? m : sl == "cushion" ? cush : sl == "leg" ? leg : Common(sl);
            if (Fixtures.Has("sofa_base"))
            {
                // modelled: two arms, the base and back stretched to the width between them, a seat and back cushion per place
                float inner = Mathf.Max(0.5f, w - 0.36f); int n = Mathf.Max(1, Mathf.RoundToInt(inner / 0.62f)); float cw = inner / n;
                Fx("sofa_arm", mm, -w / 2 + 0.09f); Fx("sofa_arm", mm, w / 2 - 0.09f, 0, 0, 1, 1, 1, true);
                Fx("sofa_base", mm, 0, 0, 0, inner); Fx("sofa_feet", mm, 0, 0, 0, w / 1.0f * 0.9f);
                for (int i = 0; i < n; i++) { float x = -inner / 2 + cw * (i + 0.5f); Fx("sofa_seat", mm, x, 0, 0, cw); Fx("sofa_back", mm, x, 0, 0, cw); }
                if (H.era >= 2 && Chance(0.7)) furn.Push(new Vector3(-w / 2 + 0.38f, 0.5f, -0.12f), 12f); else return;
                Fixtures.Draw(furn, "throw_cushion", sl => Fab(Color.Lerp(H.sofa, H.bedding, 0.6f)), Vector3.zero, Vector3.one, 0f); furn.Pop();
                return;
            }
            B(m, 0, 0.1f, 0, w, 0.32f, 0.88f); B(m, 0, 0.42f, -0.34f, w, 0.45f, 0.2f);
            B(m, -w / 2 + 0.09f, 0.42f, 0.02f, 0.18f, 0.2f, 0.76f); B(m, w / 2 - 0.09f, 0.42f, 0.02f, 0.18f, 0.2f, 0.76f);
        }
        void Armchair(Material m) { Sofa(0.95f, m); }
        void TvUnit(float w)
        {
            if (H.era <= 1 && Chance(0.8))
            {   // a tube telly on a stand
                B(wood, 0, 0f, 0f, w * 0.7f, 0.5f, 0.5f);
                if (!Fx("tv_crt", Common, 0, 0.5f, 0.02f)) { B(black, 0, 0.5f, 0.02f, 0.62f, 0.5f, 0.46f); B(ScreenM, 0, 0.55f, 0.25f, 0.5f, 0.38f, 0.02f); }
            }
            else
            {
                B(H.era >= 3 ? wood2 : wood, 0, 0f, 0f, w, 0.45f, 0.42f);
                float tw = Mathf.Min(1.1f, w - 0.1f);
                if (!Fx("tv_flat", Common, 0, 0.45f, 0.02f, tw / 1.1f, tw / 1.1f, 1f)) { B(black, 0, 0.55f, 0.02f, tw, 0.62f, 0.05f); B(ScreenM, 0, 0.57f, 0.05f, tw - 0.06f, 0.56f, 0.012f); }
                if (H.gamer && StoreKit.Has("console")) Valuable("console", "games console", 90f, new Vector3(0.34f, 0.32f, 0.3f), w * 0.3f, 0.45f, 0.02f);
                else if (H.gamer) B(black, w * 0.3f, 0.2f, 0.2f, 0.28f, 0.06f, 0.22f);
            }
        }
        void CoffeeTable()
        {
            if (Store("coffee_table", new Vector3(1.05f, 0.55f, 0.6f))) return;
            var top = H.era >= 3 ? FlatM(new Color(0.5f, 0.6f, 0.62f, 1f), 0.9f, 0f) : wood;
            B(top, 0, 0.38f, 0, 1.0f, 0.04f, 0.5f);
            foreach (float x in new[] { -0.45f, 0.45f }) foreach (float z in new[] { -0.2f, 0.2f }) B(black, x, 0f, z, 0.04f, 0.38f, 0.04f);
            if (H.era <= 1) B(wood, 0, 0.1f, 0, 0.9f, 0.02f, 0.42f);
        }
        void Sideboard(float w) { if (Store("sideboard", new Vector3(w, 1.0f, 0.5f))) return; B(wood, 0, 0.05f, 0, w, 0.8f, 0.44f); B(black, 0, 0f, 0, w - 0.1f, 0.05f, 0.38f); for (int i = 0; i < 3; i++) { float x = -w / 3 + i * w / 3; B(Shade(wood.color, 0.8f).Mat(), x, 0.12f, 0.221f, w / 3 - 0.05f, 0.62f, 0.012f); B(CotMats.brass, x + 0.1f, 0.5f, 0.23f, 0.03f, 0.03f, 0.02f); } B(wood, 0, 0.85f, 0, w + 0.04f, 0.03f, 0.47f); }
        void Bookcase(float w, float hgt = 1.8f)
        {
            if (Store("display_cabinet", new Vector3(w, hgt + 0.15f, 0.45f))) return;
            B(wood, -w / 2 + 0.01f, 0f, 0f, 0.02f, hgt, 0.3f); B(wood, w / 2 - 0.01f, 0f, 0f, 0.02f, hgt, 0.3f); B(wood, 0, 0f, -0.14f, w, hgt, 0.02f);
            for (float y = 0.05f; y < hgt; y += 0.35f) { B(wood, 0, y, 0, w - 0.02f, 0.025f, 0.3f); if (y < hgt - 0.3f) B(CotMats.books, 0, y + 0.025f, 0.0f, w - 0.1f, 0.28f, 0.22f); }
            B(wood, 0, hgt - 0.02f, 0, w, 0.025f, 0.3f);
        }
        void Shelving(float w, float hgt, bool boxes)
        {
            B(metal, -w / 2 + 0.02f, 0f, 0f, 0.04f, hgt, 0.4f); B(metal, w / 2 - 0.02f, 0f, 0f, 0.04f, hgt, 0.4f);
            for (float y = 0.2f; y < hgt; y += 0.45f)
            {
                B(wood, 0, y, 0, w, 0.03f, 0.4f);
                if (boxes) for (float x = -w / 2 + 0.2f; x < w / 2 - 0.2f; x += 0.35f) B(Flat(new Color(R(0.45f, 0.7f), R(0.35f, 0.55f), R(0.2f, 0.35f))), x, y + 0.03f, 0f, R(0.22f, 0.32f), R(0.15f, 0.32f), 0.3f);
            }
        }
        void DiningTable(float w, float d, int chairs, float h = 0.76f)
        {
            if (Store("dining_table", new Vector3(w, h + 0.12f, d))) return;
            var top = H.era >= 2 ? FlatM(new Color(0.85f, 0.85f, 0.83f), 0.6f, 0f) : wood;
            B(top, 0, h - 0.04f, 0, w, 0.04f, d); foreach (float x in new[] { -w / 2 + 0.06f, w / 2 - 0.06f }) foreach (float z in new[] { -d / 2 + 0.06f, d / 2 - 0.06f }) B(wood, x, 0f, z, 0.05f, h - 0.04f, 0.05f);
        }
        void Chair(float yawOff = 0f)
        {
            if (Store("dining_chair", new Vector3(0.52f, 1.15f, 0.58f))) return;
            var seat = H.era <= 1 ? Fab(H.curtain) : Fab(Shade(H.sofa, 0.9f));
            if (Fx("chair", sl => sl == "cushion" ? seat : Common(sl))) return;
            B(wood, 0, 0.42f, 0, 0.42f, 0.04f, 0.42f); B(wood, 0, 0.46f, -0.19f, 0.42f, 0.4f, 0.03f);
            foreach (float x in new[] { -0.18f, 0.18f }) foreach (float z in new[] { -0.18f, 0.18f }) B(wood, x, 0f, z, 0.035f, 0.42f, 0.035f);
        }
        void StandardLamp() { if (Fx("lamp_standard", Common)) return; Cy(black, 0, 0, 0, 0.12f, 0.02f); Cy(black, 0, 0.02f, 0, 0.012f, 1.45f, 6); furn.Cyl(Fab(new Color(0.9f, 0.85f, 0.7f)), new Vector3(0, 1.38f, 0), 0.17f, 0.24f, 10, false, 0.12f); }
        void Plant(float h = 0.9f) { if (Fx("plant", Common, 0, 0, 0, 1.1f, h / 0.75f, 1.1f)) return; Cy(CotMats.terracotta, 0, 0, 0, 0.15f, 0.3f); Cy(CotMats.soil, 0, 0.28f, 0, 0.13f, 0.03f); furn.Sphere(CotMats.leaf, new Vector3(0, 0.3f + h * 0.5f, 0), new Vector3(0.28f, h * 0.45f, 0.28f), 8, 5); }
        void Radiator(float w = 0.9f) { if (Fx("radiator", Common, 0, 0, 0.03f, w)) return; B(Flat(new Color(0.95f, 0.95f, 0.93f), 0.5f), 0, 0.15f, 0.03f, w, 0.55f, 0.07f); }
        void FireplaceOld() { B(wood, 0, 0f, 0, 1.2f, 1.0f, 0.2f); B(black, 0, 0.1f, 0.05f, 0.55f, 0.55f, 0.1f); B(CotMats.brass, 0, 0.1f, 0.09f, 0.5f, 0.05f, 0.04f); B(wood, 0, 1.0f, 0.02f, 1.35f, 0.05f, 0.28f); B(Flat(new Color(0.9f, 0.5f, 0.2f)), 0, 0.2f, 0.1f, 0.4f, 0.3f, 0.02f); }
        void Rug(Room r, float cu, float cd, float w, float d, Material m)
        {
            if (StoreKit.Has("rug"))
            {
                furn.Push(P(cu, Y[r.lv] + 0.003f, cd), 0f); var g = StoreGo("rug", new Vector3(w, 0.06f, d), 0, 0, 0, 0f, true); furn.Pop();
                if (g != null) return;
            }
            // flat rugs lie under the furniture: no footprint, drawn first
            Bx(furn, m, cu - w / 2, cu + w / 2, Y[r.lv], Y[r.lv] + 0.012f, cd - d / 2, cd + d / 2);
        }
        void Bed(float w, bool bunk, bool cot, Color bedc)
        {
            float L = cot ? 1.2f : 2.0f; float hw = cot ? 0.65f : w;
            var frame = H.era >= 3 ? black : wood; var bed = Fab(bedc); var pil = Fab(new Color(0.95f, 0.95f, 0.92f));
            if (!cot && Fixtures.Has("bed_base"))
            {
                // modelled: base and headboard, a soft-edged mattress, a duvet that drapes over the sides, plumped pillows
                System.Func<string, Material> mm = sl => sl == "frame" ? frame : sl == "duvet" ? bed : sl == "sheet" || sl == "pillow" ? pil : Common(sl);
                void Layer(float y0) { Fx("bed_base", mm, 0, y0, 0, hw); Fx("bed_mattress", mm, 0, y0, 0, hw); Fx("bed_duvet", mm, 0, y0, 0, hw); }
                Layer(0f);
                if (w > 1.2f) { Fx("pillow", mm, -hw / 4, 0.5f, -L / 2 + 0.3f, (hw / 2 - 0.08f) / 0.62f); Fx("pillow", mm, hw / 4, 0.5f, -L / 2 + 0.3f, (hw / 2 - 0.08f) / 0.62f); }
                else Fx("pillow", mm, 0, 0.5f, -L / 2 + 0.3f, (hw - 0.16f) / 0.62f);
                if (bunk)
                {
                    furn.Push(new Vector3(0, 1.05f, 0)); Layer(0f); Fx("pillow", mm, 0, 0.5f, -L / 2 + 0.3f, (hw - 0.16f) / 0.62f); furn.Pop();
                    foreach (float x in new[] { -hw / 2 + 0.03f, hw / 2 - 0.03f }) foreach (float z in new[] { -L / 2 + 0.03f, L / 2 - 0.03f }) B(frame, x, 0.2f, z, 0.05f, 1.6f, 0.05f);
                    for (int k = 0; k < 5; k++) B(frame, hw / 2 - 0.03f, 0.25f + k * 0.25f, L / 2 - 0.15f, 0.03f, 0.03f, 0.35f);
                }
                return;
            }
            // head at -z, foot towards +z
            B(frame, 0, 0.1f, 0, hw, 0.2f, L); B(bed, 0, 0.3f, 0.02f, hw - 0.04f, 0.2f, L - 0.06f); B(frame, 0, 0f, -L / 2 + 0.04f, hw, 1.0f, 0.06f);
            if (!cot) { B(pil, -hw / 4, 0.5f, -L / 2 + 0.3f, hw / 2 - 0.1f, 0.12f, 0.35f); if (w > 1.2f) B(pil, hw / 4, 0.5f, -L / 2 + 0.3f, hw / 2 - 0.1f, 0.12f, 0.35f); B(Fab(Shade(bedc, 0.85f)), 0, 0.5f, 0.35f, hw - 0.06f, 0.06f, L * 0.55f); }
            else { B(frame, -hw / 2, 0.3f, 0, 0.03f, 0.55f, L); B(frame, hw / 2, 0.3f, 0, 0.03f, 0.55f, L); B(frame, 0, 0.3f, L / 2, hw, 0.55f, 0.03f); }
        }
        void Wardrobe(float w, bool mirror)
        {
            if (Store("wardrobe", new Vector3(w, 2.15f, 0.62f))) return;
            B(wood, 0, 0f, 0, w, 1.95f, 0.58f); B(Shade(wood.color, 0.82f).Mat(), -w / 4, 0.05f, 0.295f, w / 2 - 0.03f, 1.8f, 0.012f); B(Shade(wood.color, 0.82f).Mat(), w / 4, 0.05f, 0.295f, w / 2 - 0.03f, 1.8f, 0.012f);
            if (mirror) B(FlatM(new Color(0.75f, 0.8f, 0.82f), 0.95f, 0.6f), w / 4, 0.2f, 0.302f, w / 2 - 0.12f, 1.5f, 0.006f);
            B(CotMats.brass, -0.03f, 0.95f, 0.31f, 0.02f, 0.14f, 0.02f); B(CotMats.brass, 0.03f, 0.95f, 0.31f, 0.02f, 0.14f, 0.02f);
        }
        void Drawers(float w, float h = 0.85f) { if (Store("drawers", new Vector3(w, h + 0.35f, 0.5f))) return; B(wood, 0, 0f, 0, w, h, 0.46f); for (int i = 0; i < 4; i++) { B(Shade(wood.color, 0.85f).Mat(), 0, 0.06f + i * (h - 0.1f) / 4, 0.235f, w - 0.06f, (h - 0.14f) / 4 - 0.01f, 0.01f); B(CotMats.brass, 0, 0.06f + i * (h - 0.1f) / 4 + 0.08f, 0.25f, 0.1f, 0.02f, 0.02f); } }
        void Bedside() { if (Store("bedside", new Vector3(0.46f, 0.66f, 0.42f))) { Fx("lamp_table", Common, 0.08f, 0.6f, -0.05f); if (Chance(0.25)) Valuable("laptop", "laptop", 120f, new Vector3(0.34f, 0.25f, 0.3f), -0.06f, 0.6f, 0.02f, R(-20f, 20f)); return; } B(wood, 0, 0f, 0, 0.42f, 0.52f, 0.38f); B(Shade(wood.color, 0.85f).Mat(), 0, 0.28f, 0.19f, 0.36f, 0.18f, 0.01f); if (Fx("lamp_table", Common, 0.08f, 0.52f, -0.05f)) return; Cy(black, 0.08f, 0.52f, -0.05f, 0.05f, 0.02f); Cy(black, 0.08f, 0.54f, -0.05f, 0.012f, 0.18f, 6); furn.Cyl(Fab(new Color(0.9f, 0.85f, 0.7f)), new Vector3(0.08f, 0.68f, -0.05f), 0.1f, 0.14f, 10, false, 0.07f); }
        void Desk(bool pc)
        {
            if (Store("desk", new Vector3(1.25f, 0.85f, 0.66f)))
            {
                float top = 0.76f;
                if (pc) Fx("monitor", Common, -0.15f, top, -0.18f); else Valuable("laptop", "laptop", 150f, new Vector3(0.36f, 0.26f, 0.3f), -0.2f, top, 0.0f, R(-15f, 15f));
                return;
            }
            B(wood, 0, 0.7f, 0, 1.2f, 0.04f, 0.6f); B(wood, -0.55f, 0f, 0, 0.04f, 0.7f, 0.55f); B(wood, 0.55f, 0f, 0, 0.04f, 0.7f, 0.55f);
            if (pc) { B(black, -0.15f, 0.74f, -0.2f, 0.58f, 0.36f, 0.03f); B(FlatM(new Color(0.1f, 0.12f, 0.2f), 0.9f, 0f), -0.15f, 0.76f, -0.18f, 0.54f, 0.32f, 0.01f); B(black, 0.35f, 0.74f, -0.1f, 0.2f, 0.42f, 0.4f); B(Flat(new Color(0.9f, 0.1f, 0.5f)), 0.35f, 0.74f, 0.1f, 0.19f, 0.01f, 0.01f); B(black, -0.15f, 0.74f, 0.1f, 0.42f, 0.015f, 0.14f); }
            else { B(Flat(new Color(0.9f, 0.9f, 0.9f)), -0.3f, 0.74f, 0f, 0.3f, 0.02f, 0.4f); B(Flat(new Color(0.2f, 0.3f, 0.6f)), 0.3f, 0.74f, 0.05f, 0.2f, 0.12f, 0.28f); }
        }
        void OfficeChair() { if (Fx("office_chair", sl => sl == "cushion" ? Fab(new Color(0.12f, 0.12f, 0.14f)) : Common(sl))) return; Cy(black, 0, 0f, 0, 0.25f, 0.05f, 6); Cy(black, 0, 0.05f, 0, 0.025f, 0.4f, 6); B(black, 0, 0.45f, 0, 0.45f, 0.08f, 0.45f); B(black, 0, 0.5f, -0.2f, 0.42f, 0.5f, 0.06f); }
        void Bath(bool shower)
        {
            if (!shower) { if (Fx("bath", Common)) return; B(ceramic, 0, 0f, 0, 0.72f, 0.56f, 1.7f); B(FlatM(new Color(0.85f, 0.9f, 0.95f), 0.9f, 0f), 0, 0.5f, 0, 0.58f, 0.04f, 1.56f); }
            else { if (Fx("shower", Common)) return; B(ceramic, 0, 0f, 0, 0.9f, 0.08f, 0.9f); }
        }
        void Toilet(bool cistern = true) { if (Fx("toilet", sl => sl == "seat" ? (H.era <= 1 && Chance(0.3) ? Gloss(new Color(0.55f, 0.38f, 0.22f)) : Gloss(new Color(0.96f, 0.96f, 0.95f))) : Common(sl))) return; B(ceramic, 0, 0f, 0.05f, 0.36f, 0.4f, 0.5f); B(ceramic, 0, 0.35f, -0.2f, 0.4f, 0.4f, 0.18f); }
        void Basin() { if (Fx("basin", Common)) return; B(ceramic, 0, 0f, 0, 0.14f, 0.8f, 0.14f); B(ceramic, 0, 0.8f, 0, 0.55f, 0.12f, 0.42f); }
        void MirrorCab() { B(wood, 0, 1.2f, 0, 0.5f, 0.6f, 0.14f); B(FlatM(new Color(0.8f, 0.85f, 0.88f), 0.95f, 0.6f), 0, 1.22f, 0.072f, 0.46f, 0.56f, 0.006f); }
        void Fridge(float h = 1.75f, bool tall = true) { if (Fx("fridge", Common, 0, 0, 0, 1f, h / 1.75f, 1f)) return; B(Flat(new Color(0.93f, 0.93f, 0.95f), 0.6f), 0, 0f, 0, 0.6f, h, 0.63f); }
        void Washer() { if (Fx("washer", Common)) return; B(Flat(new Color(0.94f, 0.94f, 0.95f), 0.6f), 0, 0f, 0, 0.6f, 0.85f, 0.58f); }
        void Cooker() { if (Fx("cooker", Common)) return; B(Flat(new Color(0.9f, 0.9f, 0.9f), 0.5f), 0, 0f, 0, 0.6f, 0.9f, 0.6f); B(black, 0, 0.9f, 0, 0.6f, 0.02f, 0.6f); }
        void KitchenUnit(float w, bool sink)
        {
            B(wood, 0, 0.1f, 0, w, 0.77f, 0.56f); B(black, 0, 0f, 0.03f, w - 0.02f, 0.1f, 0.5f); B(worktop, 0, 0.87f, 0.01f, w + 0.01f, 0.04f, 0.62f);
            // a shaker door per 0.5 m: frame and a recessed panel, a bar handle
            int nd = Mathf.Max(1, Mathf.RoundToInt(w / 0.5f)); float dw = w / nd; var door = Shade(wood.color, 0.9f).Mat();
            for (int i = 0; i < nd; i++)
            {
                float x = -w / 2 + dw * (i + 0.5f);
                B(door, x, 0.12f, 0.285f, dw - 0.01f, 0.72f, 0.018f); B(Shade(wood.color, 0.78f).Mat(), x, 0.2f, 0.29f, dw - 0.13f, 0.56f, 0.018f);
                B(Chrome, x + (i % 2 == 0 ? dw / 2 - 0.07f : -dw / 2 + 0.07f), 0.58f, 0.3f, 0.015f, 0.16f, 0.025f);
            }
            if (sink && Chance(0.6)) Store("dish_rack", new Vector3(0.45f, 0.45f, 0.36f), w / 2 - 0.25f, 0.91f, -0.05f, 90f);
            if (sink) { B(Chrome, 0, 0.9f, 0.02f, 0.5f, 0.012f, 0.4f); B(FlatM(new Color(0.55f, 0.56f, 0.58f), 0.8f, 1f), 0, 0.78f, 0.02f, 0.44f, 0.12f, 0.34f); furn.Cyl(Chrome, new Vector3(0, 0.91f, -0.22f), 0.02f, 0.26f, 10); B(Chrome, 0, 1.15f, -0.2f, 0.024f, 0.024f, 0.2f); }
            else if (Chance(0.35)) Fx("kettle", sl => Gloss(H.era >= 3 ? new Color(0.85f, 0.85f, 0.86f) : new Color(0.92f, 0.92f, 0.9f)), R(-w / 2 + 0.15f, w / 2 - 0.15f), 0.91f, -0.08f);
            else if (Chance(0.3) && w >= 0.55f) Fx("microwave", Common, 0, 0.91f, -0.08f);
        }
        void WallUnit(float w) { B(wood, 0, 1.45f, 0.12f, w, 0.7f, 0.3f); B(Shade(wood.color, 0.82f).Mat(), 0, 1.47f, 0.272f, w - 0.04f, 0.66f, 0.01f); }
        void Workbench() { if (Store("workbench", new Vector3(1.7f, 1.0f, 0.75f))) return; B(wood, 0, 0.82f, 0, 1.6f, 0.05f, 0.6f); B(wood, -0.7f, 0f, 0, 0.06f, 0.82f, 0.55f); B(wood, 0.7f, 0f, 0, 0.06f, 0.82f, 0.55f); B(wood, 0, 0.3f, 0, 1.4f, 0.03f, 0.5f); B(metal, -0.5f, 0.87f, 0.1f, 0.14f, 0.12f, 0.12f); B(Flat(new Color(0.75f, 0.2f, 0.1f)), 0.3f, 0.87f, 0f, 0.3f, 0.06f, 0.1f); }
        void Freezer() { B(Flat(new Color(0.92f, 0.92f, 0.94f), 0.6f), 0, 0f, 0, 0.65f, 0.9f, 0.62f); B(CotMats.pewter, 0.25f, 0.55f, 0.32f, 0.02f, 0.2f, 0.02f); }
        void Bike() { var tyre = FlatM(new Color(0.05f, 0.05f, 0.05f), 0.3f, 0f); furn.CylX(tyre, new Vector3(0, 0.3f, 0.5f), 0.3f, 0.04f, 14); furn.CylX(tyre, new Vector3(0, 0.3f, -0.5f), 0.3f, 0.04f, 14); B(Flat(new Color(0.15f, 0.25f, 0.55f)), 0, 0.3f, 0, 0.04f, 0.04f, 1.0f); B(Flat(new Color(0.15f, 0.25f, 0.55f)), 0, 0.3f, 0.2f, 0.04f, 0.45f, 0.04f); B(black, 0, 0.78f, -0.3f, 0.2f, 0.04f, 0.1f); B(black, 0, 0.75f, 0.5f, 0.45f, 0.03f, 0.03f); }
        void Pile(Color c, float s) { B(Flat(c, 0.1f), 0, 0, 0, s, s * 0.35f, s * 0.8f); B(Flat(Shade(c, 1.15f), 0.1f), 0.03f, s * 0.3f, 0.02f, s * 0.7f, s * 0.2f, s * 0.6f); }
        void Bag(Color c) { if (Fx("binbag", sl => Gloss(c))) return; furn.Sphere(Flat(c, 0.6f), new Vector3(0, 0.22f, 0), new Vector3(0.22f, 0.24f, 0.2f), 8, 5); B(Flat(c, 0.6f), 0, 0.42f, 0, 0.05f, 0.1f, 0.05f); }
        void Guitar() { Valuable("guitar", "guitar", 60f, new Vector3(0.4f, 1.05f, 0.2f), 0, 0, 0); }
        void Trainers() { Fx("trainers", sl => sl == "sole" ? Flat(new Color(0.15f, 0.15f, 0.16f), 0.3f) : Flat(Color.HSVToRGB(R(0f, 1f), R(0f, 0.3f), R(0.6f, 0.95f)), 0.3f)); }
        void Magazines() { Fx("magazines", sl => Flat(new Color(R(0.6f, 0.95f), R(0.6f, 0.9f), R(0.5f, 0.85f)), 0.3f)); }
        void Pizza() { B(Flat(new Color(0.8f, 0.65f, 0.45f), 0.1f), 0, 0, 0, 0.36f, 0.03f, 0.36f); B(Flat(new Color(0.75f, 0.6f, 0.4f), 0.1f), 0.03f, 0.03f, 0.02f, 0.36f, 0.02f, 0.34f); }
        void Cans(int n) { for (int i = 0; i < n; i++) Cy(FlatM(new Color(R(0.4f, 0.8f), R(0.4f, 0.8f), R(0.4f, 0.9f)), 0.6f, 0.7f), R(-0.12f, 0.12f), 0, R(-0.12f, 0.12f), 0.033f, 0.12f, 8); }
        void Toys() { for (int i = 0; i < 4; i++) B(Flat(Color.HSVToRGB(R(0f, 1f), 0.75f, 0.9f), 0.5f), R(-0.25f, 0.25f), 0, R(-0.25f, 0.25f), R(0.08f, 0.18f), R(0.08f, 0.16f), R(0.08f, 0.18f)); }
        void Ashtray() { Cy(Flat(new Color(0.5f, 0.5f, 0.52f), 0.5f), 0, 0, 0, 0.07f, 0.02f); for (int i = 0; i < 3; i++) B(Flat(new Color(0.9f, 0.85f, 0.75f)), R(-0.04f, 0.04f), 0.02f, R(-0.04f, 0.04f), 0.01f, 0.01f, 0.05f); }
        void DogBed() { Cy(Fab(new Color(0.5f, 0.35f, 0.25f)), 0, 0, 0, 0.35f, 0.12f, 12); Cy(Fab(new Color(0.65f, 0.5f, 0.4f)), 0, 0.1f, 0, 0.28f, 0.03f, 12); Cy(FlatM(new Color(0.7f, 0.7f, 0.7f), 0.7f, 0.5f), 0.5f, 0, 0.1f, 0.1f, 0.05f, 8); }
        void Airer() { foreach (float x in new[] { -0.4f, 0.4f }) B(metal, x, 0f, 0, 0.03f, 0.9f, 0.5f); for (int i = 0; i < 5; i++) B(Flat(Color.HSVToRGB(R(0f, 1f), 0.35f, 0.9f), 0.05f), 0, 0.85f - i * 0.06f, 0, 0.85f, 0.04f, 0.5f - i * 0.02f); }
        /// <summary>Curtains or a blind on any window (flats have them on the side walls too).</summary>
        void Curtains(Win wn)
        {
            char sd = wn.Side; float y0 = Y[wn.lv] + wn.sill, y1 = Y[wn.lv] + wn.head;
            if (sd == 'F' || sd == 'B') { Curtains(wn.u0, wn.u1, y0, y1, sd == 'F', wn.lv); return; }
            float u = sd == 'L' ? U0 + 0.08f : U1 - 0.1f, a = wn.u0, b = wn.u1; var m = Fab(H.curtain);
            Bx(deco, black, u - 0.03f, u + 0.03f, y1 + 0.08f, y1 + 0.1f, a - 0.1f, b + 0.1f);
            float w = Mathf.Clamp((b - a) * 0.22f, 0.22f, 0.5f);
            if (H.era <= 2) { Bx(deco, m, u - 0.03f, u + 0.04f, y0 - 0.25f, y1 + 0.08f, a - 0.08f, a - 0.08f + w); Bx(deco, m, u - 0.03f, u + 0.04f, y0 - 0.25f, y1 + 0.08f, b + 0.08f - w, b + 0.08f); }
            else Bx(deco, Flat(new Color(0.88f, 0.88f, 0.86f), 0.1f), u - 0.015f, u + 0.015f, y1 - (y1 - y0) * 0.4f, y1 + 0.06f, a, b);
            if (H.era <= 1) Bx(deco, Flat(new Color(0.95f, 0.95f, 0.92f), 0.05f), sd == 'L' ? u + 0.008f : u - 0.012f, sd == 'L' ? u + 0.012f : u - 0.008f, y0, y0 + (y1 - y0) * 0.5f, a, b);
        }
        /// <summary>A point just inside a window, to find the room it belongs to.</summary>
        Vector2 WinIn(Win w) { char sd = w.Side; float m = (w.u0 + w.u1) * 0.5f; return sd == 'F' ? new Vector2(m, D0 + 0.3f) : sd == 'B' ? new Vector2(m, D1 - 0.3f) : sd == 'L' ? new Vector2(U0 + 0.3f, m) : new Vector2(U1 - 0.3f, m); }
        void Curtains(float u0, float u1, float y0, float y1, bool front, int lv)
        {
            float d = front ? D0 + 0.08f : D1 - 0.1f; var m = H.era <= 1 ? Fab(H.curtain) : Fab(H.curtain);
            float net = H.era == 0 ? 1f : H.era == 1 ? 0.6f : 0f;
            // pelmet rail and two drops
            Bx(deco, black, u0 - 0.1f, u1 + 0.1f, y1 + 0.08f, y1 + 0.1f, d - 0.03f, d + 0.03f);
            float w = Mathf.Clamp((u1 - u0) * 0.22f, 0.22f, 0.5f);
            if (H.era <= 2) { Bx(deco, m, u0 - 0.08f, u0 - 0.08f + w, y0 - 0.25f, y1 + 0.08f, d - 0.03f, d + 0.04f); Bx(deco, m, u1 + 0.08f - w, u1 + 0.08f, y0 - 0.25f, y1 + 0.08f, d - 0.03f, d + 0.04f); }
            else Bx(deco, Flat(new Color(0.88f, 0.88f, 0.86f), 0.1f), u0, u1, y1 - (y1 - y0) * 0.4f, y1 + 0.06f, d - 0.015f, d + 0.015f);   // roller blind, part down
            if (net > 0.5f) Bx(deco, Flat(new Color(0.95f, 0.95f, 0.92f), 0.05f), u0, u1, y0, y0 + (y1 - y0) * 0.5f, d - 0.012f, d - 0.008f);   // cafe nets on the bottom half
        }
    }

    static class MatExt
    {
        /// <summary>A material for a shade of an existing colour: used for door fronts a touch darker than the carcass.</summary>
        public static Material Mat(this Color c) => HomeBuilder.Flat(c, 0.4f);
    }
}
