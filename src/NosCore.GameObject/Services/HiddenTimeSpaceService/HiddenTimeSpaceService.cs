//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Networking;
using NosCore.Shared.Enumerations;
using NosCore.Shared.Helpers;

namespace NosCore.GameObject.Services.HiddenTimeSpaceService;

public sealed class HiddenTimeSpaceService(IInventoryService inventoryService, IItemCatalog itemCatalog, INpcMonsterCatalog npcMonsters,
    ITimeSpaceEntryService timeSpaceEntryService, IQuestService questService, IRandomProvider random) : IHiddenTimeSpaceService
{
    // A search this close to the energy field finds it.
    private const double FindingRange = 5;
    private const int FindsQuestPlaces = 1;
    private const int CellAttempts = 100;
    // The stone stands a step or two from its owner, who asks it from there.
    private const int StoneReach = 3;

    private const int SearchEffect = 820;
    private const int FoundEffect = 6008;
    private const ushort FoundGroundEffect = 821;
    private const string FoundGroundId = "9995";
    private const ushort StoneGroundEffect = 822;
    private const ushort EnteredGroundEffect = 823;
    private const string EnteredGroundId = "9999";
    private const short StoneDialog = 10002;
    private const byte StoneDirection = 2;

    public bool CanSearch(PlayerComponentBundle searcher, ItemDto rod) =>
        rod.Effect == ItemEffectType.DowsingRod && searcher.MapInstance.Kind.IsOpenWorld
        && (Stones(searcher.MapInstance.Map.MapId).Any() || HiddenPlaceQuest(searcher, rod) != null);

    public async Task SearchAsync(ClientSession session)
    {
        var searcher = session.Character;
        var rod = searcher.Inventory.Values
            .FirstOrDefault(s => CanSearch(searcher, s.ItemInstance.Item));
        if (rod == null)
        {
            return;
        }

        if (!searcher.HasEnergyField)
        {
            if (searcher.MapInstance.Map.RandomWalkableCell(random, CellAttempts) is not { } cell)
            {
                return;
            }

            searcher.EnergyFieldX = cell.X;
            searcher.EnergyFieldY = cell.Y;
            searcher.HasEnergyField = true;
        }

        var quest = HiddenPlaceQuest(searcher, rod.ItemInstance.Item);
        await searcher.UseUpOneAsync(inventoryService, rod);
        var x = searcher.EnergyFieldX;
        var y = searcher.EnergyFieldY;
        var dx = x - searcher.PositionX;
        var dy = y - searcher.PositionY;
        var packets = new List<IPacket> { searcher.GenerateEff(SearchEffect) };
        var found = Math.Sqrt(dx * dx + dy * dy) <= FindingRange;
        if (found)
        {
            // The next quest hides its own place, so its search starts over.
            searcher.HasEnergyField = quest == null;
            searcher.EnergyFieldFound = quest == null;
            packets.Add(searcher.GenerateSayi(SayColorType.Yellow, Game18NConstString.DiscoveredEnergyField));
            packets.Add(searcher.GenerateEff(FoundEffect));
            packets.Add(new GroundEffectPacket { Effect = FoundGroundEffect, XYCoordinates = FoundGroundId, MapX = (ushort)x, MapY = (ushort)y });
            packets.Add(I18NPackets.Msgi(MessageType.Default, Game18NConstString.DiscoveredEnergyField));
        }
        else
        {
            packets.Add(new HidnPacket
            {
                Angle = HundredthsAngle.FromRadians(Math.Atan2(dy, dx)),
                PositionX = searcher.PositionX,
                PositionY = searcher.PositionY
            });
        }

        await session.SendPacketsAsync(packets);
        await searcher.MapInstance.SendPacketAsync(new GuriPacket
        {
            Type = GuriPacketType.CharacterAnimation,
            Argument = (uint)VisualType.Player,
            EntityId = searcher.CharacterId,
            Value = 0,
            SecondValue = 0
        });
        if (found && quest != null)
        {
            await questService.CompleteQuestAsync(searcher, quest);
        }
    }

    public bool CanRaise(PlayerComponentBundle owner, ItemDto stone) =>
        owner is { EnergyFieldFound: true, MapInstance.Kind.IsOpenWorld: true }
        && stone.Effect == ItemEffectType.HiddenTimeSpaceStone && stone.HiddenTimeSpaceMapId == owner.MapInstance.Map.MapId;

    public async Task RaiseAsync(ClientSession session, ItemDto stone, IEnumerable<RecipeItemDto> materials)
    {
        var owner = session.Character;
        // Every hidden stone's data names the NPC it rises as by the same number as its effect.
        if (!CanRaise(owner, stone) || npcMonsters.GetNpcMonster((int)stone.Effect) is not { } stoneNpc)
        {
            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantUseIt));
            return;
        }

        var x = owner.EnergyFieldX;
        var y = owner.EnergyFieldY;
        owner.EnergyFieldFound = false;
        var map = owner.MapInstance;
        var npc = map.PlaceNpc(stoneNpc, x, y);
        npc.Dialog = StoneDialog;
        npc.Direction = StoneDirection;
        npc.World.SetComponent(npc.Entity, new HiddenTimeSpaceStoneComponent(stone.VNum, owner.CharacterId, owner.Name));
        await map.SendPacketsAsync([
            npc.GenerateIn(),
            new GroundEffectPacket { Effect = StoneGroundEffect, XYCoordinates = npc.VisualId.ToString(), MapX = (ushort)x, MapY = (ushort)y }
        ]);

        var packets = new List<IPacket>();
        foreach (var material in materials)
        {
            packets.AddRange(inventoryService.RemoveItemAmountByVNum(owner, material.ItemVNum, material.Amount));
        }

        packets.Add(I18NPackets.Msgi(MessageType.Default, Game18NConstString.TimeSpaceStoneCreated));
        packets.Add(new ShopEndPacket { Type = ShopEndPacketType.PersonalShop });
        await session.SendPacketsAsync(packets);
    }

    public async Task<bool> TryRequestAsync(ClientSession session, TreqPacket packet)
    {
        var character = session.Character;
        var stone = character.MapInstance.FindNpc(npc => npc.HiddenStoneVNum != 0
            && npc.PositionX == packet.X && npc.PositionY == packet.Y);
        if (stone is not { } found)
        {
            return false;
        }

        if (found.HiddenStoneOwnerId != character.CharacterId
            || Math.Abs(character.PositionX - found.PositionX) > StoneReach
            || Math.Abs(character.PositionY - found.PositionY) > StoneReach
            || itemCatalog.GetItem(found.HiddenStoneVNum) is not { } item)
        {
            return true;
        }

        var entrance = new ScriptedInstance
        {
            MapId = character.MapInstance.Map.MapId,
            PositionX = found.PositionX,
            PositionY = found.PositionY,
            Type = ScriptedInstanceType.TimeSpace,
            TimeSpaceId = (short)item.EffectValue,
            Script = $"timespace-{item.EffectValue:00}"
        };
        if (packet.StartPress != true)
        {
            await timeSpaceEntryService.ShowAsync(session, entrance, offerToJoin: false);
            return true;
        }

        await timeSpaceEntryService.EnterAsync(session, entrance, onEntering: () => TakeDownAsync(session, found));
        return true;
    }

    private static async Task TakeDownAsync(ClientSession session, NpcComponentBundle stone)
    {
        var map = stone.MapInstance;
        var x = (ushort)stone.PositionX;
        var y = (ushort)stone.PositionY;
        var visualId = stone.VisualId;
        await session.SendPacketsAsync([
            session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.DowsingDataResetExplorationCompleted),
            new GroundEffectPacket { Effect = StoneGroundEffect, XYCoordinates = visualId.ToString(), MapX = x, MapY = y, IsRemoval = true },
            new GroundEffectPacket { Effect = EnteredGroundEffect, XYCoordinates = EnteredGroundId, MapX = x, MapY = y }
        ]);
        if (map.RemoveNpc(stone))
        {
            await map.SendPacketAsync(new OutPacket { VisualType = VisualType.Npc, VisualId = visualId });
        }
    }

    private static CharacterQuest? HiddenPlaceQuest(PlayerComponentBundle searcher, ItemDto rod) =>
        rod.EffectValue == FindsQuestPlaces
            ? searcher.Quests.Values.FirstOrDefault(q => q.ObjectivesCompletedOn == null && q.CompletedOn == null
                && q.Quest.HidesItsPlace && q.Quest.TargetMap == searcher.MapInstance.Map.MapId)
            : null;

    private IEnumerable<ItemDto> Stones(short mapId) =>
        itemCatalog.GetItemsWithEffect(ItemEffectType.HiddenTimeSpaceStone).Where(s => s.HiddenTimeSpaceMapId == mapId);
}
