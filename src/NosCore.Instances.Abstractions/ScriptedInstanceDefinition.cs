//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.Instances.Abstractions
{
    public record InstanceGift(short VNum, short Amount, byte Design = 0, bool RandomRare = false);

    public record WornRequirement(short VNum, Game18NConstString Refusal);

    // Where one side of a bout lines up, waits after a fall, and fights. Fighters line up two
    // cells apart below Entry. Standing on an order tile takes that place in the fighting order.
    public record BoutSide(Spot Entry, Spot Bench, Spot Ring, IReadOnlyList<Spot> OrderTiles);

    // The area a side starts in, and comes back to, between two opposite corners.
    public record SideBase(Spot From, Spot To);

    // The part of a ship's first room its passengers board on.
    public record DeckArea(short X, short Y, short Width, short Height);

    public enum ObjectiveKind
    {
        KillMonster,
        UseObject,
        CollectItem,
        Conversation
    }

    // An objective counts kills of the monster, uses of the objects drawn with that vnum before use,
    // items of that vnum picked up, or closings of the talk of that id.
    public record InstanceObjective(ObjectiveKind Kind, short VNum, short Count)
    {
        // Other vnums whose progress fills the same counter.
        public IReadOnlyList<short> AlsoCounted { get; init; } = [];

        public bool Counts(ObjectiveKind kind, short vNum) => Kind == kind && (VNum == vNum || AlsoCounted.Contains(vNum));
    }

    public record InstanceRoom(int Key, short VNum, byte IndexX, byte IndexY, bool KeepsMapMonsters = false)
    {
        public IReadOnlyList<short> MapNpcs { get; init; } = [];

        // The map id c_map names, when the client knows the room by another id than its grid's.
        public short? ShownMapId { get; init; }

        // The map data lists a map's monsters and NPCs under the id the client is shown.
        public short InhabitedMapId => ShownMapId ?? VNum;
    }

    // Without a MaxHp it is the one that goes with the level.
    public readonly record struct MonsterStrength(byte Level, int? MaxHp);

    public record ScriptedInstanceDefinition
    {
        public short Id { get; init; }

        public string? Label { get; init; }

        public string? Title { get; init; }

        // A time-space title differs per client language, so the window resolves it for each viewer.
        public LanguageKey? TitleKey { get; init; }

        public byte LevelMinimum { get; init; }

        public byte LevelMaximum { get; init; }

        public byte TeamSizeMinimum { get; init; }

        public byte TeamSizeMaximum { get; init; }

        public short StartX { get; init; }

        public short StartY { get; init; }

        // The cells after the first that a raid's members are dealt to in joining order, the leader taking the first.
        public IReadOnlyList<Spot> MoreStarts { get; init; } = [];

        public Spot StartOf(int member) =>
            member % (MoreStarts.Count + 1) is var start and > 0 ? MoreStarts[start - 1] : new Spot(StartX, StartY);

        public DeckArea? Deck { get; init; }

        public IReadOnlyList<InstanceGift> RequiredItems { get; init; } = [];

        // Time-spaces a character has to have cleared before entering this one.
        public IReadOnlyList<short> RequiredTimeSpaces { get; init; } = [];

        public WornRequirement? RequiredWorn { get; init; }

        // How many times a day a character may win the raid; 0 when it has no limit.
        public byte WinsPerDay { get; init; }

        // The item that gives a character today's wins back.
        public short? WinsResetItem { get; init; }

        // The client's text for the raid in the daily limit lines; without one they name it by its boss.
        public Game18NConstString? RaidName { get; init; }

        public IReadOnlyList<InstanceGift> GiftItems { get; init; } = [];

        public IReadOnlyList<InstanceGift> ConsolationItems { get; init; } = [];

        public IReadOnlyList<InstanceGift> HelperItems { get; init; } = [];

        public IReadOnlyList<InstanceGift> DrawItems { get; init; } = [];

        public IReadOnlyList<InstanceGift> SpecialItems { get; init; } = [];

        public long Gold { get; init; }

        // Gold on top of Gold for each monster the run killed; it may carry a fraction, and the total is rounded down.
        public decimal GoldPerKill { get; init; }

        public long GoldFor(int monstersKilled) => Gold + (long)Math.Floor(GoldPerKill * monstersKilled);

        // The gold the stone's record button asks for; a stone without one ignores the button.
        public long? RecordCost { get; init; }

        public int Reputation { get; init; }

        public int ConsolationReputation { get; init; }

        public int FamilyExperience { get; init; }

        // Deaths the party can afford: the one after the last life fails the run.
        public byte Lives { get; init; }

        // The kinds that have another level here than their own.
        public IReadOnlyDictionary<short, MonsterStrength> MonsterLevels { get; init; } = new Dictionary<short, MonsterStrength>();

        // The last number of a raid's raidbf and raidmbf. It never changes during a raid: 25 for Mother Cuby,
        // 20 for Zenas. What the client uses it for is not known.
        public byte RaidHudValue { get; init; }

        // The monster a raid team's call for members names the raid by.
        public short? BossVNum { get; init; }

        // An Act 6 raid (Zenas, Erenia) closes its members' team window before moving them in, where the other
        // raids close it once they have arrived.
        public bool IsAct6 { get; init; }

        // Zenas shows its team with rdlstf and raidf, and its members' HP and MP with raidfhp and raidfmp, where
        // the other raids use rdlst, raid and raid 3. Erenia's trace, Act 6 as well, uses the ordinary ones; whether
        // the raid or the players' faction decides it is not known.
        public bool UsesRaidfPackets { get; init; }

        public IReadOnlyList<BoutSide> Sides { get; init; } = [];

        public IReadOnlyList<SideBase> Bases { get; init; } = [];

        public IReadOnlyList<InstanceRoom> Rooms { get; init; } = [];

        // The exit only lets the party out once every objective is met.
        public IReadOnlyList<InstanceObjective> Objectives { get; init; } = [];

        // Killing every monster is a goal of the run, met when the script says so.
        public bool KillsAllMonsters { get; init; }

        // An NPC must be kept alive: its fall fails the run, and the mission window says so from the start.
        public bool ProtectsNpc { get; init; }

        // Whether that fall shows the failed-mission line before the failed score.
        public bool AnnouncesProtectedNpcFall { get; init; }
    }
}
