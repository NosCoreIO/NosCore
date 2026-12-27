//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.LoyaltyService;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // A time-space talk's offer to take its companion along: the NPC leaves the room and the player
    // gets it as a partner, who joins at once unless another partner is out.
    [UsedImplicitly]
    public sealed class TimeSpaceCompanionHandler(IScriptedInstanceService scriptedInstanceService,
        IMateService mateService, INpcMonsterCatalog npcMonsters,
        IPartnerSkillCatalog partnerSkillCatalog, ILoyaltyService loyaltyService, IGameEventDispatcher gameEvents,
        IPartnerStarterGearService starterGear, ITeamPresenceService teamPresence) : INrunEventHandler
    {
        private const byte JoinedAction = 3;
        private const int JoinedEffect = 198;
        private const byte NpcNameArgument = 8;

        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.GetXCompanion;

        public NrunOrigin Origin => NrunOrigin.Anywhere;

        public Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            var player = session.Character;
            if (packet.Type is not { } vNum
                || target is not PlayerComponentBundle { CharacterId: var answering } || answering != player.CharacterId
                || scriptedInstanceService.GetRun(player.MapInstance.MapInstanceId) is not { } run)
            {
                return Task.CompletedTask;
            }

            return run.CompanionAnsweredAsync(player, vNum, companion => JoinAsync(player, companion));
        }

        private async Task<bool> JoinAsync(PlayerComponentBundle player, NpcComponentBundle companion)
        {
            if (player.Mates.Values.Any(s => s.MateType == MateType.Partner && s.VNum == companion.VNum))
            {
                await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.AlreadyInYourParty));
                return false;
            }

            if (!player.HasFreePartnerSlot())
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MaximumPartnerSlots));
                return false;
            }

            if (npcMonsters.GetNpcMonster(companion.VNum) is not { } monster)
            {
                return false;
            }

            var joins = !player.Mates.Values.Any(m => m.MateType == MateType.Partner && m.IsTeamMember);
            var partner = mateService.Adopt(new MateDto
            {
                CharacterId = player.CharacterId,
                VNum = companion.VNum,
                MateType = MateType.Partner,
                Level = monster.Level,
                Loyalty = loyaltyService.MaxLoyalty,
                Hp = monster.MaxHp,
                Mp = monster.MaxMp,
                IsTeamMember = joins
            }, monster, player.Mates.Values, player.Inventory, player.Family?.MateHpPercent ?? 0);
            player.Mates[partner.MateTransportId] = partner;
            starterGear.Dress(player, partner);

            await player.SendPacketAsync(new CtlPacket
            {
                Type = VisualType.Npc, PetId = partner.MateTransportId, Action = JoinedAction, Unknown = 0
            });
            await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.SomeoneJoinGroup,
                NpcNameArgument, companion.VNum));
            if (joins && !player.KeepsTeamAway())
            {
                await partner.SpawnAsync(player, player.MapInstance, player.PositionX, player.PositionY, partnerSkillCatalog);
                await partner.RefreshMovementAsync(gameEvents);
            }

            await player.MapInstance.SendPacketAsync(player.GenerateEff(JoinedEffect));
            await player.MapInstance.SendPacketAsync(new EffectPacket
            {
                EffectType = VisualType.Npc, VisualEntityId = partner.MateTransportId, Id = JoinedEffect
            });
            if (joins)
            {
                await teamPresence.ShowTeamAsync(player);
            }

            await player.SendPacketsAsync(player.GenerateMateRoster(partnerSkillCatalog));
            return true;
        }
    }
}
