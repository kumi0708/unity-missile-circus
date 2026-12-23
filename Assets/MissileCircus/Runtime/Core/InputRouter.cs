using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace MissileCircus
{
    /// Keyboard and gamepad. Pointer input arrives through the interface, which knows whether a control was meant.
    public sealed class InputRouter
    {
        readonly CircusApp app; float repeat; int held; bool hadPad; bool padKnown; public InputRouter(CircusApp a) => app = a;
        static bool Hit(ButtonControl b) => b != null && b.wasPressedThisFrame;

        public CameraInput Poll(float dt)
        {
            var c = new CameraInput(); var ui = app.ui; var k = Keyboard.current; var pad = Gamepad.current; var s = app.settings; float deg = .115f * s.mouse * Mathf.Clamp(app.rig.fov / 50, .15f, 1.4f), inv = s.invertY ? -1 : 1;
            c.look = new Vector2(ui.LookDelta.x, ui.LookDelta.y * inv) * deg; ui.LookDelta = default; bool typing = ui.Typing, focused = ui.ControlFocused, modal = ui.Modal; float wheel = Mathf.Clamp(ui.WheelDelta, -6, 6); ui.WheelDelta = 0;
            if (k != null && !typing)
            {
                bool shift = k.shiftKey.isPressed, ctrl = k.ctrlKey.isPressed, alt = k.altKey.isPressed;
                if (Hit(k.escapeKey)) app.Back(); if (Hit(k.f1Key)) ui.Open("help"); if (Hit(k.f11Key) || alt && Hit(k.enterKey)) app.ToggleFullscreen(); if (Hit(k.mKey)) app.ToggleMute();
                if (ui.WelcomeOpen) { if (!focused && (Hit(k.spaceKey) || Hit(k.enterKey))) app.StartFilm(); return default; } if (ui.EndOpen && !focused && Hit(k.spaceKey)) { app.clock.Jump(0); app.StartFilm(); return default; }
                if (!modal)
                {
                    if (!focused && Hit(k.spaceKey)) app.TogglePlay(); if (Hit(k.hKey)) ui.SetHidden(!ui.Hidden); if (Hit(k.pKey)) app.PhotoKey(); if (Hit(k.rKey)) app.SetCamera(CameraMode.Director); if (Hit(k.bKey)) app.AddBookmark(); if (Hit(k.cKey)) app.SetStyle(app.world.style == VisualStyle.Cel ? VisualStyle.Cinematic : VisualStyle.Cel); if (Hit(k.backspaceKey)) app.ToggleReverse(); if (Hit(k.lKey)) app.ToggleLoop();
                    for (int i = 0; i < 6; i++) if (Hit(k[Key.Digit1 + i]) || Hit(k[Key.Numpad1 + i])) app.SetCamera((CameraMode)i); if (Hit(k.leftBracketKey) || Hit(k.pageUpKey)) app.StepChapter(-1); if (Hit(k.rightBracketKey) || Hit(k.pageDownKey)) app.StepChapter(1); if (Hit(k.minusKey) || Hit(k.numpadMinusKey)) app.SetSpeed(app.clock.SpeedIndex - 1); if (Hit(k.equalsKey) || Hit(k.semicolonKey) || Hit(k.numpadPlusKey)) app.SetSpeed(app.clock.SpeedIndex + 1); if (Hit(k.homeKey)) app.SeekTo(0); if (Hit(k.endKey)) app.SeekTo(DemoClock.Duration);
                    if (!focused) Arrows(k, shift, ctrl, dt); if (!focused) { c.move = new Vector3((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.eKey.isPressed ? 1 : 0) - (k.qKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)); c.fast = shift; c.slow = ctrl; c.roll = (k.commaKey.isPressed ? 1 : 0) - (k.periodKey.isPressed ? 1 : 0); }
                    if (alt || ui.Photo) c.fov = -wheel * 3; else c.zoom = wheel;
                }
            }
            else if (!modal) c.zoom = wheel;
            if (!padKnown || (pad != null) != hadPad) { if (padKnown) app.ui.Toast(L.T(pad != null ? "gamepad_on" : "gamepad_off")); padKnown = true; hadPad = pad != null; }
            if (pad != null) Pad(pad, ref c, dt, modal);
            if (c.move != default && app.rig.mode == CameraMode.Director && !modal) app.BeginLook(); return c;
        }

        void Arrows(Keyboard k, bool shift, bool ctrl, float dt)
        {
            int d = (k.rightArrowKey.isPressed ? 1 : 0) - (k.leftArrowKey.isPressed ? 1 : 0); if (d == 0) { held = 0; return; } bool fire = d != held; if (fire) repeat = .38f; else { repeat -= dt; if (repeat <= 0) { fire = true; repeat = .05f; } } held = d; if (!fire) return; if (ctrl) app.SeekBy(5 * d); else if (shift) app.SeekBy(d); else app.StepFrames(d);
        }

        void Pad(Gamepad p, ref CameraInput c, float dt, bool modal)
        {
            if (Hit(p.startButton)) app.ui.Open("help"); if (app.ui.WelcomeOpen) { if (Hit(p.buttonSouth) && !app.ui.ControlFocused) app.StartFilm(); return; } if (Hit(p.buttonEast)) app.Back(); if (modal) return;
            var l = p.leftStick.ReadValue(); var r = p.rightStick.ReadValue(); if (r.sqrMagnitude > .01f) { float g = 120 * dt * app.settings.mouse * Mathf.Clamp(app.rig.fov / 50, .15f, 1.4f); if (app.rig.mode == CameraMode.Director) app.BeginLook(); c.look += new Vector2(r.x * Mathf.Abs(r.x), -r.y * Mathf.Abs(r.y) * (app.settings.invertY ? -1 : 1)) * g; app.ui.Wake(); } if (l.sqrMagnitude > .01f) { c.move += new Vector3(l.x, 0, l.y); app.ui.Wake(); } float t = p.rightTrigger.ReadValue() - p.leftTrigger.ReadValue(); if (Mathf.Abs(t) > .05f) c.move.y += t; c.fast |= p.leftStickButton.isPressed;
            if (Hit(p.buttonSouth)) app.TogglePlay(); if (Hit(p.buttonNorth)) app.SetCamera(CameraMode.Director); if (Hit(p.buttonWest)) app.SetCamera((CameraMode)(((int)app.rig.mode + 1) % 6)); if (Hit(p.leftShoulder)) app.StepChapter(-1); if (Hit(p.rightShoulder)) app.StepChapter(1); if (Hit(p.selectButton)) app.PhotoKey(); if (Hit(p.dpad.left)) app.SeekBy(-1); if (Hit(p.dpad.right)) app.SeekBy(1); if (Hit(p.dpad.up)) app.SetSpeed(app.clock.SpeedIndex + 1); if (Hit(p.dpad.down)) app.SetSpeed(app.clock.SpeedIndex - 1); if (Hit(p.rightStickButton)) app.ui.SetHidden(!app.ui.Hidden);
        }
    }
}
