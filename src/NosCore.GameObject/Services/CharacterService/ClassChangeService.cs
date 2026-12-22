//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.CharacterService
{
    public sealed class ClassChangeService(IInventoryService inventoryService, IOptions<WorldConfiguration> worldConfiguration, ILevelService levelService,
        IItemGenerationService itemProvider, ISkillService skillService, IVitalityService vitalityService,
        IBattleStatsProvider battleStatsProvider, IGameEventDispatcher gameEvents, IPartnerSkillCatalog partnerSkills) : IClassChangeService
    {
        public async Task ChangeClassAsync(ClientSession session, CharacterClassType classType)
        {
            var character = session.Character;
            var inventory = character.Inventory;
            var characterId = character.CharacterId;
            var mapInstance = character.MapInstance;
            var group = character.Group;

            if (inventory.Any(s => s.Value.Type == NoscorePocketType.Wear))
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.RemoveEquipment));
                return;
            }

            character = session.Character;
            character.JobLevel = 1;
            character.JobLevelXp = 0;
            await session.SendPacketAsync(new NpInfoPacket());

            if (classType == CharacterClassType.Adventurer)
            {
                character = session.Character;
                var currentHairStyle = character.HairStyle;
                character.HairStyle = currentHairStyle > HairStyleType.HairStyleB ? 0 : currentHairStyle;
            }

            character = session.Character;
            character.Class = classType;
            vitalityService.Refresh(character);
            character.Hp = character.MaxHp;
            character.Mp = character.MaxMp;

            // The old class's skills are no longer usable and the new one's are not there yet:
            // without this you change job and keep the previous bar, full of icons the client
            // refuses to cast because they do not belong to the class. Training courses and
            // tattoos belong to no class and stay.
            foreach (var classSkill in character.Skills
                         .Where(s => !s.Value.Skill.IsPassive() && !s.Value.Skill.IsTattoo())
                         .Select(s => s.Key).ToList())
            {
                character.Skills.TryRemove(classSkill, out _);
            }

            // Emptying the list is not enough - the rows behind it survive, and the next login loads
            // them straight back on top of the new class's. LearnClassSkillsAsync then grants what
            // the job level allows, and the change has just put that back to 1, so it starts from
            // the first skill.
            await skillService.ForgetUnlearnableSkillsAsync(character);
            await skillService.LearnClassSkillsAsync(character);

            var itemsToAdd = worldConfiguration.Value.BasicEquipments.TryGetValue(classType.ToString(), out var byOrigin)
                && byOrigin.TryGetValue(StarterOrigin.CreateAndUpgrade, out var pack)
                ? pack
                : new List<BasicEquipment>();

            foreach (var itemToAdd in itemsToAdd)
            {
                var inv = inventoryService.AddItemToPocket(character,
                    InventoryItemInstance.Create(itemProvider.Create(itemToAdd.VNum, itemToAdd.Amount), characterId),
                    itemToAdd.NoscorePocketType);
                if (inv != null)
                {
                    await session.SendPacketsAsync(
                        inv.Select(invItem => invItem.GeneratePocketChange(invItem.Type.ToPocketType(), invItem.Slot)));
                }
            }

            character = session.Character;
            var titPacket = character.GenerateTit();
            var statPacket = character.GenerateStat();
            var eqPacket = character.GenerateEq();
            var effPacket8 = character.GenerateEff(8);
            var levPacket = levelService.GenerateLev(character);
            var cmodePacket = character.GenerateCMode();
            var msgiPacket = I18NPackets.Msgi(MessageType.Default, Game18NConstString.ClassChanged);

            await session.SendPacketAsync(titPacket);
            await session.SendPacketAsync(statPacket);
            await mapInstance.SendPacketAsync(eqPacket);
            await mapInstance.SendPacketAsync(effPacket8);
            await session.SendPacketAsync(character.GenerateSc(battleStatsProvider));
            await gameEvents.RaiseAsync(new MovementConditionChangedEvent(character));
            await session.SendPacketAsync(levPacket);
            await session.SendPacketAsync(cmodePacket);
            await session.SendPacketAsync(msgiPacket);
            await session.SendPacketsAsync(character.GenerateMateRoster(partnerSkills));

            character = session.Character;
            character.QuicklistEntries = new List<QuicklistEntryDto>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    CharacterId = characterId,
                    QuickListIndex = 0,
                    Slot = 9,
                    Type = 1,
                    IconType = 3,
                    IconVNum = 1
                }
            };

            character = session.Character;
            var channelId = session.ConnectedChannel.Id;
            var inPacket = character.GenerateIn();
            var pidxPacket = group.GeneratePidx(character);
            var effPacket6 = character.GenerateEff(6);
            var effPacket198 = character.GenerateEff(198);

            await mapInstance.SendPacketAsync(inPacket, new EveryoneBut(channelId));
            await mapInstance.SendPacketAsync(pidxPacket);
            await mapInstance.SendPacketAsync(effPacket6);
            await mapInstance.SendPacketAsync(effPacket198);
        }
    }
}
