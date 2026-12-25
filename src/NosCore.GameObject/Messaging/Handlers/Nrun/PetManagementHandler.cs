//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    [UsedImplicitly]
    public sealed class PetManagementHandler(IMinilandService minilandService, IClock clock,
            IPartnerSpecialistService partnerSpecialistService, IPetSkillBarService petSkillBarService,
            IMateBlessingService mateBlessingService, IPartnerSkillCatalog partnerSkillCatalog,
            IGameEventDispatcher gameEvents, IRandomProvider random) : INrunEventHandler
    {
        private const int BarDuration = 3000;

        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.PetManagement;

        public NrunOrigin Origin => NrunOrigin.Anywhere;

        public async Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            var character = session.Character;
            if (packet.VisualId is not { } transportId || !character.Mates.TryGetValue(transportId, out var mate))
            {
                return;
            }

            var inOwnMiniland = minilandService.GetMinilandFromMapInstanceId(character.MapInstance.MapInstanceId)
                ?.OwnerId == character.CharacterId;

            switch ((PetManagementAction?)packet.Type)
            {
                case PetManagementAction.JoinTeam when inOwnMiniland:
                    if (!await CanBringAsync(character, mate))
                    {
                        return;
                    }

                    var current = character.Mates.Values.FirstOrDefault(s =>
                        s.IsTeamMember && s.MateType == mate.MateType && s != mate);
                    if (current != null)
                    {
                        await StayAsync(character, current, inOwnMiniland);
                    }

                    await JoinAsync(character, mate);
                    break;

                case PetManagementAction.StayInMiniland when inOwnMiniland:
                case PetManagementAction.SendBack when inOwnMiniland:
                    await StayAsync(character, mate, true);
                    break;

                case PetManagementAction.SendBack:
                    await character.SendPacketAsync(new QnaiPacket
                    {
                        YesPacket = Follow(PetManagementAction.ConfirmSendBack, mate),
                        Question = Game18NConstString.AskMateReturn
                    });
                    return;

                case PetManagementAction.ConfirmSendBack:
                    await character.StartDelayAsync(new DelayPacket
                    {
                        Type = DelayPacketType.BackToMiniland,
                        Delay = BarDuration,
                        Packet = Follow(PetManagementAction.SentBack, mate)
                    }, (PetManagementAction.SentBack, mate.MateTransportId), clock.GetCurrentInstant());
                    return;

                case PetManagementAction.SentBack:
                    if (inOwnMiniland || !mate.IsTeamMember
                        || !character.TryCompleteDelay(DelayPacketType.BackToMiniland, (PetManagementAction.SentBack, mate.MateTransportId), clock.GetCurrentInstant()))
                    {
                        return;
                    }

                    await StayAsync(character, mate, false);
                    await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.SentBackToMiniland,
                        8, mate.VNum));
                    await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SentBackToMiniland, 8, mate.VNum));
                    break;

                case PetManagementAction.Summon when mate.IsSummonable:
                    if (character.Mates.Values.Any(s => s.IsTeamMember && s.MateType == mate.MateType))
                    {
                        await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, mate.MateType == MateType.Pet ? Game18NConstString.PetAlreadyAccompanying : Game18NConstString.PartnerAlreadyAccompanying));
                        return;
                    }

                    if (!await CanBringAsync(character, mate))
                    {
                        return;
                    }

                    var summoned = mate.MateType == MateType.Pet ? PetManagementAction.PetSummoned : PetManagementAction.PartnerSummoned;
                    await character.StartDelayAsync(new DelayPacket
                    {
                        Type = DelayPacketType.Invocation,
                        Delay = BarDuration,
                        Packet = Follow(summoned, mate)
                    }, (summoned, mate.MateTransportId), clock.GetCurrentInstant());
                    return;

                case (PetManagementAction.PartnerSummoned or PetManagementAction.PetSummoned) and var action:
                    if (mate.IsTeamMember
                        || !mate.IsSummonable
                        || character.Mates.Values.Any(s => s.IsTeamMember && s.MateType == mate.MateType)
                        || !character.TryCompleteDelay(DelayPacketType.Invocation, (action, mate.MateTransportId), clock.GetCurrentInstant())
                        || !await CanBringAsync(character, mate))
                    {
                        return;
                    }

                    await JoinAsync(character, mate);
                    await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MateSummoned));
                    await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.MateSummoned));
                    break;

                default:
                    return;
            }

            await character.SendPacketsAsync(character.GenerateMateSheets(partnerSkillCatalog));
            await character.SendPartyPanelAsync();
            await petSkillBarService.RefreshAsync(character);
            await mateBlessingService.BlessAsync(character);
        }

        private static async Task<bool> CanBringAsync(PlayerComponentBundle character, Services.MateService.Mate mate)
        {
            if (!character.CanBringMates())
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.DignityTooLawForNosmate));
                return false;
            }

            if (character.Level < mate.Level)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantSetNosmateWithHigherLevel));
                return false;
            }

            return true;
        }

        private async Task JoinAsync(PlayerComponentBundle character, Services.MateService.Mate mate)
        {
            if (!mate.TryJoin())
            {
                return;
            }

            var mapInstance = character.MapInstance;
            if (character.KeepsTeamAway())
            {
                // Like the rest of a rider's or hidden player's team, it comes out once the owner is back on foot and in sight.
                await mate.DespawnAsync(mapInstance);
                return;
            }

            if (mate.Entity == null)
            {
                var (x, y) = MatePlacement.Beside(character, mapInstance.Map, mate);
                await mate.SpawnAsync(character, mapInstance, x, y, partnerSkillCatalog);
            }

            await mate.RefreshMovementAsync(gameEvents);
        }

        // A mate that stays behind keeps the square it stood on as its Miniland spot; one leaving
        // from elsewhere disappears and is placed when the owner next enters the Miniland.
        private async Task StayAsync(PlayerComponentBundle character, Services.MateService.Mate mate, bool inOwnMiniland)
        {
            await partnerSpecialistService.UntransformAsync(character, mate);
            mate.TryGoHome();
            await mateBlessingService.EndAsync(character, mate);
            if (inOwnMiniland)
            {
                if (mate.Entity is { } entity)
                {
                    mate.MapX = entity.PositionX;
                    mate.MapY = entity.PositionY;
                    return;
                }

                // A rider's team and a knocked out mate are off the map until they go home.
                var (x, y) = MatePlacement.MinilandSpot(mate, character.MapInstance.Map, random);
                await mate.SpawnAsync(character, character.MapInstance, x, y, partnerSkillCatalog);
                return;
            }

            await mate.DespawnAsync(character.MapInstance);
        }

        private static NrunPacket Follow(PetManagementAction action, Services.MateService.Mate mate) => new()
        {
            Runner = NrunRunnerType.PetManagement,
            Type = (short)action,
            VisualType = VisualType.Monster,
            VisualId = mate.MateTransportId
        };

        private enum PetManagementAction : short
        {
            JoinTeam = 2,
            StayInMiniland = 3,
            SendBack = 4,
            ConfirmSendBack = 5,
            SentBack = 6,
            Summon = 7,
            PartnerSummoned = 8,
            PetSummoned = 9
        }
    }
}
