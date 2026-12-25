// The 3D map behind the 2D screens: loads the Map scene next to the Boot scene as soon as the player is in a room, so that it is
// ready for the first pick, and draws it only while a screen that lies on the map is shown.
using System;
using System.Linq;
using Game.Map;
using Game.Net;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Game.Screens
{
    public sealed class MapStage
    {
        private const string SceneName = "Map";

        private readonly Action onReady;
        private readonly Camera bootCamera = Camera.main;
        private bool loading;

        public MapStage(Action onReady) => this.onReady = onReady;

        /// <summary>The map, or null while it loads.</summary>
        public MapView View => MapView.Instance;

        public void Load()
        {
            if (loading || View != null) return;
            loading = true;
            SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive).completed += _ =>
            {
                loading = false;
                var scene = SceneManager.GetSceneByName(SceneName);
                if (!scene.isLoaded) return;           // the Boot scene was loaded again meanwhile
                SceneManager.SetActiveScene(scene);    // the light of the sky is the active scene's
                onReady();
            };
        }

        /// <summary>Draws the map under the screens, or stops drawing it. The screens' own paper is taken away meanwhile.</summary>
        public void Show(bool shown, PanelSettings panel, VisualElement root)
        {
            shown &= View != null;
            if (View != null) View.Show(shown);
            if (bootCamera != null) bootCamera.enabled = !shown;
            panel.clearColor = !shown;
            root.EnableInClassList("on-map", shown);
        }

        /// <summary>Shows a match: who owns each land and, once the lands are shared out, the towns and the armies. The player sees them where
        /// the server gives them the exact units: on their own lands, their team mates', and those next to their Watchtower, nobody's too.
        /// Everywhere else the map shows only the ground (#148).</summary>
        public void ShowMatch(MatchStateView state, bool sharedOut)
        {
            var map = View;
            if (map == null) return;
            map.Settled = sharedOut;
            foreach (var land in map.Lands)
            {
                GovernorateView now = null;
                state.Governorates?.TryGetValue(land, out now);
                map.Own(land, now?.Owner != null ? Words.Colour(now.Owner) : -1);
                map.Stand(land, sharedOut && IsSeen(now)
                    ? new LandLife(ColourOf(now.Owner), IsCapital(state, land), Army(now.Units.Total), state.Players?.FirstOrDefault(p => p.HeroAt == land)?.Hero)
                    : null);
            }
        }

        private static readonly Color Neutral = new Color32(0x9a, 0x92, 0x80, 0xff);

        /// <summary>A player's colour; a neutral garrison (null) wears undyed cloth.</summary>
        internal static Color ColourOf(string player) => player == null ? Neutral : MapView.PlayerColours[Mathf.Max(0, Words.Colour(player)) % MapView.PlayerColours.Length];

        /// <summary>A land whose town and army the player sees.</summary>
        internal static bool IsSeen(GovernorateView land) => land is { Units: not null };

        internal static bool IsCapital(MatchStateView state, string land) =>
            state.Governorates != null && state.Governorates.TryGetValue(land, out var now) && now.Owner != null && state.Players?.FirstOrDefault(p => p.Id == now.Owner)?.Capital == land;

        // Small, medium, large: ArmySize in docs/data-format.md.
        private static int Army(int units) => units == 0 ? 0 : units <= 3 ? 1 : units <= 6 ? 2 : 3;

        /// <summary>A place on the panel (from the top left) as a share of the whole screen from the bottom left, as the map counts.</summary>
        public static Vector2 ToMap(VisualElement on, Vector2 place)
        {
            var all = on.panel.visualTree.worldBound;
            return new Vector2((place.x - all.xMin) / all.width, 1 - (place.y - all.yMin) / all.height);
        }

        public static Rect ToMap(VisualElement on, Rect place)
        {
            Vector2 low = ToMap(on, new Vector2(place.xMin, place.yMax)), high = ToMap(on, new Vector2(place.xMax, place.yMin));
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        public static Vector2 FromMap(VisualElement on, Vector2 share)
        {
            var all = on.panel.visualTree.worldBound;
            return new Vector2(all.xMin + share.x * all.width, all.yMin + (1 - share.y) * all.height);
        }
    }
}
