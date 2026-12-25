// The interface over the battle close-up (#106): the two names and strengths, the bar, and Skip, in Arabic and English.
// Like the 2D screens it is a UI Toolkit document, with its own panel over theirs.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using TextElement = UnityEngine.UIElements.TextElement;

namespace Game.Battle
{
    public sealed class BattleHud : MonoBehaviour
    {
        [SerializeField] private PanelSettings panelSettings;
        [SerializeField] private VisualTreeAsset layout;
        [SerializeField] private Font latinFont, arabicFont;

        private PanelSettings panel;
        private FontAsset latin, arabic;
        private GameObject holder;
        private VisualElement hud, nearFill, farFill;
        private BattlePlay play;

        public event Action Skipped;
        public VisualElement Root => hud;

        public void Show(BattlePlay battle)
        {
            if (hud == null) Make();
            play = battle;
            holder.SetActive(true);
            if (hud.panel == null) Find();                  // a document makes its elements again each time it is switched on
            var rtl = battle.Arabic;
            hud.languageDirection = rtl ? LanguageDirection.RTL : LanguageDirection.LTR;
            hud.EnableInClassList("rtl", rtl);
            hud.EnableInClassList("ltr", !rtl);
            var font = rtl ? arabic ?? latin : latin ?? arabic;
            if (font != null) hud.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromSDFFont(font));
            hud.Q<Label>("skip-word").text = rtl ? "تخطي" : "Skip";
            hud.Q<Label>("vs-word").text = "ضد";
            Side("near", battle.Near);
            Side("far", battle.Far);
            FitSafeArea();
            Pose(0);
        }

        public void Hide()
        {
            if (holder != null) holder.SetActive(false);
        }

        /// <summary>The bar after some seconds: each half is as long as what is left of that side.</summary>
        public void Pose(float t)
        {
            var most = Mathf.Max(1, play.Near.Strength, play.Far.Strength);
            nearFill.style.width = Length.Percent(50 * Left(play, true, t) / most);
            farFill.style.width = Length.Percent(50 * Left(play, false, t) / most);
            hud.style.opacity = Mathf.Clamp01(t / .4f);
        }

        /// <summary>The strength still standing: it falls while the men fall, and the side that gives way ends with none.</summary>
        public static float Left(in BattlePlay play, bool near, float t)
        {
            var side = near ? play.Near : play.Far;
            var fought = Mathf.Clamp01((t - BattleFight.Meet - .25f) / (BattleFight.Turn - BattleFight.Meet));
            var left = side.Strength * (1 - side.Lost * fought);
            return near == play.NearWins ? left : left * (1 - Mathf.Clamp01((t - BattleFight.Turn) / .8f));
        }

        /// <summary>Draws it into a texture instead of the screen (the pictures).</summary>
        public void RenderTo(RenderTexture texture) => panel.targetTexture = texture;

        private void Side(string name, in BattleSide side)
        {
            hud.Q<Label>(name + "-name").text = side.Name ?? "";
            hud.Q<Label>(name + "-strength").text = side.Strength.ToString(System.Globalization.CultureInfo.InvariantCulture);
            hud.Q(name + "-cloth").style.unityBackgroundImageTintColor = side.Colour;
            hud.Q(name + "-fill").style.unityBackgroundImageTintColor = side.Colour;
        }

        private void Make()
        {
            panel = Instantiate(panelSettings);
            latin = latinFont != null ? FontAsset.CreateFontAsset(latinFont) : null;
            arabic = arabicFont != null ? FontAsset.CreateFontAsset(arabicFont) : null;
            var text = panel.textSettings != null ? Instantiate(panel.textSettings) : ScriptableObject.CreateInstance<PanelTextSettings>();
            text.fallbackFontAssets = new List<FontAsset> { latin, arabic }.Where(f => f != null).ToList();
            panel.textSettings = text;
            holder = new GameObject("Battle document") { hideFlags = HideFlags.DontSave };
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            var document = holder.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = layout;
            holder.SetActive(true);
            Find();
        }

        private void Find()
        {
            var root = holder.GetComponent<UIDocument>().rootVisualElement;
            root.AddToClassList("unity-ui-document__root");
            root.pickingMode = PickingMode.Ignore;
            hud = root.Q("hud");
            (nearFill, farFill) = (hud.Q("near-fill"), hud.Q("far-fill"));
            hud.Query<TextElement>().ForEach(e => e.enableRichText = false);        // a player's name is shown as typed
            hud.Q("skip").AddManipulator(new Clickable(() => Skipped?.Invoke()));
            hud.RegisterCallback<GeometryChangedEvent>(_ => FitSafeArea());
        }

        /// <summary>Skip and the names stay clear of the notch and the rounded corners.</summary>
        private void FitSafeArea()
        {
            var width = hud.resolvedStyle.width;
            if (panel.targetTexture != null || Screen.width <= 0 || float.IsNaN(width) || width <= 0) return;
            var scale = width / Screen.width;
            hud.Q("skip").style.right = 24 + (Screen.width - Screen.safeArea.xMax) * scale;
            var down = (Screen.height - Screen.safeArea.yMax) * scale;
            hud.Q("skip").style.top = 14 + down;
            hud.Q("top").style.top = 10 + down;
        }

        private void OnDestroy()
        {
            if (panel != null) DestroyImmediate(panel);
            if (latin != null) DestroyImmediate(latin);
            if (arabic != null) DestroyImmediate(arabic);
        }
    }
}
