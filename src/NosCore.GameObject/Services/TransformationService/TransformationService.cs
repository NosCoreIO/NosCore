//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.EquipmentService;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Algorithm.SkillPointService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using NosCore.Data.Enumerations.Items;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Packets.ServerPackets.Entities;

namespace NosCore.GameObject.Services.TransformationService
{
    public class TransformationService(IClock clock, ILevelService levelService, ILogger<TransformationService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IOptions<WorldConfiguration> worldConfiguration,
            SpeedCalculationService.ISpeedCalculationService speedCalculationService,
            SkillService.ISkillService skillService,
            BattleService.IBattleStatsProvider battleStatsProvider,
            BattleService.IBuffService buffService,
            BattleService.ICardCatalog cardCatalog,
            ISpecialistWingsService specialistWingsService,
            BattleService.ISkillCastService skillCastService,
            BattleService.IVitalityService vitalityService,
            MateService.IPartnerSkillCatalog partnerSkillCatalog,
            BattleService.ILowLevelBuffService lowLevelBuffService, TimeProvider time)
        : ITransformationService
    {
        private const int SideEffectSeconds = 10;

        public async Task RemoveSpAsync(ClientSession session)
        {
            var character = session.Character;
            character.TransformBack();
            if (!character.IsVehicled)
            {
                character.Morph = 0;
                character.MorphUpgrade = 0;
                character.MorphDesign = 0;
            }

            // The side effect lasts ten seconds past the moment the card's slowest skill could be cast again.
            var now = clock.GetCurrentInstant();
            character.SpCooldown = (short)(SideEffectSeconds + character.Skills.Values
                .Where(s => s.Skill.IsSpecialist())
                .Select(s => s.LastUse is { } lastUse
                    ? (int)Math.Ceiling((lastUse.Plus(skillCastService.CooldownOf(character, s)) - now).TotalSeconds)
                    : 0)
                .Append(0)
                .Max());
            var spCooldown = character.SpCooldown;

            await session.SendPacketAsync(character.GenerateSayi(SayColorType.Red, Game18NConstString.DurationOfSideEffect, 4, spCooldown));
            await session.SendPacketAsync(new SdPacket { Cooldown = spCooldown });
            await buffService.LiftAllAsync(character);
            await specialistWingsService.RefreshAsync(character);
            character.Speed = speedCalculationService.CalculateSpeed(character);
            vitalityService.Refresh(character);

            var mapInstance = character.MapInstance;
            await session.SendPacketAsync(character.GenerateCond());
            await session.SendPacketAsync(character.GenerateSc(battleStatsProvider));
            await mapInstance.SendPacketAsync(character.GenerateCMode());
            await mapInstance.SendPacketAsync(new GuriPacket
            {
                Type = GuriPacketType.CharacterAnimation,
                Argument = (uint)VisualType.Player,
                EntityId = character.CharacterId,
                Value = 0,
                SecondValue = 0
            });
            await mapInstance.SendPacketAsync(character.GenerateEq(), new EveryoneBut(session.ConnectedChannel.Id));
            await skillService.UnloadSpecialistSkillsAsync(character);
            await session.SendPacketAsync(character.GenerateSpPoint(worldConfiguration));
            await session.SendPacketAsync(levelService.GenerateLev(character));
            await session.SendPacketAsync(character.GenerateEq());
            await session.SendPacketAsync(character.GenerateStat());
            await lowLevelBuffService.RefreshAsync(character);

            _ = EndCooldownAsync(session, character.LastSp, spCooldown);
        }

        private async Task EndCooldownAsync(ClientSession session, Instant removedAt, short seconds)
        {
            await Task.Delay(TimeSpan.FromSeconds(seconds), time);
            var character = session.Character;
            // Wearing or removing the card again since then started a cooldown of its own.
            if (character.LastSp != removedAt)
            {
                return;
            }

            await session.SendPacketAsync(character.GenerateSayi(SayColorType.Red, Game18NConstString.TransformationSideEffectGone));
            await session.SendPacketAsync(new SdPacket { Cooldown = 0 });
        }

        public async Task ChangeSpAsync(ClientSession session)
        {
            var character = session.Character;
            if (character.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance is
                not SpecialistInstance sp)
            {
                logger.LogError(logLanguage[LogLanguageKey.USE_SP_WITHOUT_SP_ERROR]);
                return;
            }

            if (character.ReputIconValue < sp.Item.ReputationMinimum)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotTransformReputation));
                return;
            }

            var inventory = character.Inventory;
            if (inventory.LoadBySlotAndType(EquipmentType.Fairy, NoscorePocketType.Wear)?.ItemInstance is
                    WearableInstance fairy
                && (sp.Item.Element != 0) && (fairy.Item.Element != sp.Item.Element)
                && (fairy.Item.Element != sp.Item.SecondaryElement))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SpecialistAndFairyDifferentElement));
                return;
            }

            if (character.IsVehicled)
            {
                await RemoveVehicleAsync(session);
            }

            await buffService.ClearAsync(character);
            character.LastSp = clock.GetCurrentInstant();
            character.Transform();
            character.Morph = sp.ShownMorph;
            character.MorphUpgrade = (byte)sp.Upgrade;
            character.MorphDesign = (byte)sp.Design;

            await specialistWingsService.RefreshAsync(character);
            character.Speed = speedCalculationService.CalculateSpeed(character);
            vitalityService.Refresh(character);

            var mapInstance = character.MapInstance;
            await session.SendPacketAsync(character.GenerateCond());
            await session.SendPacketAsync(character.GenerateSc(battleStatsProvider));
            await mapInstance.SendPacketAsync(character.GenerateCMode());
            await skillService.LoadSpecialistSkillsAsync(character, sp.Item.Morph, sp.SpLevel);
            await session.SendPacketAsync(character.GenerateSpPoint(worldConfiguration));
            await session.SendPacketAsync(levelService.GenerateLev(character));
            await mapInstance.SendPacketAsync(character.GenerateEq());
            await session.SendPacketAsync(character.GenerateStat());
            await mapInstance.SendPacketAsync(character.GenerateEff(196));
            await mapInstance.SendPacketAsync(new GuriPacket
            {
                Type = GuriPacketType.CharacterAnimation,
                Argument = (uint)VisualType.Player,
                EntityId = character.CharacterId,
                Value = 0,
                SecondValue = 0
            });
            await lowLevelBuffService.RefreshAsync(character);
        }

        public async Task ChangeVehicleAsync(ClientSession session, ItemDto vehicle, ItemDto look)
        {
            var character = session.Character;
            character.Mount();
            character.VehicleSpeed = vehicle.Speed;
            character.VehicleVNum = vehicle.VNum;
            if (cardCatalog.GetItemCard(vehicle.VNum) is { } ridingCard)
            {
                await buffService.ApplyAsync(character, ridingCard, cardCatalog.GetCardBCards(ridingCard.CardId), character);
            }

            // cond carries Speed, not VehicleSpeed, and Speed is written once at login from
            // the class table. Without this line the mount changes the sprite and nothing
            // else: the player rides at walking pace, and no packet or log says otherwise.
            character.Speed = speedCalculationService.CalculateSpeed(character);
            character.MorphUpgrade = 0;
            character.MorphDesign = 0;
            character.Morph = look.SecondMorph == 0
                ? (short)((short)character.Gender + look.Morph)
                : character.Gender == GenderType.Male
                    ? look.Morph
                    : look.SecondMorph;

            var mapInstance = character.MapInstance;
            var effPacket = session.Character.GenerateEff(196);
            var cModePacket = session.Character.GenerateCMode();
            var condPacket = session.Character.GenerateCond();

            await mapInstance.SendPacketAsync(effPacket);
            await mapInstance.SendPacketAsync(cModePacket);
            await session.SendPacketAsync(condPacket);

            // The team waits off the map while its owner rides.
            foreach (var mate in character.Mates.Values.Where(m => m.IsTeamMember))
            {
                await mate.DespawnAsync(mapInstance);
            }
        }

        public async Task ChangeMonsterFormAsync(ClientSession session, int morph)
        {
            var character = session.Character;
            if (!character.TakeMonsterForm(morph))
            {
                return;
            }

            character.MorphUpgrade = 0;
            character.MorphDesign = 0;
            await character.MapInstance.SendPacketAsync(character.GenerateCMode());
        }

        public async Task RemoveMonsterFormAsync(ClientSession session)
        {
            var character = session.Character;
            character.LeaveMonsterForm();
            await character.MapInstance.SendPacketAsync(character.GenerateCMode());
        }

        public async Task RemoveVehicleAsync(ClientSession session)
        {
            var character = session.Character;
            if (character.UseSp)
            {
                if (character.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance is SpecialistInstance sp)
                {
                    character.Morph = sp.ShownMorph;
                    character.MorphDesign = (byte)sp.Design;
                    character.MorphUpgrade = (byte)sp.Upgrade;
                }
                else
                {
                    logger.LogError(logLanguage[LogLanguageKey.USE_SP_WITHOUT_SP_ERROR]);
                }
            }
            else
            {
                character.Morph = 0;
            }

            // A boost can swap the riding card for another of its group, which would otherwise outlive the ride.
            if (cardCatalog.GetItemCard(character.VehicleVNum) is { } ridingCard)
            {
                foreach (var buff in buffService.GetActiveBuffs(character)
                             .Where(b => b.CardId == ridingCard.CardId
                                 || (ridingCard.GroupId != 0 && cardCatalog.GetCard(b.CardId)?.GroupId == ridingCard.GroupId))
                             .ToList())
                {
                    await buffService.RemoveAsync(character, buff.CardId);
                }
            }

            character.Dismount();
            character.VehicleSpeed = 0;
            character.VehicleVNum = 0;
            foreach (var boost in buffService.GetActiveBuffs(character)
                         .Where(b => cardCatalog.IsGrantedBy(b.CardId, ItemEffectType.SpeedBooster)).ToList())
            {
                await buffService.RemoveAsync(character, boost.CardId);
            }
            character.Speed = speedCalculationService.CalculateSpeed(character);

            var mapInstance = character.MapInstance;
            var condPacket = session.Character.GenerateCond();
            var cModePacket = session.Character.GenerateCMode();

            await session.SendPacketAsync(condPacket);
            await mapInstance.SendPacketAsync(cModePacket);

            var team = character.Mates.Values.Where(m => m.State == MateState.WithOwner && m.Entity == null).ToList();
            foreach (var (mate, x, y) in MatePlacement.Arrange(character.PositionX, character.PositionY, mapInstance.Map, team))
            {
                await mate.SpawnAsync(character, mapInstance, x, y, partnerSkillCatalog);
            }

            // Without a fresh party list the client keeps the returned mates marked as away.
            await session.SendPacketAsync(character.GeneratePinit());
            if (character.Group is { IsEmpty: false } group)
            {
                await session.SendPacketsAsync(group.GeneratePst());
            }

            await session.SendPacketsAsync(team.Select(m => m.GenerateCond()));
            await session.SendPacketsAsync(team.Select(m => m.GeneratePst()));
        }
    }
}
