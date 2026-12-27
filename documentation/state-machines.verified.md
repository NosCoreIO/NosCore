# State machines

Generated from the code by `StateMachineChartsTests`. Each arrow is a move the code allows; any other
move is refused and changes nothing.

## Connection

From connecting to a channel until the client leaves it. (`SessionLife`)

```mermaid
stateDiagram-v2
	SigningIn --> AwaitingCode : AskForCode
	SigningIn --> ChoosingCharacter : SignIn
	SigningIn --> Closing : Close
	AwaitingCode --> ChoosingCharacter : SignIn
	AwaitingCode --> Closing : Close
	ChoosingCharacter --> LoadingCharacter : SelectCharacter
	ChoosingCharacter --> Closing : Close
	LoadingCharacter --> EnteringGame : FinishLoading
	LoadingCharacter --> Closing : Close
	EnteringGame --> Arriving : StartGame
	EnteringGame --> Closing : Close
	EnteringGame --> HandedOver : HandOver
	Arriving --> ReceivingLists : ShowMap
	Arriving --> Closing : Close
	Arriving --> HandedOver : HandOver
	ReceivingLists --> InGame : Arrive
	ReceivingLists --> Closing : Close
	ReceivingLists --> HandedOver : HandOver
	InGame --> Closing : Close
	InGame --> HandedOver : HandOver
	Closing --> HandedOver : HandOver
[*] --> SigningIn
```

## Player's life

From the killing blow until the player stands again. (`PlayerLife`)

```mermaid
stateDiagram-v2
	Alive --> Fallen : Fall
	Fallen --> AwaitingAnswer : Ask
	Fallen --> AwaitingSeal : AwaitSeal
	Fallen --> Reviving : Revive
	Fallen --> Alive : StandUp
	AwaitingAnswer --> Reviving : Revive
	AwaitingAnswer --> Reviving : TimeOut
	AwaitingAnswer --> Alive : StandUp
	AwaitingSeal --> Sealed : Seal
	AwaitingSeal --> Alive : StandUp
	Sealed --> Reviving : BreakSeal
	Sealed --> Alive : StandUp
	Reviving --> Fallen : FailToRevive
	Reviving --> Alive : StandUp
[*] --> Alive
```

## What keeps a player busy

Trading and keeping a private shop, one at a time. A blow ends either. Until then the player cannot fight, use items or change gear. (`PlayerOccupation`)

```mermaid
stateDiagram-v2
	Free --> Trading : StartTrade
	Free --> KeepingShop : OpenShop
	Trading --> Free : EndTrade
	KeepingShop --> Free : CloseShop
[*] --> Free
```

## Player's form

What a player appears and moves as. On a mount only HP and MP potions, snacks and the mount's own items work. (`PlayerForm`)

```mermaid
stateDiagram-v2
	Self --> Specialist : Transform
	Self --> Riding : Mount
	Self --> Monster : TakeMonsterForm
	Specialist --> Self : TransformBack
	Specialist --> RidingAsSpecialist : Mount
	Riding --> Self : Dismount
	RidingAsSpecialist --> Specialist : Dismount
	RidingAsSpecialist --> Riding : TransformBack
	Monster --> Self : LeaveMonsterForm
	Monster --> Specialist : Transform
	Monster --> Riding : Mount
[*] --> Self
```

## Pet or partner

Where a mate stands with its owner. (`MateLife`)

```mermaid
stateDiagram-v2
	Home --> WithOwner : Join
	WithOwner --> Recovering : KnockOut
	WithOwner --> Home : GoHome
	Recovering --> WithOwner : Recover
	Recovering --> Home : GoHome
[*] --> Home
```

## Raid, or time-space without a question

A run that starts as soon as somebody walks in. (`RunLife`)

```mermaid
stateDiagram-v2
	Waiting --> UnderWay : Begin
	Waiting --> Ending : End
	Waiting --> Abandoned : Abandon
	UnderWay --> Ending : End
	UnderWay --> Abandoned : Abandon
	Ending --> Ended : ShowEnding
	Ending --> Abandoned : Abandon
	Ended --> Abandoned : Abandon
[*] --> Waiting
```

## Time-space that asks first

A run whose opener confirms the start. (`RunLife`)

```mermaid
stateDiagram-v2
	Waiting --> AwaitingConfirmation : Begin
	Waiting --> Ending : End
	Waiting --> Abandoned : Abandon
	AwaitingConfirmation --> UnderWay : Confirm
	AwaitingConfirmation --> Ending : End
	AwaitingConfirmation --> Abandoned : Abandon
	UnderWay --> Ending : End
	UnderWay --> Abandoned : Abandon
	Ending --> Ended : ShowEnding
	Ending --> Abandoned : Abandon
	Ended --> Abandoned : Abandon
[*] --> Waiting
```

## Talent Arena fighter

One of a match's six fighters. (`TalentArenaFighter`)

```mermaid
stateDiagram-v2
	Waiting --> Called : Call
	Waiting --> Fighting : Fight
	Waiting --> Left : Leave
	Called --> Helping : Arrive
	Called --> Waiting : EndCall
	Called --> Fighting : Fight
	Called --> Left : Leave
	Helping --> Waiting : EndCall
	Helping --> Fighting : Fight
	Helping --> Left : Leave
	Fighting --> Defeated : Fall
	Fighting --> Left : Leave
	Defeated --> Left : Leave
[*] --> Waiting
```
