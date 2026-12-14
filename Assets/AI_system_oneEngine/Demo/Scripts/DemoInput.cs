using UnityEngine;
#if HYBRIDAI_INPUTSYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace OneEngine.HybridAI.Demo
{
    /// <summary>Tiny input shim for the demo: the Input System when installed and enabled, else the legacy Input Manager.</summary>
    static class DemoInput
    {
#if HYBRIDAI_INPUTSYSTEM && ENABLE_INPUT_SYSTEM
        static Keyboard K => Keyboard.current;
        public static Vector2 Move => K == null ? Vector2.zero : new Vector2(
            (K.dKey.isPressed ? 1f : 0f) - (K.aKey.isPressed ? 1f : 0f), (K.wKey.isPressed ? 1f : 0f) - (K.sKey.isPressed ? 1f : 0f));
        public static Vector2 Look => Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.1f : Vector2.zero;
        public static bool Sprint => K != null && K.leftShiftKey.isPressed;
        public static bool Crouch => K != null && (K.leftCtrlKey.isPressed || K.cKey.isPressed);
        public static bool Jump => K != null && K.spaceKey.wasPressedThisFrame;
        public static bool Fire => Mouse.current != null && Mouse.current.leftButton.isPressed;
        public static bool Click => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static Vector2 MousePosition => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        public static bool Pressed(KeyCode key) => K != null && key switch
        {
            KeyCode.R => K.rKey.wasPressedThisFrame,
            KeyCode.F => K.fKey.wasPressedThisFrame,
            KeyCode.K => K.kKey.wasPressedThisFrame,
            KeyCode.V => K.vKey.wasPressedThisFrame,
            KeyCode.E => K.eKey.wasPressedThisFrame,
            KeyCode.Escape => K.escapeKey.wasPressedThisFrame,
            KeyCode.Alpha1 => K.digit1Key.wasPressedThisFrame,
            KeyCode.Alpha2 => K.digit2Key.wasPressedThisFrame,
            KeyCode.Alpha3 => K.digit3Key.wasPressedThisFrame,
            KeyCode.Alpha4 => K.digit4Key.wasPressedThisFrame,
            _ => false,
        };
#else
        public static Vector2 Move => new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        public static Vector2 Look => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        public static bool Sprint => Input.GetKey(KeyCode.LeftShift);
        public static bool Crouch => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
        public static bool Jump => Input.GetKeyDown(KeyCode.Space);
        public static bool Fire => Input.GetMouseButton(0);
        public static bool Click => Input.GetMouseButtonDown(0);
        public static Vector2 MousePosition => Input.mousePosition;
        public static bool Pressed(KeyCode key) => Input.GetKeyDown(key);
#endif
    }
}
