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
        public static PropDoor Make(Transform parent, string id, Vector3 p, float yaw, string tag)
        {
            var e = PropLib.Get(id); if (e == null) return null;
            var hinge = new GameObject("Door_" + id); hinge.transform.SetParent(parent, false);
            // the leaf is modelled centred with its hinge at x = e.hinge (Blender) = -hinge in Unity's mirrored x
            Vector3 hingeLocal = new Vector3(-e.hinge, 0f, 0f);
            hinge.transform.localPosition = p + Quaternion.Euler(0, yaw, 0) * hingeLocal; hinge.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var leaf = new GameObject("leaf"); leaf.transform.SetParent(hinge.transform, false); leaf.transform.localPosition = -hingeLocal;
            leaf.AddComponent<MeshFilter>().sharedMesh = e.mesh;
            var mr = leaf.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { PropLib.I.opaque, PropLib.I.glass }; mr.shadowCastingMode = ShadowCastingMode.Off;
            var bc = leaf.AddComponent<BoxCollider>(); bc.center = e.center; bc.size = e.size;
            leaf.layer = Bld.DetailLayer;
            // inside doors: a proper panelled door (the pack's leaf and handle, not its frame) where it's in the build
            if (id == "door" && StoreKit.Has("door_leaf"))
            {
                var m = Matrix4x4.TRS(new Vector3(e.center.x, e.center.y - e.size.y * 0.5f, e.center.z), Quaternion.identity, Vector3.one);
                var look = StoreKit.Place(leaf.transform, "door_leaf", m, new Vector3(e.size.x, e.size.y, 0f), new System.Random(Mathf.RoundToInt(p.x * 31f + p.z * 17f)), -1, false, "frame");
                if (look != null)
                {
                    var mf0 = leaf.GetComponent<MeshFilter>();
                    if (Application.isPlaying) { Object.Destroy(mr); Object.Destroy(mf0); } else { Object.DestroyImmediate(mr); Object.DestroyImmediate(mf0); }
                }
            }
            var d = hinge.AddComponent<PropDoor>(); d.id = id; d.lockTag = tag ?? ""; d.leaf = leaf.transform;
            return d;
        }
        void Update()
        {
            if (Mathf.Abs(open - target) < 0.01f) return;
            open = Mathf.MoveTowards(open, target, Time.deltaTime * (id == "vault_door" ? 0.35f : 1.6f));
            transform.localRotation = Quaternion.Euler(0, baseYaw + Mathf.SmoothStep(0, 1, open) * (id == "vault_door" ? -110f : 100f) * swing, 0);
        }
        float baseYaw = float.NaN; float swing = 1f;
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
                // swing away from whoever's opening it
                Vector3 fwd = transform.forward; swing = into != 0 ? -into : Vector3.Dot(from - transform.position, fwd) > 0f ? 1f : -1f;
                if (id == "vault_door") swing = 1f;
                target = 1f;
            }
            else target = 0f;
            if (GameAudio.I != null) GameAudio.I.Knock(transform.position + Vector3.up, id == "vault_door" ? 6f : 2.5f, id != "door");
        }
    }
}
