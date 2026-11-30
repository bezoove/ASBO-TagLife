using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ASBO.Slice
{
    /// <summary>A door you can open and shut: swings about its hinge. Some are locked (a code, a key).</summary>
    public class PropDoor : MonoBehaviour
    {
        public string id, lockTag; public float open; public float target; public Transform leaf;
        /// <summary>Which side is in (the property, or the room off a hall): +1 the door's forward side, -1 behind it, 0 not set
        /// (then it swings away from whoever opens it). Doors open inwards.</summary>
        public int into;
        public static readonly List<PropDoor> All = new List<PropDoor>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }
        /// <summary>A door at p (bottom centre of the opening) facing yaw. fitW/fitH: the opening's clear width and height, so the leaf
        /// fills its frame (0 = the leaf as modelled, 0.9 x 2.05).</summary>
        public static PropDoor Make(Transform parent, string id, Vector3 p, float yaw, string tag, float fitW = 0f, float fitH = 0f)
        {
            var e = PropLib.Get(id); if (e == null) return null;
            var hinge = new GameObject("Door_" + id); hinge.transform.SetParent(parent, false);
            float sx = fitW > 0.3f && id != "vault_door" ? fitW / e.size.x : 1f, sy = fitH > 1f && id != "vault_door" ? fitH / e.size.y : 1f;
            // the leaf is modelled centred with its hinge at x = e.hinge (Blender) = -hinge in Unity's mirrored x
            Vector3 hingeLocal = new Vector3(-e.hinge * sx, 0f, 0f);
            hinge.transform.localPosition = p + Quaternion.Euler(0, yaw, 0) * hingeLocal; hinge.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var leaf = new GameObject("leaf"); leaf.transform.SetParent(hinge.transform, false); leaf.transform.localPosition = -hingeLocal; leaf.transform.localScale = new Vector3(sx, sy, 1f);
            leaf.AddComponent<MeshFilter>().sharedMesh = e.mesh;
            var mr = leaf.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { PropLib.I.opaque, PropLib.I.glass }; mr.shadowCastingMode = ShadowCastingMode.Off;
            var bc = leaf.AddComponent<BoxCollider>(); bc.center = e.center; bc.size = e.size;
            leaf.layer = Bld.DetailLayer;
            // inside doors: a proper panelled door (the pack's leaf and handle, not its frame) where it's in the build
            if (id == "door" && StoreKit.Has("door_leaf"))
            {
                var m = Matrix4x4.TRS(new Vector3(e.center.x, e.center.y - e.size.y * 0.5f, e.center.z), Quaternion.identity, Vector3.one);
                // the pack's prefab is the frame (its root mesh) with the leaf and knob under it: only the leaf and knob
                var look = StoreKit.Place(leaf.transform, "door_leaf", m, new Vector3(e.size.x, e.size.y, 0f), new System.Random(Mathf.RoundToInt(p.x * 31f + p.z * 17f)), -1, false, "jj_door");
                if (look != null)
                {
                    FitLeaf(leaf.transform, look.transform, e.center, e.size, -e.hinge);
                    var mf0 = leaf.GetComponent<MeshFilter>();
                    if (Application.isPlaying) { Object.Destroy(mr); Object.Destroy(mf0); } else { Object.DestroyImmediate(mr); Object.DestroyImmediate(mf0); }
                }
            }
            var d = hinge.AddComponent<PropDoor>(); d.id = id; d.lockTag = tag ?? ""; d.leaf = leaf.transform;
            return d;
        }
        /// <summary>Stretch the bought-in leaf to fill the opening exactly (width and height), centred, and turn it so its knob is on
        /// the side away from our hinge (hingeX, in the leaf's own space).</summary>
        static void FitLeaf(Transform leaf, Transform look, Vector3 centre, Vector3 size, float hingeX)
        {
            Bounds B(bool knobOnly)
            {
                var inv = leaf.worldToLocalMatrix; bool any = false; var b = new Bounds();
                foreach (var mf in look.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue; bool knob = mf.name.ToLowerInvariant().Contains("knob") || mf.name.ToLowerInvariant().Contains("handle");
                    if (knobOnly != knob) continue;
                    var mb = mf.sharedMesh.bounds; var m = inv * mf.transform.localToWorldMatrix;
                    for (int i = 0; i < 8; i++) { var c = m.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? mb.min.x : mb.max.x, (i & 2) == 0 ? mb.min.y : mb.max.y, (i & 4) == 0 ? mb.min.z : mb.max.z)); if (!any) { b = new Bounds(c, Vector3.zero); any = true; } else b.Encapsulate(c); }
                }
                return b;
            }
            var w = B(false); if (w.size.x < 0.05f || w.size.y < 0.5f) return;
            var k = B(true);
            bool flip = k.size.sqrMagnitude > 0f && Mathf.Sign(k.center.x - w.center.x) == Mathf.Sign(hingeX - centre.x); // knob on the hinge side
            float sx = size.x / w.size.x * (flip ? -1f : 1f), sy = size.y / w.size.y;
            // a holder between the leaf and the look: x' = S * (x - wingCentre) + target
            var target = new Vector3(centre.x, centre.y - size.y * 0.5f + size.y * 0.5f, centre.z);
            var S = new Vector3(sx, sy, 1f);
            var fit = new GameObject("Fit").transform; fit.SetParent(leaf, false); fit.gameObject.layer = look.gameObject.layer;
            fit.localScale = S; fit.localPosition = target - Vector3.Scale(S, w.center);
            look.SetParent(fit, false);
        }

        void Update()
        {
            if (Mathf.Abs(open - target) < 0.01f) return;
            open = Mathf.MoveTowards(open, target, Time.deltaTime * (id == "vault_door" ? 0.35f : 1.6f));
            transform.localRotation = Quaternion.Euler(0, baseYaw + Mathf.SmoothStep(0, 1, open) * (id == "vault_door" ? -110f : 100f) * swing, 0);
        }
        float baseYaw = float.NaN; float swing = 1f;
        /// <summary>The turn (+1/-1) that swings the leaf to the given side of the door (+1 its forward side). A positive turn about
        /// the hinge carries a leaf lying along +x towards -z, so it depends which side of the hinge the leaf lies.</summary>
        public float SwingFor(int side) { float a = leaf != null ? leaf.localPosition.x : -1f; return a >= 0f ? -side : side; }
        /// <summary>Where the middle of the leaf ends up fully open (for the tests).</summary>
        public Vector3 OpenLeafCentre()
        {
            int side = into != 0 ? into : 1; float by = float.IsNaN(baseYaw) ? transform.localEulerAngles.y : baseYaw;
            var q = (transform.parent != null ? transform.parent.rotation : Quaternion.identity) * Quaternion.Euler(0, by + 100f * SwingFor(side), 0);
            return transform.position + q * (leaf != null ? Vector3.Scale(leaf.localPosition, Vector3.one) : Vector3.zero);
        }
        /// <summary>A door built without a plan (the casino's back rooms): the room is the side with less floor round it; a fire
        /// exit opens out, the way real ones do.</summary>
        int Guess()
        {
            Vector3 f = transform.forward; f.y = 0f; f.Normalize(); Vector3 c = (leaf != null ? leaf.position : transform.position); c.y = transform.position.y + 1.1f;
            float Room(float sgn)
            {
                Vector3 p = c + f * sgn * 1.0f; float sum = 0f;
                foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right }) sum += Physics.Raycast(p, d, out var h, 8f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 8f;
                return sum;
            }
            if (lockTag == "exit") return Physics.Raycast(c + f, Vector3.up, 6f) ? -1 : 1;
            return Room(1f) <= Room(-1f) ? 1 : -1;
        }
        public void Toggle(Vector3 from)
        {
            if (float.IsNaN(baseYaw)) baseYaw = transform.localEulerAngles.y;
            if (into == 0 && id != "vault_door") into = Guess();
            if (target < 0.5f)
            {
                // into the room (or away from whoever's opening it when nobody said which side is in)
                Vector3 fwd = transform.forward; int side = into != 0 ? into : Vector3.Dot(from - transform.position, fwd) > 0f ? -1 : 1;
                swing = SwingFor(side);
                if (id == "vault_door") swing = 1f;
                target = 1f;
            }
            else target = 0f;
            if (GameAudio.I != null) GameAudio.I.Knock(transform.position + Vector3.up, id == "vault_door" ? 6f : 2.5f, id != "door");
        }
    }
}
