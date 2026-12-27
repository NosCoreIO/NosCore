//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// Skills reference an effect by id rather than carrying it, so the lookup back from id to Card
// has to live somewhere. The DAOs hand the rows over flat, so they are grouped once at startup.
public interface ICardCatalog
{
    /// <summary>The Card with that id, or null if it does not exist.</summary>
    CardDto? GetCard(short cardId);

    /// <summary>That Card's effects. An empty list if the Card does not exist or has none.</summary>
    IReadOnlyList<BCardDto> GetCardBCards(short cardId);

    /// <summary>The next lower Card of the same family, or null if it is the lowest.</summary>
    CardDto? GetWeakerCard(short cardId);

    /// <summary>The effects an item declares.</summary>
    IReadOnlyList<BCardDto> GetItemBCards(short itemVnum);

    /// <summary>The Card an item grants when used, or null if it grants none.</summary>
    CardDto? GetItemCard(short itemVnum);

    /// <summary>Whether that Card is the one granted by items with that effect.</summary>
    bool IsGrantedBy(short cardId, ItemEffectType effect);

    /// <summary>Whether some piece of equipment keeps that Card on whoever wears it.</summary>
    bool IsGrantedWhileWorn(short cardId);

    /// <summary>The Card a specialist wears with that wing design, or null if the design has none.</summary>
    CardDto? GetSpecialistWingsCard(short design);

    /// <summary>The Card the server applies when that situation arises, or null if none.</summary>
    CardDto? GetTriggeredCard(CardTrigger trigger);

    /// <summary>The Card a weapon shell option can put on what the weapon hits, or null if it inflicts none.</summary>
    CardDto? GetWeaponShellCard(WeaponShellOptionType option);

    /// <summary>The Card whose end opens that skill to its bearer, or null if no card does.</summary>
    short? GetOfferingCard(short skillVnum);

    /// <summary>The Card a rune power puts on its target at that level of the rune, or null if none.</summary>
    CardDto? GetRunePowerCard(RuneType power, byte runeLevel);
}
