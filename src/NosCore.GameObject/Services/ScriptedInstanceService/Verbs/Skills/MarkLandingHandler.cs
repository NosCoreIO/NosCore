//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using JetBrains.Annotations;
using NosCore.GameObject.Services.BattleService.MonsterBehaviours;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Map;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Skills;

[UsedImplicitly]
public sealed class MarkLandingHandler(IMonsterTargetResolver targets) : IScriptVerbHandler<MarkLandingVerb>
{
    // What eff_g carries between the effect and the cell for a mark that belongs to nobody.
    private const string NoOwner = "0";

    public void Handle(ScriptedInstanceRun run, MarkLandingVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, async () =>
        {
            foreach (var monster in room.EnumerateMonsters().Where(m => m.VNum == verb.VNum && m.IsAlive).ToList())
            {
                if (monster.Leap is not { } leap)
                {
                    continue;
                }

                var aimedAt = targets.Resolve(monster, leap.TargetVisualType, leap.TargetVisualId);
                if (aimedAt is not { IsAlive: true })
                {
                    var standing = run.PlayersOf(room).Where(p => p.IsAlive).ToList();
                    aimedAt = standing.Count == 0 ? null : standing[run.Random.Next(0, standing.Count)];
                }

                var (x, y) = aimedAt == null ? (monster.PositionX, monster.PositionY) : (aimedAt.PositionX, aimedAt.PositionY);
                monster.Leap = leap with { Landing = (x, y) };
                await room.SendPacketAsync(new GroundEffectPacket
                {
                    Effect = (ushort)verb.Effect, XYCoordinates = NoOwner, MapX = (ushort)x, MapY = (ushort)y
                });
            }
        });
    }
}
