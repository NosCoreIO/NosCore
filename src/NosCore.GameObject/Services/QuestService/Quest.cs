//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Time;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.BattleService;
using NosCore.Data.StaticEntities;
using NosCore.Packets.ServerPackets.Quest;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.QuestService
{
    public class CharacterQuest : CharacterQuestDto
    {
        public required Quest Quest { get; set; }

        public ConcurrentDictionary<System.Guid, int> ObjectiveProgress { get; } = new();

        // The count each objective with a range asked for when the quest was taken.
        public ConcurrentDictionary<System.Guid, int> RolledAmounts { get; } = new();

        public int RequiredAmount(QuestObjectiveDto objective) =>
            RolledAmounts.TryGetValue(objective.QuestObjectiveId, out var rolled) ? rolled : objective.RequiredAmount(Quest.QuestType);

        public void RollAmounts(IRandomProvider random)
        {
            foreach (var objective in Quest.QuestObjectives)
            {
                var minimum = objective.RequiredAmount(Quest.QuestType);
                if (objective.MaximumAmount(Quest.QuestType) is { } maximum && maximum > minimum)
                {
                    RolledAmounts[objective.QuestObjectiveId] = random.Next(minimum, maximum + 1);
                }
            }
        }

        private int _completionClaimed;

        // Two events for one character can run on different threads, and only the first may complete the quest.
        public bool TryClaimCompletion() => System.Threading.Interlocked.Exchange(ref _completionClaimed, 1) == 0;

        internal bool PaymentInProgress { get; set; }

        public byte Slot { get; set; }

        // Only the story quests handed out by tutorial.dat's "quest" steps sit in this slot.
        public const byte StorySlot = 5;

        // Main quests take the first five quest window slots and secondary quests the four after the story slot.
        // A secondary quest that follows another through its link keeps that quest's slot; a main one takes the first free slot.
        // The slot of a quest done before the last login is not kept.
        public static byte FreeSlot(IEnumerable<CharacterQuest> quests, bool secondary, byte? previous = null,
            IEnumerable<byte>? offered = null)
        {
            var taken = TakenSlots(quests, offered);
            var candidates = secondary && previous is { } slot and > StorySlot ? new[] { (int)slot }.Concat(SlotRange(secondary)) : SlotRange(secondary);
            return (byte)candidates.Concat(Enumerable.Range(0, 10)).FirstOrDefault(s => s != StorySlot && !taken.Contains((byte)s));
        }

        public static bool HasFreeSlot(IEnumerable<CharacterQuest> quests, bool secondary, IEnumerable<byte>? offered = null)
        {
            var taken = TakenSlots(quests, offered);
            return SlotRange(secondary).Any(s => !taken.Contains((byte)s));
        }

        // A Sound Flower only ever waits in one of the first four slots; the fifth holds main quests alone.
        public static byte? FreeOfferSlot(IEnumerable<CharacterQuest> quests, IEnumerable<byte> offered)
        {
            var taken = TakenSlots(quests, offered);
            return Enumerable.Range(0, 4).Select(s => (byte)s).Where(s => !taken.Contains(s)).Select(s => (byte?)s).FirstOrDefault();
        }

        private static HashSet<byte> TakenSlots(IEnumerable<CharacterQuest> quests, IEnumerable<byte>? offered) =>
            quests.Where(q => q.CompletedOn == null).Select(q => q.Slot).Concat(offered ?? []).ToHashSet();

        private static IEnumerable<int> SlotRange(bool secondary) => secondary ? Enumerable.Range(StorySlot + 1, 4) : Enumerable.Range(0, 5);

        // A daily quest can be taken again from the next server day, so it only counts as done until midnight.
        // One from a time-space's Sound Flower never counts as done.
        public bool IsDoneAt(NodaTime.Instant now) =>
            CompletedOn is { } done && !Quest.IsSoundFlowerOffer && (!Quest.IsDaily || ServerCalendar.Local.IsSameDay(done, now));

        public QstiPacket GenerateQstiPacket(bool showDialog)
        {
            return new QstiPacket(GenerateQuestSubPacket(showDialog));
        }

        public bool AreObjectivesComplete()
        {
            // A won raid still has to be told to the NPC who asked for it.
            if (!IsCountableObjective(Quest.QuestType) || Quest.QuestType == Packets.Enumerations.QuestType.WinRaid)
            {
                return ObjectivesCompletedOn != null;
            }
            return Quest.QuestObjectives.All(o =>
            {
                var required = RequiredAmount(o);
                if (required <= 0) return true;
                return ObjectiveProgress.TryGetValue(o.QuestObjectiveId, out var c) && c >= required;
            });
        }

        public QuestSubPacket GenerateQuestSubPacket(bool showDialog)
        {
            var pairs = new (short Cur, short Req)[5];
            var countable = IsCountableObjective(Quest.QuestType) && ShowsObjectiveCounts(Quest.QuestType);
            for (var i = 0; i < Quest.QuestObjectives.Count && i < 5; i++)
            {
                var objective = Quest.QuestObjectives[i];
                var required = countable ? (short)RequiredAmount(objective) : (short)0;
                var current = countable
                    && ObjectiveProgress.TryGetValue(objective.QuestObjectiveId, out var c)
                    ? (short)c
                    : (short)0;
                pairs[i] = (current, required);
            }

            return new QuestSubPacket
            {
                QuestSlot = Slot,
                QuestId = QuestId,
                QuestLineId = Quest.IsSecondary ? (short)0 : Quest.QuestLineId,
                QuestType = Quest.QuestType,
                ObjectivesCompleted = AreObjectivesComplete(),
                Objective1Current = pairs[0].Cur,
                Objective1Required = pairs[0].Req,
                Objective2Current = pairs[1].Cur,
                Objective2Required = pairs[1].Req,
                Objective3Current = pairs[2].Cur,
                Objective3Required = pairs[2].Req,
                Objective4Current = pairs[3].Cur,
                Objective4Required = pairs[3].Req,
                Objective5Current = pairs[4].Cur,
                Objective5Required = pairs[4].Req,
                QuestToShowInfo = showDialog
            };
        }

        private static bool IsCountableObjective(Packets.Enumerations.QuestType type) => type switch
        {
            Packets.Enumerations.QuestType.Hunt => true,
            Packets.Enumerations.QuestType.NumberOfKill => true,
            Packets.Enumerations.QuestType.DefeatEnemies => true,
            Packets.Enumerations.QuestType.Capture => true,
            Packets.Enumerations.QuestType.CaptureWithoutGettingTheMonster => true,
            Packets.Enumerations.QuestType.Brings => true,
            Packets.Enumerations.QuestType.Product => true,
            Packets.Enumerations.QuestType.TsPoint => true,
            Packets.Enumerations.QuestType.CollectInTs => true,
            Packets.Enumerations.QuestType.Required => true,
            Packets.Enumerations.QuestType.Needed => true,
            Packets.Enumerations.QuestType.Collect => true,
            Packets.Enumerations.QuestType.SpecialCollect => true,
            Packets.Enumerations.QuestType.CollectInRaid => true,
            Packets.Enumerations.QuestType.TransmitGold => true,
            Packets.Enumerations.QuestType.TimesSpace => true,
            Packets.Enumerations.QuestType.WinRaid => true,
            Packets.Enumerations.QuestType.CollectMapEntity => true,
            Packets.Enumerations.QuestType.FlowerQuest => true,
            Packets.Enumerations.QuestType.TamePets => true,
            Packets.Enumerations.QuestType.CatchBiggestFish => true,
            Packets.Enumerations.QuestType.Inspect => true,
            _ => false
        };

        // A gold hand-in shows 0/0 in the quest window, before and after.
        private static bool ShowsObjectiveCounts(Packets.Enumerations.QuestType type) =>
            type != Packets.Enumerations.QuestType.TransmitGold;

    }

    public class Quest : QuestDto
    {
        public TargetPacket GenerateTargetPacket()
        {
            return new TargetPacket
            {
                QuestId = QuestId, TargetMap = TargetMap ?? 0, TargetX = TargetX ?? 0,
                TargetY = TargetY ?? 0
            };
        }

        public TargetOffPacket GenerateTargetOffPacket()
        {
            return new TargetOffPacket
            {
                QuestId = QuestId, TargetMap = TargetMap ?? 0, TargetX = TargetX ?? 0,
                TargetY = TargetY ?? 0
            };
        }

        public required List<QuestObjectiveDto> QuestObjectives { get; set; }

        // A go-to quest that names a map but no cell on it: a dowsing rod has to find the place.
        public bool HidesItsPlace => QuestType == Packets.Enumerations.QuestType.GoTo && TargetMap != null && TargetX < 0;

        // Every Sound Flower hands out a flower quest, so finishing one does not close it for good.
        public bool IsRepeatable => IsDaily || IsSoundFlowerOffer || QuestType == Packets.Enumerations.QuestType.FlowerQuest;
    }
}
