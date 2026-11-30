using System.Collections;
using UnityEngine;

namespace ASBO.Slice
{
    /// <summary>Debug: stats for every house, and a walk round one of them with a screenshot per room.</summary>
    public static class HomeTest
    {
        public static void Stats()
        {
            var sb = new System.Text.StringBuilder();
            int n = 0, spots = 0, doors = 0, rooms = 0; var kinds = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var h in Home.All) { if (h == null) continue; n++; spots += h.spots.Count; doors += h.doors.Count; rooms += h.rooms.Count; foreach (var s in h.spots) { kinds.TryGetValue(s.kind, out int c); kinds[s.kind] = c + 1; } }
            foreach (var k in kinds) sb.Append(k.Key + "=" + k.Value + " ");
            Debug.Log($"[ASBO] homes: {n} rooms={rooms} spots={spots} doors={doors} :: {sb}");
        }
        /// <summary>Physical reachability: flood a 20 cm grid through each house (doors held open, step-ups allowed) from the hall and report rooms it can't reach.</summary>
        public static void Reach() { new GameObject("HomeReach").AddComponent<Run3>(); }
        class Run3 : MonoBehaviour
        {
            IEnumerator Start()
            {
                yield return new WaitForSeconds(1f);
                var list = new System.Collections.Generic.List<Home>(Home.All); list.RemoveAll(x => x == null || x.shop || x.variant == null || !x.variant.StartsWith("g")); list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                int bad = 0, total = 0, diag = 0, dbgN = 0; var sb = new System.Text.StringBuilder();
                foreach (var h in list)
                {
                    foreach (var d in h.doors) if (d.door != null) foreach (var c in d.door.GetComponentsInChildren<Collider>()) c.enabled = false;
                    Physics.SyncTransforms();
                    var zr = h.zoneRects[0]; float cs = 0.1f; int nx = Mathf.CeilToInt((zr.xMax - zr.xMin) / cs), nz = Mathf.CeilToInt((HomeBuilder.HD1 - HomeBuilder.HD0) / cs);
                    Home.RoomRec start = null; foreach (var r in h.rooms) if (r.type == "hall" && r.lv == 0 && r.use != "stairfoot") { start = r; break; }
                    if (start == null) foreach (var r in h.rooms) if (r.lv == 0) { start = r; break; }
                    var seen = new System.Collections.Generic.HashSet<long>(); var q = new System.Collections.Generic.Queue<Vector3>(); var reached = new System.Collections.Generic.List<Vector3>();
                    Vector3 s0 = start.centre; q.Enqueue(new Vector3(s0.x, s0.y + 0.05f, s0.z));
                    int guard = 0;
                    while (q.Count > 0 && guard++ < 200000)
                    {
                        var p = q.Dequeue(); long key = ((long)Mathf.RoundToInt((p.x - zr.xMin) / cs) * 4096 + Mathf.RoundToInt((p.z + HomeBuilder.HD1) / cs)) * 64 + Mathf.RoundToInt(p.y / 0.5f);
                        if (!seen.Add(key)) continue; reached.Add(p);
                        foreach (var dv in new[] { new Vector2(cs, 0), new Vector2(-cs, 0), new Vector2(0, cs), new Vector2(0, -cs) })
                        {
                            float nxp = p.x + dv.x, nzp = p.z + dv.y; if (nxp < zr.xMin || nxp > zr.xMax || nzp > -HomeBuilder.HD0 || nzp < -HomeBuilder.HD1) continue;
                            Vector3 wp = h.transform.TransformPoint(new Vector3(nxp, p.y + 0.45f, nzp));
                            bool watch = h == list[0] && nxp > 4.5f && nxp < 5.0f && -nzp > 3.3f && -nzp < 3.8f && dbgN < 14;
                            if (!Physics.Raycast(wp, Vector3.down, out var hit, 0.95f, ~0, QueryTriggerInteraction.Ignore)) { if (watch) { dbgN++; sb.Append($"\n  watch ({nxp:0.00},{-nzp:0.00}) from y{p.y:0.00}: no ground"); } continue; }
                            float gy = h.transform.InverseTransformPoint(hit.point).y; if (gy - p.y > 0.4f || p.y - gy > 0.7f) { if (watch) { dbgN++; sb.Append($"\n  watch ({nxp:0.00},{-nzp:0.00}) from y{p.y:0.00}: step gy={gy:0.00} {hit.collider.name}"); } continue; }
                            Vector3 a = h.transform.TransformPoint(new Vector3(nxp, gy + 0.65f, nzp)), b = h.transform.TransformPoint(new Vector3(nxp, gy + 1.5f, nzp));
                            if (Physics.CheckCapsule(a, b, 0.28f, ~0, QueryTriggerInteraction.Ignore)) { if (watch) { dbgN++; sb.Append($"\n  watch ({nxp:0.00},{-nzp:0.00}) from y{p.y:0.00}: capsule at gy={gy:0.00}"); } continue; }
                            q.Enqueue(new Vector3(nxp, gy, nzp));
                        }
                    }
                    var miss = new System.Collections.Generic.List<string>();
                    foreach (var r in h.rooms)
                    {
                        if (r.use == "stairfoot") continue; total++; bool ok = false; foreach (var p in reached) if (Mathf.Abs(p.y - r.centre.y) < 0.9f && (p.x - r.centre.x) * (p.x - r.centre.x) + (p.z - r.centre.z) * (p.z - r.centre.z) < 1.6f * 1.6f) { ok = true; break; }
                        if (!ok) { bad++; miss.Add(r.type + r.lv + (r.use != r.type && r.use != null ? "/" + r.use : ""));
                            if (diag++ < 4)
                            {
                                Vector3 bp = reached[0]; float bd = 1e9f; foreach (var p in reached) { if (Mathf.Abs(p.y - r.centre.y) > 0.9f) continue; float dd2 = (p.x - r.centre.x) * (p.x - r.centre.x) + (p.z - r.centre.z) * (p.z - r.centre.z); if (dd2 < bd) { bd = dd2; bp = p; } }
                                sb.Append($"\n    [{h.name} {r.type}{r.lv}] centre local ({r.centre.x:0.0},{r.centre.z:0.0}) nearest reached ({bp.x:0.0},{bp.z:0.0}) dist {Mathf.Sqrt(bd):0.0}; blockers around it:");
                                foreach (var dv in new[] { new Vector2(0.2f, 0), new Vector2(-0.2f, 0), new Vector2(0, 0.2f), new Vector2(0, -0.2f) })
                                {
                                    Vector3 a = h.transform.TransformPoint(new Vector3(bp.x + dv.x, bp.y + 0.5f, bp.z + dv.y)), b2 = h.transform.TransformPoint(new Vector3(bp.x + dv.x, bp.y + 1.5f, bp.z + dv.y));
                                    foreach (var c in Physics.OverlapCapsule(a, b2, 0.2f, ~0, QueryTriggerInteraction.Ignore)) { var lb = h.transform.InverseTransformPoint(c.bounds.center); var ls = c.bounds.size; sb.Append($" {c.name}@({lb.x:0.0},{lb.y:0.0},{lb.z:0.0}) sz({ls.x:0.0},{ls.y:0.0},{ls.z:0.0})"); }
                                    sb.Append(" |");
                                }
                            }
                        }
                    }
                    Vector3 top = reached[0]; foreach (var p in reached) if (p.y > top.y) top = p; if (miss.Count > 0) sb.Append($"\n  {h.name} [{h.variant}]: top y={top.y:0.00} at ({top.x:0.0},{top.z:0.0}) zone x {zr.xMin:0.0}..{zr.xMax:0.0} reached {reached.Count} cells, unreachable [{string.Join(",", miss)}]");
                    foreach (var d in h.doors) if (d.door != null) foreach (var c in d.door.GetComponentsInChildren<Collider>()) c.enabled = true;
                    yield return null;
                }
                Debug.Log($"[ASBO] reach: {bad}/{total} rooms unreachable{sb}"); Destroy(gameObject);
            }
        }

        /// <summary>The same physical flood for the shops and the flats over them (unit footprint: lx across, d 0.14..10.86).</summary>
        /// <summary>The one-room public buildings (variant "hall"): flood from outside the front door and count the spots you can get to.</summary>
        /// <summary>Walk-in test for one building with a Home on it: flood from a point outside (in its frame), every spot reached?</summary>
        public static void ReachHome(string goName, float sx, float sy, float sz, float x0, float x1, float z0, float z1)
        { var r = new GameObject("HomeReach").AddComponent<RunReachHome>(); r.n = goName.Replace("-", " ").Replace("~", "-"); r.seed = new Vector3(sx, sy, sz); r.box = Rect.MinMaxRect(x0, z0, x1, z1); }
        class RunReachHome : MonoBehaviour
        {
            public string n; public Vector3 seed; public Rect box;
            IEnumerator Start()
            {
                yield return null; var g = GameObject.Find(n); var h = g != null ? g.GetComponent<Home>() : null;
                if (h == null) { Debug.Log("[ASBO] homereach: no " + n); Destroy(gameObject); yield break; }
                var tr = h.transform; float cs = box.width * box.height > 600f ? 0.2f : 0.1f; var seen = new System.Collections.Generic.HashSet<long>();
                { var sp0 = tr.TransformPoint(seed + Vector3.up * 0.6f); if (Physics.Raycast(sp0, Vector3.down, out var h0, 3f, ~0, QueryTriggerInteraction.Ignore)) Debug.Log($"[ASBO] homereach seed ground {tr.InverseTransformPoint(h0.point).y:0.00} on {h0.collider.name}<{(h0.collider.transform.parent ? h0.collider.transform.parent.name : "")}"); } var q = new System.Collections.Generic.Queue<Vector3>(); var reached = new System.Collections.Generic.List<Vector3>();
                q.Enqueue(seed); int guard = 0; float top = -99f;
                while (q.Count > 0 && guard++ < 4000000)
                {
                    var p = q.Dequeue(); long key = ((long)Mathf.RoundToInt((p.x + 100f) / cs) * 8192 + Mathf.RoundToInt((p.z + 100f) / cs)) * 128 + Mathf.RoundToInt((p.y + 10f) / 0.5f);
                    if (!seen.Add(key)) continue; reached.Add(p); top = Mathf.Max(top, p.y);
                    foreach (var dv in new[] { new Vector2(cs, 0), new Vector2(-cs, 0), new Vector2(0, cs), new Vector2(0, -cs) })
                    {
                        float nx = p.x + dv.x, nz = p.z + dv.y; if (nx < box.xMin || nx > box.xMax || nz < box.yMin || nz > box.yMax) continue;
                        if (!Physics.Raycast(tr.TransformPoint(new Vector3(nx, p.y + 0.45f, nz)), Vector3.down, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        float gy = tr.InverseTransformPoint(hit.point).y; if (gy - p.y > 0.35f || p.y - gy > 0.7f) continue;
                        if (Physics.CheckCapsule(tr.TransformPoint(new Vector3(nx, gy + 0.65f, nz)), tr.TransformPoint(new Vector3(nx, gy + 1.5f, nz)), 0.28f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        q.Enqueue(new Vector3(nx, gy, nz));
                    }
                    if (guard % 20000 == 0) yield return null;
                }
                var miss = new System.Collections.Generic.List<string>(); int ok = 0;
                foreach (var sp in h.spots) { bool got = false; float best = 99f; foreach (var p in reached) { if (Mathf.Abs(p.y - sp.pos.y) > 0.6f) continue; float dd = (p.x - sp.pos.x) * (p.x - sp.pos.x) + (p.z - sp.pos.z) * (p.z - sp.pos.z); best = Mathf.Min(best, dd); if (dd < 1.4f * 1.4f) { got = true; break; } } if (got) ok++; else miss.Add($"{sp.tag}@{sp.pos.y:0.0}({Mathf.Sqrt(best):0.0})"); }
                Debug.Log($"[ASBO] homereach {n}: {reached.Count} cells, top {top:0.0}, spots {ok}/{h.spots.Count} [{string.Join(", ", miss)}]");
                Destroy(gameObject);
            }
        }

        /// <summary>Climb test indoors: in every room of a sample of homes, stand near each wall facing it and ask whether a jump
        /// (or a sprinting wall climb) would take you up: indoors that should only ever be onto furniture, never through a ceiling.</summary>
        public static void ClimbIndoors() { new GameObject("ClimbIndoors").AddComponent<RunClimb>(); }
        class RunClimb : MonoBehaviour
        {
            IEnumerator Start()
            {
                var pc = FindFirstObjectByType<PlayerCtl>(); if (pc == null) { Destroy(gameObject); yield break; }
                var homes = new System.Collections.Generic.List<Home>(); foreach (var h in Home.All) if (h != null && h.rooms.Count > 0 && !h.shop && h.gameObject.activeInHierarchy) homes.Add(h);
                homes.Sort((a, b) => string.CompareOrdinal(a.name, b.name)); int step = Mathf.Max(1, homes.Count / 60);
                int tries = 0, up = 0, furn = 0; var bad = new System.Collections.Generic.List<string>();
                for (int hi = 0; hi < homes.Count; hi += step)
                {
                    var h = homes[hi]; var tr = h.transform;
                    foreach (var r in h.rooms)
                    {
                        if (r.type == "cupboard" || r.u1 - r.u0 < 1.6f || r.d1 - r.d0 < 1.6f) continue;
                        float hw = (r.u1 - r.u0) * 0.5f - 0.75f, hd = (r.d1 - r.d0) * 0.5f - 0.75f;
                        foreach (var (dx, dz) in new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) })
                        {
                            Vector3 lp = r.centre + new Vector3(dx * hw, 0.05f, dz * hd); Vector3 wp = tr.TransformPoint(lp), fw = tr.TransformDirection(new Vector3(dx, 0f, dz));
                            if (!Physics.Raycast(wp + Vector3.up * 0.8f, Vector3.down, out var g, 1.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            pc.Teleport(g.point + Vector3.up * 0.05f, Quaternion.LookRotation(fw).eulerAngles.y, 10f); yield return null; yield return null;
                            foreach (bool wall in new[] { false, true })
                            {
                                tries++;
                                if (!pc.LedgeTest(wall, out var top, out var why)) continue;
                                float rise = top.y - pc.transform.position.y;
                                if (rise < 1.25f) { furn++; continue; }
                                up++; if (bad.Count < 14) bad.Add($"{h.name}:{r.type}{(wall ? " wall" : "")} +{rise:0.0}m ({why})");
                            }
                        }
                    }
                }
                Debug.Log($"[ASBO] climbindoors: {tries} tries in {homes.Count / step} homes: {up} would go up through a ceiling, {furn} onto furniture [{string.Join(" | ", bad)}]");
                Destroy(gameObject);
            }
        }

        /// <summary>Door swing test: every door that knows its way in, and every outside door, checked to open towards its property.</summary>
        /// <summary>
        /// Inside doors: open, does the leaf end up in the room or out in the hall? Measured from the walls themselves: the narrower
        /// way across (rays both ways along each axis) where the leaf lands against the other side of the door. A hall is narrow.
        /// </summary>
        public static void DoorRooms()
        {
            var cols = new System.Collections.Generic.List<Collider>(); foreach (var d in PropDoor.All) if (d != null) foreach (var c in d.GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; cols.Add(c); }
            Physics.SyncTransforms();
            float Span(Vector3 p)
            {
                float R(Vector3 dir) => Physics.Raycast(p, dir, out var h, 12f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 12f;
                return Mathf.Min(R(Vector3.right) + R(Vector3.left), R(Vector3.forward) + R(Vector3.back));
            }
            int n = 0, wrong = 0, both = 0; var bad = new System.Collections.Generic.List<string>();
            foreach (var d in PropDoor.All)
            {
                if (d == null || d.id != "door" || d.lockTag == "front" || d.lockTag == "back" || d.lockTag == "shopfront" || d.lockTag == "exit") continue;
                Vector3 p = d.transform.position; Vector3 lc = d.OpenLeafCentre(); Vector3 f = d.transform.forward; f.y = 0f; f.Normalize();
                float side = Mathf.Sign(Vector3.Dot(lc - p, f)); Vector3 c = d.leaf != null ? d.leaf.position : p; c.y = p.y + 1.2f;
                float sIn = Span(c + f * side * 0.9f), sOut = Span(c - f * side * 0.9f); n++;
                if (sIn < 1.7f && sOut > 2.1f)
                {
                    wrong++;
                    string RoomAt(Vector3 w)
                    {
                        foreach (var h in Home.All) { if (h == null) continue; bool mine = false; foreach (var r in h.doors) if (r.door == d) mine = true; if (!mine) continue;
                            var l = h.transform.InverseTransformPoint(w);
                            foreach (var r in h.rooms) if (Mathf.Abs(l.x - r.centre.x) <= (r.u1 - r.u0) * 0.5f && Mathf.Abs(l.z - r.centre.z) <= (r.d1 - r.d0) * 0.5f && Mathf.Abs(l.y - r.centre.y) < 2.2f) return r.type + (string.IsNullOrEmpty(r.use) ? "" : "/" + r.use);
                            return "none"; }
                        return "?";
                    }
                    if (bad.Count < 12) bad.Add($"{d.transform.parent?.name} in {sIn:0.0} {RoomAt(c + f * side * 0.9f)} out {sOut:0.0} {RoomAt(c - f * side * 0.9f)}");
                }
                else if (sIn < 1.7f && sOut < 1.7f) both++;
            }
            foreach (var c in cols) if (c != null) c.enabled = true;
            Debug.Log($"[ASBO] doorrooms: inside doors opening into a hall instead of the room: {wrong}/{n} (hall both sides {both}) [{string.Join(" | ", bad)}]");
        }

        /// <summary>Inside doors close up, shut and open, from the hall side (Shots/views/door_N_shut/open): do they fill their frames, which way do they go.</summary>
        public static void DoorLook(string block) { new GameObject("DoorLook").AddComponent<RunDoorLook>().block = block; }
        class RunDoorLook : MonoBehaviour
        {
            public string block;
            IEnumerator Start()
            {
                TowerInterior ti = null; foreach (var t in TowerInterior.All) if (t != null && t.block.Replace(" ", "-") == block) ti = t;
                if (ti == null) { Destroy(gameObject); yield break; }
                ti.BuildForTest(2); yield return null;
                int n = 0;
                var ds = new System.Collections.Generic.List<PropDoor>();
                foreach (var h in Home.All) if (h != null && h != ti.core && h.transform.IsChildOf(ti.transform)) foreach (var r in h.doors) if (r.door != null && r.door.id == "door" && r.tag != "front") ds.Add(r.door);
                Debug.Log($"[ASBO] doorlook: {ds.Count} inside doors");
                foreach (var d in ds)
                {
                    if (n >= 4) break;
                    Vector3 p = d.transform.position, f = d.transform.forward; f.y = 0f; f.Normalize();
                    Vector3 lc = d.OpenLeafCentre(); float side = Mathf.Sign(Vector3.Dot(lc - p, f)); Vector3 mid = d.leaf != null ? d.leaf.position : p; mid.y = p.y + 1.1f;
                    Vector3 c = mid - f * side * 1.9f + Vector3.up * 0.4f; // stood on the side it opens away from
                    var pc = FindFirstObjectByType<PlayerCtl>(); pc.Teleport(new Vector3(c.x, p.y + 0.05f, c.z), 0f, 8f);
                    foreach (var r in pc.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = true;
                    yield return new WaitForSeconds(1.5f);
                    { var rs = d.GetComponentsInChildren<Renderer>(true); var fit = d.leaf != null ? d.leaf.Find("Fit") : null; string info = ""; foreach (var r in rs) info += $"{r.name}:{r.enabled}/{r.gameObject.activeInHierarchy}/{r.bounds.size.x:0.00}x{r.bounds.size.y:0.00}@{(r.bounds.center - mid):F2} "; Debug.Log($"[ASBO] doorlook {n}: open {d.open} leafScale {d.leaf?.localScale} fit {(fit != null ? fit.localScale.ToString() : "none")} | {info}"); }
                    DebugCmd.ShotAt(c.x, c.y, c.z, mid.x, mid.y, mid.z, $"door_{n}_shut");
                    d.Toggle(c); yield return new WaitForSeconds(1.2f);
                    DebugCmd.ShotAt(c.x, c.y, c.z, mid.x, mid.y, mid.z, $"door_{n}_open"); d.Toggle(c); yield return new WaitForSeconds(0.2f); n++;
                }
                Destroy(gameObject);
            }
        }

        /// <summary>A plan view of a tower floor: an orthographic camera just under the ceiling looking down (Shots/views/plan_block_f).</summary>
        public static void TowerPlan(string block, int floor)
        {
            foreach (var ti in TowerInterior.All)
            {
                if (ti == null || ti.block.Replace(" ", "-") != block) continue;
                ti.BuildForTest(floor); Physics.SyncTransforms();
                var tr = ti.transform; float y = ti.Yf(floor) + 2.0f; Vector3 c = tr.TransformPoint(new Vector3(ti.W * 0.5f, y, ti.D * 0.5f));
                var cg = new GameObject("PlanCam"); var cam = cg.AddComponent<Camera>(); cam.orthographic = true; cam.orthographicSize = Mathf.Max(ti.W, ti.D) * 0.55f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 6f;
                cam.transform.position = c; cam.transform.rotation = Quaternion.LookRotation(Vector3.down, tr.forward);
                var rt = new RenderTexture(1200, 1200, 24); cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(1200, 1200, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1200, 1200), 0, 0); tex.Apply(); RenderTexture.active = null;
                string dir = System.IO.Path.GetFullPath(Application.dataPath + "/../Shots/views"); System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllBytes($"{dir}/plan_{block}_{floor}.png", tex.EncodeToPNG());
                cam.targetTexture = null; Object.Destroy(rt); Object.Destroy(cg);
                foreach (var h in ti.GetComponentsInChildren<Home>()) { if (h == ti.core || h.rooms.Count == 0) continue; var rs = new System.Collections.Generic.List<string>(); foreach (var r in h.rooms) rs.Add($"{r.type}{(r.u1 - r.u0):0.0}x{(r.d1 - r.d0):0.0}"); Debug.Log($"[ASBO] plan {h.label} {h.variant}: {string.Join(", ", rs)}"); }
                Debug.Log($"[ASBO] plan {block} floor {floor} (W {ti.W:0.0} D {ti.D:0.0})"); return;
            }
            Debug.Log("[ASBO] plan: no block " + block);
        }

        public static void DoorSwing()
        {
            int all = 0, set = 0, outside = 0, wrong = 0; var bad = new System.Collections.Generic.List<string>(); var byTag = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var d in PropDoor.All) { if (d == null) continue; all++; if (d.into != 0) set++; else { string k = string.IsNullOrEmpty(d.lockTag) ? "(inner)" : d.lockTag; byTag[k] = byTag.TryGetValue(k, out var c) ? c + 1 : 1; } }
            foreach (var h in Home.All)
            {
                if (h == null) continue;
                foreach (var r in h.doors)
                {
                    if (r.door == null || !(r.tag == "front" || r.tag == "back" || r.tag == "shopfront")) continue; outside++;
                    Vector3 p = r.door.transform.position, f = r.door.transform.forward; f.y = 0f; f.Normalize();
                    // where the leaf actually ends up when it's opened, against the middle of the property
                    Vector3 lc = r.door.OpenLeafCentre(), shut = p;
                    float dIn = (lc - h.WCentre).WithY(0f).sqrMagnitude, dOut = (shut - (lc - shut) - h.WCentre).WithY(0f).sqrMagnitude;
                    if (r.door.into == 0 || dIn >= dOut) { wrong++; if (bad.Count < 10) bad.Add($"{h.name}:{r.tag} into {r.door.into}"); }
                }
            }
            // every door with a known inside: does the open leaf land on that side?
            int checkedAll = 0, swingWrong = 0;
            foreach (var d in PropDoor.All) { if (d == null || d.into == 0 || d.id == "vault_door") continue; checkedAll++; Vector3 f = d.transform.forward; f.y = 0f; if (Vector3.Dot((d.OpenLeafCentre() - d.transform.position).WithY(0f), f * d.into) <= 0f) swingWrong++; }
            Debug.Log($"[ASBO] doorswing: open leaf on the wrong side of its door: {swingWrong}/{checkedAll}");
            var tags = new System.Collections.Generic.List<string>(); foreach (var kv in byTag) tags.Add(kv.Key + " " + kv.Value);
            Debug.Log($"[ASBO] doorswing: {set}/{all} doors know their way in (unset: {string.Join(", ", tags)}); outside doors opening the wrong way: {wrong}/{outside} [{string.Join(" | ", bad)}]");
        }

        /// <summary>Pictures of the crouch: standing for comparison, crouched still from the side, front and back, and sneaking along.</summary>
        /// <summary>Walk the fire escape: flood from the ground at its foot (a player-sized capsule, stepping like the controller) and see how high it gets.</summary>
        public static void FireEscapeWalk()
        {
            Vector3 c = Dressing.FireEscapeAt; if (c == Vector3.zero) { Debug.Log("[ASBO] fewalk: no fire escape"); return; }
            const float cs = 0.1f; var seen = new System.Collections.Generic.HashSet<long>(); var q = new System.Collections.Generic.Queue<Vector3>(); float top = -99f; int n = 0;
            Vector3 seed = c + Vector3.right * 3.3f; if (Physics.Raycast(seed + Vector3.up * 2f, Vector3.down, out var g0, 4f, ~0, QueryTriggerInteraction.Ignore)) seed.y = g0.point.y;
            q.Enqueue(seed); int guard = 0;
            while (q.Count > 0 && guard++ < 600000)
            {
                var p = q.Dequeue(); long key = ((long)Mathf.RoundToInt((p.x - c.x + 50f) / cs) * 2048 + Mathf.RoundToInt((p.z - c.z + 50f) / cs)) * 256 + Mathf.RoundToInt((p.y + 5f) / 0.3f);
                if (!seen.Add(key)) continue; n++; top = Mathf.Max(top, p.y - c.y);
                foreach (var dv in new[] { new Vector3(cs, 0, 0), new Vector3(-cs, 0, 0), new Vector3(0, 0, cs), new Vector3(0, 0, -cs) })
                {
                    Vector3 np = p + dv; if (Mathf.Abs(np.x - c.x) > 5f || Mathf.Abs(np.z - c.z) > 5f) continue;
                    if (!Physics.Raycast(np + Vector3.up * 0.45f, Vector3.down, out var h, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    float gy = h.point.y; if (gy - p.y > 0.35f || p.y - gy > 0.7f) continue;
                    if (Physics.CheckCapsule(new Vector3(np.x, gy + 0.65f, np.z), new Vector3(np.x, gy + 1.5f, np.z), 0.28f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    q.Enqueue(new Vector3(np.x, gy, np.z));
                }
            }
            Debug.Log($"[ASBO] fewalk: from the ground at the foot, got {top:0.0} m up (top landing about {Dressing.FireEscapeTop - 1.4f:0.0} m) over {n} cells");
        }

        /// <summary>Measure the fire escape kit pieces as placed: the landing's floor height and any gaps (the stair hatch) along it, and the stair
        /// flight's top surface profile (which end is low, where it starts and ends), in the escape's own along-the-wall axis.</summary>
        public static void FireEscapeMeasure()
        {
            var dr = GameObject.Find("Dressing"); if (dr == null) return;
            foreach (Transform t in dr.transform)
            {
                if (!(t.name.StartsWith("fe_platform") || t.name.StartsWith("fe_stairs"))) continue;
                Vector3 o = t.position, al = t.right, dep = t.forward; var sb = new System.Text.StringBuilder($"[ASBO] femeasure {t.name} at {o} scale {t.localScale.y:0.00} right {al} fwd {dep}: ");
                foreach (float dz in new[] { -0.4f, 0f, 0.4f })
                {
                    sb.Append($" depth {dz}: ");
                    for (float a = -3f; a <= 3.01f; a += 0.25f)
                    {
                        Vector3 p = o + al * a + dep * dz + Vector3.up * 6f; string v = ".";
                        var hits = Physics.RaycastAll(p, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore); float best = -99f;
                        foreach (var h in hits) if (h.collider.transform.IsChildOf(t)) best = Mathf.Max(best, h.point.y - o.y);
                        if (best > -90f) v = best.ToString("0.00");
                        sb.Append(v + " ");
                    }
                }
                Debug.Log(sb.ToString());
            }
        }

        public static void CrouchShots() { new GameObject("CrouchShots").AddComponent<RunCrouch>(); }
        class RunCrouch : MonoBehaviour
        {
            IEnumerator Start()
            {
                var pc = FindFirstObjectByType<PlayerCtl>(); if (pc == null) { Destroy(gameObject); yield break; }
                Vector3 at = new Vector3(-96f, 12.15f, 158f);   // the car park's roof deck: flat, empty, nobody wandering into shot
                pc.Teleport(at, 90f, 10f); yield return new WaitForSeconds(2.5f);
                Debug.Log($"[ASBO] crouchshots: standing at {pc.transform.position}, grounded {pc.GetComponent<CharacterController>().isGrounded}");
                void Shot(Vector3 off, string n) { Vector3 p = pc.transform.position, f = pc.transform.forward, r = pc.transform.right; Vector3 c = p + f * off.z + r * off.x + Vector3.up * off.y; Vector3 l = p + Vector3.up * 0.75f; DebugCmd.ShotAt(c.x, c.y, c.z, l.x, l.y, l.z, n); }
                Shot(new Vector3(2.6f, 1.1f, 0.3f), "cr_stand_side"); yield return new WaitForSeconds(0.3f);
                PlayerCtl.crouchTap = true; yield return new WaitForSeconds(3.5f); // well after getting down
                Shot(new Vector3(2.6f, 1.0f, 0.3f), "cr_side"); yield return new WaitForSeconds(0.3f);
                Shot(new Vector3(0.3f, 1.0f, 2.6f), "cr_front"); yield return new WaitForSeconds(0.3f);
                Shot(new Vector3(-0.5f, 1.3f, -2.6f), "cr_back"); yield return new WaitForSeconds(0.3f);
                PlayerCtl.TestInput = new Vector2(0f, 0.6f); yield return new WaitForSeconds(1.4f);
                Shot(new Vector3(2.6f, 1.0f, 0.6f), "cr_move_side"); yield return new WaitForSeconds(0.25f);
                Shot(new Vector3(0.4f, 1.0f, 3.2f), "cr_move_front"); yield return new WaitForSeconds(0.25f);
                PlayerCtl.TestInput = null; PlayerCtl.crouchTap = true;
                Debug.Log($"[ASBO] crouchshots done, crouched now {pc.Crouched}");
                Destroy(gameObject);
            }
        }

        public static void ReachLockups() { new GameObject("LockupReach").AddComponent<RunLockups>(); }
        class RunLockups : MonoBehaviour
        {
            IEnumerator Start()
            {
                yield return null; int tot = 0, bad = 0;
                foreach (var lk in FindObjectsByType<Lockup>(FindObjectsSortMode.None))
                {
                    lk.OpenAll(); Physics.SyncTransforms(); var h = lk.GetComponent<Home>(); var tr = lk.transform; const float cs = 0.1f;
                    float L = lk.leaves.Length * (h.radius - 3f) * 2f / lk.leaves.Length, D = h.midZ * 2f;
                    var seen = new System.Collections.Generic.HashSet<long>(); var q = new System.Collections.Generic.Queue<Vector3>(); var reached = new System.Collections.Generic.List<Vector3>();
                    for (float x = 0.5f; x < L; x += 1f) q.Enqueue(new Vector3(Mathf.Round(x / cs) * cs, 0.02f, -1.2f));
                    int guard = 0;
                    while (q.Count > 0 && guard++ < 400000)
                    {
                        var p = q.Dequeue(); long key = (long)Mathf.RoundToInt((p.x + 50f) / cs) * 8192 + Mathf.RoundToInt((p.z + 50f) / cs);
                        if (!seen.Add(key)) continue; reached.Add(p);
                        foreach (var dv in new[] { new Vector2(cs, 0), new Vector2(-cs, 0), new Vector2(0, cs), new Vector2(0, -cs) })
                        {
                            float nx = p.x + dv.x, nz = p.z + dv.y; if (nx < -1f || nx > L + 1f || nz < -1.6f || nz > D) continue;
                            if (!Physics.Raycast(tr.TransformPoint(new Vector3(nx, p.y + 0.45f, nz)), Vector3.down, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            float gy = tr.InverseTransformPoint(hit.point).y; if (gy - p.y > 0.35f || p.y - gy > 0.7f) continue;
                            if (Physics.CheckCapsule(tr.TransformPoint(new Vector3(nx, gy + 0.65f, nz)), tr.TransformPoint(new Vector3(nx, gy + 1.5f, nz)), 0.28f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            q.Enqueue(new Vector3(nx, gy, nz));
                        }
                    }
                    var miss = new System.Collections.Generic.List<string>(); int n = 0;
                    foreach (var sp in h.spots) { n++; bool g = false; foreach (var p in reached) { float dx = p.x - sp.pos.x, dz = p.z - sp.pos.z; if (dx * dx + dz * dz < 0.9f * 0.9f) { g = true; break; } } if (!g) miss.Add(sp.room + ":" + sp.tag + "(" + (Lockup.Theme)lk.theme[sp.room] + ")"); }
                    tot += n; bad += miss.Count;
                    Debug.Log($"[ASBO] lockreach {tr.name}: {n - miss.Count}/{n} spots, {reached.Count} cells [{string.Join(",", miss)}]");
                    yield return null;
                }
                Debug.Log($"[ASBO] lockreach total: {tot - bad}/{tot}");
                Destroy(gameObject);
            }
        }

        public static void ReachHalls() { new GameObject("HallReach").AddComponent<RunHalls>(); }
        class RunHalls : MonoBehaviour
        {
            IEnumerator Start()
            {
                yield return new WaitForSeconds(0.5f);
                foreach (var h in new System.Collections.Generic.List<Home>(Home.All))
                {
                    if (h == null || !(h.variant == "hall" || (h.variant != null && h.variant.StartsWith("house-down"))) || h.doors.Count == 0 || h.doors[0].door == null) continue;
                    bool house = h.variant.StartsWith("house");
                    foreach (var d in h.doors) if (d.door != null) foreach (var c in d.door.GetComponentsInChildren<Collider>()) c.enabled = false;
                    Home upH = null; if (house) { var ug = GameObject.Find(h.name + " upstairs"); if (ug != null) upH = ug.GetComponentInChildren<Home>(); if (upH != null) foreach (var d in upH.doors) if (d.door != null) foreach (var c in d.door.GetComponentsInChildren<Collider>()) c.enabled = false; }
                    Physics.SyncTransforms(); var zr = h.zoneRects[0]; const float cs = 0.1f; var tr = h.transform;
                    var seen = new System.Collections.Generic.HashSet<long>(); var q = new System.Collections.Generic.Queue<Vector3>(); var reached = new System.Collections.Generic.List<Vector3>();
                    var fd = h.doors.Count > 0 && h.doors[0].door != null ? tr.InverseTransformPoint(h.doors[0].door.transform.position) : new Vector3(zr.center.x, 0.45f, 0f);
                    float Snap(float v) => Mathf.Round(v / cs) * cs; float y0 = h.rooms.Count > 0 ? h.rooms[0].centre.y : 0.45f;
                    var fdr = h.doors.Find(x => x.tag == "front" && x.door != null) ?? h.doors[0]; float fdx = tr.InverseTransformPoint(fdr.door.transform.position).x;
                    float sy = house ? -0.4f : 0.02f; foreach (float ox in new[] { -0.3f, 0f, 0.3f }) q.Enqueue(new Vector3(Snap(fdx + ox), sy, Snap(1.0f)));
                    { var sp = tr.TransformPoint(new Vector3(Snap(fdx), sy + 0.45f, Snap(1.0f))); bool hh0 = Physics.Raycast(sp, Vector3.down, out var h0, 1.2f, ~0, QueryTriggerInteraction.Ignore); Debug.Log($"[ASBO] reachseed {h.name}: fdx {fdx:0.00} ray {hh0} {(hh0 ? h0.collider.name + "@" + tr.InverseTransformPoint(h0.point).y.ToString("0.00") : "")} zr {zr}"); }
                    int guard = 0; var rj = new int[4]; string rjn = null, rjh = null; float ymax = -9f;
                    while (q.Count > 0 && guard++ < 300000)
                    {
                        var p = q.Dequeue(); long key = ((long)Mathf.RoundToInt((p.x + 50f) / cs) * 8192 + Mathf.RoundToInt((p.z + 50f) / cs)) * 64 + Mathf.RoundToInt(p.y / 0.3f);
                        if (!seen.Add(key)) continue; reached.Add(p); if (p.y > ymax) ymax = p.y;
                        foreach (var dv in new[] { new Vector2(cs, 0), new Vector2(-cs, 0), new Vector2(0, cs), new Vector2(0, -cs) })
                        {
                            float nx = p.x + dv.x, nz = p.z + dv.y; if (nx < zr.xMin - 1f || nx > zr.xMax + 1f || nz < zr.yMin - 1f || nz > 1.5f) { rj[0]++; continue; }
                            Vector3 wp = tr.TransformPoint(new Vector3(nx, p.y + 0.45f, nz));
                            if (!Physics.Raycast(wp, Vector3.down, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore)) { rj[1]++; if (p.y > 0.5f && rjh == null) rjh = $"noray@{nx:0.0},{p.y:0.00},{nz:0.0}"; continue; }
                            float gy = tr.InverseTransformPoint(hit.point).y; if (gy - p.y > 0.4f || p.y - gy > 0.7f) { rj[2]++; if (p.y > 0.5f && rjh == null) rjh = $"step {hit.collider.name}@{nx:0.0},{p.y:0.00}->{gy:0.00},{nz:0.0}"; continue; }
                            var cap = Physics.OverlapCapsule(tr.TransformPoint(new Vector3(nx, gy + 0.65f, nz)), tr.TransformPoint(new Vector3(nx, gy + 1.5f, nz)), 0.28f, ~0, QueryTriggerInteraction.Ignore);
                            if (cap.Length > 0) { rj[3]++; if ((p.y > 0.5f || (nz < 0.1f && nz > -0.6f && Mathf.Abs(nx - fdx) < 0.6f)) && rjh == null) rjh = "cap " + cap[0].name + "/" + (cap[0].transform.parent != null ? cap[0].transform.parent.name : "-") + $"@{nx:0.0},{gy:0.00},{nz:0.0}"; if (rjn == null) rjn = cap[0].name + "/" + (cap[0].transform.parent != null ? cap[0].transform.parent.name : "") + "@" + nx.ToString("0.0") + "," + gy.ToString("0.00") + "," + nz.ToString("0.0"); continue; }
                            q.Enqueue(new Vector3(nx, gy, nz));
                        }
                    }
                    int ok = 0; var miss = new System.Collections.Generic.List<string>(); int inside = 0; foreach (var p in reached) if (zr.Contains(new Vector2(p.x, p.z))) inside++;
                    Debug.Log($"[ASBO] reachrej {h.name}: reached {reached.Count}, bounds {rj[0]} noray {rj[1]} step {rj[2]} capsule {rj[3]} first {rjn} ymax {ymax:0.00} high {rjh}");
                    if (house)
                    {
                        // every room downstairs and up (the upstairs home is a sibling named "<name> upstairs"), by its u, d rect
                        var homes = new System.Collections.Generic.List<Home> { h }; var upg = GameObject.Find(h.name + " upstairs"); if (upg != null) { var uh = upg.GetComponentInChildren<Home>(); if (uh != null) homes.Add(uh); }
                        int rt = 0, rb = 0; var rmiss = new System.Collections.Generic.List<string>();
                        foreach (var hh2 in homes) foreach (var rr in hh2.rooms)
                        {
                            rt++; bool got = false;
                            foreach (var p in reached) { var lp = hh2.transform.InverseTransformPoint(tr.TransformPoint(p)); if (Mathf.Abs(lp.y - rr.centre.y) < 0.6f && Mathf.Abs(lp.x - rr.centre.x) < (rr.u1 - rr.u0) * 0.5f - 0.15f && Mathf.Abs(lp.z - rr.centre.z) < (rr.d1 - rr.d0) * 0.5f - 0.15f) { got = true; break; } }
                            if (!got) { rb++; rmiss.Add(rr.type + (hh2 == h ? "0" : "1")); }
                        }
                        foreach (var d in h.doors) if (d.door != null) foreach (var c in d.door.GetComponentsInChildren<Collider>()) c.enabled = true;
                        if (upH != null) foreach (var d in upH.doors) if (d.door != null) foreach (var c in d.door.GetComponentsInChildren<Collider>()) c.enabled = true;
                        Debug.Log($"[ASBO] housereach {h.name} [{h.variant}]: rooms {rt - rb}/{rt} [{string.Join(",", rmiss)}], up home {(homes.Count > 1 ? "found" : "MISSING")}");
                        yield return null; continue;
                    }
                    foreach (var sp in h.spots) { bool g = false; foreach (var p in reached) if (Mathf.Abs(p.y - sp.pos.y) < 0.7f && (p.x - sp.pos.x) * (p.x - sp.pos.x) + (p.z - sp.pos.z) * (p.z - sp.pos.z) < 1.2f) { g = true; break; } if (g) ok++; else miss.Add(sp.tag); }
                    foreach (var d in h.doors) if (d.door != null) foreach (var c in d.door.GetComponentsInChildren<Collider>()) c.enabled = true;
                    Debug.Log($"[ASBO] hallreach {h.name}: {inside} cells inside, spots {ok}/{h.spots.Count} reachable [{string.Join(",", miss)}]");
                    yield return null;
                }
                Destroy(gameObject);
            }
        }

        /// <summary>Pictures from inside a named object: the player stood at (local) at, the camera at cam looking at look, all in that object's frame.</summary>
        public static void ShotIn(string goName, float ax, float ay, float az, float cx, float cy, float cz, float lx, float ly, float lz, string tag)
        { var r = new GameObject("ShotIn").AddComponent<RunShotIn>(); r.n = goName.Replace("-", " ").Replace("~", "-"); r.at = new Vector3(ax, ay, az); r.cam = new Vector3(cx, cy, cz); r.look = new Vector3(lx, ly, lz); r.tag2 = tag; }
        class RunShotIn : MonoBehaviour
        {
            public string n, tag2; public Vector3 at, cam, look;
            IEnumerator Start()
            {
                var g = GameObject.Find(n); if (g == null) { Debug.Log("[ASBO] shotin: no " + n); Destroy(gameObject); yield break; }
                var pc = FindFirstObjectByType<PlayerCtl>(); var t = g.transform; var hm = g.GetComponent<Home>(); if (hm != null) { at += hm.centre; cam += hm.centre; look += hm.centre; }
                pc.Teleport(t.TransformPoint(at), 0f, 10f); yield return new WaitForSeconds(1.2f);
                Vector3 a = t.TransformPoint(cam), b = t.TransformPoint(look); DebugCmd.ShotAt(a.x, a.y, a.z, b.x, b.y, b.z, "in_" + tag2);
                Debug.Log($"[ASBO] shotin {n} {tag2}: player at {pc.transform.position}"); Destroy(gameObject);
            }
        }

        public static void ReachShops() { new GameObject("ShopReach").AddComponent<RunShops>(); }
        class RunShops : MonoBehaviour
        {
            IEnumerator Start()
            {
                yield return new WaitForSeconds(1f);
                var list = new System.Collections.Generic.List<Home>(); foreach (var x in Home.All) if (x != null && x.shop) list.Add(x); list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                int bad = 0, total = 0, spots = 0, doors = 0, rummage = 0; var sb = new System.Text.StringBuilder();
                foreach (var h in list)
                {
                    foreach (var d in h.doors) if (d.door != null) foreach (var c in d.door.GetComponentsInChildren<Collider>()) c.enabled = false;
                    Physics.SyncTransforms();
                    spots += h.spots.Count; doors += h.doors.Count; foreach (var s in h.spots) if (s.kind == "rummage") rummage++;
                    var zr = h.zoneRects[0]; float cs = 0.1f;
                    Home.RoomRec start = null; foreach (var r in h.rooms) if (r.type == "shop") { start = r; break; }
                    var seen = new System.Collections.Generic.HashSet<long>(); var q = new System.Collections.Generic.Queue<Vector3>(); var reached = new System.Collections.Generic.List<Vector3>();
                    // start just inside the shop door, on the pavement side
                    Vector3 s0 = start.centre; q.Enqueue(new Vector3(s0.x, s0.y + 0.05f, -1.0f));
                    // seed from the doorway: find the front door
                    foreach (var d in h.doors) if (d.tag == "shopfront" && d.door != null) { var lp = h.transform.InverseTransformPoint(d.door.transform.position); q.Clear(); foreach (float ox in new[] { 0f, 0.35f, -0.35f }) q.Enqueue(new Vector3(lp.x + ox, 0.04f, -0.6f)); }
                    int guard = 0;
                    while (q.Count > 0 && guard++ < 400000)
                    {
                        var p = q.Dequeue(); long key = ((long)Mathf.RoundToInt((p.x - zr.xMin) / cs) * 4096 + Mathf.RoundToInt((p.z + 11f) / cs)) * 64 + Mathf.RoundToInt(p.y / 0.5f);
                        if (!seen.Add(key)) continue; reached.Add(p);
                        foreach (var dv in new[] { new Vector2(cs, 0), new Vector2(-cs, 0), new Vector2(0, cs), new Vector2(0, -cs) })
                        {
                            float nxp = p.x + dv.x, nzp = p.z + dv.y; if (nxp < zr.xMin || nxp > zr.xMax || nzp > -0.0f || nzp < -10.9f) continue;
                            Vector3 wp = h.transform.TransformPoint(new Vector3(nxp, p.y + 0.45f, nzp));
                            if (!Physics.Raycast(wp, Vector3.down, out var hit, 0.95f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            float gy = h.transform.InverseTransformPoint(hit.point).y; if (gy - p.y > 0.4f || p.y - gy > 0.7f) continue;
                            Vector3 a = h.transform.TransformPoint(new Vector3(nxp, gy + 0.65f, nzp)), b = h.transform.TransformPoint(new Vector3(nxp, gy + 1.5f, nzp));
                            if (Physics.CheckCapsule(a, b, 0.28f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            q.Enqueue(new Vector3(nxp, gy, nzp));
                        }
                    }
                    var miss = new System.Collections.Generic.List<string>(); float topY = 0f; foreach (var p in reached) topY = Mathf.Max(topY, p.y);
                    foreach (var r in h.rooms)
                    {
                        total++; bool ok = false; foreach (var p in reached) if (Mathf.Abs(p.y - r.centre.y) < 0.9f && (p.x - r.centre.x) * (p.x - r.centre.x) + (p.z - r.centre.z) * (p.z - r.centre.z) < 1.6f * 1.6f) { ok = true; break; }
                        if (!ok) { bad++; miss.Add(r.type + r.lv + (r.use != r.type && r.use != null ? "/" + r.use : "")); }
                    }
                    if (miss.Count > 0) sb.Append($"\n  {h.name} [{h.variant}] top y={topY:0.00} reached {reached.Count}, unreachable [{string.Join(",", miss)}]");
                    foreach (var d in h.doors) if (d.door != null) foreach (var c in d.door.GetComponentsInChildren<Collider>()) c.enabled = true;
                    yield return null;
                }
                Debug.Log($"[ASBO] shopreach: {bad}/{total} rooms unreachable in {list.Count} units; {spots} spots ({rummage} rummage), {doors} doors{sb}"); Destroy(gameObject);
            }
        }

        public static void MapShopNamed(string key, int lv) { foreach (var x in Home.All) if (x != null && x.shop && x.name.Replace(" ", "-") == key) { MapShopH(x, lv); return; } Debug.Log("[ASBO] shopmap: no " + key); }
        public static void MapShop(int idx, int lv)
        {
            var list = new System.Collections.Generic.List<Home>(); foreach (var x in Home.All) if (x != null && x.shop) list.Add(x); list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            MapShopH(list[idx], lv);
        }
        static void MapShopH(Home h, int lv)
        { float y = 0f; foreach (var r in h.rooms) if (r.lv == lv) { y = r.centre.y; break; }
            foreach (var dd in h.doors) if (dd.door != null) foreach (var c in dd.door.GetComponentsInChildren<Collider>()) c.enabled = false;
            Physics.SyncTransforms(); float x0 = h.zoneRects[0].xMin - 0.12f, wd = h.zoneRects[0].width + 0.24f;
            var sb = new System.Text.StringBuilder($"[ASBO] shopmap {h.name} [{h.variant}] floor {lv} y={y:0.00} width {wd:0.0}\n");
            for (float d = 0.1f; d < 11f; d += 0.1f)
            {
                for (float u = 0.1f; u < wd; u += 0.1f)
                {
                    Vector3 a = h.transform.TransformPoint(new Vector3(x0 + u, y + 0.65f, -d)), b = h.transform.TransformPoint(new Vector3(x0 + u, y + 1.5f, -d));
                    sb.Append(Physics.CheckCapsule(a, b, 0.28f, ~0, QueryTriggerInteraction.Ignore) ? '#' : '.');
                }
                sb.Append('\n');
            }
            foreach (var dd in h.doors) if (dd.door != null) foreach (var c in dd.door.GetComponentsInChildren<Collider>()) c.enabled = true;
            Debug.Log(sb.ToString());
        }
        /// <summary>ASCII map of the whole floor plan of one (unmirrored) house on one floor: # = capsule blocked, . = free (doors open).</summary>
        public static void Map(int house, int lv)
        {
            var list = new System.Collections.Generic.List<Home>(Home.All); list.RemoveAll(x => x == null); list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            var h = list[house]; float x0 = h.zoneRects[0].xMin - 0.2f; float y = HomeBuilder.HY[lv];
            foreach (var dd in h.doors) if (dd.door != null) foreach (var c in dd.door.GetComponentsInChildren<Collider>()) c.enabled = false;
            Physics.SyncTransforms();
            var sb = new System.Text.StringBuilder($"[ASBO] map {h.name} [{h.variant}] floor {lv} (u across 0.2..5.2, d down 0.1..8.5)\n");
            for (float d = 0.1f; d < 8.5f; d += 0.1f)
            {
                for (float u = 0.2f; u < 5.25f; u += 0.1f)
                {
                    Vector3 a = h.transform.TransformPoint(new Vector3(x0 + u, y + 0.65f, -d)), b = h.transform.TransformPoint(new Vector3(x0 + u, y + 1.5f, -d));
                    sb.Append(Physics.CheckCapsule(a, b, 0.28f, ~0, QueryTriggerInteraction.Ignore) ? '#' : '.');
                }
                sb.Append('\n');
            }
            Debug.Log(sb.ToString());
        }
        public static void StairProbe(int house)
        {
            var list = new System.Collections.Generic.List<Home>(Home.All); list.RemoveAll(x => x == null); list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            var h = list[house]; float x0 = h.zoneRects[0].xMin - 0.2f; var sb = new System.Text.StringBuilder("[ASBO] stairprobe:");
            foreach (var dd in h.doors) if (dd.door != null) foreach (var c in dd.door.GetComponentsInChildren<Collider>()) c.enabled = false;
            Physics.SyncTransforms();
            foreach (float u in new[] { 4.6f, 4.75f, 4.9f })
            {
                sb.Append($"\n u={u}:");
                for (float d = 3.9f; d >= 0.9f; d -= 0.2f)
                {
                    Vector3 wp = h.transform.TransformPoint(new Vector3(x0 + u, 3.2f, -d));
                    bool ray = Physics.Raycast(wp, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore); float gy = ray ? h.transform.InverseTransformPoint(hit.point).y : -9f;
                    // from just above the tread under us, not from the ceiling
                    Vector3 wp2 = h.transform.TransformPoint(new Vector3(x0 + u, 0.15f + (3.9f - d) * 0.98f + 0.45f, -d)); bool r2 = Physics.Raycast(wp2, Vector3.down, out var hit2, 0.95f, ~0, QueryTriggerInteraction.Ignore); float g2 = r2 ? h.transform.InverseTransformPoint(hit2.point).y : -9f;
                    Vector3 a = h.transform.TransformPoint(new Vector3(x0 + u, g2 + 0.5f, -d)), b = h.transform.TransformPoint(new Vector3(x0 + u, g2 + 1.5f, -d));
                    var cols = Physics.OverlapCapsule(a, b, 0.28f, ~0, QueryTriggerInteraction.Ignore); string who = ""; foreach (var c in cols) { var lb = h.transform.InverseTransformPoint(c.bounds.center); var ls = c.bounds.size; who += $" {c.name}({lb.x - x0:0.0},{lb.y:0.0},{-lb.z:0.0};{ls.x:0.0},{ls.y:0.0},{ls.z:0.0})"; }
                    sb.Append($"\n   d{d:0.0} gy={g2:0.00} blocked={cols.Length}{who}");
                }
            }
            Debug.Log(sb.ToString());
        }
        public static void ProbeGap(int house, float d)
        {
            var list = new System.Collections.Generic.List<Home>(Home.All); list.RemoveAll(x => x == null); list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            var h = list[house]; float x0 = h.zoneRects[0].xMin - 0.2f; var sb = new System.Text.StringBuilder($"[ASBO] probegap {h.name} d={d}:");
            foreach (var dd in h.doors) if (dd.door != null) foreach (var c in dd.door.GetComponentsInChildren<Collider>()) c.enabled = false;
            Physics.SyncTransforms();
            for (float u = 2.2f; u <= 4.4f; u += 0.1f)
            {
                Vector3 a = h.transform.TransformPoint(new Vector3(x0 + u, 0.15f + 0.5f, -d)), b = h.transform.TransformPoint(new Vector3(x0 + u, 0.15f + 1.5f, -d));
                var cols = Physics.OverlapCapsule(a, b, 0.2f, ~0, QueryTriggerInteraction.Ignore); sb.Append($"\n  u{u:0.0}:");
                foreach (var c in cols) { var lb = h.transform.InverseTransformPoint(c.bounds.center); var ls = c.bounds.size; sb.Append($" {c.name}@({lb.x - x0:0.00},{lb.y:0.0},{-lb.z:0.00}) sz({ls.x:0.00},{ls.y:0.0},{ls.z:0.00})"); }
            }
            Debug.Log(sb.ToString());
        }
        public static void Probe()
        {
            var list = new System.Collections.Generic.List<Home>(Home.All); list.RemoveAll(x => x == null); list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            var h = list[0]; var sb = new System.Text.StringBuilder("[ASBO] probe:");
            foreach (var d in h.doors) if (d.door != null) foreach (var c in d.door.GetComponentsInChildren<Collider>()) c.enabled = false;
            Physics.SyncTransforms();
            foreach (float z in new[] { -1.4f, -2.3f })
                for (float x = 3.8f; x <= 5.1f; x += 0.1f)
                {
                    Vector3 wp = h.transform.TransformPoint(new Vector3(x, 1.2f, z));
                    bool ray = Physics.Raycast(wp, Vector3.down, out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore);
                    float gy = ray ? h.transform.InverseTransformPoint(hit.point).y : -9f;
                    Vector3 a = h.transform.TransformPoint(new Vector3(x, gy + 0.5f, z)), b = h.transform.TransformPoint(new Vector3(x, gy + 1.5f, z));
                    var cols = Physics.OverlapCapsule(a, b, 0.2f, ~0, QueryTriggerInteraction.Ignore); string who = cols.Length > 0 ? cols[0].name + "@" + cols[0].transform.parent?.name : "-";
                    sb.Append($"\n  z{z:0.0} x{x:0.0} gy={gy:0.00} {(ray ? hit.collider.name : "none")} blocked={cols.Length} {who}");
                }
            Debug.Log(sb.ToString());
        }
        public static void Burgle(int house) { new GameObject("HomeBurgle").AddComponent<Run2>().house = house; }
        class Run2 : MonoBehaviour
        {
            public int house;
            IEnumerator Start()
            {
                yield return new WaitForSeconds(1f);
                var pc = FindFirstObjectByType<PlayerCtl>(); var list = new System.Collections.Generic.List<Home>(Home.All); list.RemoveAll(x => x == null); list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                var h = list[house]; int locked = 0; foreach (var d in h.doors) if (d.locked) locked++;
                Debug.Log($"[ASBO] burgle: {h.name} doors={h.doors.Count} locked={locked} occupied={h.occupantIn}");
                int tried = 0, did = 0;
                for (int i = 0; i < h.spots.Count && tried < 6; i++)
                {
                    var sp = h.spots[i]; if (sp.kind != "rummage" || sp.lv != 0) continue; tried++;
                    Vector3 w = h.transform.TransformPoint(sp.pos); Vector3 back = Quaternion.Euler(0, h.transform.eulerAngles.y + sp.yaw, 0) * Vector3.forward;
                    pc.Teleport(w + back * 0.75f + Vector3.up * 0.1f, h.transform.eulerAngles.y + sp.yaw + 180f, 8f);
                    yield return new WaitForSeconds(0.6f);
                    bool ok = PropWorld.TryUse(); if (ok) did++;
                    Debug.Log($"[ASBO] burgle: {sp.tag} prompt='{h.Prompt(i)}' used={ok} room={h.rooms[sp.room].type}");
                    yield return new WaitForSeconds(4.5f);
                }
                Debug.Log($"[ASBO] burgle: used {did}/{tried}, pockets={Pockets.Items.Count} value={Pockets.Value:0} cash={Econ.Cash:0}");
                Destroy(gameObject);
            }
        }


        /// <summary>One shot from the middle of a room of a shop, looking along yaw (degrees, unit frame: 0 = towards the back) and pitch (down positive).</summary>
        public static void ShotRoom(string key, int room, float yaw, float pitch) { var g = new GameObject("ShotRoom").AddComponent<RunShotRoom>(); g.key = key; g.room = room; g.yaw = yaw; g.pitch = pitch; }
        class RunShotRoom : MonoBehaviour
        {
            public string key; public int room; public float yaw, pitch;
            IEnumerator Start()
            {
                yield return new WaitForSeconds(1f);
                var pc = FindFirstObjectByType<PlayerCtl>(); Home h = null; foreach (var x in Home.All) if (x != null && x.shop && x.name.Replace(" ", "-") == key) h = x;
                if (pc == null || h == null) { Destroy(gameObject); yield break; }
                var r = h.rooms[room]; pc.Teleport(h.transform.TransformPoint(new Vector3(r.centre.x, r.centre.y + 0.1f, r.centre.z)), 0f, 12f);
                var cg = new GameObject("ShotCam"); var cam = cg.AddComponent<Camera>(); cam.fieldOfView = 80f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 80f;
                var src = Camera.main; if (src != null) { cam.clearFlags = src.clearFlags; cam.backgroundColor = src.backgroundColor; cam.cullingMask = src.cullingMask; }
                cg.transform.position = h.transform.TransformPoint(new Vector3(r.centre.x, r.centre.y + 1.6f, r.centre.z));
                cg.transform.rotation = h.transform.rotation * Quaternion.Euler(pitch, 180f - yaw, 0f);
                var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; yield return new WaitForSeconds(0.8f); cam.Render();
                var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
                string dir = System.IO.Path.GetFullPath(Application.dataPath + "/../Shots"); System.IO.File.WriteAllBytes(dir + $"/shotroom_{room}_{(int)yaw}_{(int)pitch}.png", tex.EncodeToPNG());
                Debug.Log($"[ASBO] shotroom {r.type}{r.lv} done"); Destroy(tex); Destroy(rt); Destroy(cg); Destroy(gameObject);
            }
        }
        public static void TourShop(string key, int maxShots) { var g = new GameObject("ShopTour").AddComponent<RunShopTour>(); g.key = key; g.max = maxShots; }
        class RunShopTour : MonoBehaviour
        {
            public string key; public int max;
            IEnumerator Start()
            {
                yield return new WaitForSeconds(1f);
                var pc = FindFirstObjectByType<PlayerCtl>(); Home h = null; foreach (var x in Home.All) if (x != null && x.shop && x.name.Replace(" ", "-") == key) h = x;
                if (pc == null || h == null) { Debug.Log("[ASBO] shoptour: nothing"); Destroy(gameObject); yield break; }
                Debug.Log($"[ASBO] shoptour: {h.name} kind={h.shopKind} rooms={h.rooms.Count} spots={h.spots.Count}");
                foreach (Transform ch in h.transform) { var mf = ch.GetComponent<MeshFilter>(); var mr = ch.GetComponent<MeshRenderer>(); if (mf != null && mf.sharedMesh != null) Debug.Log($"[ASBO] shopmesh {ch.name} active={ch.gameObject.activeSelf} verts={mf.sharedMesh.vertexCount} subs={mf.sharedMesh.subMeshCount} bounds={mf.sharedMesh.bounds.min}..{mf.sharedMesh.bounds.max} layer={ch.gameObject.layer} mats={(mr != null ? mr.sharedMaterials.Length : 0)}"); }
                int shot = 0;
                foreach (var r in h.rooms)
                {
                    if (shot >= max || r.type == "wc") continue;
                    float hw = Mathf.Abs(r.u1 - r.u0) * 0.5f, hd = Mathf.Abs(r.d1 - r.d0) * 0.5f; Vector3 c = r.centre;
                    Vector3 lf = new Vector3(c.x - hw + 0.35f, c.y + 1.65f, c.z + hd - 0.35f); Vector3 look = new Vector3(c.x + hw * 0.4f, c.y + 0.9f, c.z - hd * 0.6f) - lf;
                    pc.Teleport(h.transform.TransformPoint(new Vector3(c.x, c.y + 0.1f, c.z)), 0f, 12f);
                    var cg = new GameObject("TourCam"); var cam = cg.AddComponent<Camera>(); cam.fieldOfView = 80f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 80f;
                    var src = Camera.main; if (src != null) { cam.clearFlags = src.clearFlags; cam.backgroundColor = src.backgroundColor; cam.cullingMask = src.cullingMask; }
                    cg.transform.position = h.transform.TransformPoint(lf); cg.transform.rotation = Quaternion.LookRotation(h.transform.TransformDirection(look));
                    { var wp = cg.transform.position; string up = Physics.Raycast(wp, Vector3.up, out var hu, 6f, ~0, QueryTriggerInteraction.Ignore) ? hu.collider.name + "@" + hu.distance.ToString("0.0") : "none"; string dn = Physics.Raycast(wp, Vector3.down, out var hd2, 6f, ~0, QueryTriggerInteraction.Ignore) ? hd2.collider.name + "@" + hd2.distance.ToString("0.0") : "none"; Debug.Log($"[ASBO] shotcam {r.type}{r.lv} pos {wp.x:0.0},{wp.y:0.0},{wp.z:0.0} local {lf.x:0.0},{lf.y:0.0},{lf.z:0.0} up {up} down {dn}"); }
                    var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt;
                    yield return new WaitForSeconds(2.0f); cam.Render();
                    var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
                    string dir = System.IO.Path.GetFullPath(Application.dataPath + "/../Shots"); System.IO.File.WriteAllBytes(dir + $"/shop_{key}_{shot}_{r.type}_{r.lv}.png", tex.EncodeToPNG());
                    Destroy(tex); Destroy(rt); Destroy(cg); shot++;
                }
                Debug.Log("[ASBO] shoptour: done"); Destroy(gameObject);
            }
        }
        /// <summary>The indoor camera in a house's rooms: the shoulder view from each room's corner looking across, then first person
        /// (Shots/ic_*.png, from the game's own camera, so it's what you'd see).</summary>
        /// <summary>The look editor: face close-up, hair, accessories on, a garment recoloured. Shots/lk_*.</summary>
        public static void LookShots() { new GameObject("LookShots").AddComponent<RunLook>(); }
        class RunLook : MonoBehaviour
        {
            static void FaceShot(string name)
            {
                var pc = FindFirstObjectByType<PlayerCtl>(); var a = pc != null ? pc.GetComponentInChildren<Animator>() : null; if (a == null || !a.isHuman) return;
                var h = a.GetBoneTransform(HumanBodyBones.Head); var ch = a.GetBoneTransform(HumanBodyBones.Chest) ?? h; var f = pc.transform.forward; var r = pc.transform.right;
                Vector3 hp = h.position + Vector3.up * 0.08f, c = hp + f * 0.75f + r * 0.35f + Vector3.up * 0.05f; DebugCmd.ShotAt(c.x, c.y, c.z, hp.x, hp.y - 0.12f, hp.z, name + "_front");
                c = hp - f * 0.2f + r * 0.8f; DebugCmd.ShotAt(c.x, c.y, c.z, hp.x, hp.y - 0.05f, hp.z, name + "_side");
                var lw = a.GetBoneTransform(HumanBodyBones.LeftHand); if (lw != null) { var wp = lw.position; c = wp + f * 0.5f - r * 0.3f + Vector3.up * 0.15f; DebugCmd.ShotAt(c.x, c.y, c.z, wp.x, wp.y, wp.z, name + "_wrist"); }
                var cp = ch.position; c = cp + f * 1.1f + Vector3.up * 0.1f; DebugCmd.ShotAt(c.x, c.y, c.z, cp.x, cp.y, cp.z, name + "_chest");
            }
            IEnumerator Start()
            {
                yield return new WaitForSeconds(1f);
                var ed = LookEditor.Show(); yield return new WaitForSeconds(2f);
                var tab = typeof(LookEditor).GetField("tab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                DebugCmd.Shot("lk_0_body"); yield return new WaitForSeconds(0.4f);
                tab.SetValue(ed, 1); yield return new WaitForSeconds(1.5f); DebugCmd.Shot("lk_1_face"); yield return new WaitForSeconds(0.4f);
                var acc = typeof(LookEditor).GetMethod("Acc", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                foreach (var id in new[] { "cap", "shades", "chain", "watch", "studs" }) acc.Invoke(ed, new object[] { id });
                tab.SetValue(ed, 7); yield return new WaitForSeconds(1.5f); DebugCmd.Shot("lk_2_acc_close"); yield return new WaitForSeconds(0.4f);
                tab.SetValue(ed, 0); yield return new WaitForSeconds(1.5f); DebugCmd.Shot("lk_3_acc_body"); yield return new WaitForSeconds(0.4f);
                FaceShot("lk_face_a");
                foreach (var id in new[] { "cap", "beanie", "shades", "glasses", "headphones", "bumbag" }) acc.Invoke(ed, new object[] { id });
                tab.SetValue(ed, 2); yield return new WaitForSeconds(1.5f); DebugCmd.Shot("lk_4_beanie_glasses"); yield return new WaitForSeconds(0.4f);
                FaceShot("lk_face_b");
                var rnd = typeof(LookEditor).GetMethod("Randomise", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                rnd.Invoke(ed, null); tab.SetValue(ed, 4); yield return new WaitForSeconds(2.5f); DebugCmd.Shot("lk_5_random"); yield return new WaitForSeconds(0.4f);
                var L = PlayerLook.Current; Debug.Log($"[ASBO] look: male {L.male} wearing {string.Join(",", L.recipes)} acc {string.Join(",", L.acc)}");
                Destroy(ed.gameObject); Destroy(gameObject);
            }
        }

        /// <summary>The garage: a car at Spray &amp; Slam done up four ways, photographed. Shots/views/gar_*.</summary>
        public static void GarageShots() { new GameObject("GarageShots").AddComponent<RunGarage>(); }
        class RunGarage : MonoBehaviour
        {
            IEnumerator Start()
            {
                yield return new WaitForSeconds(1f);
                var shop = FindFirstObjectByType<SprayShop>(FindObjectsInactive.Include); Vector3 b = shop != null ? shop.bay : new Vector3(233f, 0f, -105.5f);
                Debug.Log($"[ASBO] garage: shop {(shop != null)} active {(shop != null && shop.isActiveAndEnabled)} at {b}");
                var car = PlayerCar.Create(b + Vector3.up * 0.3f, 0f, new Color(0.1f, 0.2f, 0.42f)); car.mine = true;
                yield return new WaitForSeconds(1.5f);
                var looks = new[]
                {
                    new CarLook(),
                    new CarLook { plate = "B16 ASB", hasPaint = true, paint = CarLook.Paints[12], finish = 3, tint = 2, wheelCol = 1, wheelSize = 2, drop = 3, spoiler = 2, kit = 1, glow = 0 },
                    new CarLook { hasPaint = true, paint = CarLook.Paints[6], finish = 2, tint = 3, wheelCol = 2, wheelSize = 1, drop = 2, spoiler = 1, kit = 0, glow = 1 },
                    new CarLook { plate = "W3ND B0Y", hasPaint = true, paint = CarLook.Paints[0], finish = 1, tint = 3, wheelCol = 0, wheelSize = 0, drop = 1, spoiler = 0, kit = 1, glow = -1 },
                };
                var mats = new System.Collections.Generic.List<string>();
                foreach (var r in car.Vis.GetComponentsInChildren<MeshRenderer>(true)) foreach (var m in r.sharedMaterials) if (m != null && !mats.Contains(m.name)) mats.Add(m.name);
                Debug.Log("[ASBO] garage mats: " + string.Join(" | ", mats));
                var p = car.transform.position; var f = car.transform.forward; var rt = car.transform.right;
                for (int i = 0; i < looks.Length; i++)
                {
                    CarMods.Apply(car, looks[i]); yield return new WaitForSeconds(0.6f);
                    var c1 = p + f * 4.2f + rt * 2.6f + Vector3.up * 1.3f; DebugCmd.ShotAt(c1.x, c1.y, c1.z, p.x, p.y + 0.5f, p.z, $"gar_{i}_front");
                    var c2 = p - f * 4.2f - rt * 2.4f + Vector3.up * 1.2f; DebugCmd.ShotAt(c2.x, c2.y, c2.z, p.x, p.y + 0.5f, p.z, $"gar_{i}_rear");
                }
                var o = p + Vector3.forward * 14f + Vector3.up * 5f; DebugCmd.ShotAt(o.x, o.y, o.z, p.x, p.y + 2f, p.z - 3f, "gar_shop");
                Destroy(car.gameObject); yield return null;
                DebugCmd.ShotAt(233f, 2.2f, -101.5f, 220f, 1.2f, -120f, "gar_in_booth");
                DebugCmd.ShotAt(233f, 2.2f, -101.5f, 244f, 1.5f, -120f, "gar_in_lift");
                DebugCmd.ShotAt(226f, 1.7f, -114f, 236f, 1.2f, -127.5f, "gar_in_back");
                DebugCmd.ShotAt(239.5f, 1.7f, -101f, 247f, 1.0f, -105f, "gar_in_office");
                DebugCmd.ShotAt(230f, 1.5f, -108f, 238f, 1.2f, -104f, "gar_in_rims");
                Destroy(gameObject); yield break;
                Destroy(car.gameObject); Destroy(gameObject);
            }
        }

        /// <summary>The intro, at double speed: a picture every few seconds with the part it's on (Shots/in_N_part).</summary>
        public static void IntroShots() { new GameObject("IntroShots").AddComponent<RunIntro>(); }
        class RunIntro : MonoBehaviour
        {
            IEnumerator Start()
            {
                yield return new WaitForSeconds(1f);
                Intro.Begin(); Time.timeScale = 2f; int n = 0; float t0 = Time.realtimeSinceStartup; string last = "";
                while (Intro.I != null && Time.realtimeSinceStartup - t0 < 110f)
                {
                    yield return new WaitForSecondsRealtime(2.2f);
                    if (Intro.I == null) break;
                    if (LookEditor.I != null) { yield return new WaitForSecondsRealtime(1.5f); DebugCmd.Shot($"in_{n++:00}_change"); var ed = LookEditor.I; var cb = ed.onDone; Destroy(ed.gameObject); cb?.Invoke(); continue; }
                    string part = Intro.I.Part; DebugCmd.Shot($"in_{n++:00}_{part}"); if (part != last) { Debug.Log($"[ASBO] intro part {part} at {Time.realtimeSinceStartup - t0:0}s"); last = part; }
                    if (part == "crews") { yield return new WaitForSecondsRealtime(1f); var fi = typeof(Intro).GetMethod("Finish", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); fi.Invoke(Intro.I, new object[] { -1 }); }
                }
                Time.timeScale = 1f; Intro.Reset(); Debug.Log($"[ASBO] intro done in {Time.realtimeSinceStartup - t0:0}s, {n} shots"); Destroy(gameObject);
            }
        }

        public static void IndoorCam(int house) { new GameObject("IndoorCam").AddComponent<RunIndoorCam>().house = house; }
        class RunIndoorCam : MonoBehaviour
        {
            public int house;
            IEnumerator Start()
            {
                yield return new WaitForSeconds(0.5f);
                var pc = FindFirstObjectByType<PlayerCtl>(); var list = new System.Collections.Generic.List<Home>(Home.All); list.RemoveAll(x => x == null || x.rooms.Count < 4);
                list.Sort((a, b) => string.CompareOrdinal(a.name, b.name)); if (pc == null || house >= list.Count) { Destroy(gameObject); yield break; }
                var h = list[house]; bool fpWas = PlayerCtl.FirstPerson; int n = 0;
                foreach (var r in h.rooms)
                {
                    if (r.lv != 0 || n >= 4) continue; if (r.type != "lounge" && r.type != "kitchen" && r.type != "hall" && r.type != "diner") continue;
                    Vector3 c = r.centre; float hw = Mathf.Abs(r.u1 - r.u0) * 0.5f - 0.6f, hd = Mathf.Abs(r.d1 - r.d0) * 0.5f - 0.6f;
                    Vector3 corner = h.transform.TransformPoint(new Vector3(c.x - Mathf.Max(0f, hw) * 0.6f, c.y + 0.1f, c.z + Mathf.Max(0f, hd) * 0.6f));
                    Vector3 look = h.transform.TransformPoint(new Vector3(c.x + hw, c.y, c.z - hd)) - corner; float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                    PlayerCtl.FirstPerson = false; pc.Teleport(corner, yaw, 14f); yield return new WaitForSeconds(1.6f); DebugCmd.Shot($"ic_{n}_tp_{r.type}"); yield return new WaitForSeconds(0.3f);
                    PlayerCtl.FirstPerson = true; yield return new WaitForSeconds(1.0f); DebugCmd.Shot($"ic_{n}_fp_{r.type}"); yield return new WaitForSeconds(0.3f);
                    n++;
                }
                PlayerCtl.FirstPerson = fpWas; Debug.Log($"[ASBO] indoorcam {h.name}: {n} rooms"); Destroy(gameObject);
            }
        }

        public static void Tour(int house) { new GameObject("HomeTour").AddComponent<Run>().house = house; }
        class Run : MonoBehaviour
        {
            public int house;
            IEnumerator Start()
            {
                yield return new WaitForSeconds(1f);
                var pc = FindFirstObjectByType<PlayerCtl>(); var list = new System.Collections.Generic.List<Home>(Home.All); list.RemoveAll(x => x == null);
                list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                if (pc == null || house >= list.Count) { Debug.Log("[ASBO] tour: nothing"); Destroy(gameObject); yield break; }
                var h = list[house]; Debug.Log($"[ASBO] tour: {h.name} kind={h.H.kind} era={h.H.era} rooms={h.rooms.Count} spots={h.spots.Count}");
                int shot = 0;
                foreach (var r in h.rooms)
                {
                    if (shot >= 16) break;
                    float hw = Mathf.Abs(r.u1 - r.u0) * 0.5f - 0.35f, hd = Mathf.Abs(r.d1 - r.d0) * 0.5f - 0.35f;
                    bool alongX = hw >= hd; Vector3 lc = r.centre; Vector3 off = alongX ? new Vector3(hw, 0, 0) : new Vector3(0, 0, hd);
                    if (house % 2 == 1) off = -off;
                    Vector3 lf = lc - off; Vector3 look = off; float lyaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                    pc.Teleport(h.transform.TransformPoint(lc) + Vector3.up * 0.1f, 0f, 12f);
                    var cg = new GameObject("TourCam"); var cam = cg.AddComponent<Camera>(); cam.fieldOfView = 85f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 80f;
                    var src = Camera.main; if (src != null) { cam.clearFlags = src.clearFlags; cam.backgroundColor = src.backgroundColor; cam.cullingMask = src.cullingMask; }
                    cg.transform.position = h.transform.TransformPoint(lf + Vector3.up * 1.7f); cg.transform.rotation = Quaternion.LookRotation(h.transform.TransformDirection(look) + Vector3.down * 0.25f);
                    var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt;
                    yield return new WaitForSeconds(0.8f); cam.Render();
                    var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
                    string dir = System.IO.Path.GetFullPath(Application.dataPath + "/../Shots"); System.IO.File.WriteAllBytes(dir + $"/home{house}_{shot}_{r.type}_{r.lv}.png", tex.EncodeToPNG());
                    Destroy(tex); Destroy(rt); Destroy(cg); shot++;
                }
                Debug.Log("[ASBO] tour: done"); Destroy(gameObject);
            }
        }
    }
}
