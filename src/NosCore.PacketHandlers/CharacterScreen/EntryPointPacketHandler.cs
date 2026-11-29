//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Mapster;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Core.Encryption;
using NosCore.Dao.Interfaces;
using NosCore.Data.CommandPackets;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking;
using NosCore.Networking.SessionRef;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using NosCore.GameObject.Services.PenaltyService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.CharacterScreen
{
    public class EntryPointPacketHandler(IDao<CharacterDto, long> characterDao,
            IDao<AccountDto, long> accountDao,
            IDao<MateDto, long> mateDao, IDao<InventoryItemInstanceDto, Guid> inventoryItemInstanceDao,
            IDao<IItemInstanceDto?, Guid> itemInstanceDao, IItemGenerationService itemProvider,
            ILogger<EntryPointPacketHandler> logger, IAuthHub authHttpClient,
            IChannelHub channelHub, IPenaltyService penaltyService, IOptions<WorldConfiguration> configuration,
            ISessionRefHolder sessionRefHolder, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : PacketHandler<EntryPointPacket>, IWorldPacketHandler
    {
        private const int PetListLength = 26;

        public static async Task VerifyConnectionAsync(ClientSession clientSession, ILogger _logger, IAuthHub authHttpClient,
            IDao<AccountDto, long> accountDao, IChannelHub channelHub, IPenaltyService penaltyService, string accountName, Func<AccountDto, Task<bool>> authorize, ISessionRefHolder sessionRefHolder, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        {
            var account = await accountDao.FirstOrDefaultAsync(s => s.Name == accountName);

            if (account == null)
            {
                _logger.LogError(logLanguage[LogLanguageKey.INVALID_ACCOUNT], new
                {
                    accountName
                });
                await clientSession.DisconnectAsync();
                return;
            }

            if (!await authorize(account))
            {
                _logger.LogError(logLanguage[LogLanguageKey.INVALID_PASSWORD], new
                {
                    accountName
                });
                await clientSession.DisconnectAsync();
                return;
            }

            if (account.Authority < AuthorityType.User)
            {
                _logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_AUTHORITY], accountName, account.Authority);
                await clientSession.DisconnectAsync();
                return;
            }

            if (await penaltyService.IsBannedAsync(account.AccountId))
            {
                _logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_BANNED], accountName);
                await clientSession.DisconnectAsync();
                return;
            }

            if (account.Authority < AuthorityType.GameMaster && await channelHub.IsInMaintenanceAsync())
            {
                _logger.LogWarning(logLanguage[LogLanguageKey.WORLD_ENTRY_REFUSED_MAINTENANCE], accountName);
                await clientSession.DisconnectAsync();
                return;
            }

            if (!await clientSession.ClaimAccountAsync(account))
            {
                _logger.LogError(logLanguage[LogLanguageKey.ALREADY_CONNECTED], new
                {
                    accountName
                });
                await clientSession.DisconnectAsync();
                return;
            }

            var sessionMapping = sessionRefHolder
                .FirstOrDefault(s => s.Value.SessionId == clientSession.SessionId);
            if (!sessionMapping.Equals(default(KeyValuePair<string, RegionTypeMapping>)))
            {
                sessionMapping.Value.RegionType = account.Language;
            }
            clientSession.InitializeAccount(account);
        }

        public override async Task ExecuteAsync(EntryPointPacket packet, ClientSession clientSession)
        {
            if (!clientSession.HasAccount) // we bypass this when Create new char
            {
                var password = packet.Password ?? throw new InvalidOperationException();
                await VerifyConnectionAsync(clientSession, logger, authHttpClient,
                    accountDao, channelHub, penaltyService, packet.Name, password == "thisisgfmode"
                        ? async _ =>
                        {
                            var grant = await authHttpClient.RedeemWorldEntryAsync(packet.Name, clientSession.SessionId);
                            clientSession.MfaValidated = grant?.MfaValidated ?? false;
                            return grant != null;
                        }
                        : account => Task.FromResult(account.Password?.Equals(new Sha512Hasher().Hash(password), StringComparison.OrdinalIgnoreCase) == true),
                    sessionRefHolder, logLanguage);
                if (!clientSession.HasAccount)
                {
                    return;
                }

                logger.LogInformation(logLanguage[LogLanguageKey.ACCOUNT_ARRIVED],
                    clientSession.Account.Name);
                if (!clientSession.MfaValidated && clientSession.Account.MfaSecret != null)
                {
                    await clientSession.SendPacketAsync(new GuriPacket
                    {
                        Type = GuriPacketType.TextInput,
                        Argument = 3,
                        EntityId = 0
                    });
                    return;
                }
            }

            var characters = characterDao.Where(s =>
                (s.AccountId == clientSession.Account.AccountId) && (s.State == CharacterState.Active) && s.ServerId == configuration.Value.ServerId) ?? [];

            // load characterlist packet for each character in Character
            await clientSession.SendPacketAsync(new ClistStartPacket { Type = (byte)(configuration.Value.AllClassAvailableOnCreate ? 1 : 0) });
            foreach (var character in characters)
            {
                var equipment = LoadWornItems(character.CharacterId);
                var petlist = (mateDao.Where(s => s.CharacterId == character.CharacterId) ?? [])
                    .SelectMany(mate => new short?[] { mate.Skin, mate.VNum })
                    .Take(PetListLength)
                    .ToList();
                petlist.AddRange(Enumerable.Repeat<short?>(null, PetListLength - petlist.Count));

                // 1 1 before long string of -1.-1 = act completion
                await clientSession.SendPacketAsync(new ClistPacket
                {
                    Slot = character.Slot,
                    Name = character.Name,
                    Unknown = 0,
                    Gender = character.Gender,
                    HairStyle = character.HairStyle,
                    HairColor = character.HairColor,
                    Unknown1 = 0,
                    Class = character.Class,
                    Level = character.Level,
                    HeroLevel = character.HeroLevel,
                    Equipments = new List<short?>
                    {
                        equipment.GetValueOrDefault(EquipmentType.Hat)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.Armor)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.WeaponSkin)?.LookVNum() ??
                        equipment.GetValueOrDefault(EquipmentType.MainWeapon)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.SecondaryWeapon)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.Mask)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.Fairy)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.CostumeSuit)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.CostumeHat)?.LookVNum()
                    },
                    JobLevel = character.JobLevel,
                    QuestCompletion = 1,
                    QuestPart = 1,
                    Pets = petlist,
                    Design = equipment.GetValueOrDefault(EquipmentType.Hat) is { Item.IsColored: true } hat ? hat.Design : 0,
                    Rename = character.ShouldRename
                });
            }

            await clientSession.SendPacketAsync(new ClistEndPacket());
        }

        private Dictionary<EquipmentType, IItemInstance> LoadWornItems(long characterId)
        {
            var worn = (inventoryItemInstanceDao.Where(s => s.CharacterId == characterId && s.Type == NoscorePocketType.Wear) ?? [])
                .ToList();
            var ids = worn.Select(s => s.ItemInstanceId).ToList();
            var instances = (itemInstanceDao.Where(s => ids.Contains(s.Id)) ?? []).OfType<IItemInstanceDto>()
                .ToDictionary(s => s.Id);
            return worn.Where(s => instances.ContainsKey(s.ItemInstanceId))
                .GroupBy(s => (EquipmentType)s.Slot)
                .ToDictionary(g => g.Key, g => itemProvider.Convert(instances[g.First().ItemInstanceId]));
        }
    }
}
