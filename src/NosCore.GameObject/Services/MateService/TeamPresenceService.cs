//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Mates;

namespace NosCore.GameObject.Services.MateService
{
    public sealed class TeamPresenceService(IPetSkillBarService petSkillBarService, IPartnerSkillCatalog partnerSkillCatalog,
            IMateBlessingService mateBlessingService,
            IGameEventDispatcher gameEvents, IClock clock)
        : ITeamPresenceService, ISingletonService
    {
        private const byte TeamWaits = 1;

        public async Task SendAwayAsync(PlayerComponentBundle owner)
        {
            var team = owner.Mates.Values.Where(m => m.IsTeamMember).ToList();
            if (team.Count == 0)
            {
                return;
            }

            foreach (var mate in team)
            {
                await mate.WaitAwayAsync(owner.MapInstance);
            }

            if (team.Any(m => m.SpecialistMorph != null))
            {
                await owner.SendPacketAsync(new DpskiPacket { State = TeamWaits });
            }

            await petSkillBarService.RefreshAsync(owner);
        }

        public async Task BringBackAsync(PlayerComponentBundle owner)
        {
            if (owner.KeepsTeamAway())
            {
                return;
            }

            var team = owner.Mates.Values.Where(m => m.State == MateState.WithOwner && m.Entity == null).ToList();
            foreach (var (mate, x, y) in MatePlacement.Arrange(owner.PositionX, owner.PositionY, owner.MapInstance.Map, team))
            {
                await mate.SpawnAsync(owner, owner.MapInstance, x, y, partnerSkillCatalog);
            }

            // Without a fresh party list the client keeps the returned mates marked as away.
            await owner.SendPartyPanelAsync();
            foreach (var mate in team)
            {
                await mate.RefreshMovementAsync(gameEvents);
            }

            await petSkillBarService.RefreshAsync(owner);
        }

        public async Task ShowTeamAsync(PlayerComponentBundle owner)
        {
            await owner.SendPartyPanelAsync();
            await petSkillBarService.RefreshAsync(owner);
            await mateBlessingService.BlessAsync(owner);
        }

        public async Task SetHidingAsync(PlayerComponentBundle player, CamouflageType hiding)
        {
            var wasInvisible = player.Invisible;
            var alreadyOut = player.Mates.Values.Where(m => m.Entity != null).ToList();
            player.Camouflage = hiding;
            player.Invisible = hiding == CamouflageType.Hidden;
            if (player.Invisible)
            {
                await SendAwayAsync(player);
            }
            else if (wasInvisible)
            {
                await BringBackAsync(player);
            }

            await player.MapInstance.SendPacketAsync(player.GenerateInvisible());
            if (player.Invisible || !wasInvisible)
            {
                return;
            }

            // Someone who arrived while the player was hidden was not sent these.
            await player.MapInstance.SendPacketsAsync(player.Look.OnceVisible(clock.GetCurrentInstant()));
            foreach (var mate in alreadyOut)
            {
                await mate.AnnounceAsync(player, player.MapInstance, partnerSkillCatalog);
            }
        }
    }
}
