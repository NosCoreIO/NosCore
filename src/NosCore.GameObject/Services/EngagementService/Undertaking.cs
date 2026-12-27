//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using System;

// An engagement outside the enum cannot occur. CS8509 stays on, so one without an answer does not compile.
#pragma warning disable CS8524

namespace NosCore.GameObject.Services.EngagementService
{
    // Something a player starts or is taken into, with the answer to each thing they can be busy with.
    // documentation/engagements.verified.md draws the whole table.
    public sealed class Undertaking(Func<Engagement, Ruling> rule)
    {
        public static readonly Undertaking FormParty = new(engagement => engagement switch
        {
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.CantPartyAsTeamMember),
            Engagement.KeepingShop => Ruling.RefusedWith(Game18NConstString.CannotBeMemberWhileShop),
            Engagement.FightingArenaMatch => Ruling.RefusedWith(Game18NConstString.NoGroupInBattle),
            Engagement.WaitingForArenaMatch => Ruling.RefusedWith(Game18NConstString.CantPartyDuringQueue),
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.Fallen or Engagement.Trading
                or Engagement.SignedUpForMiniGame or Engagement.SignedUpForBattle or Engagement.InParty => Ruling.Allowed,
        });

        // The lines are for whoever wants the player in their party.
        public static readonly Undertaking BeTakenIntoParty = new(engagement => engagement switch
        {
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.PlayerIsRaidMember),
            Engagement.KeepingShop => Ruling.RefusedWith(Game18NConstString.CannotAcceptCharacterWhileShop),
            Engagement.FightingArenaMatch or Engagement.WaitingForArenaMatch => Ruling.RefusedWith(Game18NConstString.CannotJoinParty),
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.Fallen or Engagement.Trading
                or Engagement.SignedUpForMiniGame or Engagement.SignedUpForBattle or Engagement.InParty => Ruling.Allowed,
        });

        public static readonly Undertaking OpenRaidTeam = new(engagement => engagement switch
        {
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.AlreadyTeamMember),
            Engagement.FightingArenaMatch => Ruling.RefusedWith(Game18NConstString.NoGroupInBattle),
            Engagement.WaitingForArenaMatch => Ruling.RefusedWith(Game18NConstString.CantPartyDuringQueue),
            Engagement.InParty => Ruling.RefusedWith(Game18NConstString.LeavePartyToFormTeam),
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.Fallen
                or Engagement.KeepingShop or Engagement.Trading or Engagement.SignedUpForMiniGame
                or Engagement.SignedUpForBattle => Ruling.Allowed,
        });

        public static readonly Undertaking JoinRaidTeam = new(engagement => engagement switch
        {
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.AlreadyMemberOfAnotherTeam),
            Engagement.FightingArenaMatch => Ruling.RefusedWith(Game18NConstString.NoGroupInBattle),
            Engagement.WaitingForArenaMatch => Ruling.RefusedWith(Game18NConstString.CantPartyDuringQueue),
            Engagement.InParty => Ruling.RefusedWith(Game18NConstString.PartyMembersNotAllowedToBeTeamMembers),
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.Fallen
                or Engagement.KeepingShop or Engagement.Trading or Engagement.SignedUpForMiniGame
                or Engagement.SignedUpForBattle => Ruling.Allowed,
        });

        // The lines are for the leader who invites.
        public static readonly Undertaking BeInvitedToRaidTeam = new(engagement => engagement switch
        {
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.AlreadyMemberOfAnotherTeam),
            Engagement.FightingArenaMatch or Engagement.WaitingForArenaMatch => Ruling.RefusedWith(Game18NConstString.CannotJoinParty),
            Engagement.InParty => Ruling.RefusedWith(Game18NConstString.PartyMembersNotAllowedToBeTeamMembers),
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.Fallen
                or Engagement.KeepingShop or Engagement.Trading or Engagement.SignedUpForMiniGame
                or Engagement.SignedUpForBattle => Ruling.Allowed,
        });

        // The leader's stone fetches only who can walk away from where they are.
        public static readonly Undertaking BeCalledToRaidGate = new(engagement => engagement switch
        {
            Engagement.InInstance or Engagement.Fallen => Ruling.Refused,
            Engagement.InMiniland or Engagement.InArena or Engagement.InRaidTeam or Engagement.KeepingShop
                or Engagement.Trading or Engagement.FightingArenaMatch or Engagement.WaitingForArenaMatch
                or Engagement.SignedUpForMiniGame or Engagement.SignedUpForBattle or Engagement.InParty => Ruling.Allowed,
        });

        // The arena puts the teams together itself, from players who come alone.
        public static readonly Undertaking RegisterForArenaOfTalents = new(engagement => engagement switch
        {
            Engagement.InInstance or Engagement.InMiniland => Ruling.RefusedWith(Game18NConstString.RegisterAtArena),
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.TeamMembersCantUseArena),
            Engagement.InParty => Ruling.RefusedWith(Game18NConstString.CantRegisterInGroup),
            Engagement.FightingArenaMatch or Engagement.WaitingForArenaMatch => Ruling.RefusedWith(Game18NConstString.AlreadyRegistered3),
            Engagement.InArena or Engagement.Fallen or Engagement.KeepingShop or Engagement.Trading
                or Engagement.SignedUpForMiniGame or Engagement.SignedUpForBattle => Ruling.Allowed,
        });

        // Asked of each member of the party; the lines are for whoever registers it.
        public static readonly Undertaking RegisterForArenaOfMasters = new(engagement => engagement switch
        {
            Engagement.InInstance or Engagement.InMiniland => Ruling.RefusedWith(Game18NConstString.RegisterAtArena),
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.TeamMembersCantUseArena),
            Engagement.FightingArenaMatch or Engagement.WaitingForArenaMatch =>
                Ruling.RefusedWith(Game18NConstString.AmongTheUsersThereArePlayersWhoAreAlreadyRegistered),
            Engagement.InArena or Engagement.Fallen or Engagement.KeepingShop or Engagement.Trading
                or Engagement.SignedUpForMiniGame or Engagement.SignedUpForBattle or Engagement.InParty => Ruling.Allowed,
        });

        public static readonly Undertaking SignUpForMiniGame = new(engagement => engagement switch
        {
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.Fallen =>
                Ruling.RefusedWith(Game18NConstString.CannotEnterNow),
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.YouCantRegisterWhileYoureOnRaid),
            Engagement.SignedUpForMiniGame => Ruling.RefusedWith(Game18NConstString.YouAreAlreadyRegisteredForAnotherMiniGame),
            Engagement.KeepingShop or Engagement.Trading or Engagement.FightingArenaMatch or Engagement.WaitingForArenaMatch
                or Engagement.SignedUpForBattle or Engagement.InParty => Ruling.Allowed,
        });

        // Asked when the sign-up closes and again as each player's turn to be moved comes.
        public static readonly Undertaking PlayMiniGame = new(engagement => engagement switch
        {
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.Fallen =>
                Ruling.RefusedWith(Game18NConstString.CannotEnterNow),
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.YouCantRegisterWhileYoureOnRaid),
            Engagement.KeepingShop or Engagement.Trading or Engagement.FightingArenaMatch or Engagement.WaitingForArenaMatch
                or Engagement.SignedUpForMiniGame or Engagement.SignedUpForBattle or Engagement.InParty => Ruling.Allowed,
        });

        public static readonly Undertaking SignUpForBattle = new(engagement => engagement switch
        {
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.Fallen =>
                Ruling.RefusedWith(Game18NConstString.CannotEnterNow),
            Engagement.InRaidTeam or Engagement.KeepingShop or Engagement.Trading or Engagement.FightingArenaMatch
                or Engagement.WaitingForArenaMatch or Engagement.SignedUpForMiniGame or Engagement.SignedUpForBattle
                or Engagement.InParty => Ruling.Allowed,
        });

        // Asked when the sign-up closes and again as each player's turn to be moved comes.
        public static readonly Undertaking PlayBattle = new(engagement => engagement switch
        {
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.Fallen =>
                Ruling.RefusedWith(Game18NConstString.CannotEnterNow),
            Engagement.InRaidTeam or Engagement.KeepingShop or Engagement.Trading or Engagement.FightingArenaMatch
                or Engagement.WaitingForArenaMatch or Engagement.SignedUpForMiniGame or Engagement.SignedUpForBattle
                or Engagement.InParty => Ruling.Allowed,
        });

        public static readonly Undertaking JoinIcebreaker = new(engagement => engagement switch
        {
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena =>
                Ruling.RefusedWith(Game18NConstString.CannotEnterNow),
            Engagement.Fallen => Ruling.RefusedWith(Game18NConstString.CannotRegisterIcebreakerAfterDeath),
            Engagement.InRaidTeam or Engagement.KeepingShop or Engagement.Trading or Engagement.FightingArenaMatch
                or Engagement.WaitingForArenaMatch or Engagement.SignedUpForMiniGame or Engagement.SignedUpForBattle
                or Engagement.InParty => Ruling.Allowed,
        });

        // Alone, with a stone, through an entrance or into a run a friend is in.
        public static readonly Undertaking EnterTimeSpace = new(engagement => engagement switch
        {
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.KeepingShop
                or Engagement.Trading => Ruling.RefusedWith(Game18NConstString.CanNotBeUsedHere),
            Engagement.Fallen => Ruling.Refused,
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.PartyCantEnterTimeSpace),
            Engagement.FightingArenaMatch or Engagement.WaitingForArenaMatch or Engagement.SignedUpForMiniGame
                or Engagement.SignedUpForBattle or Engagement.InParty => Ruling.Allowed,
        });

        // The line is for whoever invites.
        public static readonly Undertaking BeInvitedToTimeSpace = new(engagement => engagement switch
        {
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.InRaidTeam =>
                Ruling.RefusedWith(Game18NConstString.PlayerCanNotBeInvited),
            Engagement.Fallen or Engagement.KeepingShop or Engagement.Trading
                or Engagement.FightingArenaMatch or Engagement.WaitingForArenaMatch or Engagement.SignedUpForMiniGame
                or Engagement.SignedUpForBattle or Engagement.InParty => Ruling.Allowed,
        });

        public static readonly Undertaking BoardShip = new(engagement => engagement switch
        {
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.Fallen
                or Engagement.KeepingShop or Engagement.Trading => Ruling.Refused,
            Engagement.InRaidTeam or Engagement.FightingArenaMatch or Engagement.WaitingForArenaMatch
                or Engagement.SignedUpForMiniGame or Engagement.SignedUpForBattle or Engagement.InParty => Ruling.Allowed,
        });

        public static readonly Undertaking Trade = new(engagement => engagement switch
        {
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.RaidMembersCannotTrade),
            Engagement.KeepingShop => Ruling.RefusedWith(Game18NConstString.CanNotTradeShopOwners),
            Engagement.Trading => Ruling.RefusedWith(Game18NConstString.AlreadyTrading),
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.Fallen
                or Engagement.FightingArenaMatch or Engagement.WaitingForArenaMatch or Engagement.SignedUpForMiniGame
                or Engagement.SignedUpForBattle or Engagement.InParty => Ruling.Allowed,
        });

        // The lines are for whoever wants to trade with the player.
        public static readonly Undertaking BeTradedWith = new(engagement => engagement switch
        {
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.CantTradeRaidMember),
            Engagement.KeepingShop => Ruling.RefusedWith(Game18NConstString.CanNotTradeShopOwners),
            Engagement.Trading => Ruling.RefusedWith(Game18NConstString.TradingWithSomeoneElse),
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.Fallen
                or Engagement.FightingArenaMatch or Engagement.WaitingForArenaMatch or Engagement.SignedUpForMiniGame
                or Engagement.SignedUpForBattle or Engagement.InParty => Ruling.Allowed,
        });

        // Which maps allow a shop is up to the map.
        public static readonly Undertaking OpenShop = new(engagement => engagement switch
        {
            Engagement.InRaidTeam => Ruling.RefusedWith(Game18NConstString.TeammateCanNotOpenShop),
            Engagement.Fallen or Engagement.KeepingShop or Engagement.Trading => Ruling.Refused,
            Engagement.InInstance or Engagement.InMiniland or Engagement.InArena or Engagement.FightingArenaMatch
                or Engagement.WaitingForArenaMatch or Engagement.SignedUpForMiniGame or Engagement.SignedUpForBattle
                or Engagement.InParty => Ruling.Allowed,
        });

        public Ruling While(Engagement engagement) => rule(engagement);
    }
}
