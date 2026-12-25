// Fingers on the 3D map: one moves it, two bring it nearer or further, and a short touch is a tap. On a computer the mouse moves it and its
// wheel zooms. MapCamera (Assets/Map) decides how the map answers.
using System;
using System.Collections.Generic;
using System.Linq;
using Game.Map;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Screens
{
    internal sealed class MapTouch
    {
        private const float Slack = 14;          // panel units a finger moves before it moves the map: a tap is never quite still
        private const float Notch = 0.05f;       // how much one step of a mouse's wheel zooms

        private readonly VisualElement on;
        private readonly Func<MapView> map;
        private readonly Action touched;
        private readonly Action<Vector2> tapped;
        private readonly Dictionary<int, Vector2> fingers = new();
        private Vector2 start;
        private bool moving;                     // it is no tap any more

        /// <param name="touched">A finger came down.</param>
        /// <param name="tapped">A short touch, at a place on the panel.</param>
        public MapTouch(VisualElement on, Func<MapView> map, Action touched, Action<Vector2> tapped)
        {
            (this.on, this.map, this.touched, this.tapped) = (on, map, touched, tapped);
            on.RegisterCallback<PointerDownEvent>(e => { on.CapturePointer(e.pointerId); Down(e.pointerId, e.position); });
            on.RegisterCallback<PointerMoveEvent>(e => Move(e.pointerId, e.position));
            on.RegisterCallback<PointerUpEvent>(e => { Up(e.pointerId, true); on.ReleasePointer(e.pointerId); });
            on.RegisterCallback<PointerCancelEvent>(e => Up(e.pointerId, false));
            on.RegisterCallback<PointerCaptureOutEvent>(e => Up(e.pointerId, false));
            on.RegisterCallback<WheelEvent>(e => map()?.Zoom(Mathf.Exp(Mathf.Clamp(e.delta.y, -3, 3) * Notch), MapStage.ToMap(on, e.mousePosition)));
        }

        /// <summary>The screen is left: no finger counts any more.</summary>
        public void Forget() => fingers.Clear();

        private void Down(int finger, Vector2 at)
        {
            if (fingers.Count == 0) (start, moving) = (at, false);
            else moving = true;
            fingers[finger] = at;
            touched();
            map()?.Grab();
        }

        private void Move(int finger, Vector2 at)
        {
            if (!fingers.TryGetValue(finger, out var was) || at == was || map() is not { } view) return;
            if (fingers.Count == 1)
            {
                if (!moving && (at - start).magnitude < Slack) return;
                if (moving) view.Drag(Way(at - was));
                moving = true;                   // the first step only wakes it, so that the map doesn't jump by the slack
            }
            else
            {
                // Two fingers: the place between them stays between them.
                var other = fingers.First(f => f.Key != finger).Value;
                view.Drag(Way((at - was) / 2));
                view.Zoom((was - other).magnitude / Mathf.Max(1, (at - other).magnitude), MapStage.ToMap(on, (at + other) / 2));
            }
            fingers[finger] = at;
        }

        private void Up(int finger, bool lifted)
        {
            if (!fingers.Remove(finger)) return;
            if (fingers.Count > 0) { map()?.Grab(); return; }   // the finger that stays goes on from where it is
            map()?.Release();
            if (lifted && !moving) tapped(start);
        }

        // A way on the panel, in heights of the screen: right and up.
        private Vector2 Way(Vector2 way) => new Vector2(way.x, -way.y) / on.panel.visualTree.worldBound.height;
    }
}
