//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Battle;
using NosCore.GameObject.Messaging.Events;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.RainbowBattleService
{
    // How a battle under way scores and how long its bars and its ice last.
    public static class RainbowBattleRules
    {
        // No packet trace gives the capture, rescue and freeze lengths, the scoring interval or the
        // points per crystal size, nor whether the bars use InUse and UnFreeze, so all of them are
        // unconfirmed.
        public static readonly TimeSpan CaptureTime = TimeSpan.FromSeconds(5);
        public static readonly TimeSpan RescueTime = TimeSpan.FromSeconds(3);
        public static readonly TimeSpan FrozenTime = TimeSpan.FromSeconds(20);

        // How long the client plays a fall.
        public static readonly TimeSpan FallTime = TimeSpan.FromSeconds(2);
        public static readonly TimeSpan ScoringInterval = TimeSpan.FromSeconds(10);

        public static int PointsOf(RainbowCrystalSize size) => size switch
        {
            RainbowCrystalSize.Large => 3,
            RainbowCrystalSize.Medium => 2,
            _ => 1,
        };

        public static RainbowCrystalSize? SizeOf(MonsterRole role) => role switch
        {
            MonsterRole.LargeRainbowCrystal => RainbowCrystalSize.Large,
            MonsterRole.MediumRainbowCrystal => RainbowCrystalSize.Medium,
            MonsterRole.SmallRainbowCrystal => RainbowCrystalSize.Small,
            _ => null,
        };

        // Everyone still on a team at the end finished the battle; a draw has no winner.
        public static List<RainbowBattleFinisher> Finishers(
            IEnumerable<(long? FamilyId, long CharacterId, RainbowBattleTeamType Team)> players, RainbowBattleTeamType? winner) =>
            players
                .Select(s => s.FamilyId is { } familyId ? new RainbowBattleFinisher(familyId, s.CharacterId, s.Team == winner) : null)
                .OfType<RainbowBattleFinisher>()
                .ToList();
    }
}
