//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.InventoryService;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.QuestService.Handlers;

[UsedImplicitly]
public sealed class RequiredQuestHandler(IInventoryService inventoryService) : HandInQuestHandlerBase(inventoryService)
{
    public override QuestType QuestType => QuestType.Required;

    protected override Task OnItemsMissingAsync(PlayerComponentBundle character) =>
        character.SendPacketAsync(character.GenerateSayi(SayColorType.Red, Game18NConstString.InsufficientItemsToDelivery));

    protected override Task OnHandedInAsync(PlayerComponentBundle character, short npcVNum) =>
        character.SendPacketAsync(character.TalkedToLine(npcVNum));
}
