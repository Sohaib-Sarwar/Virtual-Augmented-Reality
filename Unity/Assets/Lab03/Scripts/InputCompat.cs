using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

/// <summary>
/// Lab 03 – small wrapper around Unity's Input class (Section 13 of the handout).
///
/// When "Active Input Handling" is set to "Input Manager (Old)" or "Both",
/// every call goes straight to the classic UnityEngine.Input class
/// (Input.GetKeyDown, Input.GetKey, Input.GetKeyUp, Input.GetButton ...).
///
/// Unity 6 projects are often created with ONLY the new Input System enabled,
/// in which case the classic Input class throws an exception. This wrapper then
/// falls back to the new Input System so the lab scene still works.
/// Recommended: Edit > Project Settings > Player > Other Settings >
///              Active Input Handling = "Both".
/// </summary>
public static class InputCompat
{
#if ENABLE_LEGACY_INPUT_MANAGER
    public static bool UsingLegacyInput => true;
    public static bool GetKeyDown(KeyCode key) => Input.GetKeyDown(key);
    public static bool GetKey(KeyCode key) => Input.GetKey(key);
    public static bool GetKeyUp(KeyCode key) => Input.GetKeyUp(key);
    public static bool GetMouseButton(int button) => Input.GetMouseButton(button);
    public static bool GetMouseButtonDown(int button) => Input.GetMouseButtonDown(button);
    /// <summary>"Fire1" = Left Ctrl, Left Mouse, or gamepad button 0 in the default Input Manager.</summary>
    public static bool GetFire1() => Input.GetButton("Fire1");
    public static Vector2 MouseDelta() => new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
    public static float ScrollDelta() => Input.mouseScrollDelta.y;

#elif ENABLE_INPUT_SYSTEM
    public static bool UsingLegacyInput => false;

    static ButtonControl KeyControl(KeyCode key)
    {
        var kb = Keyboard.current;
        if (kb == null) return null;
        switch (key)
        {
            case KeyCode.Space: return kb.spaceKey;
            case KeyCode.LeftShift: return kb.leftShiftKey;
            case KeyCode.LeftControl: return kb.leftCtrlKey;
            case KeyCode.B: return kb.bKey;
            case KeyCode.C: return kb.cKey;
            case KeyCode.E: return kb.eKey;
            case KeyCode.H: return kb.hKey;
            case KeyCode.P: return kb.pKey;
            case KeyCode.R: return kb.rKey;
            case KeyCode.T: return kb.tKey;
            default: return null;
        }
    }

    static ButtonControl MouseControl(int button)
    {
        var m = Mouse.current;
        if (m == null) return null;
        if (button == 0) return m.leftButton;
        if (button == 1) return m.rightButton;
        return m.middleButton;
    }

    public static bool GetKeyDown(KeyCode key) { var c = KeyControl(key); return c != null && c.wasPressedThisFrame; }
    public static bool GetKey(KeyCode key) { var c = KeyControl(key); return c != null && c.isPressed; }
    public static bool GetKeyUp(KeyCode key) { var c = KeyControl(key); return c != null && c.wasReleasedThisFrame; }
    public static bool GetMouseButton(int button) { var c = MouseControl(button); return c != null && c.isPressed; }
    public static bool GetMouseButtonDown(int button) { var c = MouseControl(button); return c != null && c.wasPressedThisFrame; }

    public static bool GetFire1()
    {
        bool mouse = GetMouseButton(0);
        bool ctrl = Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed;
        bool pad = Gamepad.current != null && Gamepad.current.buttonSouth.isPressed;
        return mouse || ctrl || pad;
    }

    public static Vector2 MouseDelta() => Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.05f : Vector2.zero;

    public static float ScrollDelta()
    {
        if (Mouse.current == null) return 0f;
        float y = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(y) > 10f) y /= 120f; // some platforms report 120 per wheel notch
        return y;
    }

#else
    public static bool UsingLegacyInput => false;
    public static bool GetKeyDown(KeyCode key) => false;
    public static bool GetKey(KeyCode key) => false;
    public static bool GetKeyUp(KeyCode key) => false;
    public static bool GetMouseButton(int button) => false;
    public static bool GetMouseButtonDown(int button) => false;
    public static bool GetFire1() => false;
    public static Vector2 MouseDelta() => Vector2.zero;
    public static float ScrollDelta() => 0f;
#endif
}
