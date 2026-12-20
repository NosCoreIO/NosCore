//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using NosCore.Algorithm.MonsterGoldService;
using NosCore.Core.Configuration;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.QuestService.Rewards;

public class QuestGoldService(IMonsterGoldService monsterGoldService, IRandomProvider random, IOptions<WorldConfiguration> worldConfiguration)
    : IQuestGoldService
{
    public long Roll(byte monsterLevel, int monsters)
    {
        var (min, max) = monsterGoldService.GetGoldDrop(monsterLevel);
        return Enumerable.Range(0, monsters).Sum(_ => (long)random.Next(min, max + 1));
    }

    public async Task<long> PayAsync(PlayerComponentBundle character, long amount)
    {
        var gold = Math.Min(amount, Math.Max(0, worldConfiguration.Value.MaxGoldAmount - character.Gold));
        character.Gold += gold;
        await character.SendPacketAsync(character.GenerateGold());
        return gold;
    }
}
