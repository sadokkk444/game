// What lies on the 3D map while the player looks at their own lands (#148): the name of each town, the number of units before it, and in
// the corner the small map of all their towns with the same numbers. A tap on the small map goes down to that town.
using System;
using System.Collections.Generic;
using System.Linq;
using Game.Map;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Screens
{
    /// <summary>One land with a town on it, as the player reads it.</summary>
    internal readonly struct TownSign
    {
        public readonly string Land, Name;
        public readonly int Units;
        public readonly bool Capital, Mine;
        public readonly Color Colour;            // its owner's

        public TownSign(string land, string name, int units, bool capital, bool mine, Color colour) =>
            (Land, Name, Units, Capital, Mine, Colour) = (land, name, units, capital, mine, colour);
    }

    internal sealed class OwnLands
    {
        private const float Highest = 262, Edge = 20;      // of the small map, in panel units; its width is what its corner leaves beside its edge
        private const float Reach = 0.077f;                // how near a town a tap on it counts, as a share of its width
        private const float Gap = 5;                       // between a name and a number, in panel units
        private const float Beside = 43, Smallest = 0.62f; // how far apart two numbers on the small map stand side by side, in panel units, and how small they get when their towns are nearer

        private sealed class Sign
        {
            public VisualElement Name, Crown, Dot, DotCrown;
            public Label Text, Units, DotUnits;
            public bool Mine;
        }

        private readonly VisualElement signs, small, picture, dots, frame;
        private readonly List<VisualElement> panels;
        private readonly Func<MapView> map;
        private readonly Dictionary<string, Sign> lands = new();
        private Texture shown;
        private Vector2 size;

        /// <param name="signs">Over the whole map, under the panels.</param>
        /// <param name="small">The small map's panel.</param>
        /// <param name="panels">All that lies over the map.</param>
        /// <param name="go">The player wants to go down to a land.</param>
        public OwnLands(VisualElement signs, VisualElement small, List<VisualElement> panels, Func<MapView> map, Action<string> go)
        {
            (this.signs, this.small, this.panels, this.map) = (signs, small, panels, map);
            picture = UI.Box("small-map-picture");
            dots = UI.Box("small-map-dots");
            frame = UI.Box("small-map-frame");
            frame.Add(UI.Box("small-map-frame-line"));
            small.Add(picture);
            picture.Add(frame);
            picture.Add(dots);
            picture.RegisterCallback<PointerDownEvent>(e =>
            {
                e.StopPropagation();
                var place = new Vector2(e.localPosition.x / size.x, 1 - e.localPosition.y / size.y);
                if (map()?.Small?.LandAt(place, Reach) is { } land) go(land);
            });
        }

        public void Show(IEnumerable<TownSign> towns)
        {
            var now = towns.ToList();
            foreach (var gone in lands.Keys.Except(now.Select(t => t.Land)).ToList())
            {
                foreach (var part in new[] { lands[gone].Name, lands[gone].Units, lands[gone].Dot }) part.RemoveFromHierarchy();
                lands.Remove(gone);
            }
            foreach (var town in now)
            {
                if (!lands.TryGetValue(town.Land, out var sign)) lands[town.Land] = sign = Make();
                sign.Text.text = town.Name;
                sign.Units.text = sign.DotUnits.text = Texts.Format(town.Units);
                sign.Units.style.backgroundColor = sign.Dot.style.backgroundColor = UnderWhite(town.Colour);
                sign.Mine = town.Mine;
                UI.Show(sign.Crown, town.Capital);
                UI.Show(sign.DotCrown, town.Capital);
                UI.Show(sign.Units, town.Units > 0);
                UI.Show(sign.Dot, town.Mine);
            }
            EveryFrame();
        }

        // A player's colour, darkened until white digits can be read on it: yellow and pink need it.
        private static Color UnderWhite(Color colour)
        {
            float Light(Color c) => 0.2126f * c.linear.r + 0.7152f * c.linear.g + 0.0722f * c.linear.b;
            while (1.05f / (Light(colour) + 0.05f) < 4.5f) colour = new Color(colour.r * 0.96f, colour.g * 0.96f, colour.b * 0.96f);
            return colour;
        }

        private Sign Make()
        {
            var sign = new Sign { Name = UI.Box("town-name"), Crown = new Crown(), Text = UI.Label("", "town-name-text"), Units = UI.Label("", "army-units"), Dot = UI.Box("town-dot"), DotCrown = new Crown(), DotUnits = UI.Label("", "town-dot-units") };
            sign.Name.Add(sign.Crown);
            sign.Name.Add(sign.Text);
            sign.Dot.Add(sign.DotUnits);
            sign.Dot.Add(sign.DotCrown);
            signs.Add(sign.Name);
            signs.Add(sign.Units);
            dots.Add(sign.Dot);
            foreach (var part in new[] { sign.Name, sign.Units })
            {
                part.usageHints = UsageHints.DynamicTransform;   // they move with the map, every frame
                part.style.visibility = Visibility.Hidden;       // until it has its place
                part.pickingMode = PickingMode.Ignore;
            }
            return sign;
        }

        /// <summary>Follows the map.</summary>
        public void EveryFrame()
        {
            var view = map();
            var ready = view != null && view.Current != null;
            UI.Show(signs, ready);
            UI.Show(small, ready && view.Small.Picture != null);
            if (!ready || signs.panel == null || !(signs.worldBound.width > 0)) return;   // in the first frame of the screen nothing has its size yet
            signs.EnableInClassList("away", view.FarAway);
            foreach (var (land, sign) in lands)
            {
                var number = Room(sign.Units, view.NumberOf(land), 0.5f);
                var name = Room(sign.Name, view.NameOf(land), 0);
                // A long name makes way for the army's number.
                if (sign.Units.resolvedStyle.display != DisplayStyle.None && name.Overlaps(number)) name.x = name.center.x < number.center.x ? number.xMin - Gap - name.width : number.xMax + Gap;
                Put(sign.Units, number);
                Put(sign.Name, name);
            }
            ShowSmall(view);
        }

        // Around a point of the map; how much of the part is above it.
        private Rect Room(VisualElement part, Vector2 share, float above)
        {
            var size = part.layout.size;
            return new Rect(MapStage.FromMap(signs, share) - new Vector2(size.x / 2, size.y * above), size);
        }

        // Hidden when it is off the screen or half under a panel: then it could not be read.
        private void Put(VisualElement part, Rect room)
        {
            var all = signs.worldBound;
            var seen = room.xMin >= all.xMin && room.yMin >= all.yMin && room.xMax <= all.xMax && room.yMax <= all.yMax;
            for (var i = 0; seen && i < panels.Count; i++) seen = panels[i].resolvedStyle.display == DisplayStyle.None || !panels[i].worldBound.Overlaps(room);
            part.style.visibility = seen ? Visibility.Visible : Visibility.Hidden;
            if (seen) part.style.translate = new Translate(Mathf.Round(room.xMin - all.xMin), Mathf.Round(room.yMin - all.yMin));
        }

        private void ShowSmall(MapView view)
        {
            var most = new Vector2(small.parent.layout.width - Edge, Highest);
            if (!(most.x > 0)) return;
            var wide = Mathf.Min(most.x, most.y * view.Small.WidthOverHeight);
            var now = new Vector2(Mathf.Round(wide), Mathf.Round(wide / view.Small.WidthOverHeight));
            var sharp = signs.scaledPixelsPerPoint;
            view.Small.Fit(Vector2Int.RoundToInt(most * sharp));
            if (size != now)
            {
                size = now;
                (picture.style.width, picture.style.height) = (now.x, now.y);
            }
            if (shown != view.Small.Picture)
            {
                shown = view.Small.Picture;
                picture.style.backgroundImage = shown == null ? new StyleBackground(StyleKeyword.None) : Background.FromRenderTexture((RenderTexture)shown);
            }
            var apart = Beside;
            foreach (var (land, sign) in lands)
            foreach (var (other, second) in lands)
                if (sign.Mine && second.Mine && land != other) apart = Mathf.Min(apart, Vector2.Scale(view.Small.PointOf(land) - view.Small.PointOf(other), size).magnitude);
            var scale = new Scale(Vector2.one * Mathf.Max(Smallest, apart / Beside));
            foreach (var (land, sign) in lands)
            {
                if (!sign.Mine) continue;
                var at = view.Small.PointOf(land);
                (sign.Dot.style.left, sign.Dot.style.top) = (Length.Percent(at.x * 100), Length.Percent((1 - at.y) * 100));
                sign.Dot.style.scale = scale;
                sign.Dot.EnableInClassList("here", land == view.Current);
            }
            var seen = view.SeenOnSmall;
            (frame.style.left, frame.style.top) = (Length.Percent(seen.xMin * 100), Length.Percent((1 - seen.yMax) * 100));
            (frame.style.width, frame.style.height) = (Length.Percent(seen.width * 100), Length.Percent(seen.height * 100));
        }
    }

    /// <summary>A small gold crown: the capital's sign.</summary>
    internal sealed class Crown : VisualElement
    {
        private static readonly Vector2[] Points = { new(1, 3), new(5.6f, 7), new(10, 1), new(14.4f, 7), new(19, 3), new(17, 15), new(3, 15) };   // in a box of 20 x 16

        public Crown()
        {
            AddToClassList("crown");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            var scale = new Vector2(contentRect.width / 20, contentRect.height / 16);
            var pen = context.painter2D;
            pen.fillColor = new Color32(0xff, 0xd7, 0x6a, 0xff);
            pen.strokeColor = new Color32(0x4a, 0x32, 0x04, 0xff);
            pen.lineWidth = 1.2f * scale.x;
            pen.lineJoin = LineJoin.Round;
            pen.BeginPath();
            pen.MoveTo(Vector2.Scale(Points[0], scale));
            foreach (var point in Points.Skip(1)) pen.LineTo(Vector2.Scale(point, scale));
            pen.ClosePath();
            pen.Fill();
            pen.Stroke();
        }
    }
}
