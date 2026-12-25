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
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FactionService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.PlayerRefreshService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.CharacterService
{
    public sealed class ClassChangeService(IInventoryService inventoryService, IItemDeliveryService itemDelivery, IOptions<WorldConfiguration> worldConfiguration, IPlayerRefreshService playerRefresh,
        IItemGenerationService itemProvider, ISkillService skillService, IVitalityService vitalityService,
        IGameEventDispatcher gameEvents, IPartnerSkillCatalog partnerSkills, IFactionService factionService, IRandomProvider random) : IClassChangeService
    {
        private const int ClassChangedEffect = 8;
        private const int ProtectionReceivedEffect = 196;
        private const int FactionEffect = 4799;

        public async Task ChangeClassAsync(ClientSession session, CharacterClassType classType)
        {
            var character = session.Character;
            var inventory = character.Inventory;
            var characterId = character.CharacterId;
            var mapInstance = character.MapInstance;

            if (inventory.Any(s => s.Value.Type == NoscorePocketType.Wear))
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.RemoveEquipment));
                return;
            }

            character = session.Character;
            character.JobLevel = 1;
            character.WithheldSkillPoints = 0;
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
            character.Mp = Math.Min(character.Mp, character.MaxMp);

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

            await skillService.LearnAdventurerSkillsAsync(character);
            foreach (var skillVNum in worldConfiguration.Value.BasicSkills.GetValueOrDefault(classType.ToString())
                         ?.GetValueOrDefault(StarterOrigin.CreateAndUpgrade) ?? [])
            {
                await skillService.GrantAsync(character, skillVNum);
            }

            var itemsToAdd = worldConfiguration.Value.BasicEquipments.TryGetValue(classType.ToString(), out var byOrigin)
                && byOrigin.TryGetValue(StarterOrigin.CreateAndUpgrade, out var pack)
                ? pack
                : new List<BasicEquipment>();

            foreach (var itemToAdd in itemsToAdd)
            {
                var item = itemProvider.Create(itemToAdd.VNum, itemToAdd.Amount);
                if (itemToAdd.NoscorePocketType == NoscorePocketType.Wear)
                {
                    inventoryService.AddItemToPocket(character, InventoryItemInstance.Create(item, characterId), NoscorePocketType.Wear);
                }
                else
                {
                    await itemDelivery.GiveAsync(character, item, null);
                }
            }

            character = session.Character;
            var titPacket = character.GenerateTit();
            var effPacket8 = character.GenerateEff(ClassChangedEffect);
            var cmodePacket = character.GenerateCMode();
            var msgiPacket = I18NPackets.Msgi(MessageType.Default, Game18NConstString.ClassChanged);

            await session.SendPacketAsync(titPacket);
            await playerRefresh.ShowAsync(character, PlayerChange.Class | PlayerChange.WornGear);
            await skillService.SendSkillBarAsync(character);
            await mapInstance.SendPacketAsync(effPacket8);
            await gameEvents.RaiseAsync(new MovementConditionChangedEvent(character));
            await session.SendPacketAsync(cmodePacket);
            await session.SendPacketAsync(msgiPacket);
            await session.SendPacketsAsync(character.GenerateMateRoster(partnerSkills));

            await JoinAFactionAsync(session.Character);
        }

        private async Task JoinAFactionAsync(PlayerComponentBundle character)
        {
            if (character.Faction != FactionType.Neutral || character.Family != null)
            {
                return;
            }

            var faction = random.Next(0, 2) == 0 ? FactionType.Angel : FactionType.Demon;
            await character.MapInstance.SendPacketAsync(character.GenerateEff(ProtectionReceivedEffect));
            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ReceivingPowerProtection));
            await factionService.ChangeAsync(character, faction);
            await character.MapInstance.SendPacketAsync(character.GenerateEff(FactionEffect + (int)faction));
            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ObtainedPowerLatheoreEgg, 12,
                (int)(faction == FactionType.Angel ? Game18NConstString.Angel : Game18NConstString.Demon)));
        }
    }
}
