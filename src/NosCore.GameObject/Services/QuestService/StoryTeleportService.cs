//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapSpotService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Infrastructure;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;

namespace NosCore.GameObject.Services.QuestService
{
    public sealed class StoryTeleportService(IMapSpotCatalog mapSpots, IMinilandRegistry minilandRegistry,
        ISessionRegistry sessionRegistry, IMapChangeService mapChangeService) : IStoryTeleportService, ISingletonService
    {
        public async Task ReportAsync(PlayerComponentBundle player, ScriptDto run)
        {
            if (run.TeleportMapId == null || player.TeleportedScriptRunId == run.Id)
            {
                return;
            }

            if (!CanTeleport(player))
            {
                player.DelayedScriptTeleport = run;
                return;
            }

            if (LeadsToMiniland(run))
            {
                await TeleportAsync(player, run);
                return;
            }

            await AskAsync(player, run);
        }

        public Task OfferDelayedAsync(PlayerComponentBundle player) =>
            player.DelayedScriptTeleport is { } run && CanTeleport(player) ? AskAsync(player, run) : Task.CompletedTask;

        public async Task AcceptAsync(PlayerComponentBundle player, int mapId, long x, long y)
        {
            if (player.OfferedScriptTeleport is not { } run || run.TeleportMapId != mapId || run.TeleportX != x || run.TeleportY != y)
            {
                return;
            }

            player.OfferedScriptTeleport = null;
            if (!CanTeleport(player))
            {
                player.DelayedScriptTeleport = run;
                await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.CanNotBeUsedHere));
                return;
            }

            await TeleportAsync(player, run);
        }

        // An instance and Glacernon have their own ways out.
        private bool CanTeleport(PlayerComponentBundle player) =>
            player.IsAlive && player.MapInstance is { IsAct4: false } map
            && (map.Kind.IsOpenWorld || minilandRegistry.GetByMapInstanceId(map.MapInstanceId) != null);

        private bool LeadsToMiniland(ScriptDto run) => mapSpots.Find(MapSpotType.MinilandArrival)?.MapId == run.TeleportMapId;

        private static Task AskAsync(PlayerComponentBundle player, ScriptDto run)
        {
            if (run is not { TeleportMapId: { } mapId, TeleportX: { } x, TeleportY: { } y })
            {
                return Task.CompletedTask;
            }

            player.DelayedScriptTeleport = null;
            player.OfferedScriptTeleport = run;
            return player.SendPacketAsync(new DlgiPacket
            {
                YesPacket = new ClientGuriPacket { Type = GuriPacketType.ScriptTeleport, Argument = mapId, VisualId = x, Data = y },
                NoPacket = new ClientGuriPacket { Type = GuriPacketType.ScriptTeleportDeclined, IsWrittenWithoutHash = true },
                Question = Game18NConstString.TeleportNow
            });
        }

        private async Task TeleportAsync(PlayerComponentBundle player, ScriptDto run)
        {
            if (player.TeleportedScriptRunId == run.Id || sessionRegistry.GetSessionByCharacterId(player.CharacterId) is not { } session)
            {
                return;
            }

            if (!LeadsToMiniland(run))
            {
                player.TeleportedScriptRunId = run.Id;
                await mapChangeService.ChangeMapAsync(session, run.TeleportMapId, run.TeleportX, run.TeleportY);
            }
            else if (minilandRegistry.GetByCharacterId(player.CharacterId) is { } miniland)
            {
                player.TeleportedScriptRunId = run.Id;
                await mapChangeService.ChangeMapInstanceAsync(session, miniland.MapInstanceId, run.TeleportX, run.TeleportY);
            }
        }
    }
}
