// GameInput.cs  ->  Assets/Scripts/GameInput.cs
// Lee teclado y mouse con el sistema de entrada configurado en Unity.

using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

public static class GameInput
{
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    public static Vector2 Move
    {
        get
        {
            var k = Keyboard.current;
            if (k == null) return Vector2.zero;
            float x = (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
            float y = (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f);
            return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        }
    }

    public static Vector2 Look
    {
        get
        {
            var m = Mouse.current;
            return m == null ? Vector2.zero : m.delta.ReadValue() * 0.1f;
        }
    }

    public static bool JumpPressed   { get { return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame; } }
    public static bool SprintHeld    { get { return Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed; } }
    public static bool SlidePressed  { get { return Keyboard.current != null && Keyboard.current.leftCtrlKey.wasPressedThisFrame; } }
    public static bool SlideHeld     { get { return Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed; } }
    public static bool CrouchPressed { get { return Keyboard.current != null && Keyboard.current.leftCtrlKey.wasPressedThisFrame; } }
    public static bool CrouchHeld    { get { return Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed; } }
    public static bool EscapePressed { get { return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame; } }
    public static bool AimHeld       { get { return Mouse.current != null && Mouse.current.rightButton.isPressed; } }
    public static bool ClickPressed  { get { return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame; } }
    public static bool EmotePressed  { get { return Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame; } }
    public static bool EmotePagePrevious { get { return Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame; } }
    public static bool EmotePageNext { get { return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame; } }
    public static Vector2 PointerPosition { get { return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero; } }
#else
    public static Vector2 Move
    {
        get { return Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f); }
    }

    // Raw evita que el último delta del mouse siga filtrándose tras soltar el botón derecho.
    public static Vector2 Look
    {
        get { return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")); }
    }

    public static bool JumpPressed   { get { return Input.GetKeyDown(KeyCode.Space); } }
    public static bool SprintHeld    { get { return Input.GetKey(KeyCode.LeftShift); } }
    public static bool SlidePressed  { get { return Input.GetKeyDown(KeyCode.LeftControl); } }
    public static bool SlideHeld     { get { return Input.GetKey(KeyCode.LeftControl); } }
    public static bool CrouchPressed { get { return Input.GetKeyDown(KeyCode.LeftControl); } }
    public static bool CrouchHeld    { get { return Input.GetKey(KeyCode.LeftControl); } }
    public static bool EscapePressed { get { return Input.GetKeyDown(KeyCode.Escape); } }
    public static bool AimHeld       { get { return Input.GetMouseButton(1); } }
    public static bool ClickPressed  { get { return Input.GetMouseButtonDown(0); } }
    public static bool EmotePressed  { get { return Input.GetKeyDown(KeyCode.B); } }
    public static bool EmotePagePrevious { get { return Input.GetKeyDown(KeyCode.Q); } }
    public static bool EmotePageNext { get { return Input.GetKeyDown(KeyCode.E); } }
    public static Vector2 PointerPosition { get { return Input.mousePosition; } }
#endif
}
