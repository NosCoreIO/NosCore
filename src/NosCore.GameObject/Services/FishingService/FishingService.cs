//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.FishingService;

// How often a cast stays without a bite, how soon a fish bites and how often the line breaks are not known: every
// cast has a bite at a random moment, the fish stays on until the time is up, and the line holds.
public sealed class FishingService(IFishingCatalog catalog, INpcCombatCatalog skillCards, ICardCatalog cards, IBuffService buffService,
    IHeldEffectService heldEffects, IRandomProvider random, IClock clock, IItemDeliveryService itemDelivery,
    IItemGenerationService itemGeneration, IExperienceProgressionService experience, IQuestService questService,
    IParcelPostService parcelPost, ISessionRegistry sessionRegistry, IInventoryService inventoryService) : IFishingService, ISingletonService
{
    private const short FishingLine = 2615;
    private const short CovertFishing = 970;
    private const short AnglersBible = 2485;
    private const short ChampionAngler = 9408;

    private const uint RodAtRest = 0;
    private const uint RodBent = 30;
    private const uint RodBentHard = 31;

    private const int CertainChance = 100_000;
    private const short MostFishAtOnce = 2;
    private const byte PlayerNameArgument = 1;
    private const byte ItemNameArgument = 2;
    private const byte TwoNumbersArgument = 9;

    public async Task<bool> RefusesAsync(PlayerComponentBundle character, SkillDto skill)
    {
        if (Refusal(character, skill) is not { } refusal)
        {
            return false;
        }

        await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, refusal));
        return true;
    }

    private Game18NConstString? Refusal(PlayerComponentBundle character, SkillDto skill)
    {
        switch (skill.Trigger)
        {
            case SkillTrigger.ReelIn:
                return character.CastLine is { IsReelingIn: false } ? null : Game18NConstString.OnlyAvailableWhileFishing;
            case SkillTrigger.CastLine when character.CastLine != null:
                return Game18NConstString.AlreadyFishing;
            case SkillTrigger.CastLine:
                return GroundUnder(character) is not { } ground ? Game18NConstString.CanNotFishHere
                    : SpecialistLevel(character) < ground.LevelMinimum ? Game18NConstString.FishingLevelTooLow
                    : character.Inventory.CountItem(skill.ItemVNum) < 1 ? Game18NConstString.NoBaitForFishing
                    : character.Inventory.CountItem(FishingLine) < 1 ? Game18NConstString.NoFishingLine
                    : !HasRoomForEveryFish(character, ground) ? Game18NConstString.NotEnoughSpace
                    : null;
            default:
                return skill.SkillVNum == CovertFishing && GroundUnder(character) == null ? Game18NConstString.CanNotFishHere : null;
        }
    }

    // The cast uses up the bait and the line, so it waits until whatever bites can be kept.
    private bool HasRoomForEveryFish(PlayerComponentBundle character, FishingGroundDto ground) => catalog.FishOf(ground.FishingGroundId)
        .All(row => inventoryService.HasRoomFor(character, itemGeneration.Create(row.Fish.ItemVNum, MostFishAtOnce)));

    public async Task<bool> CastAsync(PlayerComponentBundle character, SkillDto? skill, Func<Task<bool>> cast)
    {
        switch (skill?.Trigger)
        {
            case SkillTrigger.CastLine:
                if (!await cast())
                {
                    return false;
                }

                PutLineOut(character, skill);
                return true;

            case SkillTrigger.ReelIn when character.CastLine is { } line:
                character.CastLine = line with { IsReelingIn = true };
                if (!await cast())
                {
                    character.CastLine = line;
                    return false;
                }

                await ReelInAsync(character, line);
                return true;

            default:
                return await cast();
        }
    }

    public async Task TickAsync(PlayerComponentBundle character, Instant now)
    {
        if (character.CastLine is not { IsReelingIn: false } line)
        {
            return;
        }

        if (!character.IsAlive || !character.UseSp || (character.PositionX, character.PositionY) != (line.X, line.Y)
            || GroundUnder(character)?.FishingGroundId != line.Ground.FishingGroundId)
        {
            await TakeLineInAsync(character, line);
            return;
        }

        if (now >= line.EndsAt)
        {
            await TakeLineInAsync(character, line);
            await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow,
                line.Hooked == null ? Game18NConstString.FishingTimeIsUp : Game18NConstString.FishAitBait));
            return;
        }

        if (line.Hooked == null && now >= line.BitesAt && PickFish(character, line) is { } fish)
        {
            character.CastLine = line with { Hooked = fish };
            await ShowRodAsync(character, fish.IsLegendary ? RodBentHard : RodBent);
        }
    }

    private void PutLineOut(PlayerComponentBundle character, SkillDto skill)
    {
        var effects = skillCards.GetSkillBCards(skill.SkillVNum);
        if (GroundUnder(character) is not { } ground
            || effects.FirstOrDefault(card => card.Effect() == BCardEffect.BuffChanceCausing) is not { } fishing
            || cards.GetCard((short)fishing.SecondData) is not { } card)
        {
            return;
        }

        var now = clock.GetCurrentInstant();
        var time = Duration.FromMilliseconds(card.Duration * 100L);
        character.CastLine = new CastLine(ground, character.PositionX, character.PositionY, card.CardId,
            now + Duration.FromMilliseconds(random.Next(0, (int)time.TotalMilliseconds)), now + time, effects);
    }

    private async Task ReelInAsync(PlayerComponentBundle character, CastLine line)
    {
        await TakeLineInAsync(character, line);
        if (line.Hooked is not { } fish)
        {
            await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.BadLuck));
            return;
        }

        var amount = (short)(random.RollsPercent(Total(character, line, BCardEffect.ExtraFishChance)) ? MostFishAtOnce : 1);
        if (!await itemDelivery.OfferAsync(character, itemGeneration.Create(fish.ItemVNum, amount)))
        {
            return;
        }

        var size = RollSize(character, line, fish);
        await LogCatchAsync(character, line.Ground, fish, amount, size);
        await questService.OnFishCaughtAsync(character, fish.ItemVNum, size);
        foreach (var extra in catalog.ExtrasOf(line.Ground.FishingGroundId).Where(extra => random.Next(0, CertainChance) < extra.Chance))
        {
            await itemDelivery.GiveAsync(character, itemGeneration.Create(extra.ItemVNum, 1));
        }

        if (SpecialistLevel(character) < line.Ground.LevelMaximum)
        {
            var percent = 100 + Total(character, line, BCardEffect.FishingFishingExperienceIncreased)
                - Total(character, line, BCardEffect.FishingFishingExperienceReduced);
            await experience.AddExperienceAsync(character, 0, 0, 0, fish.JobExperience * (long)Math.Max(0, percent) / 100, 0);
        }
    }

    private async Task LogCatchAsync(PlayerComponentBundle character, FishingGroundDto ground, FishDto fish, short amount, short size)
    {
        var log = character.CaughtFish ?? ImmutableDictionary<short, CaughtFish>.Empty;
        var earlier = log.GetValueOrDefault(fish.ItemVNum);
        log = log.SetItem(fish.ItemVNum, new CaughtFish(fish.LogIndex, (earlier?.Amount ?? 0) + amount, Math.Max(earlier?.BiggestSize ?? 0, size)));
        character.CaughtFish = log;
        await character.SendPacketAsync(character.GenerateFishLog());
        if (earlier != null)
        {
            if (size > earlier.BiggestSize)
            {
                await SayAsync(Game18NConstString.CaughtBiggerFish, ItemNameArgument, fish.ItemVNum);
            }

            return;
        }

        await SayAsync(Game18NConstString.CaughtFishFirstTime, ItemNameArgument, fish.ItemVNum);
        // A fish can be the last one missing from several grounds at once.
        foreach (var completed in catalog.Grounds.Where(g => HoldsAllOf(g) && FishVNums(g).Contains(fish.ItemVNum)))
        {
            await SayAsync(Game18NConstString.CaughtAllFish, TwoNumbersArgument, completed.LevelMinimum, completed.LevelMaximum);
            await PostAsync(completed.TitleVNum);
        }

        if (catalog.Grounds.All(HoldsAllOf))
        {
            await SayAsync(Game18NConstString.EncyclopediaOfFishComplete);
            await PostAsync(ChampionAngler);
            await PostAsync(AnglersBible);
            await sessionRegistry.BroadcastPacketAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.MasterAngler,
                PlayerNameArgument, character.Name));
            await sessionRegistry.BroadcastPacketAsync(character.GenerateSayi2(SayColorType.Yellow, Game18NConstString.MasterAngler,
                PlayerNameArgument, character.Name));
        }

        Task PostAsync(short reward) => parcelPost.SendAsync(character, itemGeneration.Create(reward, 1), 1);

        IEnumerable<short> FishVNums(FishingGroundDto g) => catalog.FishOf(g.FishingGroundId).Select(row => row.Fish.ItemVNum);

        bool HoldsAllOf(FishingGroundDto g) => FishVNums(g).All(log.ContainsKey);

        Task SayAsync(Game18NConstString message, byte? argumentType = null, params object[] arguments) =>
            character.SendPacketAsync(argumentType is { } type
                ? character.GenerateSayi(SayColorType.Green, message, type, arguments)
                : character.GenerateSayi(SayColorType.Green, message));
    }

    private FishDto? PickFish(PlayerComponentBundle character, CastLine line)
    {
        var rare = 100 + Total(character, line, BCardEffect.RareFishChance) - Total(character, line, BCardEffect.RareFishChanceNegated);
        var fish = catalog.FishOf(line.Ground.FishingGroundId)
            .Select(row => (row.Fish, Weight: row.Chance * (row.Fish.IsLegendary ? Math.Max(0, rare) : 100) / 100)).ToList();
        var roll = random.Next(0, Math.Max(1, fish.Sum(row => row.Weight)));
        foreach (var (candidate, weight) in fish)
        {
            if (roll < weight)
            {
                return candidate;
            }

            roll -= weight;
        }

        return null;
    }

    // Each effect that makes the fish bigger or smaller rolls its own chance and names how much, in percent.
    private short RollSize(PlayerComponentBundle character, CastLine line, FishDto fish)
    {
        var percent = 100;
        foreach (var effect in Effects(character, line))
        {
            percent += effect.Effect() switch
            {
                BCardEffect.FishingFishSizeIncreasedChance when random.RollsPercent(effect.FirstData) => effect.SecondData,
                BCardEffect.FishingFishSizeReducedChance when random.RollsPercent(Math.Abs(effect.FirstData)) => -effect.SecondData,
                _ => 0,
            };
        }

        return (short)(random.Next(fish.MinimumSize, fish.MaximumSize + 1) * Math.Max(0, percent) / 100);
    }

    private IEnumerable<BCardDto> Effects(PlayerComponentBundle character, CastLine line) =>
        heldEffects.Of(character).Concat(line.SkillEffects);

    private int Total(PlayerComponentBundle character, CastLine line, BCardEffect effect) =>
        Effects(character, line).Where(card => card.Effect() == effect).Sum(card => Math.Abs(card.FirstData));

    private async Task TakeLineInAsync(PlayerComponentBundle character, CastLine line)
    {
        character.CastLine = null;
        await buffService.RemoveAsync(character, line.CardId);
        await ShowRodAsync(character, RodAtRest);
    }

    private static Task ShowRodAsync(PlayerComponentBundle character, uint pose) => character.MapInstance.SendPacketAsync(new GuriPacket
    {
        Type = GuriPacketType.CharacterAnimation,
        Argument = (uint)VisualType.Player,
        EntityId = character.VisualId,
        Value = pose,
    });

    private static byte SpecialistLevel(PlayerComponentBundle character) =>
        (character.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance as SpecialistInstance)?.SpLevel ?? 0;

    private FishingGroundDto? GroundUnder(PlayerComponentBundle character) => character.MapInstance is { Kind.IsOpenWorld: true } map
        ? catalog.FindGround(map.Map.MapId, character.PositionX, character.PositionY)
        : null;
}
