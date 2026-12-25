//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.QuestService;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace NosCore.GameObject.Ecs.Components;

public record struct PlayerInventoryComponent(
    Inventory Inventory,
    ConcurrentDictionary<short, CharacterSkill> Skills,
    ConcurrentDictionary<Guid, CharacterQuest> Quests,
    // The Sound Flowers waiting in the quest window, by slot, with the quest each one starts. They do not outlive the session.
    ConcurrentDictionary<byte, short> SoundFlowerOffers,
    List<QuicklistEntryDto> QuicklistEntries,
    List<StaticBonusDto> StaticBonusList,
    List<TitleDto> Titles,
    List<RespawnDto> Respawns);
