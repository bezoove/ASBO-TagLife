using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ASBO.Slice
{
    /// <summary>
    /// Mill Lane Industrial Estate, down Mill Lane off the Long Road: Wend Motors (MOT, servicing, a ramp and a lift),
    /// A1 Taxis' office with its bays, a row of lock-ups, Briggs Scrap Metal (corrugated fence, stacks of crushed cars,
    /// a grab crane, the portakabin and the weighbridge), Swap Shop Pawnbrokers' trade counter, Carpet King's warehouse
    /// and two units to let on Mill Lane East. Portal-frame sheds clad in profiled steel on a brick plinth, roller
    /// doors, fascia boards; the garage, the taxi office and the pawn shop have insides.
    /// </summary>
    public static class Industrial
    {
        public const string RootName = "Industrial";
        static CouncilEstate.Mats E;
        /// <summary>Where wrecks sit in the scrapyard and taxis wait outside A1 (filled at runtime).</summary>
        public static readonly List<(Vector3 p, float yaw)> ScrapSpots = new List<(Vector3, float)>(), TaxiBays = new List<(Vector3, float)>();

        public static Transform Build(Transform parent)
        {
            if (!TownMats.Load()) return null; E = CouncilEstate.M; ScrapSpots.Clear(); TaxiBays.Clear();
            var root = new GameObject(RootName).transform; root.SetParent(parent, false);
            Motors(root); Taxis(root); LockUps(root); Scrapyard(root); Pawn(root); East(root);
            Debug.Log("[ASBO] industrial estate built");
            return root;
        }
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Rect R(float x0, float z0, float x1, float z1) => new Rect(x0, z0, x1 - x0, z1 - z0);
        static Material Clad => TownMats.metalSheet != null ? TownMats.metalSheet : E.concrete;

        /// <summary>
        /// A portal-frame shed on a footprint with its front to the west or east: brick plinth, steel cladding, a shallow
        /// pitched roof (ridge running front to back), the given openings in the front. Returns the Bld for its inside.
        /// </summary>
        static Bld Shed(Transform root, string name, Rect fp, bool frontEast, float eave, Bld.Hole[] front, Bld.Hole[] sides = null)
        {
            var b = new Bld(root, name); var brick = TownMats.brownBrick; var paint = TownMats.panel;
            var none = new Bld.Hole[0];
            Bld.Hole[] Plinth(Bld.Hole[] hs) { var l = new List<Bld.Hole>(); foreach (var h in hs) if (h.y0 < 1.2f) l.Add(new Bld.Hole { s0 = h.s0, s1 = h.s1, y0 = h.y0, y1 = 1.2f, door = h.door }); return l.ToArray(); }
            Bld.Hole[] Above(Bld.Hole[] hs) { var l = new List<Bld.Hole>(); foreach (var h in hs) if (h.y1 > 1.2f) l.Add(new Bld.Hole { s0 = h.s0, s1 = h.s1, y0 = Mathf.Max(1.2f, h.y0), y1 = h.y1, door = h.door, frosted = h.frosted }); return l.ToArray(); }
            // openings are measured along each wall the way Shell runs it: an east front from its south end, a west front from its north end
            Bld.Hole[] W = frontEast ? (sides ?? none) : front, Eh = frontEast ? front : (sides ?? none);
            b.Shell(fp, 0f, 1.2f, brick, paint, none, Plinth(Eh), none, Plinth(W));
            b.Shell(fp, 1.2f, eave, Clad, paint, none, Above(Eh), none, Above(W));
            // the roof: two slopes falling to the long sides (north and south), gables in cladding front and back
            float rise = fp.height * 0.5f * 0.12f, zc = fp.center.y; var k = b.outK;
            foreach (var (z0, z1) in new[] { (fp.yMin - 0.3f, zc), (fp.yMax + 0.3f, zc) })
            {
                Vector3 a = V(fp.xMin - 0.3f, eave, z0), c = V(fp.xMax + 0.3f, eave, z0), d = V(fp.xMax + 0.3f, eave + rise, z1), e = V(fp.xMin - 0.3f, eave + rise, z1);
                k.Quad(Clad, a, c, d, e, (Vector3.up + V(0, 0, z0 < zc ? -0.12f : 0.12f)).normalized);
                k.Quad(Clad, a + Vector3.down * 0.05f, c + Vector3.down * 0.05f, d + Vector3.down * 0.05f, e + Vector3.down * 0.05f, Vector3.down);
            }
            foreach (float x in new[] { fp.xMin, fp.xMax }) k.TriN(Clad, V(x, eave, fp.yMin), V(x, eave, fp.yMax), V(x, eave + rise, zc), x == fp.xMin ? Vector3.left : Vector3.right);
            b.Slab(fp, 0.05f, TownMats.panelDark, null);
            // gutters and downpipes
            foreach (float z in new[] { fp.yMin - 0.32f, fp.yMax + 0.18f }) k.Box(E.black, V(fp.xMin - 0.3f, eave - 0.15f, z), V(fp.xMax + 0.3f, eave, z + 0.14f));
            return b;
        }
        /// <summary>A roller door on an x-facing front (closed: the slats; open: just its box at the top).</summary>
        static void Roller(Bld b, float x, float z0, float z1, float h, bool open, bool facesEast)
        {
            float o = facesEast ? 0.08f : -0.08f;
            if (!open) { b.Box(TownMats.rollerDoor, V(Mathf.Min(x, x + o), 0.05f, z0), V(Mathf.Max(x, x + o), h, z1), true, true); }
            b.Box(TownMats.steel, V(Mathf.Min(x, x + o * 4f), h, z0 - 0.1f), V(Mathf.Max(x, x + o * 4f), h + 0.5f, z1 + 0.1f), false, true);
            foreach (float z in new[] { z0 - 0.08f, z1 }) b.Box(TownMats.steel, V(Mathf.Min(x, x + o * 1.5f), 0.05f, z), V(Mathf.Max(x, x + o * 1.5f), h, z + 0.08f), false, true);
        }
        static void Fascia(Bld b, int cell, float x, float zc, float y, float w, bool facesEast) => b.Sign(TownMats.signsServices, Bld.SignCell(cell), V(x + (facesEast ? 0.05f : -0.05f), y, zc), facesEast ? Vector3.right : Vector3.left, w, w * 0.166f);
        static void Apron(MeshKit k, Rect r, Material m = null) { m ??= E.asphalt; k.Quad(m, V(r.xMin, 0.04f, r.yMin), V(r.xMax, 0.04f, r.yMin), V(r.xMax, 0.04f, r.yMax), V(r.xMin, 0.04f, r.yMax), Vector3.up); }
        static void CorrFence(MeshKit k, Vector3 a, Vector3 b2, float h = 2.4f)
        {
            a = a.WithY(0); b2 = b2.WithY(0); Vector3 d = b2 - a; float len = d.magnitude; d /= len; Vector3 s = new Vector3(-d.z, 0, d.x) * 0.03f;
            k.Box(Clad, Vector3.Min(a - s, b2 + s), Vector3.Max(a - s, b2 + s) + Vector3.up * h);
            for (float t = 0; t <= len; t += 3f) { var p = a + d * t; k.Box(E.black, p - V(0.06f, 0, 0.06f), p + V(0.06f, h + 0.1f, 0.06f)); }
        }

        // ------------------------------------------------------------------ Wend Motors
        static void Motors(Transform root)
        {
            var fp = R(160f, -76f, 184f, -56f); const float eave = 6.2f;
            // front (east) measured from the south end: office door and window, two roller doors (the north one up)
            var b = Shed(root, "Wend Motors", fp, true, eave, new[] { Bld.Door(1.2f, 2.2f), Bld.Win(2.8f, 5f, 1.2f, 2.4f), Bld.Door(6.5f, 11f, 4.2f), Bld.Door(13f, 17.5f, 4.2f) }, new[] { Bld.Win(8f, 12f, 3.5f, 5f) });
            Roller(b, fp.xMax, -69.5f, -65f, 4.2f, false, true); Roller(b, fp.xMax, -63f, -58.5f, 4.2f, true, true);
            Fascia(b, 14, fp.xMax, -66f, 5.4f, 10f, true);
            // inside: a two-post lift with its arms, the MOT bay lines, tool chests, a tyre stack, the bench, the office
            var red = TownMats.redPaint != null ? TownMats.redPaint : E.black;
            foreach (float z in new[] { -63.8f, -57.7f }) b.Box(TownMats.steel, V(176.5f, 0.05f, z), V(177.1f, 4f, z + 0.5f), true);
            b.Box(TownMats.steel, V(176.6f, 3.8f, -63.8f), V(177f, 4.1f, -57.2f));
            foreach (float z in new[] { -63.3f, -58.2f }) b.Box(TownMats.steel, V(173.5f, 1.6f, z - 0.06f), V(176.5f, 1.7f, z + 0.06f));
            foreach (float z in new[] { -69.3f, -65.2f }) b.Box(TownMats.yellow, V(166f, 0.06f, z), V(183.5f, 0.065f, z + 0.12f));
            b.Box(E.black, V(172f, 0.05f, -68.4f), V(178f, 0.07f, -66.1f)); // the inspection pit cover
            for (int i = 0; i < 3; i++) b.Box(red, V(160.4f, 0.05f, -64f + i * 1.3f), V(161.1f, 1.1f, -62.9f + i * 1.3f), true);
            for (int i = 0; i < 6; i++) b.Box(TownMats.tyre != null ? TownMats.tyre : E.black, V(181.8f, 0.05f + i * 0.21f, -74.6f), V(182.6f, 0.25f + i * 0.21f, -73.8f));
            b.Box(TownMats.steel, V(160.3f, 0.05f, -60f), V(161f, 0.95f, -57f), true); b.Shelf(V(160.5f, 0.05f, -74f), V(160.5f, 0.05f, -70f), 2.2f);
            b.Part(V(180f, 0, -76f), V(180f, 0, -71f), 0.05f, 2.8f, TownMats.lobbyWall, (2f, 1f)); b.Part(V(180f, 0, -71f), V(184f, 0, -71f), 0.05f, 2.8f, TownMats.lobbyWall);
            b.Desk(V(182f, 0.05f, -74f), 0f); b.Poster(V(180.08f, 1.6f, -73f), Vector3.right, 0.5f, 0.7f, TownMats.notice);
            b.Strip(V(172f, eave - 0.3f, -66f), true); b.Strip(V(172f, eave - 0.3f, -60f), true); b.Strip(V(182f, 2.8f, -73.5f), false);
            var k = new MeshKit(); Apron(k, R(184f, -76f, 192.4f, -56f)); k.Build("Forecourt", b.Root, true, ShadowCastingMode.Off);
            b.Done();
        }

        // ------------------------------------------------------------------ A1 Taxis
        static void Taxis(Transform root)
        {
            var b = new Bld(root, "A1 Taxis"); var fp = R(176f, -92f, 186f, -84f);
            b.Shell(fp, 0f, 2.9f, TownMats.render, TownMats.lobbyWall, null, new[] { Bld.Win(1f, 3.6f, 0.9f, 2.2f), Bld.Door(5f, 6.1f), Bld.Win(6.5f, 7.5f, 1.2f, 2.2f, true) }, null, null);
            b.Roof(fp, 2.9f, 0.3f); b.Slab(fp, 0.05f, TownMats.lino, null); b.Slab(fp, 2.9f, null, E.white);
            b.Sign(TownMats.signsServices, Bld.SignCell(15), V(186.05f, 2.45f, -88f), Vector3.right, 4.6f, 0.76f);
            b.Counter(V(182.5f, 0.05f, -88f), 90f, 3f, true); b.Desk(V(180.5f, 0.05f, -88f), 90f); b.Box(E.black, V(180f, 0.8f, -89.2f), V(180.4f, 1.05f, -88.8f)); // the radio
            b.Box(E.fence, V(184.5f, 0.45f, -91.6f), V(185.7f, 0.5f, -89.4f), true); b.Telly(V(184f, 1.7f, -84.3f), Vector3.back); b.Vending(V(185.2f, 0.05f, -85f), -90f);
            b.Strip(V(181f, 2.6f, -88f), true);
            var k = new MeshKit(); Apron(k, R(186f, -98f, 192.4f, -80f));
            for (int i = 0; i < 4; i++) { float z = -97f + i * 4.2f; k.Box(E.line, V(186f, 0.045f, z), V(192f, 0.05f, z + 0.1f)); if (i < 3) TaxiBays.Add((V(189f, 0, z + 2.1f), -90f)); }
            k.Build("Bays", b.Root, true, ShadowCastingMode.Off);
            b.Done();
        }

        static void LockUps(Transform root)
        {
            var g = new GameObject("Mill Lane Lock-ups").transform; g.SetParent(root, false);
            Towers.Garages(g, "Lock-ups", V(191f, 0, -108f), 180f, 10, 31); // x 162..191, facing north onto a yard
            var k = new MeshKit(); Apron(k, R(162f, -108f, 192.4f, -99.5f)); k.Build("Yard", g, true, ShadowCastingMode.Off);
        }

        // ------------------------------------------------------------------ Briggs Scrap Metal
        static void Scrapyard(Transform root)
        {
            var g = new GameObject("Briggs Scrap Metal").transform; g.SetParent(root, false);
            var k = new MeshKit(); var r = new System.Random(55); var yard = R(160f, -150f, 192f, -118f);
            k.Quad(TownMats.gravel != null ? TownMats.gravel : E.asphalt, V(yard.xMin, 0.03f, yard.yMin), V(yard.xMax, 0.03f, yard.yMin), V(yard.xMax, 0.03f, yard.yMax), V(yard.xMin, 0.03f, yard.yMax), Vector3.up);
            CorrFence(k, V(160f, 0, -150f), V(160f, 0, -118f)); CorrFence(k, V(160f, 0, -118f), V(192f, 0, -118f)); CorrFence(k, V(160f, 0, -150f), V(192f, 0, -150f));
            CorrFence(k, V(192f, 0, -150f), V(192f, 0, -138f)); CorrFence(k, V(192f, 0, -130f), V(192f, 0, -118f));
            k.Box(E.railGreen, V(191.9f, 0f, -138f), V(192.1f, 2.2f, -134.2f)); // one gate leaf open, one shut
            // stacks of flattened cars in faded colours
            // (existing paints only: the editor saves this into the scene, and a material made here wouldn't be kept)
            var mats = new List<Material>(); foreach (var m in new[] { TownMats.redPaint, TownMats.nhsBlue, TownMats.panelDark, TownMats.rust, E.garage[0], E.garage[1], E.garage[3] }) if (m != null) mats.Add(m);
            foreach (var (sx, sz) in new[] { (163f, -147f), (163f, -141f), (163f, -135f), (169f, -147f), (175f, -147f) })
            {
                int n = 3 + r.Next(4);
                for (int i = 0; i < n; i++)
                {
                    float y = i * 0.55f, jx = (float)(r.NextDouble() - 0.5) * 0.4f, jz = (float)(r.NextDouble() - 0.5) * 0.4f;
                    k.Box(mats[r.Next(mats.Count)], V(sx + jx, y, sz + jz), V(sx + 4f + jx, y + 0.5f, sz + 1.7f + jz));
                    k.Box(TownMats.glassDark, V(sx + 1.2f + jx, y + 0.45f, sz + 0.3f + jz), V(sx + 2.6f + jx, y + 0.52f, sz + 1.4f + jz));
                }
                var col = new GameObject("Stack"); col.transform.SetParent(g, false); var bc = col.AddComponent<BoxCollider>(); bc.center = V(sx + 2f, n * 0.275f, sz + 0.85f); bc.size = V(4.4f, n * 0.55f, 2.1f);
            }
            // the grab crane: tracked base, cab, boom and a grab hanging
            Vector3 cb = V(176f, 0f, -132f);
            k.Box(E.black, cb + V(-1.8f, 0f, -1.4f), cb + V(1.8f, 0.9f, -0.6f)); k.Box(E.black, cb + V(-1.8f, 0f, 0.6f), cb + V(1.8f, 0.9f, 1.4f));
            k.Box(TownMats.yellow, cb + V(-1.5f, 0.9f, -1.3f), cb + V(1.5f, 2.2f, 1.3f)); k.Box(TownMats.glassDark, cb + V(0.4f, 2.2f, -1.2f), cb + V(1.5f, 3.6f, -0.1f)); k.Box(TownMats.yellow, cb + V(0.35f, 3.6f, -1.25f), cb + V(1.55f, 3.75f, -0.05f));
            k.Push(cb + V(0.5f, 2.6f, 0.4f), 0f); k.Push(Matrix4x4.Rotate(Quaternion.Euler(0, 0, 38f))); k.Box(TownMats.yellow, V(0f, -0.25f, -0.25f), V(7f, 0.25f, 0.25f)); k.Pop(); k.Pop();
            Vector3 tip = cb + V(0.5f, 2.6f, 0.4f) + Quaternion.Euler(0, 0, 38f) * V(7f, 0, 0);
            k.Push(Matrix4x4.Rotate(Quaternion.identity)); k.Box(TownMats.yellow, tip + V(-0.15f, -3.2f, -0.15f), tip + V(0.15f, 0f, 0.15f)); k.Pop();
            k.Box(E.black, tip + V(-0.7f, -4.2f, -0.6f), tip + V(0.7f, -3.2f, 0.6f));
            var cc = new GameObject("Crane"); cc.transform.SetParent(g, false); var cbx = cc.AddComponent<BoxCollider>(); cbx.center = cb + V(0, 1.1f, 0); cbx.size = V(3.6f, 2.2f, 2.8f); // the deck (you can climb onto it)
            var cab = cc.AddComponent<BoxCollider>(); cab.center = cb + V(0.95f, 2.95f, -0.65f); cab.size = V(1.2f, 1.5f, 1.2f);                                                  // and the cab on top
            // the portakabin office and the weighbridge
            var b = new Bld(g, "Scrapyard Office"); var of = R(182f, -126f, 189f, -121f);
            b.Shell(of, 0.4f, 3.1f, TownMats.metalSheet != null ? TownMats.metalSheet : E.concrete, TownMats.lobbyWall, new[] { Bld.Win(1f, 3f, 1.3f, 2.4f), Bld.Door(4.5f, 5.4f, 2.4f) }, null, null, null);
            b.Roof(of, 3.1f, 0.1f); b.Slab(of, 0.4f, TownMats.lino, null); b.Box(E.black, V(of.xMin, 0f, of.yMin), V(of.xMax, 0.4f, of.yMax), true, true);
            b.Box(E.slabs, V(186.4f, 0f, -127f), V(187.6f, 0.2f, -126f), true, true); b.Box(E.slabs, V(186.4f, 0f, -126.6f), V(187.6f, 0.4f, -126f), true, true);
            b.Desk(V(185f, 0.4f, -122.5f), 180f); b.Strip(V(185.5f, 2.8f, -123.5f), true);
            b.Sign(TownMats.signsServices, Bld.SignCell(17), V(192.15f, 2.9f, -127f), Vector3.right, 5.4f, 0.9f);
            b.Done();
            k.Box(TownMats.steel, V(178f, 0.03f, -142f), V(188f, 0.12f, -138.6f)); // the weighbridge plate
            for (int i = 0; i < 8; i++) { var p = V(165f + (i % 4) * 1.1f, 0.03f, -124f - (i / 4) * 1.1f); k.Cyl(i % 3 == 0 ? (TownMats.redPaint ?? E.black) : TownMats.nhsBlue ?? E.black, p, 0.3f, 0.88f, 10); }
            for (int i = 0; i < 9; i++) { var p = V(170f + r.Next(6), 0.03f + (i % 3) * 0.22f, -122f); k.Cyl(TownMats.tyre != null ? TownMats.tyre : E.black, p, 0.33f, 0.22f, 10); }
            foreach (var spot in new[] { (V(181f, 0, -146f), 20f), (V(186f, 0, -146.5f), 70f), (V(170f, 0, -127f), 140f), (V(183f, 0, -131f), 260f) }) ScrapSpots.Add(spot);
            k.Build("Yard", g, true, ShadowCastingMode.On);
        }

        // ------------------------------------------------------------------ Swap Shop Pawnbrokers
        static void Pawn(Transform root)
        {
            var fp = R(214f, -62f, 230f, -48f);
            var b = Shed(root, "Swap Shop Pawnbrokers", fp, false, 5f, new[] { Bld.Win(1.5f, 6f, 0.6f, 2.8f), Bld.Door(7f, 8.4f, 2.4f), Bld.Win(9.5f, 12.5f, 0.6f, 2.8f) });
            Fascia(b, 16, fp.xMin, -55f, 3.7f, 9f, false);
            // a security grille over the windows
            for (float z = -60.5f; z < -49.5f; z += 0.15f) if (z < -56.5f || z > -54.9f) b.Box(TownMats.steel, V(213.86f, 0.6f, z), V(213.9f, 2.8f, z + 0.02f), false, true);
            // inside: glass display counters, shelves of tellies, guitars, tools and games, the counter with its screen
            for (int i = 0; i < 3; i++) { var c = V(219f, 0.05f, -60f + i * 3f); b.Box(TownMats.panelDark, c + V(-0.4f, 0, -1.1f), c + V(0.4f, 0.75f, 1.1f), true); b.Box(TownMats.glass, c + V(-0.4f, 0.75f, -1.1f), c + V(0.4f, 1.05f, 1.1f)); for (int j = 0; j < 4; j++) b.Box(j % 2 == 0 ? TownMats.yellow : TownMats.steel, c + V(-0.2f, 0.78f, -0.9f + j * 0.5f), c + V(0.1f, 0.82f, -0.7f + j * 0.5f)); }
            b.Shelf(V(229.6f, 0.05f, -61f), V(229.6f, 0.05f, -49f), 2.2f);
            for (int i = 0; i < 6; i++) b.Telly(V(229.3f, 0.55f + (i % 2) * 0.9f, -60f + (i / 2) * 3.5f), Vector3.left);
            for (int i = 0; i < 4; i++) b.Box(i % 2 == 0 ? (TownMats.redPaint ?? E.black) : E.black, V(225f + i * 0.5f, 0.6f, -61.7f), V(225.3f + i * 0.5f, 1.6f, -61.6f)); // guitars on the wall
            b.Counter(V(226f, 0.05f, -52f), 90f, 4f, true);
            b.Strip(V(222f, 4.7f, -58f), true); b.Strip(V(222f, 4.7f, -51f), false);
            var k = new MeshKit(); Apron(k, R(207.7f, -64f, 214f, -46f), TownMats.panel); k.Build("Forecourt", b.Root, true, ShadowCastingMode.Off);
            b.Done();
        }

        // ------------------------------------------------------------------ Mill Lane East: Carpet King, units to let, the estate sign
        static void East(Transform root)
        {
            var g = new GameObject("Mill Lane East").transform; g.SetParent(root, false);
            var k = new MeshKit(); var kerb = new MeshKit();
            // the estate road east from Mill Lane at z -90
            k.Quad(E.asphalt, V(207.6f, 0.04f, -93.2f), V(288f, 0.04f, -93.2f), V(288f, 0.04f, -86.8f), V(207.6f, 0.04f, -86.8f), Vector3.up);
            foreach (float z in new[] { -93.35f, -86.65f }) kerb.Box(E.kerb, V(207.6f, 0f, z - 0.08f), V(288f, 0.14f, z + 0.08f));
            // Carpet King (north side, front to the south) and two units to let (south side, fronts north)
            var ck = new Bld(g, "Carpet King"); var cf = R(236f, -82f, 288f, -50f); var brick = TownMats.brownBrick;
            ck.Shell(cf, 0f, 1.2f, brick, TownMats.panel, new[] { Bld.Door(6f, 8f, 1.2f), Bld.Door(30f, 36f, 1.2f) }, null, null, null);
            ck.Shell(cf, 1.2f, 8f, Clad, TownMats.panel, new[] { Bld.Door(6f, 8f, 2.4f), Bld.Win(9f, 16f, 1.2f, 3f), Bld.Door(30f, 36f, 5f) }, null, null, null);
            ck.Roof(cf, 8f, 0.8f, Clad); ck.Slab(cf, 0.05f, TownMats.panelDark, null);
            ck.Box(TownMats.rollerDoor, V(266f, 0.05f, -82.08f), V(272f, 5f, -82f), true, true);
            ck.Sign(TownMats.signsServices, Bld.SignCell(19), V(256f, 6.6f, -82.05f), Vector3.back, 12f, 2f);
            for (int i = 0; i < 6; i++) ck.Box(i % 2 == 0 ? (TownMats.redPaint ?? E.black) : TownMats.nhsBlue ?? E.black, V(240f + i * 3f, 0.05f, -78f), V(242.4f + i * 3f, 0.9f, -60f), true); // rolls of carpet
            ck.Strip(V(250f, 7.6f, -70f), true); ck.Strip(V(274f, 7.6f, -70f), true);
            ck.Done();
            foreach (var (x0, x1) in new[] { (214f, 248f), (254f, 288f) })
            {
                var u = new Bld(g, "Unit to let " + x0); var uf = R(x0, -128f, x1, -100f);
                u.Shell(uf, 0f, 1.2f, brick, TownMats.panel, null, null, new[] { Bld.Door(4f, 6f, 1.2f), Bld.Door(12f, 18f, 1.2f) }, null);
                u.Shell(uf, 1.2f, 7f, Clad, TownMats.panel, null, null, new[] { Bld.Door(4f, 6f, 2.4f), Bld.Door(12f, 18f, 5f) }, null);
                u.Roof(uf, 7f, 0.6f, Clad); u.Slab(uf, 0.05f, TownMats.panelDark, null);
                bool spray = x0 < 250f; // the first unit's been taken: Spray & Slam, the respray and tuning shop
                if (!spray) u.Box(TownMats.rollerDoor, V(x1 - 18f, 0.05f, -100f), V(x1 - 12f, 5f, -99.92f), true, true);
                else u.Box(TownMats.rollerDoor, V(x1 - 18f, 4.4f, -100f), V(x1 - 12f, 5f, -99.92f), true, true); // shutter rolled up
                u.Sign(TownMats.signsServices, Bld.SignCell(spray ? 23 : 18), V((x0 + x1) * 0.5f + 4f, 5.8f, -99.95f), Vector3.forward, spray ? 9f : 6f, spray ? 1.5f : 1f);
                if (spray) SprayAndSlam(u, x0, x1, g);
                u.Done();
            }
            Apron(k, R(236f, -86.6f, 288f, -82f)); Apron(k, R(214f, -100f, 288f, -93.4f));
            // the estate sign at the top of Mill Lane
            var s = new Bld(g, "Estate Sign");
            s.Box(E.black, V(208.6f, 0f, -47.1f), V(208.7f, 2.4f, -47f), true, true); s.Box(E.black, V(208.6f, 0f, -43.1f), V(208.7f, 2.4f, -43f), true, true);
            s.Sign(TownMats.signsServices, Bld.SignCell(13), V(208.75f, 1.9f, -45f), Vector3.left, 4.2f, 0.7f);
            s.Done();
            k.Build("Road", g, true, ShadowCastingMode.Off); kerb.Build("Kerbs", g, true, ShadowCastingMode.Off);
        }

        /// <summary>
        /// Inside Spray &amp; Slam (x0..x1, z -128..-100, shutter at x1-18..x1-12): an epoxy floor and the drive-in bay, the spray booth
        /// (white panels, filter ceiling, extraction, strip curtain) down the west side with a car in it, a two-post lift with a car up
        /// on it to the east, the reception office by the side door, and the back wall of benches, racking, tyres and paint.
        /// </summary>
        static void SprayAndSlam(Bld u, float x0, float x1, Transform g)
        {
            float bx = x1 - 15f; var k = u.inK;
            Material C(Color c, float sm = 0.35f, float me = 0f) => HomeBuilder.FlatMetal(c, sm, me);
            var white = C(new Color(0.9f, 0.9f, 0.88f), 0.45f); var epoxy = C(new Color(0.34f, 0.36f, 0.38f), 0.5f); var epoxyLt = C(new Color(0.6f, 0.62f, 0.62f), 0.5f);
            var steel = C(new Color(0.6f, 0.62f, 0.64f), 0.6f, 0.8f); var blue = C(new Color(0.08f, 0.22f, 0.55f), 0.5f, 0.2f); var red = C(new Color(0.7f, 0.06f, 0.06f), 0.55f, 0.2f);
            var black = C(new Color(0.04f, 0.04f, 0.045f), 0.4f); var pink = HomeBuilder.FlatMetal(new Color(0.95f, 0.2f, 0.6f), 0.5f, 0f); var yellow = TownMats.hiVis ?? E.black;
            var tyre = TownMats.tyre ?? black; var wood = C(new Color(0.55f, 0.4f, 0.25f), 0.3f); var glass = TownMats.glassDark ?? E.windows;
            // floor: grey epoxy, lighter in the booth, a pink stripe round the bay
            k.Box(epoxy, V(x0 + 0.2f, 0.05f, -127.8f), V(x1 - 0.2f, 0.06f, -100.2f));
            k.Box(epoxyLt, V(x0 + 0.4f, 0.06f, -126f), V(x0 + 12.6f, 0.065f, -112f));
            foreach (float sx in new[] { -1.6f, 1.5f }) u.Box(yellow, V(bx + sx, 0.06f, -110f), V(bx + sx + 0.1f, 0.07f, -100.4f));
            u.Box(pink, V(bx - 1.6f, 0.06f, -110.1f), V(bx + 1.6f, 0.07f, -110f));
            // ---- the spray booth: x0+0.4 .. x0+12.6, z -126 .. -112, 3.4 high, open to the bay at the front behind a strip curtain
            float b0 = x0 + 0.4f, b1 = x0 + 12.6f, bz0 = -126f, bz1 = -112f, bh = 3.4f;
            u.Part(V(b0, 0, bz0), V(b1, 0, bz0), 0.05f, bh, white); u.Part(V(b0, 0, bz0), V(b0, 0, bz1), 0.05f, bh, white); u.Part(V(b1, 0, bz0), V(b1, 0, bz1), 0.05f, bh, white, (12f, 1f));
            u.Box(white, V(b0, bh, bz0), V(b1, bh + 0.08f, bz1), false);                                    // booth ceiling
            for (int i = 0; i < 4; i++) { float zz = bz0 + 1.6f + i * 3.4f; u.Box(E.glow, V(b0 + 1.2f, bh - 0.02f, zz), V(b1 - 1.2f, bh, zz + 0.5f)); } // filter ceiling lights
            u.Light(V((b0 + b1) * 0.5f, bh - 0.4f, (bz0 + bz1) * 0.5f), new Color(1f, 0.98f, 0.95f), 10f);
            for (int i = 0; i < 6; i++) { float zz = bz0 + 1f + i * 2.2f; u.Box(C(new Color(0.75f, 0.76f, 0.74f), 0.2f), V(b0 + 0.02f, 0.3f, zz), V(b0 + 0.06f, 1.0f, zz + 1.6f)); } // extraction filters in the back wall
            u.Box(steel, V(b0 + 5.5f, bh + 0.08f, bz0 + 0.5f), V(b0 + 6.5f, 6.9f, bz0 + 1.5f), false);       // the extraction duct up through the roof
            u.Box(steel, V(b0 + 5.3f, bh + 0.08f, bz0 + 0.3f), V(b0 + 6.7f, bh + 0.6f, bz0 + 1.7f), false);
            for (int i = 0; i < 28; i++) { float xx = b0 + 0.1f + i * 0.43f; u.Box(C(new Color(0.85f, 0.88f, 0.9f), 0.8f), V(xx, 0.25f, bz1 - 0.02f), V(xx + 0.4f, bh, bz1)); } // strip curtain
            // a spray gun on its stand and a mixing bench inside
            u.Box(steel, V(b1 - 1.2f, 0.06f, bz0 + 0.6f), V(b1 - 1.15f, 1.4f, bz0 + 0.65f)); u.Box(black, V(b1 - 1.3f, 1.3f, bz0 + 0.55f), V(b1 - 1.05f, 1.45f, bz0 + 0.75f));
            u.Box(steel, V(b0 + 0.3f, 0.06f, bz0 + 0.3f), V(b0 + 2.6f, 0.95f, bz0 + 1.0f), true); u.Box(steel, V(b0 + 0.3f, 0.95f, bz0 + 0.3f), V(b0 + 2.6f, 0.99f, bz0 + 1.0f));
            Color[] tins = { new Color(0.9f, 0.2f, 0.6f), new Color(0.15f, 0.45f, 0.9f), new Color(0.95f, 0.8f, 0.1f), new Color(0.1f, 0.1f, 0.1f), new Color(0.85f, 0.15f, 0.1f), new Color(0.2f, 0.7f, 0.3f) };
            for (int i = 0; i < 6; i++) k.Cyl(C(tins[i], 0.6f, 0.4f), V(b0 + 0.6f + i * 0.33f, 0.99f, bz0 + 0.65f), 0.12f, 0.24f, 10);
            // ---- the two-post lift (east): blue posts, arms under a car that's up in the air
            float lx = x1 - 4.6f, lz = -118f;
            foreach (float sx in new[] { -1.75f, 1.75f })
            {
                u.Box(blue, V(lx + sx - 0.18f, 0.06f, lz - 0.25f), V(lx + sx + 0.18f, 4.2f, lz + 0.25f), true);
                u.Box(steel, V(lx + sx - 0.3f, 0.06f, lz - 0.35f), V(lx + sx + 0.3f, 0.12f, lz + 0.35f));
                u.Box(red, V(lx + sx - 0.12f, 3.7f, lz - 0.28f), V(lx + sx + 0.12f, 3.9f, lz + 0.28f));       // the motor housing
                foreach (float sz in new[] { -1f, 1f }) { Vector3 a1 = V(lx + sx, 1.46f, lz + sz * 0.1f), a2 = V(lx + sx * 0.35f, 1.54f, lz + sz * 1.3f); u.Box(steel, Vector3.Min(a1, a2), Vector3.Max(a1, a2)); } // arms
            }
            u.Box(steel, V(lx - 1.95f, 4.2f, lz - 0.1f), V(lx + 1.95f, 4.35f, lz + 0.1f));                   // the top beam
            u.Box(black, V(lx + 2.1f, 1.0f, lz - 0.1f), V(lx + 2.3f, 1.4f, lz + 0.1f));                    // control box
            k.Cyl(yellow, V(lx + 0.4f, 0.06f, lz - 1.2f), 0.3f, 0.5f, 12); k.Cyl(black, V(lx + 0.4f, 0.56f, lz - 1.2f), 0.04f, 0.9f, 6); k.Cyl(black, V(lx + 0.4f, 1.46f, lz - 1.2f), 0.25f, 0.06f, 10, true, 0.12f); // oil drainer
            // a roll cab of tools by the lift
            u.Box(red, V(x1 - 1.4f, 0.06f, lz + 2.5f), V(x1 - 0.5f, 1.05f, lz + 4.0f), true);
            for (int i = 0; i < 6; i++) u.Box(steel, V(x1 - 1.42f, 0.18f + i * 0.15f, lz + 2.6f), V(x1 - 1.4f, 0.2f + i * 0.15f, lz + 3.9f));
            // ---- reception: the office by the side door (x1-10 .. x1, z -106 .. -100), glazed onto the workshop
            float o0 = x1 - 10f, oz = -106f;
            u.Part(V(o0, 0, oz), V(o0 + 4.5f, 0, oz), 0.05f, 2.7f, white, (3f, 1f)); u.Part(V(x1 - 1f, 0, oz), V(x1 - 0.2f, 0, oz), 0.05f, 2.7f, white);
            u.Box(white, V(o0 + 4.5f, 0.05f, oz - 0.06f), V(x1 - 1f, 1.0f, oz + 0.06f), true); u.Box(white, V(o0 + 4.5f, 2.3f, oz - 0.06f), V(x1 - 1f, 2.7f, oz + 0.06f));
            u.Solid(V(o0 + 4.5f, 0f, oz - 0.06f), V(x1 - 1f, 2.7f, oz + 0.06f));
            u.Part(V(o0, 0, oz), V(o0, 0, -100.2f), 0.05f, 2.7f, white);
            u.Box(glass, V(o0 + 4.5f, 1.0f, oz - 0.02f), V(x1 - 1f, 2.3f, oz + 0.02f));                       // window onto the workshop
            u.Box(white, V(o0, 2.7f, oz), V(x1 - 0.2f, 2.78f, -100.2f));                                     // office ceiling
            u.Strip(V(o0 + 5f, 2.68f, -103f), false);
            u.Store("desk", V(o0 + 6.5f, 0.06f, -104.6f), 0f, V(1.6f, 0.78f, 0.75f));
            u.Fx("monitor", V(o0 + 6.5f, 0.82f, -104.75f), 180f); u.Fx("office_chair", V(o0 + 6.5f, 0.06f, -103.6f), 180f);
            u.Sofa(V(o0 + 1.6f, 0.06f, -101.2f), 0f); u.Store("coffee_table", V(o0 + 1.6f, 0.06f, -102.6f), 0f, V(1.0f, 0.45f, 0.55f));
            u.Fx("vending", V(o0 + 0.6f, 0.06f, -104.8f), 90f); u.Fx("plant", V(x1 - 0.7f, 0.06f, -100.8f), 0f);
            u.Store("picture", V(o0 + 0.08f, 1.5f, -102.2f), 90f, V(1.0f, 0.7f, 0.05f), false); u.Store("picture", V(x1 - 0.3f, 1.5f, -103.5f), -90f, V(0.8f, 0.6f, 0.05f), false);
            // the price board behind the desk
            u.Box(black, V(o0 + 5.5f, 1.4f, -105.88f), V(o0 + 7.5f, 2.4f, -105.84f)); for (int i = 0; i < 6; i++) u.Box(i % 2 == 0 ? pink : white, V(o0 + 5.7f, 2.2f - i * 0.14f, -105.84f), V(o0 + 5.7f + 1.2f - (i * 7 % 4) * 0.15f, 2.26f - i * 0.14f, -105.82f));
            // rims on the outside of the office wall (a display for the punters)
            for (int r = 0; r < 2; r++) for (int c = 0; c < 4; c++)
            {
                var rimC = new[] { steel, black, C(new Color(0.85f, 0.68f, 0.3f), 0.8f, 1f), C(new Color(0.9f, 0.9f, 0.92f), 0.6f, 0.2f) }[(r + c) % 4];
                k.CylX(tyre, V(o0 - 0.12f, 0.9f + r * 0.85f, -105f + c * 1.0f), 0.32f, 0.2f, 14); k.CylX(rimC, V(o0 - 0.23f, 0.9f + r * 0.85f, -105f + c * 1.0f), 0.22f, 0.02f, 14);
            }
            // ---- the back wall: lockers, benches, pegboard, drill, compressor, racking, tyres
            u.Store("tool_locker", V(x0 + 14f, 0.06f, -127.4f), 0f, V(1.0f, 1.9f, 0.5f)); u.Store("tool_locker", V(x0 + 15.1f, 0.06f, -127.4f), 0f, V(1.0f, 1.9f, 0.5f));
            u.Store("workbench", V(x0 + 17.6f, 0.06f, -127.4f), 0f, V(2.0f, 1.0f, 0.7f)); u.Store("drill_press", V(x0 + 19.6f, 0.06f, -127.4f), 0f, V(0.6f, 1.7f, 0.6f));
            u.Box(wood, V(x0 + 16.4f, 1.2f, -127.86f), V(x0 + 18.8f, 2.4f, -127.82f));                       // pegboard
            for (int i = 0; i < 12; i++) { float tx = x0 + 16.55f + (i % 6) * 0.38f, ty = 1.35f + (i / 6) * 0.5f; u.Box(i % 3 == 0 ? red : black, V(tx, ty, -127.82f), V(tx + 0.05f, ty + 0.3f - (i % 4) * 0.04f, -127.78f)); }
            // compressor: a red tank on its side with the motor on top
            k.CylX(red, V(x0 + 21.6f, 0.45f, -127.2f), 0.32f, 1.2f, 14); u.Box(black, V(x0 + 21.3f, 0.75f, -127.4f), V(x0 + 21.9f, 1.1f, -127.0f)); u.Solid(V(x0 + 20.9f, 0f, -127.6f), V(x0 + 22.3f, 1.1f, -126.8f));
            // steel racking with boxes of parts
            for (int lv = 0; lv < 4; lv++) u.Box(steel, V(x0 + 23f, 0.15f + lv * 0.6f, -127.8f), V(x0 + 26f, 0.19f + lv * 0.6f, -127.1f), lv == 0);
            foreach (float px in new[] { x0 + 23f, x0 + 25.95f }) foreach (float pz in new[] { -127.8f, -127.15f }) u.Box(blue, V(px, 0.06f, pz), V(px + 0.05f, 2.3f, pz + 0.05f));
            u.Solid(V(x0 + 23f, 0f, -127.8f), V(x0 + 26f, 2.3f, -127.1f));
            for (int lv = 0; lv < 4; lv++) for (int i = 0; i < 4; i++) { var bc = new[] { C(new Color(0.6f, 0.45f, 0.28f), 0.2f), red, blue, black }[(lv + i) % 4]; float bxx = x0 + 23.15f + i * 0.72f; u.Box(bc, V(bxx, 0.19f + lv * 0.6f, -127.7f), V(bxx + 0.6f, 0.19f + lv * 0.6f + 0.32f + (i % 2) * 0.08f, -127.2f)); }
            // tyres stacked by the lift
            for (int t = 0; t < 4; t++) for (int h = 0; h < 5; h++) k.Cyl(tyre, V(x1 - 3.4f + t * 0.72f, 0.06f + h * 0.22f, -127.1f), 0.32f, 0.21f, 12, true, 0.32f);
            u.Solid(V(x1 - 3.8f, 0f, -127.5f), V(x1 - 0.7f, 1.2f, -126.7f));
            // fire point, oil drums, a wheelie bin of rags
            u.Store("extinguisher", V(x0 + 13.2f, 0.06f, -111.5f), 90f, V(0.2f, 0.6f, 0.2f), false); u.Store("extinguisher", V(o0 - 0.3f, 0.06f, -107f), -90f, V(0.2f, 0.6f, 0.2f), false);
            for (int i = 0; i < 3; i++) u.Store("barrel", V(x0 + 13.6f + i * 0.7f, 0.06f, -126.6f), i * 40f, V(0.6f, 0.9f, 0.6f));
            // posters and the house rules
            u.Store("picture", V(x0 + 12.75f, 2.0f, -119f), 90f, V(1.2f, 0.8f, 0.05f), false); u.Store("picture", V(x0 + 20f, 3.0f, -127.85f), 0f, V(1.6f, 1.0f, 0.05f), false);
            // wall lining: pale grey panels to 3m with a pink stripe, the house sign on the back wall, cones by the shutter
            var lining = C(new Color(0.78f, 0.79f, 0.8f), 0.35f);
            void Line(Vector3 a, Vector3 b, Vector3 n)
            {
                Vector3 mn = Vector3.Min(a, b), mx = Vector3.Max(a, b); Vector3 t = new Vector3(Mathf.Abs(n.x), 0f, Mathf.Abs(n.z)) * 0.025f;
                k.Box(lining, mn.WithY(0.06f), mx.WithY(3f) + t); k.Box(pink, mn.WithY(1.1f) + n * 0.01f, (mx + t).WithY(1.26f) + n * 0.01f);
            }
            Line(V(x0 + 0.3f, 0, -127.7f), V(x0 + 0.3f, 0, -100.3f), Vector3.right);
            Line(V(x1 - 0.325f, 0, -127.7f), V(x1 - 0.325f, 0, -106.1f), Vector3.left);
            Line(V(x0 + 0.3f, 0, -127.7f), V(x1 - 0.3f, 0, -127.7f), Vector3.forward);
            Line(V(x0 + 0.3f, 0, -100.325f), V(x1 - 18f, 0, -100.325f), Vector3.back); Line(V(x1 - 12f, 0, -100.325f), V(o0, 0, -100.325f), Vector3.back);
            u.Sign(TownMats.signsServices, Bld.SignCell(23), V(x0 + 20f, 4.6f, -127.6f), Vector3.forward, 7.2f, 1.2f, false);
            for (int i = 0; i < 4; i++) { var cp = V(x1 - 18.6f + (i % 2) * 0.25f, 0.06f, -101.2f - i * 0.5f); k.Box(black, cp + V(-0.17f, 0f, -0.17f), cp + V(0.17f, 0.03f, 0.17f)); k.Cyl(C(new Color(0.95f, 0.35f, 0.05f), 0.4f), cp + V(0, 0.03f, 0), 0.13f, 0.45f, 10, true, 0.025f); }
            // workshop lights: rows of strips, a couple of them real
            for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) u.Strip(V(x0 + 16f + c * 6f, 6.4f, -104f - r * 8f), (r == 0 && c == 1) || (r == 1 && c == 2));
            var shop = new GameObject("Spray & Slam bay").AddComponent<SprayShop>(); shop.transform.SetParent(g, false);
            shop.bay = V(bx, 0f, -105.5f); shop.yaw = 0f; // nose out to the road
        }

        /// <summary>Wrecks in the scrapyard (runtime: they're the cars from CarKit).</summary>
        public static void Dress(Transform parent)
        {
            if (ScrapSpots.Count == 0) { ScrapSpots.Add((V(181f, 0, -146f), 20f)); ScrapSpots.Add((V(186f, 0, -146.5f), 70f)); ScrapSpots.Add((V(170f, 0, -127f), 140f)); ScrapSpots.Add((V(183f, 0, -131f), 260f)); }
            var root = new GameObject("Scrapyard Wrecks").transform; root.SetParent(parent, false);
            string[] kinds = { "saloon90", "hatch70", "boxy80", "estate90" }; int i = 0;
            foreach (var (p, yaw) in ScrapSpots) CarKit.Scenery(root, kinds[i % kinds.Length], i++ % 2 == 0 ? CarKit.Wear.Wreck : CarKit.Wear.Burnt, p + Vector3.up * 0.05f, yaw, 900 + i);
            // Spray & Slam: a car in the booth getting a respray, another up on the lift
            var ss = new GameObject("Spray & Slam cars").transform; ss.SetParent(parent, false);
            var inBooth = CarKit.Scenery(ss, "hatch90", CarKit.Wear.Clean, V(220.5f, 0.07f, -119f), 0f, 7311);
            CarKit.Scenery(ss, "saloon90", CarKit.Wear.Dirty, V(243.2f, 0.07f, -109.5f), 180f, 7313); // a customer's, waiting its turn
            Debug.Log($"[ASBO] spray & slam cars: booth {(inBooth != null)}");
            var up = CarKit.Scenery(ss, "saloon90", CarKit.Wear.Tired, V(243.4f, 0.07f, -118f), 0f, 7312);
            if (up != null)
            {
                up.transform.position = V(243.4f, 1.55f, -118f);
                foreach (var c in up.GetComponents<ParkedCar>()) Object.Destroy(c);
                foreach (var c in up.GetComponents<UnityEngine.AI.NavMeshObstacle>()) Object.Destroy(c);
            }
        }
    }
}
