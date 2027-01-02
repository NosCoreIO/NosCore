//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.ArenaService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// Who may strike whom.
public static class Hostility
{
    // NoAttack is a state-only gate (locked / sleeping / vehicled); the faction
    // rule below is what decides who's on whose side. Characters and NPCs are
    // allies — players can't kill a shop NPC via a crafted UseSkill packet, and
    // guards never friendly-fire a player — so any ally pairing bails first.
    // Monsters are opposing-faction to both and are free to hit either, apart from
    // a monster summoned to fight beside one of them, which takes its side. Area
    // targets go through this too, so PvP only needs deciding here.
    public static bool CanAttack(IAliveEntity origin, IAliveEntity target) => CanCast(origin) && CanBeStruck(origin, target);

    // Whether the target takes a blow from the origin, whatever state the origin itself is in.
    public static bool CanBeStruck(IAliveEntity origin, IAliveEntity target)
    {
        if (!target.IsAlive) return false;
        if (target.NoAttack) return false;
        if (target is MonsterComponentBundle { Leap: not null }) return false;
        if (IsObject(target)) return false;
        if (FightingPlayer(origin) is { } attacker && StruckPlayer(target) is { } defender)
        {
            return AreOpponents(attacker, defender) && Arena.IsOnFightingGround(origin) && Arena.IsOnFightingGround(target);
        }
        return AreEnemies(origin, target);
    }

    // The statues, trees and signposts of a map have 7 HP: one that fell would take its quest or harvest with it.
    private static bool IsObject(IAliveEntity target) =>
        target is NpcComponentBundle { Race: (byte)MonsterRace.Object };

    // A pet, a partner, a Sun Wolf and the monsters a player or a NosMate summons fight whoever their owner fights.
    private static PlayerComponentBundle? FightingPlayer(IAliveEntity? entity) => entity switch
    {
        PlayerComponentBundle player => player,
        MateComponentBundle mate => mate.OwnerOnMap(),
        MonsterComponentBundle summon => FightingPlayer(summon.Summoner()),
        NpcComponentBundle npc => SunWolfOwner(npc),
        _ => null,
    };

    // A player's summoned monster is not here: nothing yet shows whether the other side can bring it down.
    private static PlayerComponentBundle? StruckPlayer(IAliveEntity entity) => entity switch
    {
        PlayerComponentBundle player => player,
        MateComponentBundle mate => mate.OwnerOnMap(),
        NpcComponentBundle npc => SunWolfOwner(npc),
        _ => null,
    };

    private static PlayerComponentBundle? SunWolfOwner(NpcComponentBundle npc) =>
        npc.IsSunWolf() ? npc.Summoner() as PlayerComponentBundle? : null;

    public static bool IsPvp(IAliveEntity origin, IAliveEntity target) =>
        target is PlayerComponentBundle or MateComponentBundle && FightingPlayer(origin) != null;

    // Who may be helped, which is not everyone who may not be struck: a pet, a partner or a summon has its
    // player's opponents, and someone who can't fight right now still has theirs.
    public static bool AreFriends(IAliveEntity helper, IAliveEntity helped, ISessionRegistry sessions)
    {
        if (AreEnemies(helper, helped)
            || helper is MonsterComponentBundle one && helped is MonsterComponentBundle other && one.Faction != other.Faction)
        {
            return false;
        }

        return helper.ControllingPlayer(sessions) is not { } player || helped.ControllingPlayer(sessions) is not { } opponent
            || !AreOpponents(player, opponent);
    }

    private static bool AreOpponents(PlayerComponentBundle attacker, PlayerComponentBundle defender) =>
        Arena.AreOpponents(attacker, defender) || AreTalentArenaOpponents(attacker, defender)
        || AreRainbowBattleOpponents(attacker, defender) || AreOpponentsOnPvpMap(attacker, defender) || AreAct4Opponents(attacker, defender);

    // Whose side each is on, whether or not either can be struck right now.
    public static bool AreEnemies(IAliveEntity origin, IAliveEntity target) =>
        !AreAllies(origin, target) && !AreOnTheSameSide(origin, target);

    // Only the two fighters in the ring hit each other, and only once their round has started.
    public static bool AreTalentArenaOpponents(PlayerComponentBundle attacker, PlayerComponentBundle defender)
    {
        return attacker.InTalentArenaRing && defender.InTalentArenaRing
            && attacker.TalentArenaTeam != defender.TalentArenaTeam
            && attacker.MapInstance?.MapInstanceType == MapInstanceType.TalentArenaMapInstance
            && defender.MapInstance?.MapInstanceId == attacker.MapInstance.MapInstanceId;
    }

    public static bool AreRainbowBattleOpponents(PlayerComponentBundle attacker, PlayerComponentBundle defender)
    {
        return attacker.RainbowBattleTeam is { } team && defender.RainbowBattleTeam is { } other && team != other
            && attacker.RainbowBattleThawsAt == null && defender.RainbowBattleThawsAt == null
            && attacker.MapInstance?.MapInstanceType == MapInstanceType.RainbowBattleInstance
            && defender.MapInstance?.MapInstanceId == attacker.MapInstance.MapInstanceId;
    }

    public static bool AreOpponentsOnPvpMap(PlayerComponentBundle attacker, PlayerComponentBundle defender)
    {
        return attacker.CharacterId != defender.CharacterId
            && attacker.MapInstance is { IsPvp: true } mapInstance
            && defender.MapInstance?.MapInstanceId == mapInstance.MapInstanceId
            && !attacker.Group.ContainsKey(new Tuple<VisualType, long>(VisualType.Player, defender.VisualId));
    }

    public static bool AreAct4Opponents(PlayerComponentBundle attacker, PlayerComponentBundle defender)
    {
        return attacker.MapInstance is { IsAct4: true } mapInstance
            && defender.MapInstance?.MapInstanceId == mapInstance.MapInstanceId
            && attacker.Faction != FactionType.Neutral && defender.Faction != FactionType.Neutral
            && attacker.Faction != defender.Faction;
    }

    // A mate that has lost all loyalty no longer fights for its owner.
    public static bool CanCast(IAliveEntity origin) =>
        origin.IsAlive && !origin.NoAttack && origin is not MateComponentBundle { Mate.Loyalty: <= 0 };

    // A monster of an Act 4 side, its base camp or a guardian, neither fights that side's players
    // and NosMates nor is fought by them.
    public static bool AreOnTheSameSide(IAliveEntity origin, IAliveEntity target) =>
        SidesWith(target, origin) || SidesWith(origin, target);

    private static bool SidesWith(IAliveEntity monster, IAliveEntity other) =>
        monster is MonsterComponentBundle { Faction: not FactionType.Neutral } sided
        && other switch
        {
            PlayerComponentBundle player => player.Faction == sided.Faction,
            MateComponentBundle mate => mate.Faction == sided.Faction,
            _ => false,
        };

    // Two monsters never hurt each other, and neither does a monster's area skill hurt the monster that cast it.
    private static bool AreAllies(IAliveEntity a, IAliveEntity b) =>
        a.FightsForPlayers() == b.FightsForPlayers() && !AreOpposingCommanders(a, b);

    // The two sides' commanders in Glacernon fight each other, and still no player.
    private static bool AreOpposingCommanders(IAliveEntity a, IAliveEntity b) =>
        a is NpcComponentBundle { Faction: not FactionType.Neutral } one
        && b is NpcComponentBundle { Faction: not FactionType.Neutral } other
        && one.Faction != other.Faction;
}
