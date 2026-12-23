//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Networking;

namespace NosCore.GameObject.Services.BattleService;

// The pushes, pulls and charges a skill's cards carry on its hit. A target resists being moved
// with its type 81 subtype 2 chance.
public static class SkillMovement
{
    private const int MovedEffect = 212;
    private const byte PushSpeed = 2;
    private const byte GatherSpeed = 4;

    /// <summary>
    /// Type 40, "Special Actions". Three of its subtypes are used by the game's skills, and all
    /// three move somebody:
    ///
    ///     11: Push your opponent back %s fields.          49 declarations
    ///     21: Draws enemies to %s fields away from you.    64
    ///     31: Charge at enemies within %s fields.          21
    ///
    /// The second value of a push or a pull is how fast it slides; a third value of 1 hides its effect.
    /// </summary>
    /// <remarks>
    /// SUBTYPE 21 IS A PULL, not a taunt. The value is a distance - 0 to 4 across the file, and
    /// 0 means "up against you" - and the skills carrying it are called Drawing Shot, Rotating
    /// Hammer and Spider King's Draw. A taunt would have nothing to do with a number of fields.
    ///
    /// THE RULE FOR ALL THREE IS THE SAME: walk cell by cell and stop in front of the first
    /// obstacle. Jumping straight to the destination would put somebody inside a wall or past the
    /// edge of the map, and from there they cannot get out - the client and the server would
    /// disagree about where they are.
    ///
    /// Subtypes 41 "Run Away!" and 51 "Hide" are not written here: no skill carries them on its
    /// hit. Buffs carry them, and they act for as long as the buff lasts - running away in
    /// <see cref="MonsterAi" />, hiding through the buff service.
    /// </remarks>
    public static async Task ApplyAsync(IRandomProvider random, IReadOnlyList<BCardDto> bCards, IAliveEntity origin,
        IAliveEntity target, int resistance, bool isPvp, bool movesCaster)
    {
        for (var i = 0; i < bCards.Count; i++)
        {
            var bCard = bCards[i];
            var fields = Math.Max(0, (int)bCard.FirstData);
            switch (bCard.Effect())
            {
                // The target slides backwards along the line joining it to whoever struck.
                case BCardEffect.SpecialActionsPushBack when CanBeMoved(target) && !random.RollsPercent(resistance):
                    await ShowMovedAsync(target, bCard);
                    await SlideAsync(target, origin.PositionX, origin.PositionY, Math.Max(1, fields),
                        away: true, stopAt: 0, SlideSpeed(bCard));
                    break;

                // The target is drawn in until it is `fields` away from the caster.
                case BCardEffect.SpecialActionsDrawEnemies when CanBeMoved(target) && !random.RollsPercent(resistance):
                    await ShowMovedAsync(target, bCard);
                    await SlideAsync(target, origin.PositionX, origin.PositionY, int.MaxValue,
                        away: false, stopAt: fields, SlideSpeed(bCard));
                    break;

                // Type 75: a chance (first) of moving `second` fields, the caster back from the
                // target or the target away from the caster; the second push only counts in PvP.
                // The caster moves once a cast, off its main target, however many the skill hits.
                case BCardEffect.JumpBackPushJumpBackChance or BCardEffect.JumpBackPushMoveBackChanceNegated
                    when movesCaster && random.RollsPercent(bCard.FirstData):
                    await SlideAsync(origin, target.PositionX, target.PositionY, Math.Max(1, (int)bCard.SecondData),
                        away: true, stopAt: 0, PushSpeed);
                    break;

                case BCardEffect.JumpBackPushPushBackChance or BCardEffect.JumpBackPushPushBackChanceNegated
                        or BCardEffect.KnockBackOnAttackChance
                    when (isPvp || bCard.Effect() == BCardEffect.JumpBackPushPushBackChance)
                        && CanBeMoved(target) && random.RollsPercent(bCard.FirstData) && !random.RollsPercent(resistance):
                    await ShowMovedAsync(target, bCard);
                    await SlideAsync(target, origin.PositionX, origin.PositionY, Math.Max(1, (int)bCard.SecondData),
                        away: true, stopAt: 0, PushSpeed);
                    break;
            }
        }
    }

    // Type 40 subtype 31: the caster closes on its target, at the speed in the second value, and stops beside it.
    // It belongs to the cast, so a miss, a kill or a caster already beside its target sends it too.
    public static async Task ChargeAsync(IReadOnlyList<BCardDto> bCards, IAliveEntity origin, IAliveEntity target)
    {
        for (var i = 0; i < bCards.Count; i++)
        {
            var bCard = bCards[i];
            if (bCard.Effect() != BCardEffect.SpecialActionsCharge || !origin.IsAlive || origin.MapInstance?.Map is not { } map)
            {
                continue;
            }

            var (x, y) = ForcedMovement.Destination(origin.PositionX, origin.PositionY, target.PositionX, target.PositionY,
                Math.Max(1, (int)bCard.FirstData), Math.Sign(target.PositionX - origin.PositionX),
                Math.Sign(target.PositionY - origin.PositionY), stopAt: 1, map.IsWalkable);
            await origin.ForceMoveAsync(x, y, PushSpeed, (short)bCard.SecondData);
        }
    }

    public static Task PullToAsync(IRandomProvider random, IAliveEntity target, short x, short y, int resistance) =>
        CanBeMoved(target) && !random.RollsPercent(resistance)
            ? SlideAsync(target, x, y, int.MaxValue, away: false, stopAt: 0, GatherSpeed)
            : Task.CompletedTask;

    private static byte SlideSpeed(BCardDto bCard) => bCard.SecondData > 0 ? (byte)bCard.SecondData : PushSpeed;

    // Shown even when the target already stands where it would end up.
    private static Task ShowMovedAsync(IAliveEntity target, BCardDto bCard) =>
        bCard.ThirdData == 1
            ? Task.CompletedTask
            : target.MapInstance?.SendPacketAsync(target.GenerateEff(MovedEffect)) ?? Task.CompletedTask;

    // A caster's own jump back or charge still moves it; only being pushed or pulled is refused.
    private static bool CanBeMoved(IAliveEntity target) =>
        target is not INonPlayableEntity { NpcMonster.CantBeMoved: true };

    /// <summary>
    /// Walks <paramref name="entity" /> one cell at a time along the line to (towardsX, towardsY),
    /// for at most <paramref name="steps" /> cells, stopping before the first wall and never
    /// closing nearer than <paramref name="stopAt" /> cells.
    /// </summary>
    private static async Task SlideAsync(IAliveEntity entity, short towardsX, short towardsY,
        int steps, bool away, int stopAt, byte speed)
    {
        var map = entity.MapInstance?.Map;
        if (map == null)
        {
            return;
        }

        // The step is the sign of the difference, so it runs diagonally when both coordinates
        // differ - the same way everything else in the game moves.
        var stepX = Math.Sign(entity.PositionX - towardsX);
        var stepY = Math.Sign(entity.PositionY - towardsY);
        if (!away)
        {
            stepX = -stepX;
            stepY = -stepY;
        }

        if (stepX == 0 && stepY == 0)
        {
            return;
        }

        var (x, y) = ForcedMovement.Destination(entity.PositionX, entity.PositionY, towardsX, towardsY, steps, stepX, stepY,
            stopAt, map.IsWalkable);

        if (x == entity.PositionX && y == entity.PositionY)
        {
            return;
        }

        // The client has to be told, or it goes on drawing the entity where it was and the two
        // sides stop agreeing about who is within reach of what.
        await entity.ForceMoveAsync(x, y, speed);
    }
}
