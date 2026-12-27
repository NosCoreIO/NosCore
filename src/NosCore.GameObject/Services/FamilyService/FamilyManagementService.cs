//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.FamilyUpgradeService;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using FamilyMemberRank = NosCore.Data.Enumerations.Family.FamilyMemberRank;
using FamilyLogType = NosCore.Data.Enumerations.Family.FamilyLogType;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Interfaces;
using System.Linq;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Algorithm.FamilyExperienceService;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Group;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.CharacterService;
using NodaTime;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;

using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ServicePriceService;

namespace NosCore.GameObject.Services.FamilyService
{
    public class FamilyManagementService(IFamilyService familyService, IPubSubHub pubSubHub,
        IFamilyExperienceService familyExperienceService, ISessionRegistry sessionRegistry,
        IFamilyLogService familyLogService, IFamilyContributionService familyContributionService,
        IFamilyUpgradeService familyUpgradeService, IServicePriceCatalog prices, IBagTransferService bag, IClock clock) : IFamilyManagementService
    {
        private const int MessageMaxLength = 255;
        private const int FoundingMembers = 3;
        private const byte NameMinLength = 3;
        private const byte NameMaxLength = 14;

        public async Task ChangeAuthorityAsync(ClientSession session, string? characterName, FamilyAuthority authority)
        {
            if (session.Character.Family is not { } family || string.IsNullOrWhiteSpace(characterName))
            {
                return;
            }

            var target = await familyService.FindMemberAsync(family, characterName, session.Account.Language);
            if (target == null || await ChangeAuthorityAsync(session, target.CharacterId, authority) == FamilyAuthorityChange.NotInFamily)
            {
                await session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.CanNotFind, 1, characterName));
            }
        }

        public async Task DismissKeeperAsync(ClientSession session, string? characterName)
        {
            if (await FindMemberAsync(session, characterName) is not { } keeper)
            {
                return;
            }

            if (keeper.Authority != FamilyAuthority.Manager)
            {
                await session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.CanNotFind, 1, characterName ?? string.Empty));
                return;
            }

            await DemoteAsync(session, keeper.CharacterId);
        }

        public async Task ChangeDeputyAsync(ClientSession session, string? characterName, string? replacedName)
        {
            if (await FindMemberAsync(session, characterName) is not { } target)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(replacedName))
            {
                await (target.Authority == FamilyAuthority.Assistant
                    ? DemoteAsync(session, target.CharacterId)
                    : ChangeAuthorityAsync(session, target.CharacterId, FamilyAuthority.Assistant));
                return;
            }

            if (await FindMemberAsync(session, replacedName) is not { } replaced)
            {
                return;
            }

            if (replaced.Authority != FamilyAuthority.Assistant || replaced.CharacterId == target.CharacterId)
            {
                await session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.CanNotFind, 1, replacedName));
                return;
            }

            if (target.Authority == FamilyAuthority.Assistant)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CanNotAppointMoreDeputy));
                return;
            }

            await ChangeAuthorityAsync(session, target.CharacterId, FamilyAuthority.Assistant, replaced.CharacterId);
        }

        private async Task DemoteAsync(ClientSession session, long characterId)
        {
            if (await ChangeAuthorityAsync(session, characterId, FamilyAuthority.Member) == FamilyAuthorityChange.Changed)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.Dismissed1));
            }
        }

        private async Task<FamilyCharacterDto?> FindMemberAsync(ClientSession session, string? characterName)
        {
            if (session.Character.Family is not { } family || string.IsNullOrWhiteSpace(characterName))
            {
                return null;
            }

            var character = await familyService.FindMemberAsync(family, characterName, session.Account.Language);
            var member = family.Members.FirstOrDefault(s => s.CharacterId == character?.CharacterId);
            if (member == null)
            {
                await session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.CanNotFind, 1, characterName));
            }

            return member;
        }

        public Task<FamilyAuthorityChange> ChangeAuthorityAsync(ClientSession session, long targetId, FamilyAuthority authority) =>
            ChangeAuthorityAsync(session, targetId, authority, null);

        private async Task<FamilyAuthorityChange> ChangeAuthorityAsync(ClientSession session, long targetId, FamilyAuthority authority,
            long? replacedDeputyId)
        {
            var family = session.Character.Family;
            if (family == null)
            {
                return FamilyAuthorityChange.NotInFamily;
            }

            var actorId = session.Character.CharacterId;
            var result = replacedDeputyId is { } replacedId
                ? await familyService.ReplaceDeputyAsync(family, actorId, targetId, replacedId)
                : await familyService.ChangeAuthorityAsync(family, actorId, targetId, authority);
            if (result == FamilyAuthorityChange.NotInFamily)
            {
                await ReloadAsync(session, family);
            }

            Game18NConstString? message = result switch
            {
                FamilyAuthorityChange.NotAuthorized when authority == FamilyAuthority.Manager => Game18NConstString.YouAreNotAuthorizedToChangeKeeper,
                FamilyAuthorityChange.NotAuthorized => Game18NConstString.NotAuthorized,
                FamilyAuthorityChange.OnlyAssistantCanBecomeHead => Game18NConstString.OnlyFamilyDeputyCanBecomeHEad,
                FamilyAuthorityChange.TooManyAssistants => Game18NConstString.CanNotAppointMoreDeputy,
                FamilyAuthorityChange.TooManyManagers => Game18NConstString.MaxFamilyKeeper,
                FamilyAuthorityChange.Changed => authority switch
                {
                    FamilyAuthority.Head => Game18NConstString.FamilyHeadChanged,
                    FamilyAuthority.Assistant => Game18NConstString.NewFamilyDeputyAppointed,
                    FamilyAuthority.Manager => Game18NConstString.NewFamilyKeeperAppointed,
                    _ => null
                },
                _ => null
            };
            if (message != null)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(message.Value));
            }

            if (result == FamilyAuthorityChange.Changed)
            {
                var names = (await familyService.GetMemberCharactersAsync(family)).ToDictionary(s => s.CharacterId, s => s.Name);
                await familyLogService.AddAsync(family.FamilyId, FamilyLogType.AuthorityChanged,
                    session.Character.Name, (byte)authority, names.GetValueOrDefault(targetId, string.Empty));
                var changed = new FamilyChangedData { FamilyId = family.FamilyId, CharacterIds = { targetId } };
                if (authority == FamilyAuthority.Head)
                {
                    changed.CharacterIds.Add(actorId);
                }

                if (replacedDeputyId is { } replaced)
                {
                    changed.CharacterIds.Add(replaced);
                    await familyLogService.AddAsync(family.FamilyId, FamilyLogType.AuthorityChanged,
                        session.Character.Name, (byte)FamilyAuthority.Member, names.GetValueOrDefault(replaced, string.Empty));
                }

                await pubSubHub.AnnounceAsync(changed);
            }

            return result;
        }

        // The master refused what this session's copy of the family allowed, so the copy is behind:
        // every session holding one reloads it and shows the ranks as they are stored.
        private Task ReloadAsync(ClientSession session, Family family) =>
            pubSubHub.AnnounceAsync(new FamilyChangedData
            {
                FamilyId = family.FamilyId,
                CharacterIds = { session.Character.CharacterId }
            });

        public async Task<IReadOnlySet<long>> GetOnlineAsync()
        {
            try
            {
                return await pubSubHub.GetOnlineCharacterIdsAsync();
            }
            catch (MasterUnavailableException)
            {
                return sessionRegistry.GetCharacters().Select(s => s.CharacterId).ToHashSet();
            }
        }

        public async Task SendMemberListAsync(ClientSession session)
        {
            if (session.Character.Family != null)
            {
                await SendMemberListAsync(session, await GetOnlineAsync());
            }
        }

        public async Task SendMemberListAsync(ClientSession session, IReadOnlySet<long> online)
        {
            var family = session.Character.Family;
            if (family == null)
            {
                return;
            }

            var characters = await familyService.GetMemberCharactersAsync(family);
            await session.SendPacketsAsync(new IPacket?[]
            {
                session.Character.GenerateGInfo(familyExperienceService),
                session.Character.GenerateFmi(),
                session.Character.GenerateFmp(clock.GetCurrentInstant()),
                family.GenerateGmbr(characters, online,
                    id => sessionRegistry.TryGetCharacter(c => c.CharacterId == id, out var player) ? player : null, clock.GetCurrentInstant()),
                family.GenerateGmsg(),
                family.GenerateGexp()
            }.OfType<IPacket>());
        }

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

        public async Task SetNoticeAsync(ClientSession session, string? message)
        {
            var family = session.Character.Family;
            if (family == null)
            {
                return;
            }

            if (!family.CanNotice(session.Character.CharacterId))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotAuthorizedToChangeNoticed));
                return;
            }

            var notice = message?.Trim() ?? string.Empty;
            if (notice.Length > MessageMaxLength)
            {
                return;
            }

            if (!await familyService.UpdateAsync(family.FamilyId, session.Character.CharacterId, new FamilyChange { FamilyMessage = notice }, []))
            {
                await ReloadAsync(session, family);
                return;
            }

            family.FamilyMessage = notice;
            await pubSubHub.AnnounceAsync(new FamilyChangedData { FamilyId = family.FamilyId });
        }

        public async Task SetDailyMessageAsync(ClientSession session, string? message)
        {
            var family = session.Character.Family;
            var membership = family?.Members.FirstOrDefault(s => s.CharacterId == session.Character.CharacterId);
            var dailyMessage = message?.Trim() ?? string.Empty;
            if (family == null || membership == null || dailyMessage.Length > MessageMaxLength)
            {
                return;
            }

            if (await familyLogService.HasWrittenDailyMessageTodayAsync(family.FamilyId, session.Character.Name))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.QuotePublished));
                return;
            }

            if (!await familyService.UpdateAsync(family.FamilyId, session.Character.CharacterId, null,
                    [new FamilyMemberChange(membership.CharacterId) { DailyMessage = dailyMessage }]))
            {
                await ReloadAsync(session, family);
                return;
            }

            membership.DailyMessage = dailyMessage;
            await familyLogService.AddAsync(family.FamilyId, FamilyLogType.DailyMessage, session.Character.Name, dailyMessage);
            await familyContributionService.DailyMessageWrittenAsync(family.FamilyId);
        }

        public async Task SetTitleAsync(ClientSession session, string? characterName, FamilyMemberRank rank)
        {
            var family = session.Character.Family;
            if (family == null || string.IsNullOrWhiteSpace(characterName)
                || family.AuthorityOf(session.Character.CharacterId) != FamilyAuthority.Head)
            {
                return;
            }

            var target = await familyService.FindMemberAsync(family, characterName, session.Account.Language);
            var membership = target == null ? null : family.Members.FirstOrDefault(s => s.CharacterId == target.CharacterId);
            if (membership == null)
            {
                await session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.CanNotFind, 1, characterName));
                return;
            }

            if (!await familyService.UpdateAsync(family.FamilyId, session.Character.CharacterId, null,
                    [new FamilyMemberChange(membership.CharacterId) { Rank = rank }]))
            {
                await ReloadAsync(session, family);
                return;
            }

            membership.Rank = rank;
            await pubSubHub.AnnounceAsync(new FamilyChangedData { FamilyId = family.FamilyId, TitledCharacterId = membership.CharacterId });
        }

        public async Task SetHeadGenderAsync(ClientSession session, GenderType gender)
        {
            var family = session.Character.Family;
            if (family == null || family.AuthorityOf(session.Character.CharacterId) != FamilyAuthority.Head)
            {
                return;
            }

            if (!await familyService.UpdateAsync(family.FamilyId, session.Character.CharacterId, new FamilyChange { FamilyHeadGender = gender },
                    family.Members.Select(s => new FamilyMemberChange(s.CharacterId) { Rank = FamilyMemberRank.Nothing }).ToList()))
            {
                await ReloadAsync(session, family);
                return;
            }

            foreach (var member in family.Members)
            {
                member.Rank = FamilyMemberRank.Nothing;
            }

            family.FamilyHeadGender = gender;

            await pubSubHub.AnnounceAsync(new FamilyChangedData { FamilyId = family.FamilyId });
        }
}
}
