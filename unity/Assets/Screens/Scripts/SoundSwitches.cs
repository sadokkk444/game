// The two switches of the settings (#106), small in a corner of every screen: music and sounds. A press turns one on or off, says so in
// words, and the phone keeps it (GameSound). The game can be played with both off: all that is heard is also seen.
using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sound;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Screens
{
    internal sealed class SoundSwitches
    {
        private readonly List<SoundSwitch> all = new();
        private VisualElement said;

        /// <param name="root">The two go in each part of it with the class "sound-switches".</param>
        /// <param name="say">Shows a short message.</param>
        public SoundSwitches(VisualElement root, Func<string, VisualElement> say)
        {
            foreach (var place in root.Query(className: "sound-switches").ToList())
            foreach (var music in new[] { true, false })
            {
                var one = new SoundSwitch(music);
                one.clicked += () =>
                {
                    one.On = !one.On;
                    ScreenSounds.Play(Sfx.UiTap);     // after it: heard when the sounds come on, not when they go off
                    foreach (var same in all.Where(s => s.Music == music)) same.MarkDirtyRepaint();
                    said?.RemoveFromHierarchy();
                    said = say(Texts.Get(music ? one.On ? "musicOn" : "musicOff" : one.On ? "soundsOn" : "soundsOff"));
                };
                place.Add(one);
                all.Add(one);
            }
        }
    }

    /// <summary>A note or a loudspeaker, faded and crossed out while it is off.</summary>
    internal sealed class SoundSwitch : Button
    {
        private const float Box = 24;                 // the drawing's size
        private static readonly Color Cross = new Color32(0xe0, 0x48, 0x3e, 0xff);

        public readonly bool Music;

        public bool On
        {
            get => Music ? GameSound.MusicOn : GameSound.SoundsOn;
            set { if (Music) GameSound.MusicOn = value; else GameSound.SoundsOn = value; }
        }

        public SoundSwitch(bool music)
        {
            Music = music;
            AddToClassList("sound-switch");
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            var scale = Mathf.Min(contentRect.width, contentRect.height) / Box;
            var corner = contentRect.center - Vector2.one * (Box / 2 * scale);
            Vector2 At(float x, float y) => corner + new Vector2(x, y) * scale;
            var pen = context.painter2D;
            void Line(float width, params Vector2[] points)
            {
                pen.lineWidth = width * scale;
                pen.BeginPath();
                pen.MoveTo(points[0]);
                foreach (var point in points.Skip(1)) pen.LineTo(point);
                pen.Stroke();
            }
            void Shape(params Vector2[] points)
            {
                pen.BeginPath();
                pen.MoveTo(points[0]);
                foreach (var point in points.Skip(1)) pen.LineTo(point);
                pen.ClosePath();
                pen.Fill();
            }

            var colour = resolvedStyle.color;
            if (!On) colour.a *= 0.45f;
            (pen.fillColor, pen.strokeColor, pen.lineCap, pen.lineJoin) = (colour, colour, LineCap.Round, LineJoin.Round);
            if (Music)
            {
                foreach (var head in new[] { At(6.2f, 18.6f), At(17.2f, 16.2f) })
                {
                    pen.BeginPath();
                    pen.Arc(head, 3.4f * scale, Angle.Degrees(0), Angle.Degrees(360));
                    pen.Fill();
                }
                Shape(At(7.6f, 5.4f), At(20.6f, 2.6f), At(20.6f, 6.8f), At(7.6f, 9.6f));
                Shape(At(7.6f, 6), At(9.6f, 6), At(9.6f, 18.6f), At(7.6f, 18.6f));
                Shape(At(18.6f, 4), At(20.6f, 4), At(20.6f, 16.2f), At(18.6f, 16.2f));
            }
            else
            {
                Shape(At(2, 8.8f), At(6.4f, 8.8f), At(12, 4), At(12, 20), At(6.4f, 15.2f), At(2, 15.2f));
                pen.lineWidth = 2 * scale;
                foreach (var wave in new[] { 4f, 8f })
                {
                    pen.BeginPath();
                    pen.Arc(At(12.6f, 12), wave * scale, Angle.Degrees(-42), Angle.Degrees(42));
                    pen.Stroke();
                }
            }
            if (On) return;
            pen.strokeColor = Cross;
            Line(2.4f, At(3, 3), At(21, 21));
        }
    }
}
