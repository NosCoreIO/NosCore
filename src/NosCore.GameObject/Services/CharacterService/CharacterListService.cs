//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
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
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ActProgressService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Networking;
using NosCore.Networking.SessionRef;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService
{
    public interface ICharacterListService
    {
        Task SendAsync(ClientSession session);
    }

    public class CharacterListService(IDao<CharacterDto, long> characterDao, IDao<MateDto, long> mateDao,
            IDao<InventoryItemInstanceDto, Guid> inventoryItemInstanceDao, IDao<IItemInstanceDto?, Guid> itemInstanceDao,
            IDao<CompletedTimeSpaceDto, Guid> completedTimeSpaceDao, IActProgressService actProgressService,
            IItemGenerationService itemProvider, IOptions<WorldConfiguration> configuration)
        : ICharacterListService
    {
        private const int PetListLength = 26;

        public async Task SendAsync(ClientSession session)
        {
            var characters = await characterDao.Where(s =>
                (s.AccountId == session.Account.AccountId) && (s.State == CharacterState.Active) && s.ServerId == configuration.Value.ServerId).ToListAsync();

            // load characterlist packet for each character in Character
            await session.SendPacketAsync(new ClistStartPacket { Mode = configuration.Value.AllClassAvailableOnCreate ? CharacterCreationMode.AllClassesAtLevel81 : CharacterCreationMode.Default });
            foreach (var character in characters)
            {
                var equipment = await LoadWornItemsAsync(character.CharacterId);
                var petlist = (await mateDao.Where(s => s.CharacterId == character.CharacterId).ToListAsync())
                    .SelectMany(mate => new short?[] { mate.Skin, mate.VNum })
                    .Take(PetListLength)
                    .ToList();
                petlist.AddRange(Enumerable.Repeat<short?>(null, PetListLength - petlist.Count));

                var completedTimeSpaces = (await completedTimeSpaceDao.Where(s => s.CharacterId == character.CharacterId).ToListAsync())
                    .Select(s => s.TimeSpaceId).ToHashSet();
                var progress = actProgressService.GenerateRsfi(completedTimeSpaces);
                await session.SendPacketAsync(new ClistPacket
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
                        character.HatInvisible ? EquipmentPackets.HiddenHat : equipment.GetValueOrDefault(EquipmentType.Hat)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.Armor)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.MainWeapon)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.SecondaryWeapon)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.Mask)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.Fairy)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.CostumeSuit)?.LookVNum(),
                        character.HatInvisible ? EquipmentPackets.HiddenHat : equipment.GetValueOrDefault(EquipmentType.CostumeHat)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.WeaponSkin)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.WingSkin)?.LookVNum(),
                        equipment.GetValueOrDefault(EquipmentType.MiniPet)?.LookVNum()
                    },
                    JobLevel = character.JobLevel,
                    QuestCompletion = progress.Act,
                    QuestPart = progress.ActPart,
                    Pets = petlist,
                    Design = equipment.GetValueOrDefault(EquipmentType.Hat) is { Item.IsColored: true } hat ? hat.Design : 0,
                    Rename = character.ShouldRename
                });
            }

            await session.SendPacketAsync(new ClistEndPacket());
        }

        private async Task<Dictionary<EquipmentType, IItemInstance>> LoadWornItemsAsync(long characterId)
        {
            var worn = await inventoryItemInstanceDao.Where(s => s.CharacterId == characterId && s.Type == NoscorePocketType.Wear).ToListAsync();
            var ids = worn.Select(s => s.ItemInstanceId).ToList();
            var instances = (await itemInstanceDao.Where(s => ids.Contains(s.Id)).ToListAsync()).OfType<IItemInstanceDto>()
                .ToDictionary(s => s.Id);
            return worn.Where(s => instances.ContainsKey(s.ItemInstanceId))
                .GroupBy(s => (EquipmentType)s.Slot)
                .ToDictionary(g => g.Key, g => itemProvider.Convert(instances[g.First().ItemInstanceId]));
        }
    }
}
