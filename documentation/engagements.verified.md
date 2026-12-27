# What a player may start while busy with something else

Generated from the code by `EngagementServiceTests`. Each column is something a player starts or is taken into,
each row what they are busy with. A dash is no obstacle, `no` a refusal without a word, and a name the client's
own line that says why not. The first row that refuses is the one the player hears about.

| | FormParty | BeTakenIntoParty | OpenRaidTeam | JoinRaidTeam | BeInvitedToRaidTeam | BeCalledToRaidGate | RegisterForArenaOfTalents | RegisterForArenaOfMasters | SignUpForMiniGame | PlayMiniGame | SignUpForBattle | PlayBattle | JoinIcebreaker | EnterTimeSpace | BeInvitedToTimeSpace | BoardShip | Trade | BeTradedWith | OpenShop |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| InInstance | - | - | - | - | - | no | RegisterAtArena | RegisterAtArena | no | no | no | no | no | CanNotBeUsedHere | PlayerCanNotBeInvited | no | - | - | - |
| InMiniland | - | - | - | - | - | - | RegisterAtArena | RegisterAtArena | no | no | no | no | no | CanNotBeUsedHere | PlayerCanNotBeInvited | no | - | - | - |
| InArena | - | - | - | - | - | - | - | - | no | no | no | no | no | CanNotBeUsedHere | PlayerCanNotBeInvited | no | - | - | - |
| Fallen | - | - | - | - | - | no | - | - | no | no | no | no | no | no | - | no | - | - | no |
| InRaidTeam | CantPartyAsTeamMember | PlayerIsRaidMember | AlreadyTeamMember | AlreadyMemberOfAnotherTeam | AlreadyMemberOfAnotherTeam | - | TeamMembersCantUseArena | TeamMembersCantUseArena | YouCantRegisterWhileYoureOnRaid | no | - | - | - | - | - | - | RaidMembersCannotTrade | CantTradeRaidMember | TeammateCanNotOpenShop |
| KeepingShop | CannotBeMemberWhileShop | CannotAcceptCharacterWhileShop | - | - | - | - | - | - | - | - | - | - | - | CanNotBeUsedHere | - | no | CanNotTradeShopOwners | CanNotTradeShopOwners | no |
| Trading | - | - | - | - | - | - | - | - | - | - | - | - | - | CanNotBeUsedHere | - | no | AlreadyTrading | TradingWithSomeoneElse | no |
| FightingArenaMatch | NoGroupInBattle | CannotJoinParty | NoGroupInBattle | NoGroupInBattle | CannotJoinParty | - | no | AmongTheUsersThereArePlayersWhoAreAlreadyRegistered | - | - | - | - | - | - | - | - | - | - | - |
| WaitingForArenaMatch | CantPartyDuringQueue | CannotJoinParty | CantPartyDuringQueue | CantPartyDuringQueue | CannotJoinParty | - | no | AmongTheUsersThereArePlayersWhoAreAlreadyRegistered | - | - | - | - | - | - | - | - | - | - | - |
| SignedUpForMiniGame | - | - | - | - | - | - | - | - | YouAreAlreadyRegisteredForAnotherMiniGame | - | - | - | - | - | - | - | - | - | - |
| SignedUpForBattle | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - |
| InParty | - | - | LeavePartyToFormTeam | PartyMembersNotAllowedToBeTeamMembers | PartyMembersNotAllowedToBeTeamMembers | - | TeamMembersCantUseArena | - | - | - | - | - | - | - | - | - | - | - | - |
