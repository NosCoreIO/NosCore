//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

/// <summary>
/// Tables built once at startup, on the same model as <see cref="NpcCombatCatalog"/>:
/// NosCore.Data keeps its navigation collections internal, so the rows arrive flat from the
/// DAOs and are grouped here.
/// </summary>
public sealed class CardCatalog : ICardCatalog, ISingletonService
{
    private static readonly IReadOnlyList<BCardDto> EmptyBCards = Array.Empty<BCardDto>();

    private readonly IReadOnlyDictionary<short, CardDto> _cards;
    private readonly IReadOnlyDictionary<short, IReadOnlyList<BCardDto>> _bcardsByCard;
    private readonly IReadOnlyDictionary<short, IReadOnlyList<BCardDto>> _bcardsByItem;
    private readonly IReadOnlyDictionary<int, short> _offeringCardBySkill;
    private readonly HashSet<(short CardId, ItemEffectType Effect)> _grants;
    private readonly HashSet<short> _wornCards;
    private readonly IReadOnlyDictionary<CardTrigger, CardDto> _triggered;
    private readonly IReadOnlyDictionary<WeaponShellOptionType, CardDto> _weaponShellCards;
    private readonly IReadOnlyDictionary<int, short> _wingCardByDesign;
    private readonly IReadOnlyDictionary<(RuneType Power, byte Level), CardDto> _runePowers;

    public CardCatalog(List<CardDto> cards, List<BCardDto> bCards, List<ItemDto> items)
    {
        // Duplicate cards should not exist, but a database imported twice does happen: keep
        // the first and carry on rather than bringing the startup down.
        _cards = cards
            .GroupBy(c => c.CardId)
            .ToDictionary(g => g.Key, g => g.First());

        _bcardsByCard = bCards
            .Where(b => b.CardId.HasValue)
            .GroupBy(b => b.CardId.GetValueOrDefault())
            .ToDictionary(g => g.Key, g => (IReadOnlyList<BCardDto>)g.ToArray());

        _offeringCardBySkill = _bcardsByCard
            .SelectMany(c => c.Value, (c, line) => (Card: c.Key, Line: line))
            .Where(c => c.Line.Effect() == BCardEffect.MeditationSkillCausingChance)
            .GroupBy(c => c.Line.SecondData)
            .ToDictionary(g => g.Key, g => g.First().Card);

        _bcardsByItem = bCards
            .Where(b => b.ItemVNum.HasValue)
            .GroupBy(b => b.ItemVNum.GetValueOrDefault())
            .ToDictionary(g => g.Key, g => (IReadOnlyList<BCardDto>)g.ToArray());

        _grants = items
            .Where(i => i.Effect != ItemEffectType.NoEffect)
            .Select(i => (Card: GrantedCardId(i.VNum), i.Effect))
            .Where(g => g.Card.HasValue)
            .Select(g => (g.Card.GetValueOrDefault(), g.Effect))
            .ToHashSet();

        _wornCards = bCards
            .Where(b => b.ItemVNum.HasValue && b.Effect() == BCardEffect.GuaranteedBuffOnOwnerOnly)
            .Select(b => (short)b.FirstData)
            .ToHashSet();

        _triggered = _cards.Values
            .Where(c => c.Trigger != CardTrigger.None)
            .GroupBy(c => c.Trigger)
            .ToDictionary(g => g.Key, g => g.First());

        _weaponShellCards = _cards.Values
            .Where(c => c.WeaponShellOption.HasValue)
            .GroupBy(c => c.WeaponShellOption.GetValueOrDefault())
            .ToDictionary(g => g.Key, g => g.First());

        _runePowers = _cards.Values
            .Where(c => c is { RunePower: not null, RunePowerLevel: not null })
            .GroupBy(c => (c.RunePower.GetValueOrDefault(), c.RunePowerLevel.GetValueOrDefault()))
            .ToDictionary(g => g.Key, g => g.First());

        _wingCardByDesign = items
            .Where(i => i.Effect == ItemEffectType.ChangeSpecialistWings)
            .Select(i => (Design: i.EffectValue, Card: GrantedCardId(i.VNum)))
            .Where(w => w.Card.HasValue)
            .GroupBy(w => w.Design)
            .ToDictionary(g => g.Key, g => g.First().Card.GetValueOrDefault());
    }

    public CardDto? GetCard(short cardId) => _cards.GetValueOrDefault(cardId);

    public IReadOnlyList<BCardDto> GetCardBCards(short cardId) =>
        _bcardsByCard.TryGetValue(cardId, out var list) ? list : EmptyBCards;

    public CardDto? GetWeakerCard(short cardId) => GetCard(cardId) is { GroupId: not 0 } card
        ? _cards.Values.Where(c => c.GroupId == card.GroupId && c.Level < card.Level).MaxBy(c => c.Level)
        : null;

    public IReadOnlyList<BCardDto> GetItemBCards(short itemVnum) =>
        _bcardsByItem.TryGetValue(itemVnum, out var list) ? list : EmptyBCards;

    public CardDto? GetItemCard(short itemVnum) =>
        GrantedCardId(itemVnum) is { } cardId ? GetCard(cardId) : null;

    public bool IsGrantedBy(short cardId, ItemEffectType effect) => _grants.Contains((cardId, effect));

    public bool IsGrantedWhileWorn(short cardId) => _wornCards.Contains(cardId);

    public CardDto? GetSpecialistWingsCard(short design) =>
        _wingCardByDesign.TryGetValue(design, out var cardId) ? GetCard(cardId) : null;

    public CardDto? GetTriggeredCard(CardTrigger trigger) => _triggered.GetValueOrDefault(trigger);

    public CardDto? GetWeaponShellCard(WeaponShellOptionType option) => _weaponShellCards.GetValueOrDefault(option);

    public short? GetOfferingCard(short skillVnum) =>
        _offeringCardBySkill.TryGetValue(skillVnum, out var cardId) ? cardId : null;

    public CardDto? GetRunePowerCard(RuneType power, byte runeLevel) => _runePowers.GetValueOrDefault((power, runeLevel));

    private short? GrantedCardId(short itemVnum) =>
        (short?)GetItemBCards(itemVnum).FirstOrDefault(b => b.Type == BCardType.CardType.Buff)?.SecondData;
}
