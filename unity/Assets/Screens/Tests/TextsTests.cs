// The screens' texts (#136): every text in Arabic and English with the same placeholders, and a text for every
// code the server and the engine can send (read from docs/data-format.md and the engine's sources, so a new
// code without a text fails here).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Client;
using Game.Net;
using NUnit.Framework;
using UnityEngine;

namespace Game.Screens.Tests
{
    public sealed class TextsTests
    {
        private static readonly string Repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        private static IEnumerable<(string table, string key, string[] pair)> AllTexts()
        {
            var tables = new Dictionary<string, Dictionary<string, string[]>>
            {
                ["Table"] = Texts.Table, ["Heroes"] = Texts.Heroes, ["HeroShortNames"] = Texts.HeroShortNames, ["Spells"] = Texts.Spells,
                ["UnitNames"] = Texts.UnitNames, ["Terrains"] = Texts.Terrains, ["Regions"] = Texts.Regions, ["Buildings"] = Texts.Buildings,
                ["Sizes"] = Texts.Sizes, ["Resources"] = Texts.Resources, ["Themes"] = Texts.Themes, ["QuickChats"] = Texts.QuickChats,
                ["BotLevels"] = Texts.BotLevels, ["ServerErrors"] = Texts.ServerErrors, ["OrderErrors"] = Texts.OrderErrors,
            };
            foreach (var table in tables)
                foreach (var entry in table.Value)
                    yield return (table.Key, entry.Key, entry.Value);
        }

        [Test]
        public void EveryTextIsInArabicAndEnglishWithTheSamePlaceholders()
        {
            foreach (var (table, key, pair) in AllTexts())
            {
                Assert.AreEqual(2, pair.Length, $"{table}.{key}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(pair[0]), $"{table}.{key}: no Arabic");
                Assert.IsFalse(string.IsNullOrWhiteSpace(pair[1]), $"{table}.{key}: no English");
                Assert.IsTrue(Regex.IsMatch(pair[0], "[\u0600-\u06FF]") || key == "language" || pair[0] == pair[1], $"{table}.{key}: the Arabic text has no Arabic letter");
                var ar = Regex.Matches(pair[0], @"\{\w+\}").Select(m => m.Value).OrderBy(v => v);
                var en = Regex.Matches(pair[1], @"\{\w+\}").Select(m => m.Value).OrderBy(v => v);
                CollectionAssert.AreEqual(en, ar, $"{table}.{key}: placeholders differ");
            }
        }

        /// <summary>One word for one thing, as on the store page and in how-to-play.md (#106): "land", never "governorate"; a pact is «تحالف».</summary>
        [Test]
        public void TheAppSaysLandAndPact()
        {
            foreach (var (table, key, pair) in AllTexts())
            {
                Assert.IsFalse(Regex.IsMatch(pair[0], "ولاي|معاهد"), $"{table}.{key}: {pair[0]}");
                Assert.IsFalse(Regex.IsMatch(pair[1], "governorate|alliance", RegexOptions.IgnoreCase), $"{table}.{key}: {pair[1]}");
            }
            Assert.AreEqual("ورثة الحبر", Texts.Table["title"][0]);
            Assert.AreEqual("Heirs of Ink", Texts.Table["title"][1]);
        }

        [Test]
        public void EveryServerErrorOfTheDataFormatHasAText()
        {
            var doc = File.ReadAllText(Path.Combine(Repo, "docs", "data-format.md"));
            var codes = Codes(doc, "type ServerError");
            Assert.That(codes.Count, Is.GreaterThan(15));
            CollectionAssert.IsEmpty(codes.Except(Texts.ServerErrors.Keys), "server errors with no text");
        }

        [Test]
        public void EveryOrderErrorOfTheEngineHasAText()
        {
            var sources = string.Join("\n", Directory.GetFiles(Path.Combine(Repo, "prototype", "engine", "src"), "*.ts").Select(File.ReadAllText));
            var codes = new[] { "export type MoveError", "export type EconomyError", "export type FriendError" }.SelectMany(t => Codes(sources, t)).ToList();
            Assert.That(codes.Distinct().Count(), Is.GreaterThan(30));
            CollectionAssert.IsEmpty(codes.Except(Texts.OrderErrors.Keys), "order errors with no text");
        }

        [Test]
        public void EveryLandRegionTerrainAndThemeOfARecordedMatchHasAText()
        {
            var lines = Recording.Read(File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "Game", "Recordings", "vs-bots-draxen.txt")));
            var messages = lines.Where(l => l.In != null).Select(l => Json.ReadServerMessage(l.In)).ToList();
            var welcome = messages.OfType<WelcomeMessage>().Single();
            foreach (var land in welcome.Governorates)
            {
                Assert.IsFalse(string.IsNullOrEmpty(land.Name?.Ar) || string.IsNullOrEmpty(land.Name?.En), land.Id);
                Assert.IsTrue(Texts.Regions.ContainsKey(land.Region), land.Region);
                Assert.IsTrue(Texts.Terrains.ContainsKey(land.Terrain), land.Terrain);
            }
            foreach (var question in messages.OfType<QuestionMessage>()) Assert.IsTrue(Texts.Themes.ContainsKey(question.Question.Theme), question.Question.Theme);
        }

        [Test]
        public void PlaceholdersAreFilledAndNumbersUseWesternDigits()
        {
            var lang = Texts.Lang;
            try
            {
                Texts.Set(Lang.En);
                Assert.AreEqual("Players (3 of 4)", Texts.Get("playersCount", ("n", 3), ("seats", 4)));
                Assert.AreEqual("Right answer: 42.195", Texts.Get("answerWas", ("answer", Texts.Format(42.195))));
                Texts.Set(Lang.Ar);
                Assert.AreEqual("اللاعبون (3 من 4)", Texts.Get("playersCount", ("n", 3), ("seats", 4)));
                Assert.AreEqual("فيرا، الكشّافة", Texts.Hero("veyra"));
                Assert.AreEqual("unknown-code", Texts.Hero("unknown-code"));
                Assert.AreEqual(Texts.ServerError("bad-message"), Texts.ServerError("a-code-nobody-knows"));
            }
            finally { Texts.Set(lang); }
        }

        private static List<string> Codes(string source, string typeStart)
        {
            var start = source.IndexOf(typeStart, System.StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), typeStart);
            var end = source.IndexOf(';', start);
            var body = Regex.Replace(source.Substring(start, end - start), "//[^\n]*", "");
            return Regex.Matches(body, "'([a-z0-9-]+)'").Select(m => m.Groups[1].Value).ToList();
        }
    }
}
