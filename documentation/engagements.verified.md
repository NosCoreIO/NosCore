# What a player may start while busy with something else

Generated from the code by `EngagementServiceTests`. Each column is something a player starts or is taken into,
each row what they are busy with. A dash is no obstacle, `no` a refusal without a word, and a name the client's
own line that says why not. The first row that refuses is the one the player hears about.

| | FormParty | BeTakenIntoParty | OpenRaidTeam | JoinRaidTeam | BeInvitedToRaidTeam | BeCalledToRaidGate | RegisterForArenaOfTalents | RegisterForArenaOfMasters | SignUpForMiniGame | PlayMiniGame | SignUpForBattle | PlayBattle | JoinIcebreaker | EnterTimeSpace | BeInvitedToTimeSpace | BoardShip | Trade | BeTradedWith | OpenShop |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| InInstance | - | - | - | - | - | no | RegisterAtArena | RegisterAtArena | CannotEnterNow | CannotEnterNow | CannotEnterNow | CannotEnterNow | CannotEnterNow | CanNotBeUsedHere | PlayerCanNotBeInvited | no | - | - | - |
| InMiniland | - | - | - | - | - | - | RegisterAtArena | RegisterAtArena | CannotEnterNow | CannotEnterNow | CannotEnterNow | CannotEnterNow | CannotEnterNow | CanNotBeUsedHere | PlayerCanNotBeInvited | no | - | - | - |
| InArena | - | - | - | - | - | - | - | - | CannotEnterNow | CannotEnterNow | CannotEnterNow | CannotEnterNow | CannotEnterNow | CanNotBeUsedHere | PlayerCanNotBeInvited | no | - | - | - |
| Fallen | - | - | - | - | - | no | - | - | CannotEnterNow | CannotEnterNow | CannotEnterNow | CannotEnterNow | CannotRegisterIcebreakerAfterDeath | no | - | no | - | - | no |
| InRaidTeam | CantPartyAsTeamMember | PlayerIsRaidMember | AlreadyTeamMember | AlreadyMemberOfAnotherTeam | AlreadyMemberOfAnotherTeam | - | TeamMembersCantUseArena | TeamMembersCantUseArena | YouCantRegisterWhileYoureOnRaid | YouCantRegisterWhileYoureOnRaid | - | - | - | PartyCantEnterTimeSpace | PlayerCanNotBeInvited | - | RaidMembersCannotTrade | CantTradeRaidMember | TeammateCanNotOpenShop |
| KeepingShop | CannotBeMemberWhileShop | CannotAcceptCharacterWhileShop | - | - | - | - | - | - | - | - | - | - | - | CanNotBeUsedHere | - | no | CanNotTradeShopOwners | CanNotTradeShopOwners | no |
| Trading | - | - | - | - | - | - | - | - | - | - | - | - | - | CanNotBeUsedHere | - | no | AlreadyTrading | TradingWithSomeoneElse | no |
| FightingArenaMatch | NoGroupInBattle | CannotJoinParty | NoGroupInBattle | NoGroupInBattle | CannotJoinParty | - | AlreadyRegistered3 | AmongTheUsersThereArePlayersWhoAreAlreadyRegistered | - | - | - | - | - | - | - | - | - | - | - |
| WaitingForArenaMatch | CantPartyDuringQueue | CannotJoinParty | CantPartyDuringQueue | CantPartyDuringQueue | CannotJoinParty | - | AlreadyRegistered3 | AmongTheUsersThereArePlayersWhoAreAlreadyRegistered | - | - | - | - | - | - | - | - | - | - | - |
| SignedUpForMiniGame | - | - | - | - | - | - | - | - | YouAreAlreadyRegisteredForAnotherMiniGame | - | - | - | - | - | - | - | - | - | - |
| SignedUpForBattle | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - |
| InParty | - | - | LeavePartyToFormTeam | PartyMembersNotAllowedToBeTeamMembers | PartyMembersNotAllowedToBeTeamMembers | - | CantRegisterInGroup | - | - | - | - | - | - | - | - | - | - | - | - |
