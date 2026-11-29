// What the menus chose for the next match, and how the last one ended; both survive the change of scene.
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using ZombieTag.Core;
using ZombieTag.Logic;

namespace ZombieTag.Services
{
    public static class MatchChoice
    {
        public static string MapId = "hospital";
        /** "classic" or "tournament". */
        public static string Mode = "classic";
        public static string TournamentId;
        public static string Difficulty = "normal";
        /** What the classic lobby chose; null for the usual number of bots, length and rules. */
        public static int? BotCount;
        public static double? DurationSec;
        public static MatchRules Rules;
        /** The players of the next knockout round; null for a match that starts afresh. */
        public static List<RosterEntry> Roster;
        /** The online room whose match is about to be played; null for a match against bots. */
        public static JObject Room;

        /** The match that just ended, for the results screen; null when there is none to show. */
        public static FinishedMatch Finished;
    }

    public sealed class FinishedPlayer
    {
        public string Name, SkinId;
        public Role Role;
        public bool IsBot, IsLocal;
        public int Infections, Tasks;
    }

    public sealed class FinishedMatch
    {
        public MatchResult Result;
        public AppliedMatch Applied;
        public List<FinishedPlayer> Players;
        /** Everyone as the match started, with their roles of then: the next knockout round is made of them. */
        public List<RosterEntry> Roster;
        public string LocalId;
        /** The online room the match was played in, or null. */
        public string RoomCode;
        /** The win or lose sound was played. */
        public bool Heard;
    }
}
