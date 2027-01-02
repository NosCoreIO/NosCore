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
    internal sealed record MonsterSpec(short VNum) : IMonster
    {
        private Placement? Place { get; init; }

        private int[] Copies { get; init; } = [1];

        private bool IsTarget { get; init; }

        private short Dialog { get; init; }

        private Game18NConstString? Line { get; init; }

        private bool IsBoss { get; init; }

        private MonsterStrength? Strength { get; init; }

        private byte FallsAtPercent { get; init; }

        private IReadOnlyList<short>? HeldSkills { get; init; }

        private short? SummonSpread { get; init; }

        private SkillJumps? Jumps { get; init; }

        private IReadOnlyDictionary<short, SkillSounds>? Sounds { get; init; }

        private Action<RoomEvent>? Death { get; init; }

        private Action<RoomEvent>? Hit { get; init; }

        private Action<RoomEvent>? FirstHit { get; init; }

        private Action<RoomEvent>? FirstKill { get; init; }

        private IReadOnlyList<(byte Percent, Action<RoomEvent, Spot> Step)> HpSteps { get; init; } = [];

        internal static IReadOnlyList<MonsterSpec> All(IMonster[] monsters) => monsters.Select(Of).ToList();

        private static MonsterSpec Of(IMonster monster)
        {
            var spec = monster as MonsterSpec
                ?? throw new ArgumentException($"{monster} is not a monster of this script.", nameof(monster));
            return spec.Place == null
                ? throw new InvalidOperationException($"Monster {spec.VNum} has no place: give it At, Anywhere or Around.")
                : spec;
        }

        public IMonster At(short x, short y) => this with { Place = new Placement(new Spot(x, y), null) };

        public IMonster Anywhere() => this with { Place = new Placement(null, null) };

        public IMonster Around(short x, short y, short radius)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(radius);
            return this with { Place = new Placement(new Spot(x, y), radius) };
        }

        public IMonster AtOneOf(params Spot[] cells)
        {
            ArgumentOutOfRangeException.ThrowIfZero(cells.Length, nameof(cells));
            return this with { Place = new Placement(null, null) { OneOf = cells } };
        }

        public IMonster Count(int copies)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(copies, 1);
            return this with { Copies = [copies] };
        }

        public IMonster CountOneOf(params int[] copies)
        {
            ArgumentOutOfRangeException.ThrowIfZero(copies.Length, nameof(copies));
            foreach (var count in copies)
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(count, 1, nameof(copies));
            }

            return this with { Copies = [.. copies] };
        }

        public IMonster Near(short vNum, short radius)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(radius);
            return this with { Place = new Placement(null, radius) { NearVNum = vNum } };
        }

        public IMonster OnAPlayer(short radius)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(radius);
            return this with { Place = new Placement(null, radius) { OnAPlayer = true } };
        }

        public IMonster Target() => this with { IsTarget = true };

        public IMonster Boss() => this with { IsBoss = true };

        public IMonster Level(byte level, int? maxHp = null)
        {
            ArgumentOutOfRangeException.ThrowIfZero(level);
            return this with { Strength = new MonsterStrength(level, maxHp) };
        }

        public IMonster FallsAt(byte percent)
        {
            ArgumentOutOfRangeException.ThrowIfZero(percent);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, (byte)99);
            return this with { FallsAtPercent = percent };
        }

        public IMonster SummonsWithin(short radius)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(radius);
            return this with { SummonSpread = radius };
        }

        public IMonster JumpsWith(short reach, params short[] skills)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(reach);
            ArgumentOutOfRangeException.ThrowIfZero(skills.Length, nameof(skills));
            return this with { Jumps = new SkillJumps(reach, skills) };
        }

        public IMonster Holds(params short[] skills) => this with { HeldSkills = [.. HeldSkills ?? [], .. skills] };

        public IMonster Sound(short skill, SkillSounds sounds) =>
            this with { Sounds = new Dictionary<short, SkillSounds>(Sounds ?? new Dictionary<short, SkillSounds>()) { [skill] = sounds } };

        public IMonster Talk(short dialog)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dialog);
            return this with { Dialog = dialog };
        }

        public IMonster Says(Game18NConstString line) => this with { Line = line };

        public IMonster OnDeath(Action<RoomEvent> step) => this with { Death = Death + step };

        public IMonster OnHit(Action<RoomEvent> step) => this with { Hit = Hit + step };

        public IMonster OnFirstHit(Action<RoomEvent> step) => this with { FirstHit = FirstHit + step };

        public IMonster OnFirstKill(Action<RoomEvent> step) => this with { FirstKill = FirstKill + step };

        public IMonster OnHpBelow(byte percent, Action<RoomEvent> step) => OnHpBelow(percent, (hurt, _) => step(hurt));

        public IMonster OnHpBelow(byte percent, Action<RoomEvent, Spot> step)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(percent, (byte)1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, (byte)99);
            return this with { HpSteps = [.. HpSteps, (percent, step)] };
        }

        // Each copy is placed on its own: copies sent Anywhere or Around draw their cells independently and may share one.
        // Copies sent OnAPlayer all go to the same player, and none spawn when nobody is standing.
        internal IEnumerable<MonsterSpawn> Spawns(IInstanceRun run, RoomHandle room)
        {
            var death = Bind(Death, room);
            var hit = Bind(Hit, room);
            var thresholds = HpSteps.Count == 0
                ? null
                : HpSteps.OrderByDescending(s => s.Percent)
                    .Select(s => new HpThreshold(s.Percent, (r, at) => s.Step(new RoomEvent(r, room), at)))
                    .ToList();
            var player = Place is { OnAPlayer: true } ? run.RandomPlayerCell(room.Key) : null;
            if (Place is { OnAPlayer: true } && player == null)
            {
                yield break;
            }

            var copies = Copies.Length == 1 ? Copies[0] : Copies[Random.Shared.Next(Copies.Length)];
            for (var copy = 0; copy < copies; copy++)
            {
                yield return new MonsterSpawn(VNum, PlaceIn(run, room, player), OnDeath: death, Dialog: Dialog,
                    OnHit: hit + Once(FirstHit, room), OnKill: Once(FirstKill, room), OnHpBelow: thresholds, IsBoss: IsBoss, OrderedSkills: HeldSkills, Sounds: Sounds, IsTarget: IsTarget,
                    Says: Line, SummonSpread: SummonSpread, Strength: Strength, FallsAtPercent: FallsAtPercent, Jumps: Jumps);
            }
        }

        private Spot PlaceIn(IInstanceRun run, RoomHandle room, Spot? player) => Place switch
        {
            { At: { } around, Radius: { } radius } => run.RandomCell(room.Key, around, radius),
            { At: { } at } => at,
            { OneOf: { } cells } => cells[Random.Shared.Next(cells.Length)],
            { NearVNum: { } vNum, Radius: { } radius } when run.WhereIs(room.Key, vNum) is { } around =>
                run.RandomCell(room.Key, around, radius),
            { OnAPlayer: true, Radius: { } radius } when player is { } around =>
                run.RandomCell(room.Key, around, radius),
            _ => run.RandomCell(room.Key)
        };

        private static Action<IInstanceRun>? Once(Action<RoomEvent>? step, RoomHandle room)
        {
            if (step == null)
            {
                return null;
            }

            var done = false;
            return run =>
            {
                if (!done)
                {
                    done = true;
                    step(new RoomEvent(run, room));
                }
            };
        }

        private static Action<IInstanceRun>? Bind(Action<RoomEvent>? step, RoomHandle room) =>
            step == null ? null : run => step(new RoomEvent(run, room));

        private sealed record Placement(Spot? At, short? Radius)
        {
            public short? NearVNum { get; init; }

            public bool OnAPlayer { get; init; }

            public Spot[]? OneOf { get; init; }
        }
    }

    internal sealed record NpcSpec(short VNum) : INpc
    {
        private Spot? Place { get; init; }

        private bool IsEscort { get; init; }

        private bool IsAlly { get; init; }

        private bool IsProtected { get; init; }

        private Game18NConstString? Line { get; init; }

        private Action<RoomEvent>? Death { get; init; }

        internal static NpcSpec Of(INpc npc)
        {
            var spec = npc as NpcSpec ?? throw new ArgumentException($"{npc} is not an NPC of this script.", nameof(npc));
            return spec.Place == null ? throw new InvalidOperationException($"NPC {spec.VNum} has no place: give it At.") : spec;
        }

        public INpc At(short x, short y) => this with { Place = new Spot(x, y) };

        public INpc Escort() => this with { IsEscort = true };

        public INpc Ally() => this with { IsAlly = true };

        public INpc Protected() => this with { IsProtected = true };

        public INpc Says(Game18NConstString line) => this with { Line = line };

        public INpc OnDeath(Action<RoomEvent> step) => this with { Death = Death + step };

        internal NpcSpawn Spawn(RoomHandle room) =>
            new(VNum, Place ?? default, IsEscort, IsAlly,
                Death is { } death ? run => death(new RoomEvent(run, room)) : null, IsProtected, Line);
    }

    internal sealed record ItemSpec(short VNum) : IItem
    {
        private Func<IInstanceRun, int, Spot>? Place { get; init; }

        internal static ItemSpec Of(IItem item)
        {
            var spec = item as ItemSpec ?? throw new ArgumentException($"{item} is not an item of this script.", nameof(item));
            return spec.Place == null ? throw new InvalidOperationException($"Item {spec.VNum} has no place: give it At or Anywhere.") : spec;
        }

        public IItem At(short x, short y) => this with { Place = (_, _) => new Spot(x, y) };

        public IItem Anywhere() => this with { Place = (run, room) => run.RandomCell(room) };

        internal Spot CellIn(IInstanceRun run, int room) => Place!(run, room);
    }
}
