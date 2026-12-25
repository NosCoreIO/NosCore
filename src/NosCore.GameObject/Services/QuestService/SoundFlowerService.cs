//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Mapping;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService;

public sealed class SoundFlowerService(IQuestService questService, List<QuestDto> quests, IQuestCatalog questCatalog,
    IRandomProvider random) : ISoundFlowerService
{
    public async Task<bool> StartFlowerQuestAsync(PlayerComponentBundle character)
    {
        var pool = quests.Where(q => q.QuestType == QuestType.FlowerQuest).ToList();
        if (pool.Count == 0)
        {
            return false;
        }

        var quest = pool[random.Next(0, pool.Count)];
        return await questService.AddQuestAsync(character, QuestActionType.Achieve, quest.QuestId);
    }

    public async Task OfferFlowerQuestAsync(PlayerComponentBundle character)
    {
        var offers = character.SoundFlowerOffers;
        if (CharacterQuest.FreeOfferSlot(character.Quests.Values, offers.Keys) is not { } slot)
        {
            return;
        }

        var level = character.Level;
        var held = character.Quests.Values.Where(q => q.CompletedOn == null).Select(q => q.QuestId).Concat(offers.Values).ToHashSet();
        var pool = quests.Where(q => q.IsSoundFlowerOffer && q.LevelMin <= level && q.LevelMax >= level && !held.Contains(q.QuestId)).ToList();
        if (pool.Count == 0 || !offers.TryAdd(slot, pool[random.Next(0, pool.Count)].QuestId))
        {
            return;
        }

        await character.SendPacketAsync(character.GenerateQuestPacket());
    }

    public async Task OpenOfferedFlowerAsync(PlayerComponentBundle character, int slot)
    {
        if (slot is < byte.MinValue or > byte.MaxValue
            || !character.SoundFlowerOffers.TryRemove((byte)slot, out var questId)
            || questCatalog.GetQuest(questId) is not { } questDto)
        {
            return;
        }

        var quest = new Quest { QuestObjectives = questCatalog.GetObjectives(questId).ToList() };
        GameObjectMapper.CopyTo(questDto, quest);
        var opened = new CharacterQuest
        {
            CharacterId = character.VisualId,
            Id = Guid.NewGuid(),
            Quest = quest,
            QuestId = questId,
            Slot = (byte)slot
        };
        opened.RollAmounts(random);
        character.Quests.TryAdd(opened.Id, opened);
        await character.SendPacketAsync(opened.GenerateQstiPacket(true));
    }
}
