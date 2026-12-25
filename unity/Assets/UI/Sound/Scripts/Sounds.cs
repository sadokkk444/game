// The names of the game's sounds and music. Each one is a file of Assets/Art/Sound: AnswerRight is answer-right.ogg, and Track.GreatWar is
// music-great-war.ogg. When each one plays: art/sound/README.md. After a change here or there: Game > Sound > Collect Sounds.
using System.Runtime.CompilerServices;
using System.Text;

[assembly: InternalsVisibleTo("Game.Sound.Editor")]
[assembly: InternalsVisibleTo("Game.Sound.Tests")]
[assembly: InternalsVisibleTo("Game.Sound.PlayTests")]

namespace Game.Sound
{
    public enum Sfx
    {
        // Buttons
        UiTap, UiConfirm, UiBack, UiError, UiNotice,
        // Room
        RoomJoin, HeroPick, Chat, MatchStart,
        // Questions
        QuestionShow, AnswerLock, TimerTick, TimeUp, AnswerRight, AnswerWrong,
        // Lands and capital
        YourTurn, LandTap, LandTaken, CapitalReveal,
        // Planning
        PlanningStart, OrderArmy, OrderRecruit, OrderBuild, OrderSpell,
        // The round's battles
        OrdersReveal, March, Battle, BattleWon, BattleLost, LandCaptured, CapitalFell, RegionDone, HeroWounded, Traitor, PactSigned, Rebel, Coins, GreatWar,
        // The six spells: GameSound.PlaySpell
        SpellVeyra, SpellKorrik, SpellDraxen, SpellBrakka, SpellTivor, SpellMirell,
    }

    public enum Track { Home, Question, Planning, Battle, GreatWar, Victory, Defeat }

    internal static class SoundFiles
    {
        public static string Of(Sfx sound) => Dashes(sound.ToString());
        public static string Of(Track track) => "music-" + Dashes(track.ToString());

        // AnswerRight -> answer-right
        private static string Dashes(string name)
        {
            var file = new StringBuilder();
            foreach (var c in name)
            {
                if (char.IsUpper(c) && file.Length > 0) file.Append('-');
                file.Append(char.ToLowerInvariant(c));
            }
            return file.ToString();
        }
    }
}
