//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Map;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.ShopService;
using Riok.Mapperly.Abstractions;

namespace NosCore.GameObject.Mapping;

// Builds game objects from the rows they extend, and copies rows. Every column of the row is
// copied, so a game object built here starts with exactly what was loaded; a member the game
// object adds keeps its default. A game object with required members is created by the caller
// and filled with CopyTo.
[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Source, UseDeepCloning = true)]
public static partial class GameObjectMapper
{
    // Nothing writes to a map's grid or to a loaded text, so the copies share them with their row.
    private static byte[] Share(byte[] grid) => grid;

    private static I18NString Share(I18NString text) => text;

    public static partial Map.Map ToMap(MapDto row);

    public static partial Portal ToPortal(PortalDto row);

    public static partial Shop ToShop(ShopDto row);

    public static partial Recipe ToRecipe(RecipeDto row);

    public static partial Miniland ToMiniland(MinilandDto row);

    public static partial MapDesignObject ToMapDesignObject(MinilandObjectDto row);

    public static partial ScriptedInstance ToScriptedInstance(ScriptedInstanceDto row);

    public static partial Family ToFamily(FamilyDto row);

    public static partial Services.ItemGenerationService.Item.Item ToItem(ItemDto row);

    public static partial void CopyTo(MateDto row, MateDto target);

    public static partial void CopyTo(QuestDto row, QuestDto target);

    public static partial void CopyTo(CharacterQuestDto row, CharacterQuestDto target);

    public static partial void CopyTo(CharacterSkillDto row, CharacterSkillDto target);

    public static partial void CopyTo(ShopItemDto row, ShopItemDto target);

    public static partial void CopyTo(ShopSkillDto row, ShopSkillDto target);

    // A row passed as a game object is copied as the row alone.
    public static partial MateDto ToMateDto(MateDto row);

    public static partial NpcMonsterDto ToNpcMonsterDto(NpcMonsterDto row);

    public static partial MailDto ToMailDto(MailDto row);

    public static partial FamilyDto ToFamilyDto(FamilyDto row);

    public static partial CharacterSkillDto ToCharacterSkillDto(CharacterSkillDto row);

    // Every item, row or game object, extends ItemInstanceDto; the copy keeps only its columns.
    public static ItemInstanceDto ToItemInstanceDto(IItemInstanceDto row) => row is ItemInstanceDto item
        ? CopyAsItemInstanceDto(item)
        : throw new System.ArgumentException($"{row.GetType().Name} is not an item instance row");

    private static partial ItemInstanceDto CopyAsItemInstanceDto(ItemInstanceDto row);

    // The copy keeps the row's own kind of item.
    [MapDerivedType<BoxInstanceDto, BoxInstanceDto>]
    [MapDerivedType<SpecialistInstanceDto, SpecialistInstanceDto>]
    [MapDerivedType<WearableInstanceDto, WearableInstanceDto>]
    [MapDerivedType<UsableInstanceDto, UsableInstanceDto>]
    [MapDerivedType<ItemInstanceDto, ItemInstanceDto>]
    public static partial IItemInstanceDto CopyItemInstance(IItemInstanceDto row);

    public static void CopyTo(IItemInstanceDto row, IItemInstance target)
    {
        switch (row, target)
        {
            case (BoxInstanceDto box, BoxInstanceDto boxTarget):
                CopyTo(box, boxTarget);
                break;
            case (SpecialistInstanceDto specialist, SpecialistInstanceDto specialistTarget):
                CopyTo(specialist, specialistTarget);
                break;
            case (WearableInstanceDto wearable, WearableInstanceDto wearableTarget):
                CopyTo(wearable, wearableTarget);
                break;
            case (UsableInstanceDto usable, UsableInstanceDto usableTarget):
                CopyTo(usable, usableTarget);
                break;
            case (ItemInstanceDto item, ItemInstanceDto itemTarget):
                CopyTo(item, itemTarget);
                break;
            default:
                throw new System.ArgumentException($"{row.GetType().Name} cannot be copied into {target.GetType().Name}");
        }
    }

    private static partial void CopyTo(BoxInstanceDto row, BoxInstanceDto target);

    private static partial void CopyTo(SpecialistInstanceDto row, SpecialistInstanceDto target);

    private static partial void CopyTo(WearableInstanceDto row, WearableInstanceDto target);

    private static partial void CopyTo(UsableInstanceDto row, UsableInstanceDto target);

    private static partial void CopyTo(ItemInstanceDto row, ItemInstanceDto target);
}
