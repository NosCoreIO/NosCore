//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.LevelRequirementService;
using NosCore.Algorithm.LoyaltyService;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MateService.MateItems;

public abstract class LevelUpItem(TeacherItemEffectType effect, MateType worksOn, IMateStatsService mateStatsService,
    IPartnerSkillCatalog partnerSkillCatalog) : TeacherItem(effect, worksOn)
{
    private const int LevelUpEffect = 6;
    private const int LevelUpAura = 198;
    private const int ExperienceAfterLevelUpItem = 1;

    protected abstract Game18NConstString TooHighLevel { get; }

    protected abstract bool CanRise(Mate mate, PlayerComponentBundle owner);

    protected abstract Task SayItHelpsAsync(PlayerComponentBundle owner, Mate mate);

    protected virtual void Rise(Mate mate) => mate.Level++;

    public override async Task<bool> UseAsync(PlayerComponentBundle owner, Mate mate, Item item)
    {
        if (!CanRise(mate, owner))
        {
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, TooHighLevel));
            return false;
        }

        await mate.ShowEatingAsync(owner);
        await SayItHelpsAsync(owner, mate);
        Rise(mate);
        mate.Experience = ExperienceAfterLevelUpItem;
        mateStatsService.ApplyLevel(mate);
        if (mate.RefillAfterLevelUp() is { } entity)
        {
            await owner.MapInstance.SendPacketAsync(entity.GenerateEff(LevelUpEffect));
            await owner.MapInstance.SendPacketAsync(entity.GenerateEff(LevelUpAura));
        }

        await mate.RefreshSheetAsync(owner, partnerSkillCatalog);
        return true;
    }
}

public sealed class PetLevelUpFood(ILevelRequirementService levelRequirementService, ILoyaltyService loyaltyService,
        IMateStatsService mateStatsService, IPartnerSkillCatalog partnerSkillCatalog)
    : LevelUpItem(TeacherItemEffectType.PetLevelUp, MateType.Pet, mateStatsService, partnerSkillCatalog)
{
    protected override Game18NConstString TooHighLevel => Game18NConstString.CannotRaiseMoreWithFood;

    public override bool Is(Item item) => base.Is(item) && item.EffectValue != FullLoyaltyFood.Value;

    protected override bool CanRise(Mate mate, PlayerComponentBundle owner) =>
        levelRequirementService.CanFeedPet(mate.Level, owner.Level);

    protected override Task SayItHelpsAsync(PlayerComponentBundle owner, Mate mate) =>
        owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Yellow, Game18NConstString.YourPetLikeItALot));

    protected override void Rise(Mate mate)
    {
        base.Rise(mate);
        mate.SetLoyalty(Math.Min(mate.Loyalty + loyaltyService.FoodGain, loyaltyService.MaxLoyalty));
    }
}

public sealed class PartnerLevelUpMedicine(ILevelRequirementService levelRequirementService, IMateStatsService mateStatsService,
        IPartnerSkillCatalog partnerSkillCatalog)
    : LevelUpItem(TeacherItemEffectType.PartnerLevelUp, MateType.Partner, mateStatsService, partnerSkillCatalog)
{
    protected override Game18NConstString TooHighLevel => Game18NConstString.CannotRaiseMoreWithMedicine;

    protected override bool CanRise(Mate mate, PlayerComponentBundle owner) =>
        levelRequirementService.CanFeedPartner(mate.Level, owner.Level);

    protected override async Task SayItHelpsAsync(PlayerComponentBundle owner, Mate mate)
    {
        if (mate.Entity is { } entity)
        {
            await owner.MapInstance.SendPacketAsync(entity.GenerateSayi(SayColorType.Default, Game18NConstString.BoostPower));
        }
    }
}
