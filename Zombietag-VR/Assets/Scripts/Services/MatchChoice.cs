// What the menus chose for the next match, and how the last one ended; both survive the change of scene.
using System.Collections.Generic;
using ZombieTag.Core;
using ZombieTag.Logic;

namespace ZombieTag.Services
{
    public static class MatchChoice
    {
        public static string MapId = "hospital";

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
        /** The win or lose sound was played. */
        public bool Heard;
    }
}
