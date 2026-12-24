//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.BroadcastService;
using NosCore.Algorithm.LoyaltyService;
using NosCore.Algorithm.LevelRequirementService;
using System;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MateService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using MateModel = NosCore.GameObject.Services.MateService.Mate;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemType(ItemType.Teacher)]
    [OnItemEffect(ItemEffectType.ApplySkinPartner)]
    public sealed class MateItemHandler(IInventoryService inventoryService, IMateService mateService, IMateStatsService mateStatsService,
        IMateProgressionService mateProgressionService, IPartnerSkillCatalog partnerSkillCatalog,
        ILevelRequirementService levelRequirementService, ILoyaltyService loyaltyService,
        ISessionRegistry sessionRegistry, IGameEventDispatcher gameEvents)
    {
        private const int LevelUpEffect = 6;
        private const int LevelUpAura = 198;
        private const int PickUpEffect = 5;
        private const int PickUpAura = 5002;
        private const int ExperienceAfterLevelUpItem = 1;

        // The effect value that turns pet food of the level-up kind into food that fills loyalty instead.
        private const int FullLoyaltyFood = 1;

        // The effect value that turns the summoning book into its remover.
        private const int SummoningBookRemover = 1;

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            var isTeacher = item.ItemType == ItemType.Teacher;
            var isSkin = item.ItemType == ItemType.Special && item.Effect == ItemEffectType.ApplySkinPartner;
            if (!isTeacher && !isSkin)
            {
                return;
            }

            var owner = evt.ClientSession.Character;
            // The client names the mate the player has selected as the target of the item.
            var isPetFood = isTeacher && (TeacherItemEffectType)item.Effect == TeacherItemEffectType.PetFood;
            if (evt.Packet.VisualType != VisualType.Npc)
            {
                if (isPetFood)
                {
                    await SayFoodIsForPetsAsync(owner);
                }

                return;
            }

            if (!owner.Mates.TryGetValue(evt.Packet.VisualId, out var mate))
            {
                if (sessionRegistry.GetClientSessionsByMapInstance(owner.MapInstance.MapInstanceId)
                    .Any(s => s.HasPlayerEntity && s.Character.Mates.ContainsKey(evt.Packet.VisualId)))
                {
                    await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotUseOnOtherPlayersNosMates));
                }

                return;
            }

            if (isPetFood && mate.MateType != MateType.Pet)
            {
                await SayFoodIsForPetsAsync(owner);
                return;
            }

            var used = isSkin
                ? await ApplySkinAsync(owner, mate, item.EffectValue, item.Morph)
                : (TeacherItemEffectType)item.Effect switch
                {
                    TeacherItemEffectType.PetFood when mate.MateType == MateType.Pet => await FeedAsync(owner, mate, item.EffectValue),
                    TeacherItemEffectType.PetLevelUp when mate.MateType == MateType.Pet && item.EffectValue == FullLoyaltyFood => await FillLoyaltyAsync(owner, mate),
                    TeacherItemEffectType.PetLevelUp when mate.MateType == MateType.Pet => await LevelUpAsync(owner, mate, loyaltyService.FoodGain),
                    TeacherItemEffectType.PartnerLevelUp when mate.MateType == MateType.Partner => await LevelUpAsync(owner, mate, 0),
                    TeacherItemEffectType.PetLevelDown when mate.MateType == MateType.Pet => await LevelDownAsync(owner, mate),
                    TeacherItemEffectType.PartnerLevelDown when mate.MateType == MateType.Partner => await LevelDownAsync(owner, mate),
                    TeacherItemEffectType.PetNameTag when mate.MateType == MateType.Pet => await AskNameAsync(owner, mate),
                    TeacherItemEffectType.PetPickUpTraining when mate.MateType == MateType.Pet => await TeachPickUpAsync(owner, mate),
                    TeacherItemEffectType.MateSummoningBook when item.EffectValue == SummoningBookRemover => await RemoveSummonableAsync(owner, mate),
                    TeacherItemEffectType.MateSummoningBook => await MakeSummonableAsync(owner, mate),
                    TeacherItemEffectType.ReleasePet when mate.MateType == MateType.Pet => await ReleaseAsync(owner, mate),
                    TeacherItemEffectType.ReleasePartner when mate.MateType == MateType.Partner => await ReleaseAsync(owner, mate),
                    _ => false
                };
            if (!used)
            {
                return;
            }

            await owner.UseUpOneAsync(inventoryService, evt.InventoryItem);
        }

        private static Task SayFoodIsForPetsAsync(PlayerComponentBundle owner) =>
            owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Yellow, Game18NConstString.FeedPetIncreaseLoyaltyAndExperience));

        private async Task<bool> LevelUpAsync(PlayerComponentBundle owner, MateModel mate, short loyalty)
        {
            // Food stops five levels under the owner; no refusal for a partner has been seen yet.
            if (!(mate.MateType == MateType.Pet
                    ? levelRequirementService.CanFeedPet(mate.Level, owner.Level)
                    : levelRequirementService.CanFeedPartner(mate.Level, owner.Level)))
            {
                await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, mate.MateType == MateType.Pet
                    ? Game18NConstString.CannotRaiseMoreWithFood
                    : Game18NConstString.TooLowLevelToUpPartner));
                return false;
            }

            if (mate.Entity is { } eating)
            {
                await owner.MapInstance.SendPacketAsync(eating.GenerateEff(PickUpEffect));
                await owner.MapInstance.SendPacketAsync(eating.GenerateEff(PickUpAura));
                if (mate.MateType == MateType.Partner)
                {
                    await owner.MapInstance.SendPacketAsync(eating.GenerateSayi(SayColorType.Default, Game18NConstString.BoostPower));
                }
            }

            if (mate.MateType == MateType.Pet)
            {
                await owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Yellow, Game18NConstString.YourPetLikeItALot));
            }

            mate.Level++;
            mate.Experience = ExperienceAfterLevelUpItem;
            mate.Loyalty = (short)Math.Min(mate.Loyalty + loyalty, loyaltyService.MaxLoyalty);
            mateStatsService.ApplyLevel(mate);
            if (mate.RefillAfterLevelUp() is { } entity)
            {
                await owner.MapInstance.SendPacketAsync(entity.GenerateEff(LevelUpEffect));
                await owner.MapInstance.SendPacketAsync(entity.GenerateEff(LevelUpAura));
            }

            await RefreshAsync(owner, mate);
            return true;
        }

        private async Task<bool> LevelDownAsync(PlayerComponentBundle owner, MateModel mate)
        {
            if (mate.Level <= 1)
            {
                return false;
            }

            mate.Level--;
            mateStatsService.ApplyLevel(mate);
            mate.FitToLevel();
            await RefreshAsync(owner, mate);
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, mate.MateType == MateType.Pet
                ? Game18NConstString.MateEatTentatively
                : Game18NConstString.PartnerEatHesitantly));
            return true;
        }

        // The tag is used up once the client sends the name back.
        private static async Task<bool> AskNameAsync(PlayerComponentBundle owner, MateModel mate)
        {
            await owner.SendPacketAsync(new GuriPacket
            {
                Type = GuriPacketType.TextInput,
                Argument = Guri.PetNameHandler.TextInputArgument,
                SecondArgument = 1,
                EntityId = mate.MateTransportId
            });
            return false;
        }

        private async Task<bool> FeedAsync(PlayerComponentBundle owner, MateModel mate, long experience)
        {
            if (mate.Loyalty >= loyaltyService.MaxLoyalty)
            {
                return false;
            }

            mate.Loyalty = (short)Math.Min(mate.Loyalty + loyaltyService.FoodGain, loyaltyService.MaxLoyalty);
            // The food's value is taken as the experience it gives; the description only says "to the appropriate level".
            await mateProgressionService.AddExperienceAsync(owner, mate, experience);
            if (mate.Entity is { } entity)
            {
                await owner.MapInstance.SendPacketAsync(entity.GenerateEff(PickUpEffect));
                await owner.MapInstance.SendPacketAsync(entity.GenerateEff(PickUpAura));
            }

            await owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Yellow, Game18NConstString.PetEatenEverything));
            return true;
        }

        private async Task<bool> FillLoyaltyAsync(PlayerComponentBundle owner, MateModel mate)
        {
            if (mate.Loyalty >= loyaltyService.MaxLoyalty)
            {
                return false;
            }

            mate.Loyalty = loyaltyService.MaxLoyalty;
            if (mate.Entity is { } entity)
            {
                await owner.MapInstance.SendPacketAsync(entity.GenerateEff(PickUpEffect));
                await owner.MapInstance.SendPacketAsync(entity.GenerateEff(PickUpAura));
            }

            await RefreshAsync(owner, mate);
            await owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Yellow, Game18NConstString.PetEatenEverything));
            return true;
        }

        private async Task<bool> TeachPickUpAsync(PlayerComponentBundle owner, MateModel mate)
        {
            if (mate.CanPickUp)
            {
                return false;
            }

            if (!mate.IsTeamMember)
            {
                await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.UseOnlyIfPetAccompanyingPlayer));
                return false;
            }

            mate.CanPickUp = true;
            if (mate.Entity is { } entity)
            {
                entity.RefreshAmbientEffect(mate);
                await owner.MapInstance.SendPacketAsync(entity.GenerateEff(PickUpEffect));
                await owner.MapInstance.SendPacketAsync(entity.GenerateEff(PickUpAura));
            }

            await RefreshAsync(owner, mate);
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PetCollectItems));
            return true;
        }

        private async Task<bool> MakeSummonableAsync(PlayerComponentBundle owner, MateModel mate)
        {
            if (mate.IsSummonable)
            {
                await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SummoningBookAlreadyUsed));
                return false;
            }

            mate.IsSummonable = true;
            await RefreshAsync(owner, mate);
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.UsedMateSummoningBook, 8, mate.VNum));
            return true;
        }

        private async Task<bool> RemoveSummonableAsync(PlayerComponentBundle owner, MateModel mate)
        {
            if (!mate.IsSummonable)
            {
                await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NosMateWithoutSummoningBookEffect));
                return false;
            }

            mate.IsSummonable = false;
            await RefreshAsync(owner, mate);
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.RemovedNosMateSummoningBookEffect, 8, mate.VNum));
            return true;
        }

        private async Task<bool> ReleaseAsync(PlayerComponentBundle owner, MateModel mate)
        {
            var isPet = mate.MateType == MateType.Pet;
            if (mate.IsTeamMember)
            {
                await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, isPet
                    ? Game18NConstString.CanNotReleasePetInYourTeam
                    : Game18NConstString.CannotSeparateFromPartnerInTeam));
                return false;
            }

            if (mate.EquipmentPocket is { } pocket && owner.Inventory.Values.Any(s => s.Type == pocket))
            {
                await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ReleasePartnerWithoutEquipmentOnly));
                return false;
            }

            if (!await mateService.ReleaseAsync(owner, mate))
            {
                return false;
            }

            await owner.SendPacketsAsync(owner.GenerateMateRoster(partnerSkillCatalog));
            return true;
        }

        private async Task<bool> ApplySkinAsync(PlayerComponentBundle owner, MateModel mate, int partnerVNum, short skin)
        {
            if (mate.MateType != MateType.Partner || mate.VNum != partnerVNum || skin == 0)
            {
                await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CostumeNotFit));
                return false;
            }

            if (mate.Skin != 0)
            {
                return false;
            }

            mate.Skin = skin;
            if (mate.Entity is { } entity)
            {
                entity.Morph = mate.Morph;
                await owner.MapInstance.SendPacketAsync(entity.GenerateCMode());
                await mate.RefreshMovementAsync(gameEvents);
            }

            await RefreshAsync(owner, mate);
            return true;
        }

        private Task RefreshAsync(PlayerComponentBundle owner, MateModel mate) =>
            owner.SendPacketAsync(mate.MateType == MateType.Pet
                ? mate.GenerateScp()
                : mate.GenerateScn(owner.Inventory, partnerSkillCatalog));
    }
}
