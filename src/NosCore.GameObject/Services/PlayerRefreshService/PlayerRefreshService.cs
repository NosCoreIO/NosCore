//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.GroupService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Packets.ServerPackets.Player;

namespace NosCore.GameObject.Services.PlayerRefreshService;

public sealed class PlayerRefreshService : IPlayerRefreshService
{
    private const PlayerChange AnyLevel =
        PlayerChange.Level | PlayerChange.JobLevel | PlayerChange.ChampionLevel | PlayerChange.SpecialistLevel;

    // In the order they are sent. The party and the family come last, so that the player's own windows never wait for them.
    private readonly (PlayerChange Shown, Func<PlayerComponentBundle, Task> Send)[] _windows;

    public PlayerRefreshService(ILevelService levels, IBattleStatsProvider battleStats, IPubSubHub pubSubHub)
    {
        _windows =
        [
            (AnyLevel | PlayerChange.Class, player => player.SendPacketAsync(player.GenerateStat())),
            (AnyLevel, player => player.SendPacketAsync(player.GenerateStatInfo())),
            (PlayerChange.Class | PlayerChange.WornGear, player => player.MapInstance.SendPacketAsync(player.GenerateEq())),
            (PlayerChange.WornGear, player => player.SendPacketAsync(player.GenerateEquipment())),
            (PlayerChange.Gender | PlayerChange.Hair, player => player.SendPacketAsync(player.GenerateEq())),
            (PlayerChange.Gender, player => player.SendPacketAsync(new PSexPacket { Gender = player.Gender })),
            (AnyLevel | PlayerChange.Class | PlayerChange.WornGear, player => player.SendPacketAsync(player.GenerateSc(battleStats))),
            (AnyLevel | PlayerChange.Class | PlayerChange.Experience, player => player.SendPacketAsync(levels.GenerateLev(player))),
            (PlayerChange.Class | PlayerChange.Gender | PlayerChange.Hair, ShowToOthersAsync),
            (PlayerChange.Level | PlayerChange.ChampionLevel, player => player.RefreshGroupPanelsAsync()),
            (PlayerChange.Level | PlayerChange.ChampionLevel, player => AnnounceLevelsToFamilyAsync(pubSubHub, player)),
        ];
    }

    public async Task ShowAsync(PlayerComponentBundle player, PlayerChange change)
    {
        foreach (var (shown, send) in _windows)
        {
            if ((shown & change) != 0)
            {
                await send(player);
            }
        }
    }

    private static Task ShowToOthersAsync(PlayerComponentBundle player) => player.Channel is { } channel
        ? player.MapInstance.SendPacketAsync(player.GenerateIn(), new EveryoneBut(channel.Id))
        : player.MapInstance.SendPacketAsync(player.GenerateIn());

    private static Task AnnounceLevelsToFamilyAsync(IPubSubHub pubSubHub, PlayerComponentBundle player) => player.Family is not { } family
        ? Task.CompletedTask
        : pubSubHub.AnnounceAsync(new FamilyMemberLevelData
        {
            FamilyId = family.FamilyId,
            CharacterId = player.CharacterId,
            Level = player.Level,
            HeroLevel = player.HeroLevel
        });
}
