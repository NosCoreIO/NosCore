//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public class ScriptedInstance : ScriptedInstanceDto
    {
        public IInstanceScript? Logic { get; set; }

        // The time-space stone that opened this run; one is used up when the run succeeds.
        public short? StoneVNum { get; set; }

        public ScriptedInstanceDefinition? Definition => Logic?.Definition;

        public byte EffectiveLevelMinimum =>
            Definition is { LevelMinimum: > 0 } ? Definition.LevelMinimum : LevelMinimum;

        public byte EffectiveLevelMaximum
        {
            get
            {
                var ceiling = Definition is { LevelMaximum: > 0 } ? Definition.LevelMaximum : LevelMaximum;
                return ceiling == 0 ? byte.MaxValue : ceiling;
            }
        }

        public RbrPacket GenerateRbr(bool loserMode = false, bool completed = false, bool locked = false,
            RbrSubPacketHighScore? highScore = null, string? title = null)
        {
            return new RbrPacket
            {
                TsBasicInfo = new RbrSubPacketBasicInfo
                {
                    TsId = Definition?.Id ?? 0,
                    TsType = IsHeroic ? RbrPacketTsType.HeroMission : RbrPacketTsType.MainMission,
                    TsConditionType = RbrPacketTsConditionType.CanEnterAlone
                },
                // A stone whose required time-spaces are not cleared yet is captured with 5 here.
                Unknown = (byte)(locked ? 5 : completed ? 4 : 1),
                Unknown2 = (byte)(completed ? 15 : 0),
                MinMaxLevel = new RbrSubPacketMinMaxLevel
                {
                    MinLevel = EffectiveLevelMinimum,
                    MaxLevel = EffectiveLevelMaximum
                },
                RequiredSeeds = (short)(Definition?.RequiredItems.Sum(s => s.Amount) ?? 0),
                DrawRewards = Slots(Definition?.DrawItems, 5),
                SpecialRewards = Slots(Definition?.SpecialItems, 2),
                BonusRewards = Slots(Definition?.GiftItems, 3),
                HighScore = highScore ?? new RbrSubPacketHighScore { Score = 0, Nickname = null },
                IsHidden = false,
                LoserMode = loserMode,
                TitleAndDescription = new RbrSubPacketTitleAndDescription
                {
                    Title = title ?? Definition?.Title ?? Definition?.Label ?? string.Empty,
                    Description = title ?? Definition?.Label ?? string.Empty
                }
            };
        }

        private static List<RbrSubPacketItem?> Slots(IReadOnlyList<InstanceGift>? gifts, int count) =>
            [.. Enumerable.Range(0, count).Select(i => gifts?.ElementAtOrDefault(i) is { } gift
                ? new RbrSubPacketItem { ItemId = gift.VNum, Quantity = gift.Amount }
                : (RbrSubPacketItem?)new RbrSubPacketItem { Quantity = 0 })];
    }
}
