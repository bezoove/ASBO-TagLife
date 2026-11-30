using System.Collections.Generic;
using UMA;
using UnityEngine;
using UnityEngine.Rendering;

namespace ASBO.Slice
{
    /// <summary>
    /// Things worn on top of the clothes (caps, beanies, shades, glasses, a chain, a watch, headphones round the neck, a bum bag,
    /// studs): modelled pieces (Resources/Fixtures/acc_*) fixed to the skeleton's head, neck, chest or wrist, so they move with you.
    /// An id is "name" or "name:colourindex".
    /// </summary>
    public static class Accessories
    {
        public static readonly string[] All = { "cap", "beanie", "shades", "glasses", "chain", "watch", "headphones", "bumbag", "studs" };
        public static readonly string[] Names = { "Baseball cap", "Beanie", "Shades", "Glasses", "Gold chain", "Watch", "Headphones", "Bum bag", "Stud earrings" };
        /// <summary>Which ones can't be worn together (both on the head).</summary>
        public static string Clash(string a) => a == "cap" ? "beanie" : a == "beanie" ? "cap" : a == "shades" ? "glasses" : a == "glasses" ? "shades" : null;
        public static readonly Color[] Colours =
        {
            new Color(0.06f, 0.06f, 0.07f), new Color(0.92f, 0.92f, 0.9f), new Color(0.55f, 0.08f, 0.08f), new Color(0.1f, 0.18f, 0.42f),
            new Color(0.16f, 0.32f, 0.18f), new Color(0.45f, 0.45f, 0.47f), new Color(0.85f, 0.55f, 0.1f), new Color(0.6f, 0.2f, 0.55f)
        };

        static Material M(Color c, float smooth = 0.3f, float metal = 0f) => HomeBuilder.FlatMetal(c, smooth, metal);

        /// <summary>Put the listed accessories on a built UMA character (taking off any from before).</summary>
        public static void Apply(UMAData d, List<string> ids)
        {
            if (d == null) return;
            var a = d.animator != null ? d.animator : d.GetComponentInChildren<Animator>(); if (a == null || !a.isHuman) return;
            foreach (var old in d.GetComponentsInChildren<AccessoryTag>(true)) Object.Destroy(old.gameObject);
            if (ids == null) return;
            var root = d.transform; var head = a.GetBoneTransform(HumanBodyBones.Head); var neck = a.GetBoneTransform(HumanBodyBones.Neck) ?? head;
            var chest = a.GetBoneTransform(HumanBodyBones.UpperChest) ?? a.GetBoneTransform(HumanBodyBones.Chest); var hips = a.GetBoneTransform(HumanBodyBones.Hips);
            var lHand = a.GetBoneTransform(HumanBodyBones.LeftHand); var lArm = a.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            if (head == null) return;
            Vector3 up = root.up, fwd = root.forward;
            // measure the face from the eyes (the head bone sits at the top of the neck, which says little about where the face is)
            var le = a.GetBoneTransform(HumanBodyBones.LeftEye); var re = a.GetBoneTransform(HumanBodyBones.RightEye);
            Vector3 eyes = le != null && re != null ? (le.position + re.position) * 0.5f : head.position + up * 0.11f + fwd * 0.08f;
            float hs = Mathf.Clamp(le != null && re != null ? Vector3.Distance(le.position, re.position) / 0.064f : 1f, 0.85f, 1.2f); // head scale from eye spacing
            Vector3 face = eyes + fwd * 0.012f * hs, crown = eyes - fwd * 0.055f * hs, ears = eyes - fwd * 0.085f * hs - up * 0.03f * hs;
            Vector3 neckFront = neck.position + fwd * 0.03f;
            foreach (var id in ids)
            {
                string[] p = id.Split(':'); string n = p[0]; int ci = p.Length > 1 && int.TryParse(p[1], out var v) ? Mathf.Clamp(v, 0, Colours.Length - 1) : 0;
                Color col = Colours[ci];
                Transform bone; Vector3 at; Quaternion rot = root.rotation; float sc = hs; System.Func<string, Material> mat;
                switch (n)
                {
                    case "cap": bone = head; at = crown + up * 0.045f * hs; sc = hs * 1.08f; mat = s => M(s == "fabric2" ? col * 0.85f : col, 0.15f); break;
                    case "beanie": bone = head; at = crown + up * 0.04f * hs; sc = hs * 1.08f; mat = s => M(s == "fabric2" ? col * 0.8f : col, 0.1f); break;
                    case "shades": bone = head; at = face + fwd * 0.014f * hs + up * 0.004f; sc = hs * 1.1f; mat = s => s == "lens" ? M(new Color(0.02f, 0.02f, 0.03f), 0.95f, 0.3f) : M(new Color(0.05f, 0.05f, 0.05f), 0.6f); break;
                    case "glasses": bone = head; at = face + fwd * 0.014f * hs + up * 0.004f; sc = hs * 1.1f; mat = s => s == "clear" ? M(new Color(0.55f, 0.6f, 0.65f), 0.97f, 0.2f) : M(col, 0.6f, 0.4f); break;
                    case "chain": bone = chest != null ? chest : neck; at = neckFront + fwd * 0.015f + up * 0.01f; sc = 1.35f; mat = s => M(new Color(0.95f, 0.75f, 0.3f), 0.85f, 1f); break;
                    case "watch":
                        if (lHand == null || lArm == null) continue;
                        bone = lArm; at = Vector3.Lerp(lArm.position, lHand.position, 0.88f); sc = 1.15f; rot = Quaternion.LookRotation(lHand.position - lArm.position, up);
                        mat = s => s == "strap" ? M(col, 0.4f) : s == "lens" ? M(new Color(0.05f, 0.05f, 0.07f), 0.95f) : M(new Color(0.9f, 0.75f, 0.35f), 0.8f, 1f); break;
                    case "headphones": bone = chest != null ? chest : neck; at = neckFront + up * 0.02f; sc = 1.25f; mat = s => M(s == "fabric" ? new Color(0.08f, 0.08f, 0.08f) : col, 0.5f); break;
                    case "bumbag": bone = chest != null ? chest : hips; at = (chest != null ? chest.position : hips.position) + fwd * 0.18f + up * -0.09f; rot = root.rotation * Quaternion.Euler(0f, 0f, 24f); mat = s => s == "gold" ? M(new Color(0.8f, 0.8f, 0.8f), 0.8f, 1f) : s == "strap" ? M(new Color(0.08f, 0.08f, 0.08f), 0.3f) : M(col, 0.3f); break;
                    case "studs": bone = head; at = ears; sc = hs * 1.05f; mat = s => M(new Color(0.95f, 0.8f, 0.4f), 0.9f, 1f); break;
                    default: continue;
                }
                var k = new MeshKit(); if (!Fixtures.Draw(k, "acc_" + n, mat, Vector3.zero, Vector3.one)) continue;
                var go = k.Build("Acc_" + n, null, false, ShadowCastingMode.Off); if (go == null) continue;
                go.AddComponent<AccessoryTag>();
                go.transform.SetPositionAndRotation(at, rot); go.transform.localScale = Vector3.one * sc;
                go.transform.SetParent(bone, true);
                go.layer = bone.gameObject.layer;
                var smr = d.GetComponentInChildren<SkinnedMeshRenderer>(); if (smr != null && smr.forceRenderingOff) foreach (var mr in go.GetComponentsInChildren<Renderer>()) mr.forceRenderingOff = true; // first person: stays hidden
            }
        }
    }

    /// <summary>Marks an accessory so it can be taken off again.</summary>
    public class AccessoryTag : MonoBehaviour { }
}
