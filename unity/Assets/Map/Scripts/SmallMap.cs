// The small map of a player's own lands (#148): the island from far away, cut out along their lands, with their colour on the edge and the
// land the big camera looks at lit up. The picture is taken with a second camera, so the towns are on it too, and only when something on it
// changed: then it costs one frame of the map. Lighting up another land only mixes it again (Shaders/Small.shader).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Map
{
    public sealed class SmallMap
    {
        private const float Around = 0.22f;                         // map units left free around the lands
        private const int Finer = 2;                                // the picture is taken this much finer than it is shown, for smooth edges
        private const int Edge = 2, Lit = 1;                        // how far the cut and the light are softened, in cells of SeenLands
        private static readonly int PhotoId = Shader.PropertyToID("_Photo"), MaskId = Shader.PropertyToID("_Mask"), AreaId = Shader.PropertyToID("_Area"), OwnerId = Shader.PropertyToID("_Owner");

        private readonly SeenLands seen;
        private Material material;                                  // a copy: the small map's own colour and area don't belong into the project's file
        private readonly Camera camera;
        private readonly byte[] pixels = new byte[SeenLands.Width * SeenLands.Height * 2];
        private readonly bool[] mine;
        private readonly Dictionary<string, Vector2> towns = new();   // on the camera's axes
        private Texture2D mask;
        private RenderTexture photo, shown;
        private Vector2Int largest;
        private string lit;
        private Color colour;
        private bool photoOld, mixOld;

        internal SmallMap(SeenLands seen, Material material, Camera camera)
        {
            (this.seen, this.material, this.camera) = (seen, new Material(material), camera);
            mine = new bool[seen.Many];
            camera.enabled = false;
        }

        /// <summary>The picture, or null until the first one is taken.</summary>
        public Texture Picture => shown;
        /// <summary>A new picture, or the first one.</summary>
        public event Action Changed;
        /// <summary>The part of the map it shows, on the camera's axes.</summary>
        public Rect Area { get; private set; } = new(-1, -1, 2, 2);
        public float WidthOverHeight => Area.width / Area.height;
        public IReadOnlyCollection<string> Lands => towns.Keys;

        /// <summary>How large it may be on the screen, in pixels.</summary>
        public void Fit(Vector2Int pixels)
        {
            if (pixels == largest) return;
            largest = pixels;
            photoOld = true;
        }

        /// <summary>Where a land's town is on it (0 to 1, from the bottom left).</summary>
        public Vector2 PointOf(string land) => towns.TryGetValue(land, out var at) ? Rect.PointToNormalized(Area, at) : new Vector2(0.5f, 0.5f);

        /// <summary>A part of the map, as a share of the small one.</summary>
        public Rect Share(Rect part) => Rect.MinMaxRect(Mathf.InverseLerp(Area.xMin, Area.xMax, part.xMin), Mathf.InverseLerp(Area.yMin, Area.yMax, part.yMin),
            Mathf.InverseLerp(Area.xMin, Area.xMax, part.xMax), Mathf.InverseLerp(Area.yMin, Area.yMax, part.yMax));

        /// <summary>The land a finger means: a town near it, or else the land under it, or else the nearest town. <paramref name="reach"/>:
        /// how near a town must be, as a share of the small map's width.</summary>
        public string LandAt(Vector2 point, float reach)
        {
            if (towns.Count == 0) return null;
            var at = Rect.NormalizedToPoint(Area, point);
            var town = towns.OrderBy(t => (t.Value - at).sqrMagnitude).First();
            if ((town.Value - at).magnitude <= reach * Area.width) return town.Key;
            var land = seen.At(at);
            return land != null && towns.ContainsKey(land) ? land : town.Key;
        }

        /// <summary>The player's lands and where their towns are, and the player's colour.</summary>
        internal void Show(IReadOnlyDictionary<string, Vector2> lands, Color owner)
        {
            if (owner == colour && lands.Count == towns.Count && lands.All(l => towns.TryGetValue(l.Key, out var at) && at == l.Value)) return;
            material.SetColor(OwnerId, (colour = owner).linear);
            photoOld = true;
            towns.Clear();
            Array.Clear(mine, 0, mine.Length);
            foreach (var (land, at) in lands) { towns[land] = at; mine[seen.NumberOf(land)] = true; }
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (var i = 0; i < SeenLands.Width * SeenLands.Height; i++)
            {
                if (!mine[seen[i]]) continue;
                var at = SeenLands.Middle(i);
                (x0, y0, x1, y1) = (Mathf.Min(x0, at.x), Mathf.Min(y0, at.y), Mathf.Max(x1, at.x), Mathf.Max(y1, at.y));
            }
            if (towns.Count > 0) Area = Rect.MinMaxRect(x0 - Around, y0 - Around, x1 + Around, y1 + Around);
        }

        /// <summary>Something that stands on the lands changed: the picture is taken again.</summary>
        internal void Old() => photoOld = true;

        internal void Light(string land)
        {
            if (land == lit) return;
            lit = land;
            mixOld = true;
        }

        /// <summary>Takes the picture again when it is old, or when the phone lost it.</summary>
        internal void Step()
        {
            if (towns.Count == 0 || largest.x <= 0 || largest.y <= 0) return;
            if (photo == null || !photo.IsCreated() || !shown.IsCreated()) photoOld = true;
            if (photoOld) Take();
            if (mixOld) Mix();
        }

        private void Take()
        {
            var scale = Mathf.Min(largest.x / Area.width, largest.y / Area.height);
            int w = Mathf.Max(8, Mathf.RoundToInt(Area.width * scale)), h = Mathf.Max(8, Mathf.RoundToInt(Area.height * scale));
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (photo == null || shown.width != w || shown.height != h)
            {
                Forget(ref photo);
                Forget(ref shown);
                photo = new RenderTexture(w * Finer, h * Finer, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "The own lands from far away", hideFlags = HideFlags.DontSave };
                shown = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Small map", hideFlags = HideFlags.DontSave };
            }
            camera.orthographic = true;
            camera.orthographicSize = Area.height / 2;
            camera.aspect = Area.width / Area.height;
            camera.transform.SetPositionAndRotation(MapView.Place(Area.center), Quaternion.Euler(SeenLands.Turn, 0, 0));
            // The light level draws the map smaller and stretches it; this one picture is drawn whole.
            var share = urp == null ? 1 : urp.renderScale;
            if (urp != null && share < 1) urp.renderScale = 1;
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = photo };
            if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
            if (urp != null && share < 1) urp.renderScale = share;
            (photoOld, mixOld) = (false, true);
        }

        private void Mix()
        {
            mixOld = false;
            if (mask == null) mask = new Texture2D(SeenLands.Width, SeenLands.Height, TextureFormat.RG16, false, true) { name = "The own lands", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var light = seen.NumberOf(lit);
            for (var i = 0; i < pixels.Length / 2; i++)
            {
                pixels[2 * i] = (byte)(mine[seen[i]] ? 255 : 0);
                pixels[2 * i + 1] = (byte)(light > 0 && seen[i] == light ? 255 : 0);
            }
            Soften(0, Edge);
            Soften(1, Lit);
            mask.SetPixelData(pixels, 0);
            mask.Apply(false, false);
            material.SetTexture(PhotoId, photo);
            material.SetTexture(MaskId, mask);
            var all = SeenLands.Area;
            material.SetVector(AreaId, new Vector4((Area.xMin - all.xMin) / all.width, (Area.yMin - all.yMin) / all.height, Area.width / all.width, Area.height / all.height));
            var before = RenderTexture.active;
            Graphics.Blit(null, shown, material);
            RenderTexture.active = before;
            Changed?.Invoke();
        }

        private readonly byte[] line = new byte[Mathf.Max(SeenLands.Width, SeenLands.Height)];

        // The mean of the cells around each one, twice along and twice across.
        private void Soften(int channel, int reach)
        {
            int w = SeenLands.Width, h = SeenLands.Height, wide = 2 * reach + 1;
            void Line(int first, int step, int many)
            {
                var sum = 0;
                for (var i = 0; i < many; i++) line[i] = pixels[first + i * step];
                for (var i = -reach; i <= reach; i++) sum += line[Mathf.Clamp(i, 0, many - 1)];
                for (var i = 0; i < many; i++)
                {
                    pixels[first + i * step] = (byte)((sum + reach) / wide);
                    sum += line[Mathf.Min(i + reach + 1, many - 1)] - line[Mathf.Max(i - reach, 0)];
                }
            }
            for (var turn = 0; turn < 2; turn++)
            {
                for (var y = 0; y < h; y++) Line(y * w * 2 + channel, 2, w);
                for (var x = 0; x < w; x++) Line(x * 2 + channel, w * 2, h);
            }
        }

        internal void Free()
        {
            Forget(ref photo);
            Forget(ref shown);
            Forget(ref mask);
            Forget(ref material);
        }

        private static void Forget<T>(ref T thing) where T : UnityEngine.Object
        {
            if (thing == null) return;
            if (thing is RenderTexture target) target.Release();
            if (Application.isPlaying) UnityEngine.Object.Destroy(thing);
            else UnityEngine.Object.DestroyImmediate(thing);
            thing = null;
        }
    }
}
