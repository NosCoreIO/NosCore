# What can be done to a piece of gear

Generated from the code by `ImprovementTests`. Each column is something done to a piece, each row what can be
true of that piece. A dash is no obstacle, `no` a refusal without a word, a name the client's own line that
says why not, and `depends` an answer that takes more than this one thing, given where the piece is changed.
The first row that refuses is the one the player hears about.

| | UpgradeEquipment | BetOnRarity | CombineResistance | AddCellonOption | UpgradeSpecialist | PerfectSpecialist | UseSoulstone | ExchangeForPartnerGear | FuseCostumes | CarveRune | RemoveRunes | DissolveRune | ApplyShell | EngraveShell | UpgradeShell | PurifyShell | DissolveShell | EnchantFairy | UpgradeFairy | RestoreFairy | ResetFairy | LockFairyEffect |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| LookChanged | - | - | - | - | - | - | - | - | CannotUseItemWithChangedAppearance | - | - | - | - | - | - | - | - | - | - | - | - | - |
| Timed | - | - | - | - | - | - | - | - | BothMaterialsMustBePermanent | - | - | - | - | - | - | - | - | - | - | - | - | - |
| Limited | - | - | - | - | - | - | - | - | depends | - | - | - | - | - | - | - | - | - | - | - | - | - |
| Untradable | - | - | - | - | - | - | - | depends | - | - | - | - | - | - | - | - | - | - | - | - | - | - |
| Unbound | - | depends | - | - | - | - | - | - | BothMaterialsMustBeBound | - | - | - | - | - | - | - | - | - | - | - | - | - |
| Ordinary | - | depends | - | - | - | - | - | - | - | - | - | - | - | TheShellEngravingCanOnlyBe | TheShellUpgradeCanOnlyBe | - | - | - | - | - | - | - |
| BoundToAnother | - | depends | - | - | - | - | - | - | - | CannotCarveNotYourWeapon | CannotCarveNotYourWeapon | RuneSolventCannotBeUsed | ItemBoundToAnotherPlayer | ThatIsSomeoneElseSExclusive | ThatIsSomeoneElseSExclusive | TheShellUpgradePurifierCannotBe | ShellUpgradeSolventCannotBeUsed | FairyBoundToSomeoneElseBetting | FairyBoundToSomeoneElseLevelling | FairyBoundToSomeoneElse | FairyResetHammerCannotBeUsed | TheFairyIsBoundToSomeone |
| PartnerGear | - | - | - | - | - | - | - | no | - | CantBeUsed | - | - | CantShellPartnerItems | - | - | - | - | - | - | - | - | - |
| Champion | - | depends | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - |
| FixedLevel | depends | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - |
| SoulDestroyed | - | - | - | - | CantUseBecauseSoulDestroyed | CantUseBecauseSoulDestroyed | no | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - |
| RuneDamaged | - | - | - | - | - | - | - | - | - | WeaponIsDamaged | - | RuneSolventCannotBeUsed | - | - | - | - | - | - | - | - | - | - |
| RuneDissolved | - | - | - | - | - | - | - | - | - | - | - | RuneSolventCannotBeUsed | - | - | - | - | - | - | - | - | - | - |
| ShellDissolved | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | CannotBeUsedAsAShell | - | - | - | - | - |
| Overcharged | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | FairyOverchargedUseItem | - | - | - |
| Restored | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | FairyRestorationSetAlreadyUsed | - | - |
| EffectLocked | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | depends | - | - | - | CannotBeUsedAsTheItem |
| HasOptions | - | - | - | depends | - | - | - | NoOptionsOnPartnerItems | - | - | - | - | depends | - | - | - | - | - | - | - | - | - |
| HasRunes | - | - | - | - | - | - | - | YouCantTradeRuneWeaponsForPartnerEquipment | - | - | - | - | - | - | - | - | - | - | - | - | - | - |
| CombinesOnlyWithItself | - | - | depends | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - | - |
