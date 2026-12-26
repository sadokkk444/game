// The waiting room on phones and tablets of every width, in both languages, with heroes taken by others and without (#106): each hero card
// holds its words, and what comes under the cards doesn't lie over them.
using System.Collections;
using System.Linq;
using Game.Client;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.Screens.Tests
{
    public sealed class RoomOnPhonesTests
    {
        [UnityTest, PrebuildSetup(typeof(RecordingSetup)), PostBuildCleanup(typeof(RecordingSetup))]
        public IEnumerator TheHeroCardsHaveTheirPlace()
        {
            var lang = Texts.Lang;
            var client = Kit.FreshClient();
            yield return Kit.LoadBoot();
            var sizes = new[] { 960, 1280, 1480, 1600, 1740 }.Select(width => new RenderTexture(width, 720, 24)).ToList();
            try
            {
                for (var i = 0; i < 20 && client.Room == null; i++) client.NextRecordedMessage();
                foreach (var others in new[] { new string[0], new[] { "brakka" }, new[] { "korrik", "tivor" }, new[] { "veyra", "draxen", "mirell" } })
                {
                    var players = string.Concat(others.Select((hero, i) => $",{{\"id\":\"p{i + 2}\",\"name\":\"Friend {i + 2}\",\"bot\":false,\"connected\":true,\"hero\":\"{hero}\"}}"));
                    Kit.Session(client).HandleText($"{{\"now\":{client.ServerNow},\"type\":\"room\",\"room\":{{\"code\":\"4YMM\",\"mode\":\"solo\",\"seats\":4,\"host\":\"p1\",\"matchmaking\":false,\"botLevel\":\"normal\",\"started\":false,\"players\":[{{\"id\":\"p1\",\"name\":\"Player\",\"bot\":false,\"connected\":true}}{players}]}}}}");
                    foreach (var language in new[] { Lang.Ar, Lang.En })
                    foreach (var size in sizes)
                    {
                        Texts.Set(language);
                        ScreensController.Instance.RenderTo(size);
                        for (var f = 0; f < 3; f++) yield return null;
                        var where = $"{size.width} x {size.height}, {language}, taken: {string.Join(" ", others)}";
                        var box = Kit.Screen("heroes");
                        var cards = box.Query<Button>(className: "hero-card").ToList();
                        Assert.AreEqual(6, cards.Count, where);
                        Assert.AreEqual(others.Length, cards.Count(card => !card.enabledSelf), where);
                        foreach (var card in cards)
                        {
                            Assert.AreEqual(cards[0].layout.width, card.layout.width, 1.5f, $"{where}: not as wide as the others");
                            Assert.That(card.Children().Last().worldBound.yMax, Is.LessThanOrEqualTo(card.worldBound.yMax), $"{where}: the words leave the card");
                            Assert.That(card.worldBound.yMax, Is.LessThanOrEqualTo(box.worldBound.yMax + 0.5f), $"{where}: a card leaves the box");
                        }
                        var next = box.parent.Children().SkipWhile(part => part != box).Skip(1).First(Kit.IsSeen);
                        Assert.That(next.worldBound.yMin, Is.GreaterThan(cards.Max(card => card.worldBound.yMax)), $"{where}: \"{(next as Label)?.text}\" lies over the cards");
                    }
                }
            }
            finally
            {
                Texts.Set(lang);
                if (ScreensController.Instance != null) ScreensController.Instance.RenderTo(null);
                foreach (var size in sizes) size.Release();
                Kit.FreshClient();
            }
        }
    }
}
