//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.LoyaltyService;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using MateModel = NosCore.GameObject.Services.MateService.Mate;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemType(ItemType.Box)]
    public sealed class NosMateBeadHandler(IMateService mateService,
        IMinilandService minilandService, INpcMonsterCatalog npcMonsters,
        IPartnerSkillCatalog partnerSkillCatalog, IRandomProvider random,
        ILoyaltyService loyaltyService, IMateBlessingService mateBlessingService,
        ITeamPresenceService teamPresence)
    {
        private const byte PartnerSubType = 1;
        private const byte TopStarRating = 6;

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var item = evt.InventoryItem.ItemInstance.Item;
            if (item.ItemSubType > PartnerSubType)
            {
                return;
            }

            var mateType = item.ItemSubType == PartnerSubType ? MateType.Partner : MateType.Pet;
            switch ((BoxItemEffectType)item.Effect)
            {
                case BoxItemEffectType.NosMateBead:
                    await ReleaseAsync(evt, mateType, (short)item.EffectValue, (byte)System.Math.Max(1, (int)item.LevelMinimum), 0, 0, 0,
                        mateType == MateType.Pet ? loyaltyService.MaxLoyalty : loyaltyService.NewMateLoyalty);
                    break;
                case BoxItemEffectType.NosMateHolder when evt.InventoryItem.ItemInstance is BoxInstance { HoldingVNum: > 0 } holder:
                    await ReleaseAsync(evt, mateType, holder.HoldingVNum.Value, System.Math.Max((byte)1, holder.SpLevel),
                        holder.SpDamage, holder.SpDefence, holder.HoldingStarRating, loyaltyService.NewMateLoyalty);
                    break;
                case BoxItemEffectType.NosMateHolder when evt.InventoryItem.ItemInstance is BoxInstance holder:
                    await StoreAsync(evt, mateType, holder);
                    break;
            }
        }

        private async Task StoreAsync(ItemUsedEvent evt, MateType mateType, BoxInstance holder)
        {
            var source = evt.InventoryItem;
            var owner = evt.ClientSession.Character;
            // The client names the NosMate the player has selected as the target of the item.
            if (evt.Packet.VisualType != VisualType.Npc
                || !owner.Mates.TryGetValue(evt.Packet.VisualId, out var mate)
                || mate.MateType != mateType)
            {
                await SendAsync(owner, Game18NConstString.CanNotPutNosmateInBead);
                return;
            }

            if (mateType == MateType.Pet && holder.Item.HoldsOnlyTopStarPets != (mate.StarRating >= TopStarRating))
            {
                await SendAsync(owner, holder.Item.HoldsOnlyTopStarPets
                    ? Game18NConstString.CanOnlyContainSixStarPets
                    : Game18NConstString.BeadCannotContainSixStarPet);
                return;
            }

            if (mate.EquipmentPocket is { } pocket && owner.Inventory.Values.Any(s => s.Type == pocket))
            {
                await SendAsync(owner, Game18NConstString.DisarmPetToBeadHim);
                return;
            }

            if (evt.Packet.Mode == 0)
            {
                await owner.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = new UseItemPacket
                    {
                        VisualType = VisualType.Npc,
                        VisualId = mate.MateTransportId,
                        Type = source.Type.ToPocketType(),
                        Slot = source.Slot,
                        Mode = 1,
                        Parameter = 0
                    },
                    Question = mateType == MateType.Pet ? Game18NConstString.AskPutNosmateInBead
                        : mate.Skin != 0 ? Game18NConstString.AskPartnerInBead
                        : Game18NConstString.AskPutPartnerToBead
                });
                return;
            }

            var (vnum, level, attack, defence, starRating) = ((short)mate.VNum, mate.Level, mate.Attack, mate.Defence, mate.StarRating);
            if (!await mateService.ReleaseAsync(owner, mate))
            {
                return;
            }

            await mateBlessingService.EndAsync(owner, mate);
            holder.HoldingVNum = vnum;
            holder.SpLevel = level;
            holder.SpDamage = attack;
            holder.SpDefence = defence;
            holder.HoldingStarRating = starRating;

            await owner.SendPacketAsync(source.GeneratePocketChange(source.Type.ToPocketType(), source.Slot));
            await owner.SendPacketsAsync(owner.GenerateMateRoster(partnerSkillCatalog));
            await teamPresence.ShowTeamAsync(owner);
            await SendAsync(owner, mateType == MateType.Partner ? Game18NConstString.PartnerIsNowInBead : Game18NConstString.PetIsNowInBead);
        }

        private async Task ReleaseAsync(ItemUsedEvent evt, MateType mateType, short monsterVNum, byte level, byte attack, byte defence,
            byte starRating, short loyalty)
        {
            var source = evt.InventoryItem;
            var session = evt.ClientSession;
            var owner = session.Character;
            if (evt.Packet.Mode == 0)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = owner.GenerateUseItem(source.Type.ToPocketType(), source.Slot, 1, 0),
                    Question = mateType == MateType.Partner
                        ? Game18NConstString.AskRemovePartnerFromBead
                        : Game18NConstString.AskRemovePetFromBead
                });
                return;
            }

            if (minilandService.GetMinilandFromMapInstanceId(owner.MapInstance.MapInstanceId)?.OwnerId != owner.CharacterId)
            {
                await SendAsync(owner, Game18NConstString.MinilandOnly);
                return;
            }

            if (mateType == MateType.Pet ? !owner.HasFreePetSlot() : !owner.HasFreePartnerSlot())
            {
                await SendAsync(owner, mateType == MateType.Pet ? Game18NConstString.MaxPets : Game18NConstString.MaximumPartnerSlots);
                return;
            }

            if (npcMonsters.GetNpcMonster(monsterVNum) is not { } monster
                || !owner.Inventory.TryConsume(source, 1))
            {
                return;
            }

            var mate = mateService.Adopt(new MateDto
            {
                CharacterId = owner.CharacterId,
                VNum = (short)monster.NpcMonsterVNum,
                MateType = mateType,
                Level = level,
                Attack = attack,
                Defence = defence,
                StarRating = starRating,
                Loyalty = loyalty,
                Hp = monster.MaxHp,
                Mp = monster.MaxMp,
                IsTeamMember = false
            }, monster, owner.Mates.Values, owner.Inventory, owner.Family?.MateHpPercent ?? 0);
            owner.Mates[mate.MateTransportId] = mate;
            var (x, y) = MatePlacement.MinilandSpot(mate, owner.MapInstance.Map, random);
            await mate.SpawnAsync(owner, owner.MapInstance, x, y, partnerSkillCatalog);

            await session.SendPacketAsync(owner.Inventory.LoadBySlotAndType(source.Slot, source.Type)
                .GeneratePocketChange(source.Type.ToPocketType(), source.Slot));
            await session.SendPacketsAsync(owner.GenerateMateRoster(partnerSkillCatalog));
            await session.SendPacketAsync(owner.GenerateSayi(SayColorType.Yellow, Game18NConstString.SomeoneJoinGroup, 8, mate.VNum));
            await session.SendPacketAsync(I18NPackets.Infoi(mateType == MateType.Partner
                ? Game18NConstString.PartnerOutOfBead
                : Game18NConstString.PetOutOfBead));
        }

        private static Task SendAsync(PlayerComponentBundle owner, Game18NConstString message) =>
            owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message));
    }
}
