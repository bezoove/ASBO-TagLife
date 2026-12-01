using UnityEngine;

namespace ASBO.Slice
{
    // its own file: a component saved in the scene must live in a file of its own name, or the build stores it without its fields
    /// <summary>Spray &amp; Slam: drive in, pick your mods, pay, drive out. Hooks: a trigger box in front of the shutter.</summary>
    public class SprayShop : MonoBehaviour
    {
        public static SprayShop Near; public Vector3 bay; public float yaw;
        GUIStyle bt; float check;

        void Update()
        {
            if ((check -= Time.deltaTime) > 0f) return; check = 0.25f;
            var car = PlayerCar.I; bool near = car != null && car.driven && (car.transform.position - bay).sqrMagnitude < 36f && car.Speed < 3f && !GarageEditor.Open;
            Near = near ? this : (Near == this ? null : Near);
        }
        void OnGUI()
        {
            if (Near != this || GarageEditor.Open) return;
            float s = Screen.height / 1080f; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f)); float W = Screen.width / s;
            if (bt == null) { bt = new GUIStyle(GUI.skin.button) { fontSize = 34, fontStyle = FontStyle.Bold }; var t = new Texture2D(1, 1); t.SetPixel(0, 0, new Color(0.9f, 0.2f, 0.6f, 0.92f)); t.Apply(); bt.normal.background = t; bt.normal.textColor = Color.white; bt.hover = bt.normal; }
            if (GUI.Button(new Rect(W * 0.5f - 260f, 150f, 520f, 110f), "SPRAY & SLAM: do the motor up", bt)) Go();
        }
        void LateUpdate() { if (Near == this && ((UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.enterKey.wasPressedThisFrame) || (UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.buttonNorth.wasPressedThisFrame))) Go(); } // Enter (E gets you out of the car)
        void Go()
        {
            var car = PlayerCar.I; if (car == null) return;
            car.transform.SetPositionAndRotation(new Vector3(bay.x, car.transform.position.y, bay.z), Quaternion.Euler(0f, yaw, 0f));
            var rb = car.GetComponent<Rigidbody>(); if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            GarageEditor.Show(car);
        }
    }

}
