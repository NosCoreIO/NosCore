//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Infrastructure;

namespace NosCore.GameObject.Services.BattleService;

// Immutable lookup tables built once at construction. NosCore.Data keeps the
// navigation collections internal, so bootstrap pulls the rows out of their DAOs and
// hands us flat lists which we bucket by foreign-key vnum.
public sealed class NpcCombatCatalog : INpcCombatCatalog, ISingletonService
{
    private static readonly IReadOnlyList<NpcMonsterSkillDto> EmptyNpcSkills = Array.Empty<NpcMonsterSkillDto>();
    private static readonly IReadOnlyList<DropDto> EmptyDrops = Array.Empty<DropDto>();
    private static readonly IReadOnlyList<BCardDto> EmptyBCards = Array.Empty<BCardDto>();

    private readonly IReadOnlyDictionary<short, IReadOnlyList<NpcMonsterSkillDto>> _skillsByMob;
    private readonly IReadOnlyDictionary<short, IReadOnlyList<DropDto>> _dropsByMob;
    private readonly IReadOnlyDictionary<short, IReadOnlyList<DropDto>> _dropsByMap;
    private readonly IReadOnlyDictionary<short, IReadOnlyList<BCardDto>> _bcardsByMob;
    private readonly IReadOnlyDictionary<short, IReadOnlyList<BCardDto>> _deathBCardsByMob;
    private readonly IReadOnlyDictionary<short, IReadOnlyList<BCardDto>> _modeBCardsByMob;
    private readonly IReadOnlyDictionary<short, IReadOnlyList<BCardDto>> _bcardsBySkill;
    private readonly IReadOnlyDictionary<short, byte> _goldMultiplierByMap;
    private readonly IReadOnlySet<short> _championExperienceMaps;
    private readonly IReadOnlySet<short> _followUpSkills;

    public NpcCombatCatalog(
        List<NpcMonsterSkillDto> npcMonsterSkills,
        List<DropDto> drops,
        List<BCardDto> bCards,
        List<MapTypeMapDto> mapTypeMaps,
        List<MapTypeDto> mapTypes)
    {
        _skillsByMob = npcMonsterSkills
            .GroupBy(s => s.NpcMonsterVNum)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<NpcMonsterSkillDto>)g.ToArray());

        _dropsByMob = drops
            .Where(d => d.MonsterVNum.HasValue)
            .GroupBy(d => d.MonsterVNum.GetValueOrDefault())
            .ToDictionary(g => g.Key, g => (IReadOnlyList<DropDto>)g.ToArray());

        var dropsByMapType = drops.Where(d => !d.MonsterVNum.HasValue && d.MapTypeId.HasValue).ToLookup(d => d.MapTypeId);
        var ownDropsByMap = drops.Where(d => d.MapId.HasValue).ToLookup(d => d.MapId.GetValueOrDefault());
        var mapTypesByMap = mapTypeMaps.ToLookup(m => m.MapId, m => m.MapTypeId);
        _dropsByMap = mapTypesByMap.Select(m => m.Key).Union(ownDropsByMap.Select(m => m.Key))
            .ToDictionary(map => map, map => (IReadOnlyList<DropDto>)mapTypesByMap[map].Distinct()
                .SelectMany(type => dropsByMapType[type]).Concat(ownDropsByMap[map]).ToArray());

        _bcardsByMob = bCards
            .Where(b => b.NpcMonsterVNum.HasValue && b.Slot != BCardSlots.Mode)
            .GroupBy(b => b.NpcMonsterVNum.GetValueOrDefault())
            .ToDictionary(g => g.Key, g => (IReadOnlyList<BCardDto>)g.ToArray());

        _deathBCardsByMob = bCards
            .Where(b => b.NpcMonsterVNum.HasValue && b.Slot == 2)
            .GroupBy(b => b.NpcMonsterVNum.GetValueOrDefault())
            .ToDictionary(g => g.Key, g => (IReadOnlyList<BCardDto>)g.ToArray());

        _modeBCardsByMob = bCards
            .Where(b => b.NpcMonsterVNum.HasValue && b.Slot == BCardSlots.Mode)
            .GroupBy(b => b.NpcMonsterVNum.GetValueOrDefault())
            .ToDictionary(g => g.Key, g => (IReadOnlyList<BCardDto>)g.ToArray());

        _bcardsBySkill = bCards
            .Where(b => b.SkillVNum.HasValue)
            .GroupBy(b => b.SkillVNum.GetValueOrDefault())
            .ToDictionary(g => g.Key, g => (IReadOnlyList<BCardDto>)g.ToArray());

        _followUpSkills = bCards
            .Where(b => b.SkillVNum.HasValue && b.Effect() == BCardEffect.MeditationSkillCausingChance)
            .Select(b => (short)b.SecondData)
            .ToHashSet();

        var goldMultipliers = mapTypes.ToDictionary(t => t.MapTypeId, t => t.GoldMultiplier);
        _goldMultiplierByMap = mapTypeMaps
            .GroupBy(m => m.MapId)
            .ToDictionary(g => g.Key, g => g.Select(m => goldMultipliers.GetValueOrDefault(m.MapTypeId)).Max());

        var championTypes = mapTypes.Where(t => t.GivesChampionExperience).Select(t => t.MapTypeId).ToHashSet();
        _championExperienceMaps = mapTypeMaps.Where(m => championTypes.Contains(m.MapTypeId)).Select(m => m.MapId).ToHashSet();
    }

    public IReadOnlyList<NpcMonsterSkillDto> GetSkills(short npcMonsterVnum)
        => _skillsByMob.TryGetValue(npcMonsterVnum, out var list) ? list : EmptyNpcSkills;

    public IReadOnlyList<DropDto> GetDrops(short npcMonsterVnum)
        => _dropsByMob.TryGetValue(npcMonsterVnum, out var list) ? list : EmptyDrops;

    public IReadOnlyList<DropDto> GetMapDrops(short mapId)
        => _dropsByMap.TryGetValue(mapId, out var list) ? list : EmptyDrops;

    public int GetGoldMultiplier(short mapId)
        => _goldMultiplierByMap.TryGetValue(mapId, out var multiplier) ? Math.Max((byte)1, multiplier) : 1;

    public bool GivesChampionExperience(short mapId) => _championExperienceMaps.Contains(mapId);

    public IReadOnlyList<BCardDto> GetNpcBCards(short npcMonsterVnum)
        => _bcardsByMob.TryGetValue(npcMonsterVnum, out var list) ? list : EmptyBCards;

    public IReadOnlyList<BCardDto> GetDeathBCards(short npcMonsterVnum)
        => _deathBCardsByMob.TryGetValue(npcMonsterVnum, out var list) ? list : EmptyBCards;

    public IReadOnlyList<BCardDto> GetModeBCards(short npcMonsterVnum)
        => _modeBCardsByMob.TryGetValue(npcMonsterVnum, out var list) ? list : EmptyBCards;

    public IReadOnlyList<BCardDto> GetSkillBCards(short skillVnum)
        => _bcardsBySkill.TryGetValue(skillVnum, out var list) ? list : EmptyBCards;

    public bool IsFollowUpSkill(short skillVnum) => _followUpSkills.Contains(skillVnum);
}
