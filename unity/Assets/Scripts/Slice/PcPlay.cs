using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ASBO.Slice
{
    /// <summary>
    /// The PC version's extras (not on phones): sharper graphics than the phone settings, a free mouse pointer while a menu is
    /// up, and a controller-driven pointer for the menus (left stick moves it, A clicks, right stick scrolls, Start skips the intro).
    /// In play, the controller already drives everything: move, look, jump, punch, kick, shove, crouch, sprint, talk, the car.
    /// </summary>
    public class PcPlay : MonoBehaviour
    {
        /// <summary>A menu that wants the mouse is up (the look editor, the garage, the intro, the casino).</summary>
        public static bool MenuOpen => LookEditor.Open || GarageEditor.Open || Intro.Running || ASBO.Casino.CasinoUI.Open;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.isMobilePlatform) return;
            var g = new GameObject("PcPlay"); DontDestroyOnLoad(g); g.AddComponent<PcPlay>();
            if (Application.isEditor) return; // the editor keeps the phone settings, so the tests measure what phones get
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = Mathf.Max(urp.shadowDistance, 90f); urp.renderScale = 1f; urp.msaaSampleCount = 2;
            }
            QualitySettings.lodBias = Mathf.Max(QualitySettings.lodBias, 1.6f);
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 1;
        }

        bool padClickDown; float wheelAcc;
        void Update()
        {
            if (MenuOpen) { if (Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } }
            var pad = Gamepad.current; if (pad == null || !MenuOpen) { padClickDown = false; return; }
            if (pad.startButton.wasPressedThisFrame && Intro.Running) { Intro.SkipNow(); return; }
            var m = Mouse.current; if (m == null) return;
            Vector2 ls = pad.leftStick.ReadValue(); if (ls.magnitude < 0.15f) ls = Vector2.zero;
            if (ls != Vector2.zero)
            {
                var p = m.position.ReadValue() + ls * ls.magnitude * Screen.height * 1.1f * Time.unscaledDeltaTime;
                p.x = Mathf.Clamp(p.x, 0f, Screen.width - 1f); p.y = Mathf.Clamp(p.y, 0f, Screen.height - 1f);
                m.WarpCursorPosition(p);
            }
            if (pad.buttonSouth.wasPressedThisFrame) { Native.Down(); padClickDown = true; }
            if (padClickDown && !pad.buttonSouth.isPressed) { Native.Up(); padClickDown = false; }
            float rs = pad.rightStick.ReadValue().y; if (Mathf.Abs(rs) > 0.2f) { wheelAcc += rs * 900f * Time.unscaledDeltaTime; if (Mathf.Abs(wheelAcc) >= 120f) { int n = (int)(wheelAcc / 120f); Native.Wheel(n * 120); wheelAcc -= n * 120f; } }
        }

        /// <summary>A real mouse click and scroll from the controller (the menus read the system's mouse).</summary>
        static class Native
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, int data, System.UIntPtr extra);
            public static void Down() => mouse_event(0x0002, 0, 0, 0, System.UIntPtr.Zero);
            public static void Up() => mouse_event(0x0004, 0, 0, 0, System.UIntPtr.Zero);
            public static void Wheel(int d) => mouse_event(0x0800, 0, 0, d, System.UIntPtr.Zero);
#else
            public static void Down() { }
            public static void Up() { }
            public static void Wheel(int d) { }
#endif
        }
    }
}
