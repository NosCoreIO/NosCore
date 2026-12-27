//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.FamilyUpgradeService;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using NosCore.GameObject.Ecs.Extensions;
using System.Linq;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Shared.Enumerations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ServicePriceService;

namespace NosCore.GameObject.Services.FamilyService
{
    public class FamilyFoundationService(IFamilyService familyService, IPubSubHub pubSubHub, ISessionRegistry sessionRegistry,
        IFamilyUpgradeService familyUpgradeService, IServicePriceCatalog prices, IBagTransferService bag) : IFamilyFoundationService
    {
        private const int FoundingMembers = 3;
        private const byte NameMinLength = 3;
        private const byte NameMaxLength = 14;

        public async Task OfferCreationAsync(ClientSession session)
        {
            if (await GetFoundersAsync(session) == null)
            {
                return;
            }

            await session.SendPacketAsync(new InboxPacket(new CreateFamilyPacket { FamilyName = string.Empty })
            {
                MaxLength = NameMaxLength,
                Type = 1,
                Message = Game18NConstString.EnterFamilyName
            });
        }

        public async Task CreateAsync(ClientSession session, string? name)
        {
            var founders = await GetFoundersAsync(session);
            if (founders == null || name == null || prices.Find(ServicePriceType.FamilyCreation) is not { } price)
            {
                return;
            }

            if (session.Character.Gold < price.Gold)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NeedMoneyForFamily));
                return;
            }

            if (name.Length is < NameMinLength or > NameMaxLength)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FamilyNameTooShortOrTooLong));
                return;
            }

            if (!NameRules.HasOnlyAllowedCharacters(name))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.InvalidCharacterInName));
                return;
            }

            if (await familyService.IsNameTakenAsync(name))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FamilyAlreadyExist));
                return;
            }

            long? familyId = null;
            await bag.PayThenAsync(session, new Payment(price.Gold), async () =>
            {
                familyId = await familyService.CreateAsync(name, familyUpgradeService.GetMemberLimit(0), session.Character.CharacterId,
                    founders.Where(s => s.CharacterId != session.Character.CharacterId).Select(s => s.CharacterId));
                return familyId != null;
            });
            if (familyId == null)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FamilyCreationFailed));
                return;
            }

            var created = I18NPackets.Msgi2(MessageType.Default, Game18NConstString.FamilyCreated, 1, name);
            await Task.WhenAll(sessionRegistry.GetSessions(s => s.HasSelectedCharacter).Select(s => s.SendPacketAsync(created)));

            var changed = new FamilyChangedData { FamilyId = familyId.Value };
            changed.CharacterIds.AddRange(founders.Select(s => s.CharacterId));
            await pubSubHub.AnnounceAsync(changed);
        }

        public async Task OfferDisbandAsync(ClientSession session)
        {
            if (await GetDisbandableFamilyAsync(session) == null)
            {
                return;
            }

            await session.SendPacketAsync(new QnaiPacket
            {
                YesPacket = new FamilyDismissPacket(),
                Question = Game18NConstString.AreYouSureToDisbandFamily
            });
        }

        public async Task DisbandAsync(ClientSession session)
        {
            var family = await GetDisbandableFamilyAsync(session);
            if (family == null)
            {
                return;
            }

            if (!await familyService.DisbandAsync(family, session.Character.CharacterId))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FailedToDisbandFamily));
                return;
            }

            await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FamilyDisbanded));
            var changed = new FamilyChangedData { FamilyId = family.FamilyId };
            changed.CharacterIds.AddRange(family.Members.Select(s => s.CharacterId));
            await pubSubHub.AnnounceAsync(changed);
        }

        private async Task<Family?> GetDisbandableFamilyAsync(ClientSession session)
        {
            var family = session.Character.Family;
            if (family?.AuthorityOf(session.Character.CharacterId) == FamilyAuthority.Head)
            {
                return family;
            }

            await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.OnlyHeadCanDisbandFamily));
            return null;
        }

        private async Task<List<PlayerComponentBundle>?> GetFoundersAsync(ClientSession session)
        {
            var group = session.Character.Group;
            var founders = new List<PlayerComponentBundle>();
            if (group is { Type: GroupType.Group })
            {
                foreach (var member in group.Keys.Where(s => s.Item1 == VisualType.Player))
                {
                    if (sessionRegistry.TryGetCharacter(s => s.VisualId == member.Item2, out var founder))
                    {
                        founders.Add(founder);
                    }
                }
            }

            if (founders.Count != FoundingMembers)
            {
                await session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.NeedThreeMember, 4, FoundingMembers));
                return null;
            }

            if (founders.Any(s => s.Family != null))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.OneMemberAlreadyHaveAFamily));
                return null;
            }

            if (founders.Any(s => s.Class == CharacterClassType.Adventurer))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.OneOrMoreMemberHaveToChangeClass));
                return null;
            }

            PlayerComponentBundle? waiting = null;
            await founders.ForEachPlayerAsync(async founder =>
            {
                if (waiting == null && await familyService.IsWaitingAsync(founder.CharacterId))
                {
                    waiting = founder;
                }
            });
            if (waiting is { } barred)
            {
                await session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.CannotFoundFamily, 1, barred.Name));
                return null;
            }

            return founders;
        }
    }
}
