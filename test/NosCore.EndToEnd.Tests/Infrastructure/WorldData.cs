//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Tests.Shared;
using NosCore.Data.Enumerations.Buff;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Database;
using NosCore.Database.Entities;
using Microsoft.EntityFrameworkCore;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Map;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using FamilyUpgradeType = NosCore.Data.Enumerations.Family.FamilyUpgradeType;
using MapType = NosCore.Database.Entities.MapType;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // The smallest world a server will run: no client files, only what the scenarios stand on.
    // Two open maps joined by a portal, a miniland, a shopkeeper with one item to sell, a broker
    // to talk to, a family manager, a chest and a weapon to hand out, what a new adventurer is
    // given, a mount with its booster, creatures to hit, a market where players may keep a shop,
    // with a grocer, and a gambler who rolls an item's rarity.
    // Characters are added by the scenarios.
    public static class WorldData
    {
        public const short EtcSlots = 84;
        public const short ParcelBoxSize = 20;
        public const string Password = "test";
        public const short Town = 1;
        public const short Meadow = 2;
        public const short SunsetCliff = 98;
        public const short SunsetTeleport = 2188;
        public const short MinilandMap = 20001;
        public const short Seed = 2024;
        public const short ReputationRankingBox = 5994;
        public const long SeedPrice = 100;
        public const short Chest = 3000;
        public const short Blade = 4000;
        public const short Pebble = 2025;
        public const short Potion = 1002;
        public const short PotionHp = 50;
        public const short Hat = 4001;
        public const short Fairy = 4002;
        public const short FairyElementRate = 30;
        public const short FairyMaxElementRate = 70;
        public const short CostumeHat = 4003;

        // Lasts an hour from when it is first worn.
        public const short Amulet = 4004;
        public const long AmuletSeconds = 3600;
        public const byte AmuletLevel = 10;

        // Holds three seeds and two pebbles.
        public const short Box = 4100;
        public const short BoxSeeds = 3;
        public const short BoxPebbles = 2;

        // Holds one blade a swordsman may wield or one an adventurer may, whichever fits who opens it.
        public const short ClassBox = 4101;
        public const short SwordsmanBlade = 4102;
        public const short AdventurerBlade = 4103;

        // A box made to lie on a map, opened where it lies; it holds two pebbles.
        public const short RaidBox = 4105;
        public const short GroundBox = 4104;
        public const short GroundBoxPebbles = 2;
        public const short Bench = 3001;
        public const short PowerSeed = 2026;
        // A quarry: a score above 999 earns a box of seeds, one above 1999 a box of pebbles.
        public const short Quarry = 3003;
        public const short QuarryDurability = 1000;
        public const short QuarryBox = 3004;
        public const short SeparationLetter = 3005;
        public const short QuarrySeeds = 2;
        public const short QuarryPebbles = 3;

        // Kept in the etc pocket like the seeds, but food, so a sort puts it after them.
        public const short Kebab = 9200;
        public const short FriedStrawberries = 2570;
        public const short FullBelly = 861;
        public const int ChestSlots = 4;
        public const short ShopkeeperX = 84;
        public const short ShopkeeperY = 118;
        public static readonly int Shopkeeper = CellId(Town, ShopkeeperX, ShopkeeperY);
        private const short ShopkeeperVNum = 1;
        public static readonly int WeakMonster = CellId(Meadow, 30, 30);
        public static readonly int SturdyMonster = CellId(Meadow, 60, 60);
        private const short WeakVNum = 2;
        public const short SturdyVNum = 3;

        // Takes several hits to fall, so two players can both hit it before it does, and leaves seeds.
        public const int ContestedDrop = 3;
        public static readonly int ContestedMonster = CellId(Meadow, 20, 50);
        private const short ContestedVNum = 20;

        // Stands beside the sample time-space's stone, to be hit from it.
        public static readonly int StoneGuard = CellId(Meadow, (short)(SampleTimeSpaceX - 1), SampleTimeSpaceY);

        // Falls to any hit and takes ten minutes to come back: only one scenario may kill it.
        public static readonly int SlowMonster = CellId(Meadow, 45, 45);
        private const short SlowVNum = 4;
        public const byte FamilySize = 50;

        // Falls to any hit, is back a second later and leaves two pebbles every time.
        public static readonly int Prey = CellId(Meadow, 30, 70);
        public const short PreyVNum = 6;
        public const int PreyDrop = 2;

        // Monsters that are hard to kill keep vnums no instance script spawns, so played scripts fell theirs in one hit.

        // Leaves everyone alone until it is hit, then hits back: a first blow is survived at full
        // HP and a second one is not. It cannot be killed in a scenario.
        public static readonly int Biter = CellId(Meadow, 80, 20);
        private const short BiterVNum = 9901;

        // Leaves everyone alone until it is hit, then hits back hard enough to knock a pet out with one blow.
        public static readonly int Mauler = CellId(Meadow, 90, 60);
        private const short MaulerVNum = 1101;

        // Hits back whoever has its attention, for a single HP a blow, so a fight with it can last.
        public static readonly int Brute = CellId(Meadow, 80, 80);
        private const short BruteVNum = 9902;

        // Notices whoever comes near and keeps hitting them for next to nothing.
        public static readonly int Pester = CellId(Meadow, 70, 50);
        private const short PesterVNum = 9905;

        // Notice whoever comes near and wind up CasterSkill on them for two seconds; one hit fells them
        // for ten minutes, so only one scenario may kill each.
        public static readonly int Caster = CellId(Meadow, 6, 6);
        public static readonly int SecondCaster = CellId(Meadow, 6, 20);
        public static readonly int PillarCaster = CellId(Meadow, 6, 34);
        private const short CasterVNum = 9910;
        public const short CasterSkill = 290;

        // Stand still, strike from up to six cells away and pay for their skill, but only once they are hit.
        public const short ArcherX = 95;
        public const short ArcherY = 78;
        public static readonly int Archer = CellId(Meadow, ArcherX, ArcherY);
        public static readonly int SecondArcher = CellId(Meadow, ArcherX, 92);
        private const short ArcherVNum = 9915;
        public const byte ArcherRange = 6;
        public const short ArcherMp = 100;
        public const short ArcherSkill = 292;
        public const short ArcherSkillMp = 10;

        // Stands at its place without wandering and goes after the monsters that come near it.
        public const short GuardX = 30;
        public const short GuardY = 8;
        public static readonly int Guard = CellId(Meadow, GuardX, GuardY);
        private const short GuardVNum = 9914;

        // Never leaves its cell, and calls two helpers with a support skill that names a target but has no range.
        public const short CallerX = 95;
        public const short CallerY = 8;
        public static readonly int Caller = CellId(Meadow, CallerX, CallerY);
        private const short CallerVNum = 9912;
        public const short HelperVNum = 9913;
        public const short CallSkill = 291;
        public const int HelpersCalled = 2;

        // Two monsters far above a low character's level, each felled by one hit, that give no experience.
        public static readonly int FirstElder = CellId(Meadow, 70, 30);
        public static readonly int SecondElder = CellId(Meadow, 70, 34);
        public static readonly int ThirdElder = CellId(Meadow, 95, 30);
        public static readonly int FourthElder = CellId(Meadow, 95, 34);
        private const short ElderVNum = 9906;

        // Never hits back and is never pushed or pulled; a pushable twin stands beside it.
        public static readonly int Anchored = CellId(Meadow, 46, 90);
        private const short AnchoredVNum = 1102;
        public static readonly int Pushable = CellId(Meadow, 54, 90);

        // Hits back once and blows up doing it: every enemy within two cells takes WigglerBlast, and
        // it is gone. Its blow is magic, which never misses: a miss sets off no blast.
        private const short WigglerVNum = 1100;
        public const int WigglerBlast = 50;
        public const short WigglerX = 50;
        public const short WigglerY = 15;
        public static readonly int Wiggler = CellId(Meadow, WigglerX, WigglerY);

        // Charge Power as the client data has it: melee attack +250 on the Swordsman's next blow,
        // and a basic Swordsman blow to spend it on.
        public const short ChargeSkill = 400;
        public const short ChargeSkillCastId = 12;
        public const int ChargeAttack = 250;
        public const short SwordsmanSwing = 401;

        // Taunting Shot as the client data has it: a Swordsman's debuff from job level 9 that deals
        // no damage and draws the target's attention to the caster.
        public const short TauntSkill = 230;
        public const short TauntSkillCastId = 10;
        public const byte TauntSkillJobLevel = 9;
        public const short SwordsmanSword = 18;
        public const short SwordsmanCrossbow = 68;
        public const short SwordsmanArmor = 94;
        public const short CrossbowBolts = 2082;

        // A skill no adventurer starts with: costly, and a long time before it can be used again.
        public const short SlowSkill = 210;
        public const short SlowSkillCastId = 2;
        public const short SlowSkillMp = 20;
        public static readonly TimeSpan SlowSkillCooldown = TimeSpan.FromSeconds(30);
        public static readonly TimeSpan SlowSkillCastTime = TimeSpan.FromMilliseconds(200);

        // A swordsman skill that uses up a bandage every time it is cast.
        public const short BandageSkill = 211;
        public const short BandageSkillCastId = 4;
        public const short Bandage = 2087;

        // A swordsman skill that carries its caster up to what it strikes.
        public const short RushSkill = 214;
        public const short RushSkillCastId = 11;

        // Aimed at a cell: everything within its radius of that cell is hit.
        // A ranged skill that always pushes what it hits two cells away.
        public const short ShoveSkill = 257;
        public const short ShoveSkillCastId = 27;

        public const short GroundSkill = 255;
        public const short GroundSkillCastId = 25;
        public const byte GroundSkillReach = 8;
        public const byte GroundSkillRadius = 3;

        // Strikes its target and whatever the client listed for it just before the cast.
        public const short ListSkill = 256;
        public const short ListSkillCastId = 26;
        public const byte ListSkillReach = 15;

        // An upgrade of the adventurer's first skill that has it weaken what it strikes.
        public const short WeakeningUpgrade = 202;
        public const short WeakeningCard = 58;

        // A time-space stone on the meadow, far from everything else there.
        public const short StoneX = 5;
        public const short StoneY = 95;
        public const short StoneTimeSpace = 4;

        // The sample time-space, entered on foot from the meadow; its rooms are one open map.
        public const short SampleTimeSpaceX = 15;
        public const short SampleTimeSpaceY = 95;
        public const short SampleRoomMap = 2550;

        // A swordsman's skill cast on a friendly player, laid out like Sacrifice: a card for whoever
        // it is cast on, and one for whoever casts it.
        public const short SacrificeSkill = 213;
        public const short SacrificeSkillCastId = 8;
        public const short SacrificeCircleCard = 59;
        public const short SacrificeSpiritCard = 60;
        public const int SacrificeCardTime = 300;

        // A creature to own as a pet: it has mana, and one skill of its own for its skill bar that takes
        // a moment to cast and three seconds to come back.
        public const short PetVNum = 10;
        public const short PetSkill = 320;
        public const short PetSkillMp = 40;
        public const short PetSkillCooldown = 30;
        public const short PetBasicCooldown = 20;

        // A partner, and a partner card whose one skill is cast on the partner itself and buffs it.
        public const short PartnerVNum = 13;
        public const short PartnerCard = 4005;

        // A player's weapon that cannot be traded, and the partner's the blacksmith turns it into, which can.
        public const short PlayerSword = 4011;
        public const short PlayerSwordDamageMinimum = 20;
        public const short PlayerSwordDamageMaximum = 30;
        public const short PartnerSword = 4012;
        private const byte PartnerWeaponSubType = 12;
        private const short PartnerMorph = 2333;
        private const byte PartnerSkillSet = 9;
        public const short PartnerSkill = 231;
        public const short PartnerSkillMp = 30;
        public const short PartnerSkillCooldown = 300;
        public const short PartnerBuff = 61;

        // Has something to say, so talking to it is answered, and stands away from the shopkeeper.
        public const short BrokerX = 76;
        public const short BrokerY = 118;
        public static readonly int Broker = CellId(Town, BrokerX, BrokerY);
        public const short BrokerDialog = 1;
        private const short BrokerVNum = 5;

        // The one map where players may keep a shop, with a portal in a far corner.
        public const short Market = 3;
        public const short MarketPortalX = 95;
        public const short MarketPortalY = 5;

        // Sells a seed, a blade, a token for reputation and a gem on its first shelf, and a
        // trinket and a sword for reputation on its second.
        private const short GrocerVNum = 8;
        public const short GrocerX = 20;
        public const short GrocerY = 20;
        public static readonly int Grocer = CellId(Market, GrocerX, GrocerY);
        public const long BladePrice = 1000;
        public const short Gem = 2027;
        public const long GemPrice = 5000;
        public const short Token = 2028;
        public const long TokenReputation = 300;
        public const short Trinket = 2030;
        public const long TrinketPrice = 40;
        public const short ReputSword = 4010;
        public const long ReputSwordReputation = 500;

        // Worth something, yet neither sold to a shop nor handed to another player.
        public const short Keepsake = 2029;

        // A quest item, which the warehouse refuses.
        public const short QuestItem = 9702;

        // Two titles a character learns by using them.
        public const short Title = 9390;
        public const short OtherTitle = 9391;

        // Teaches one skill nobody starts with, on the market.
        private const short TeacherVNum = 9701;
        public const short TeacherX = 30;
        public const short TeacherY = 20;
        public static readonly int Teacher = CellId(Market, TeacherX, TeacherY);
        public const short TaughtSkill = SlowSkill;

        // Makes one charm out of two gems, on the market.
        private const short CrafterVNum = 9703;
        public const short CrafterX = 60;
        public const short CrafterY = 60;
        public static readonly int Crafter = CellId(Market, CrafterX, CrafterY);
        public const short Charm = 2036;
        public const short GemsPerCharm = 2;
        public const short CampfireWood = 1375;
        public const short SmallCampfire = 956;
        public const short CampfireDish = 2288;
        public const short FirstIngredient = 2115;
        public const short SecondIngredient = 2295;

        // A mount whose booster gives one buff when it is used and another when the boost runs out,
        // and restores some HP.
        public const short Steed = 5000;
        public const short SteedLook = 2000;
        public const byte SteedSpeed = 20;
        public const byte SteedBoost = 2;
        public const byte SteedBoostSeconds = 2;
        public const byte SteedHpPerLevel = 10;
        public const short Booster = 5001;

        // A mount whose rider earns no experience from kills while in a party.
        public const short LoneSteed = 5003;

        // Shows what its user writes over their head for this many minutes.
        public const short SpeechBubble = 2173;
        public const short SpeechBubbleMinutes = 30;
        public const short BoostCard = 50;
        public const short SteedStartCard = 51;
        public const short SteedEndCard = 52;
        public const int SteedCardTime = 30;

        // Two adventurer skills nobody starts with, cast on oneself: one leaves a light and a heavy
        // bleeding, the other stops bleedings up to the light one's level. Bleedings are in card
        // group 0, as in the client data.
        public const short WoundSkill = 206;
        public const short WoundSkillCastId = 6;
        public const short StopBleedingSkill = 207;
        public const short StopBleedingSkillCastId = 7;
        public const short LightBleeding = 56;
        public const short HeavyBleeding = 57;

        // A skill cast on oneself that puts on a card whose effect stays on its bearer. An adventurer
        // keeps only skills 200 to 210, so it takes one of those nobody else uses.
        public const short WingsSkill = 208;
        public const short WingsSkillCastId = 17;
        public const short WingsCard = 9300;
        public const short WingsCardTime = 600;

        // The Chef card and the skin that dresses it as a masterchef.
        public const short ChefCard = 4575;

        // A swordsman's first card and a stone for the first four cards of a class.
        public const short FencerCard = 901;
        public const short Soulstone = 1620;

        // Keeps one specialist card, with its level and upgrades, in the bag.
        public const short SpecialistHolder = 1906;
        public const short ChefLook = 38;
        public const short MasterchefSkin = 9227;
        public const short MasterchefLook = 37;

        // A potion that tops up the basic specialist bar, and one that adds to the additional bar.
        public const short BasicSpPotion = 1245;
        public const short SpecialistPointPotion = 1244;
        public const int SpPotionPoints = 10_000;

        // Wings for a transformed specialist from +1, with the card they give.
        public const short WingsChanger = 5002;
        public const short SpecialistWingsDesign = 3;
        public const short SpecialistWingsCard = 9301;

        // A buff whose main weapon always puts one mark on what it hits, and whose secondary weapon
        // always puts another. The marks do nothing else, so a monster wearing one fights as before.
        public const short WeaponCard = 53;

        // Cards that act on their bearer every pulse of two seconds, or for as long as they are borne.
        public const short BurnCard = 70;
        public const int BurnPerPulse = 40;
        public const short MendCard = 71;
        public const int MendPerPulse = 30;
        public const short ManaBurnCard = 72;
        public const int ManaBurnPerPulse = 10;
        public const short VigourCard = 73;
        public const int VigourHp = 100;
        public const short LeechCard = 74;
        public const int LeechPercent = 50;
        // Takes resting recovery below nothing, so only a hit or a card can change its bearer's HP and MP.
        public const short NoRestCard = 86;
        public const short FleetingCard = 75;
        public const short ManaShieldCard = 76;
        public const int ManaShieldPercent = 50;
        public const short WardCard = 77;
        public const short HealBlockCard = 78;
        public const short NumbCard = 79;
        public const short RefreshCard = 80;
        public const int RefreshPercent = 10;
        public const short FadingCard = 81;
        public const short AftermathCard = 82;

        // Adventurer skills that put a card on their caster, or take one off.
        public const short DispelSkill = 340;
        public const short DispelSkillCastId = 18;
        public const short HasteSkill = 341;
        public const short HasteSkillCastId = 19;
        public const short HasteCard = 83;
        public const short SprintSkill = 242;
        public const short SprintSkillCastId = 20;
        public const short SprintCard = 84;
        public const short BriefSkill = 243;
        public const short BriefSkillCastId = 21;
        public const short BriefCard = 85;
        // Holds every HP and MP gain, the way 57/42 does.
        public const short NoRecoveryCard = 87;
        // Lands from its skill and takes away one debuff of level 1 or less, the way Letter Received! does.
        public const short LetterSkill = 262;
        public const short LetterSkillCastId = 31;
        public const short LetterCard = 88;
        // A Fairy Booster and the buff it gives, which keeps the worn fairy on.
        public const short FairyBooster = 6201;
        public const short FairyBoostCard = 89;
        // A costume that speeds its wearer up only while hidden, the way the Desert Robe does.
        public const short DesertRobe = 6202;
        public const byte DesertRobeSpeed = 3;
        public const short HideCard = 90;
        // The buff a married couple carries while both are in one group.
        public const short CoupleCard = 91;
        // The cards the server puts on a player by itself: after a failed mission and after an arena revival.
        public const short MissionEndedCard = 96;
        public const short ArenaRevivalCard = 97;
        // A skill that casts only under a buff of the haste group, the way Reload needs its Heating card.
        public const short HeatedSkill = 265;
        public const short HeatedSkillCastId = 32;
        // A training course: a passive that belongs to no class.
        public const short TrainingCourse = 266;
        // The cook card's basic attack, and a skill it unlocks at its second level.
        public const short ChefSwing = 267;
        public const short ChefLevelTwoSkill = 268;
        private const byte ChefSkillClass = 33;
        // A support skill aimed at a selected friend, the way Healing is.
        public const short HealingSkill = 270;
        public const short HealingSkillCastId = 34;
        public const int HealingSkillHp = 50;
        // A blow that hits harder the second and the third time in a row, each with its own animation.
        public const short ComboSkill = 271;
        public const short ComboSkillCastId = 35;
        public const short ComboFirstAnimation = 11;
        public const short ComboSecondAnimation = 12;
        public const short ComboThirdAnimation = 13;
        // Lengthens the reach of its caster's attacks for two seconds.
        public const short RangeSkill = 274;
        public const short RangeSkillCastId = 38;
        public const short RangeCard = 92;
        public const short RangeCardCells = 3;
        // Puts RangeCard on the friend it is aimed at, who may be a NosMate.
        public const short LongReachSkill = 279;
        public const short LongReachSkillCastId = 43;
        // A blow whose card shortens the reach of its bearer's attacks and doubles the MP they cost.
        public const short HobbleSkill = 275;
        public const short HobbleSkillCastId = 39;
        public const short HobbleCard = 94;
        public const short HobbleCells = 4;
        private const short HobbleManaPercent = 100;
        // A card that the first hit on its bearer breaks, which opens OfferedSkill to them.
        public const short OfferingSkill = 277;
        public const short OfferingSkillCastId = 41;
        public const short OfferingCard = 95;
        public const short OfferedSkill = 278;
        public const short OfferedSkillCastId = 42;
        // A skill of the fairy's element, whose blow carries the fairy's rate.
        public const short FireSkill = 273;
        public const short FireSkillCastId = 37;
        // Takes all elemental damage off its bearer, from a skill cast on oneself.
        public const short ElementWardSkill = 272;
        public const short ElementWardSkillCastId = 36;
        public const short ElementWardCard = 93;
        public const short MainWeaponMark = 54;
        public const short SecondaryWeaponMark = 55;

        // The Mother Cuby raid as its script lays it out: its gate on the entrance map, the seal that opens a
        // team, and the field the team starts in with the square behind it.
        public const short JellyEntrance = 2510;
        public const short JellyField = 2511;
        public const short JellySquare = 2512;
        public const short RaidGateX = 20;
        public const short RaidGateY = 5;
        public const short RaidSeal = 1127;
        public const short RaidReward = 4684;
        public const byte RaidLevel = 30;

        // Above Mother Cuby's 30-49 range.
        public const byte AboveRaidLevel = 91;
        public const int RaidTeamMinimum = 5;

        // The Lord Draco raid, which a character wins at most five times a day.
        public const short DracoSeal = 5500;
        public const short LordDraco = 2034;
        public const byte DracoLevel = 75;
        public const byte DracoWinsPerDay = 5;

        // The Glacerus raid, short enough to play through: one lever opens the den, whose boss falls to any hit.
        public const short GlacerusEntrance = 2587;
        public const short GlacerusGrotto = 2588;
        public const short GlacerusDen = 2589;
        public const short GlacerusGateX = 12;
        public const short GlacerusGateY = 43;
        public const short GlacerusSeal = 5512;
        public const short GlacerusReward = 4772;
        public const short MysticalGlacierStone = 4504;

        public static readonly short[] MartialArtistStarterItems =
            [884, 885, 886, 887, 4503, MysticalGlacierStone, 4833, 4834, 4870, 4989, 4995, 4996, 4997, 4998];
        public const short MartialArtistFist = 4756;
        public const short MartialArtistUniform = 4757;
        public const short MartialArtistToken = 4999;
        public const short MartialArtistStarterPotion = 9042;
        public const short MartialArtistPunch = 1525;
        public const short MartialArtistKick = 1529;
        public static readonly short[] MartialArtistSkills =
            [1525, 1526, 1527, 1528, 1529, 1530, 1531, 1532, 1533, 1534, 1535, 1536, 1537, 1538, 1539, 1565];
        public static readonly short[] MartialArtistCourses = [22, 26, 30, LifeExtension, MentalTraining, 46, 50, 54, 58, 60];
        public const short LifeExtension = 38;
        public const short MentalTraining = 42;
        public const int CourseBonus = 400;
        public const byte GlacerusLevel = 80;
        public const short GlacerusRaidId = 17;
        public const short RaidMissionId = 9100;
        public const short MonthlyExperienceMission = 9000;

        // A chain of daily-message achievements, the second carrying the first one's count on, and one
        // more that waits for a higher family level.
        public const short FirstMessageAchievement = 9037;
        public const short SecondMessageAchievement = 9038;
        public const short LevelThreeMessageAchievement = 9039;
        public const short FirstMessageAchievementName = 5900;
        public const short SecondMessageAchievementName = 5901;
        public const short LevelThreeMessageAchievementName = 5902;
        public const int MessageAchievementExperience = 50;
        public const byte MessageAchievementFamilyLevel = 3;

        // The Instant Combat arena, with one standing monster for each wave of the lowest bracket and a
        // prize of two after the first wave.
        public const short InstantCombatArena = 2004;
        public const short InstantCombatWaveVNum = 9903;
        public const short InstantCombatPrize = 9600;
        public const short InstantCombatPrizeAmount = 2;

        // The Sheep Farm raid's map and its sheep, which stand where they appear: the raid's monster is the one
        // this seed already has as the family manager.
        public const short SheepFarm = 2009;
        public const short Sheep = 9;

        // The Bushi King Defence raid's field, its king and its soldiers.
        public const short BushiField = 9307;
        public const short BushiKing = 839;
        public const short BlueSoldier = 2200;

        // The Dodge Meteor raid is played on the Instant Combat's map; its two meteors.
        public const short MeteorField = InstantCombatArena;
        public const short Meteor = 2116;
        public const short HeavyMeteor = 2117;

        // Sells a family its warehouse, to families of the second level and above only.
        public const short FamilyManagerX = 76;
        public const short FamilyManagerY = 108;
        public static readonly int FamilyManager = CellId(Town, FamilyManagerX, FamilyManagerY);
        private const short FamilyManagerVNum = 9;
        private const byte FamilyShop = 48;
        public const short FamilyWarehouse = 3002;
        public const long FamilyWarehousePrice = 500;
        public const byte FamilyWarehouseLevel = 2;

        // Starts the one flower quest when picked up, which a character below its level cannot take.
        public const short WildSoundFlower = 1086;

        // Examines a relict for the gold it costs, giving the one piece the relict holds.
        private const short ArchaeologistVNum = 11;
        private const short ArchaeologistDialog = 2;
        private const byte ArchaeologistShop = 31;
        public const short ArchaeologistX = 100;
        public const short ArchaeologistY = 130;
        public static readonly int Archaeologist = CellId(Town, ArchaeologistX, ArchaeologistY);
        public const short Relict = 2031;
        public const int RelictFee = 10000;
        public const short RelictPiece = 2032;
        public const short FlowerQuest = 5981;
        public const byte FlowerQuestLevel = 20;

        // Done with a single kill of the prey and handed in by nobody, so the kill completes it.
        public const short PreyQuest = 600;
        public const short RaidBossQuest = 601;

        // The same hunt, for a prize of seeds.
        public const short TwoPrizeQuest = 219;
        public const short PrizeQuest = 602;
        private const short PrizeQuestReward = 602;
        public const short PrizeSeeds = 4;

        // Hands out a score quest per button: the first for any level, the second only from level 50.
        private const short ScoreKeeperVNum = 1000;
        public const short ScoreKeeperDialog = 1000;
        public const short ScoreKeeperX = 70;
        public const short ScoreKeeperY = 130;
        public static readonly int ScoreKeeper = CellId(Town, ScoreKeeperX, ScoreKeeperY);
        public const short AnyLevelScoreQuest = 1000;
        public const short HighLevelScoreQuest = 1001;
        public const byte HighLevelScoreQuestLevel = 50;

        // Names the quest it hands out in its button, as the specialist story NPCs do.
        private const short FishermanVNum = 1200;
        public const short FishermanDialog = 1200;
        public const short FishermanX = 60;
        public const short FishermanY = 140;
        public static readonly int Fisherman = CellId(Town, FishermanX, FishermanY);
        public const short FishermanQuest = 1200;
        // The fisherman also hands out a daily quest from a button that picks one of its quests.
        // One prey completes it.
        public const short FishermanDailyQuest = 1201;
        // What the fisherman's named quest leads to.
        public const short FishermanNextQuest = 1202;
        // Done by talking to the fisherman with this many seeds in the bag.
        public const short FishermanNeededQuest = 1203;
        public const short FishermanNeededSeeds = 3;
        // Done by handing the fisherman a seed; it leads to a quest that asks to talk to the fisherman too.
        public const short FishermanHandInQuest = 1204;
        public const short FishermanTalkQuest = 1205;

        // Glacernon: the angels' citadel the ship lands on, the demons' beside it, and the deck the
        // act4-ship script opens. The shipmaster in town takes passengers.
        public const short AngelCitadel = 130;
        public const short DemonCitadel = 131;
        public const short Battlefield = 134;
        public const short CitadelReviveX = 39;
        public const short CitadelReviveY = 42;
        // Each side's guardian in the Angel citadel, and an animal there for a capture to be tried on.
        public static readonly int AngelGuardian = CellId(AngelCitadel, 30, 20);
        public static readonly int DemonGuardian = CellId(AngelCitadel, 30, 50);
        public static readonly int CitadelCritter = CellId(AngelCitadel, 45, 20);
        private const short AngelGuardianVNum = 9907;
        private const short DemonGuardianVNum = 9908;
        private const short CritterVNum = 9909;
        // Lord Mukraju, whom a full bar calls to the demons' camp, falls to any hit.
        public const short MukrajuVNum = 556;
        public const short DemonCampX = 30;
        public const short DemonCampY = 30;
        public const short AngelBaseFlag = 1446;
        public const short AngelCampVNum = 965;
        public const short CaptureSkill = 269;
        public const short CaptureSkillCastId = 33;
        // The deck is drawn on one map's grid and shown to the client as another.
        private const short ShipGrid = 148;
        public const short ShipDeck = 149;
        public const short CaptainVNum = 540;
        private const short CaptainDialog = 433;
        private const short ShipmasterVNum = 14;
        public const short ShipmasterX = 90;
        public const short ShipmasterY = 112;
        public static readonly int Shipmaster = CellId(Town, ShipmasterX, ShipmasterY);
        private const short ShipmasterDialog = 3;

        // Boards the ship to Moritius, one option of a runner whose others go elsewhere.
        public const short MoritiusDeck = 2650;
        public const short PortMoritius = 2631;
        public const short MoritiusLandingX = 7;
        public const short MoritiusLandingY = 46;
        private const short MerchantVNum = 9990;
        public const short MerchantX = 90;
        public const short MerchantY = 122;
        public static readonly int Merchant = CellId(Town, MerchantX, MerchantY);

        // Act 8 has a place of revival of its own, set at its captain.
        public const short Dragonveil = 2700;
        public const short Skytrail = 2701;
        public const short EnricoX = 30;
        public const short EnricoY = 30;
        public static readonly int Enrico = CellId(Dragonveil, EnricoX, EnricoY);
        // Enrico also leads to the Land of Life and tells how long a family member may still stay there today.
        public const short LandOfLife = 2702;

        // Walls all over but for one cell.
        public const short WalledMap = 2710;
        public const short OpenCellX = 10;
        public const short OpenCellY = 12;
        public static readonly int SkytrailBiter = CellId(Skytrail, 20, 20);

        // Falls to one hit.
        public static readonly int SkytrailPrey = CellId(Skytrail, 40, 40);
        public const byte SkytrailPreyLevel = 80;
        public const int SkytrailPreyXp = 5000;
        private const short SkytrailPreyVNum = 9911;

        private const short EnricoVNum = 9989;
        private const short EnricoDialog = 9989;
        private const short MerchantDialog = 9;

        // Gambles an item's rarity, and does nothing else: its shop type offers that one service.
        private const short GamblerVNum = 16;
        public const short GamblerX = 94;
        public const short GamblerY = 112;
        public static readonly int Gambler = CellId(Town, GamblerX, GamblerY);
        private const short GamblerDialog = 4;
        private const byte GamblingShop = 4;
        public const short CellaPowder = 1014;
        public const short EquipmentProtectionScroll = 1218;
        public const short EventEquipmentProtectionScroll = 9458;
        private const byte ProtectionScrollMenu = 26;
        public const short BlessingAmulet = 282;
        public const short ChampionBlade = 4007;
        // Raise a champion item by one rarity from the bag, the first with new options and the second with those it has.
        public const short RandomRisingAmulet = 4018;
        public const short StaticRisingAmulet = 4019;
        // Guards a gamble only on an item bound to the gambler.
        public const short EventAmulet = 4006;
        public const int EventAmuletUses = 3;

        // A bow that holds two shots, reloaded from a box of arrows in the bag.
        public const short Bow = 4009;
        public const byte BowShots = 2;
        public const short ArcherShot = 402;
        public const short Arrows = 2033;

        // Pet food that gives the pet this much experience.
        public const short PetSnack = 2034;
        public const short PetSnackExperience = 50;

        // Pet food that fills loyalty, and the item that takes a summoning book's effect away.
        public const short PremiumPetFood = 2040;
        public const short SummoningBookRemover = 2041;

        // Pet food that raises the pet by one level.
        public const short GourmetPetFood = 2043;

        // Brings a knocked-out pet back beside its owner with half its health.
        public const short PetGuardianAngel = 2042;

        // A mini pet worn for a limited time, shown in hours in its window.
        public const short MiniPet = 4008;
        public const long MiniPetSeconds = 5 * 3600;
        public const long MiniPetPrice = 300;

        // Sends players into the individual arena for a fee, and does nothing else.
        private const short ArenaMasterVNum = 19;
        public const short ArenaMasterX = 120;
        public const short ArenaMasterY = 112;
        public static readonly int ArenaMaster = CellId(Town, ArenaMasterX, ArenaMasterY);
        private const short ArenaMasterDialog = 6;
        public const short IndividualArena = 2006;
        public const short FamilyArena = 2106;

        // The ring a talent arena match is fought in; large enough for the spots its script names.
        private const short TalentArenaRing = 2015;
        private const short TalentArenaRingWidth = 130;
        private const short TalentArenaRingHeight = 105;

        // Registers players for the Arena of Talents and the Arena of Masters. The arenas are so small
        // that wherever the arena master drops a player, the registrar is within reach.
        private const short ArenaRegistrarVNum = 21;
        public const short ArenaRegistrarX = 2;
        public const short ArenaRegistrarY = 2;
        public static readonly int ArenaRegistrar = CellId(IndividualArena, ArenaRegistrarX, ArenaRegistrarY);
        private const short ArenaRegistrarDialog = 7;
        private const short ArenaSize = 5;

        // Adds one entry to the Arena of Masters.
        public const short MasterArenaTicket = 5934;

        // Upgrades weapons and armour and turns them into a partner's, and does nothing else.
        private const short BlacksmithVNum = 18;
        public const short BlacksmithX = 98;
        public const short BlacksmithY = 104;
        public static readonly int Blacksmith = CellId(Town, BlacksmithX, BlacksmithY);
        private const short BlacksmithDialog = 5;
        private const byte BlacksmithShop = 1;
        public const short SoulGem = 1015;
        public const short RiverSand = 1027;

        // Upgrades and perfects specialist cards, through the same upgrade window as the blacksmith.
        private const short AlchemistVNum = 22;
        public const short AlchemistX = 104;
        public const short AlchemistY = 104;
        public static readonly int Alchemist = CellId(Town, AlchemistX, AlchemistY);
        private const short AlchemistDialog = 8;
        private const byte AlchemistShop = 7;

        // Hands out the second of two story chapters from level 19, once the first is played to its
        // end. The first is offered too, so a character with no story is not started on it. Story
        // chapter ids are bytes.
        public const short StorytellerVNum = 9150;
        private const short StorytellerDialog = 9150;
        public const short StorytellerX = 110;
        public const short StorytellerY = 140;
        public static readonly int Storyteller = CellId(Town, StorytellerX, StorytellerY);
        public const byte FirstChapter = 91;
        public const byte NextChapter = 92;
        public const byte NextChapterLevel = 19;
        public const short ChapterStep = 10;
        public static readonly Guid FirstChapterLastStep = new("9150a91c-0000-4000-8000-000000009150");
        public const short ChapterOpeningStep = 5;
        public static readonly Guid FirstChapterOpening = new("9150a91c-0000-4000-8000-000000009105");

        // A chapter on its own whose one step is a run the client plays, paid in seeds.
        public const byte RunChapter = 93;
        public static readonly Guid RunStep = new("9150a91c-0000-4000-8000-000000009310");
        public const short Run = 77;
        public const short RunSeeds = 3;

        // A chapter on its own that waits for the prize hunt and then has one step more.
        public const byte HuntChapter = 94;
        public static readonly Guid HuntStep = new("9150a91c-0000-4000-8000-000000009405");

        public static async Task SeedAsync(NosCoreContext context)
        {
            context.Add(OpenMap(Town, 200, 200));
            var meadow = OpenMap(Meadow, 100, 100);
            // A pillar hides (8,34) from the caster at (6,34), but leaves (8,35) in sight.
            meadow.Data[4 + 34 * 100 + 7] = 3;
            context.Add(meadow);
            context.Add(OpenMap(SunsetCliff, 100, 100));
            context.Add(new MapSpot { MapSpotType = MapSpotType.SunsetCliff, MapId = SunsetCliff, MapX = 15, MapY = 24, Size = 1 });
            context.Add(new Item
            {
                VNum = SunsetTeleport, Name = "Sunset Teleport", Type = NoscorePocketType.Etc, ItemType = ItemType.Magical,
                Effect = ItemEffectType.Teleport, EffectValue = (short)TeleportEffectValue.SunsetTeleport
            });
            context.Add(OpenMap(MinilandMap, 40, 40, NosCore.Packets.Enumerations.MapType.Miniland));
            context.Add(new MapSpot { MapSpotType = MapSpotType.MinilandArrival, MapId = MinilandMap, MapX = 5, MapY = 8, Size = 1 });
            context.Add(new ServicePrice { ServicePriceType = ServicePriceType.FamilyCreation, Gold = 200000 });
            context.Add(new ServicePrice { ServicePriceType = ServicePriceType.Act4Ship, Gold = 50000 });
            context.Add(new ServicePrice { ServicePriceType = ServicePriceType.IndividualArenaEntry, Gold = 500 });
            context.Add(new ServicePrice { ServicePriceType = ServicePriceType.FamilyArenaEntry, Gold = 1000 });
            context.Add(new ServicePrice { ServicePriceType = ServicePriceType.ArenaRevival, Gold = 100 });
            context.Add(new ServicePrice { ServicePriceType = ServicePriceType.Revival, SeedsOfPower = 10 });
            context.Add(new ServicePrice { ServicePriceType = ServicePriceType.MateRevival, SeedsOfPower = 5 });
            context.Add(new ServicePrice { ServicePriceType = ServicePriceType.TimeSpaceGiveUp, SeedsOfPower = 5 });
            context.Add(new Portal
            {
                SourceMapId = Town, SourceX = 90, SourceY = 116,
                DestinationMapId = Meadow, DestinationX = 10, DestinationY = 10,
                Type = PortalType.Open
            });
            context.Add(new Portal
            {
                SourceMapId = Meadow, SourceX = 8, SourceY = 10,
                DestinationMapId = Town, DestinationX = 88, DestinationY = 116,
                Type = PortalType.Open
            });
            context.Add(new Portal
            {
                SourceMapId = Town, SourceX = 70, SourceY = 116,
                DestinationMapId = MinilandMap, DestinationX = 5, DestinationY = 8,
                Type = PortalType.Miniland
            });
            context.Add(new Portal
            {
                SourceMapId = MinilandMap, SourceX = 3, SourceY = 8,
                DestinationMapId = Town, DestinationX = 70, DestinationY = 116,
                Type = PortalType.MapPortal
            });
            context.Add(new Item
            {
                VNum = Seed,
                Name = "seed",
                Type = NoscorePocketType.Etc,
                ItemType = ItemType.Main,
                Price = SeedPrice,
                IsDroppable = true,
                IsSoldable = true,
                IsTradable = true
            });
            context.Add(new Item
            {
                VNum = ReputationRankingBox, Name = "rankingbox", Type = NoscorePocketType.Main, ItemType = ItemType.Box
            });
            // Kept in the miniland pocket, a chest is a warehouse of as many slots as its points.
            context.Add(new Item
            {
                VNum = Chest, Name = "chest", Type = NoscorePocketType.Miniland, ItemType = ItemType.House,
                IsWarehouse = true, MinilandObjectPoint = ChestSlots
            });
            // Something to stand in a miniland wherever its owner likes, and what an invitation there costs.
            context.Add(new Item
            {
                VNum = Bench, Name = "bench", Type = NoscorePocketType.Miniland, ItemType = ItemType.Terrace, Width = 1, Height = 1,
                MinilandObjectPoint = 3
            });
            context.Add(new Item
            {
                VNum = PowerSeed, Name = "powerseed", Type = NoscorePocketType.Etc, ItemType = ItemType.Main, Material = MaterialType.SeedOfPower
            });
            context.Add(new Item
            {
                VNum = Quarry, Name = "quarry", Type = NoscorePocketType.Miniland, ItemType = ItemType.Minigame, Width = 1, Height = 1,
                MinigameType = MinigameType.Quarry, MinilandObjectPoint = QuarryDurability
            });
            context.Add(new Item
            {
                VNum = QuarryBox, Name = "quarrybox", Type = NoscorePocketType.Etc, ItemType = ItemType.Main, Effect = ItemEffectType.MinigameChest, EffectValue = 0
            });
            context.Add(new Item
            {
                VNum = SeparationLetter, Name = "separation", Type = NoscorePocketType.Etc, ItemType = ItemType.Main, Effect = ItemEffectType.MarriageSeparation
            });
            context.Add(new MinigameScore { MinigameScoreId = 1, MinigameType = MinigameType.Quarry, Level = 0, MaximumScore = 999 });
            context.Add(new MinigameScore { MinigameScoreId = 2, MinigameType = MinigameType.Quarry, Level = 1, MaximumScore = 1999 });
            context.Add(new MinigameScore { MinigameScoreId = 3, MinigameType = MinigameType.Quarry, Level = 2, MaximumScore = 2999 });
            context.Add(new MinigameReward { MinigameRewardId = 1, MinigameVNum = Quarry, Level = 0, ItemVNum = Seed, Amount = QuarrySeeds });
            context.Add(new MinigameReward { MinigameRewardId = 2, MinigameVNum = Quarry, Level = 1, ItemVNum = Pebble, Amount = QuarryPebbles });
            context.Add(new MinigameBox { MinigameBoxId = 1, MinigameVNum = Quarry, Level = 0, DurabilityCost = 10 });
            context.Add(new MinigameBox { MinigameBoxId = 2, MinigameVNum = Quarry, Level = 1, DurabilityCost = 15 });
            context.Add(new Item { VNum = FriedStrawberries, Name = "fried strawberries", Type = NoscorePocketType.Etc, ItemType = ItemType.Food });
            context.Add(new BCard { ItemVNum = FriedStrawberries, Type = BCardType.CardType.FairyXpIncrease, SubType = 41, FirstData = 16_000, SecondData = 1 });
            context.Add(new Card { CardId = FullBelly, Name = "full belly", Trigger = CardTrigger.FullBellyI, GroupId = FullBelly });
            context.Add(new Card { CardId = 862, Name = "full belly II", Trigger = CardTrigger.FullBellyII, GroupId = FullBelly });
            context.Add(new Card { CardId = 863, Name = "full belly III", Trigger = CardTrigger.FullBellyIII, GroupId = FullBelly });
            context.Add(new Item { VNum = Kebab, Name = "kebab", Type = NoscorePocketType.Etc, ItemType = ItemType.Food, Hp = 300, Mp = 300 });
            // A weapon that may change hands, unlike what an adventurer starts with.
            context.Add(new Item
            {
                VNum = Blade, Name = "blade", Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, Price = 1000, IsSoldable = true, IsTradable = true
            });
            // A second thing to stack, a potion, and things to wear: a hat, a fairy and a costume hat.
            context.Add(new Item
            {
                VNum = Pebble, Name = "pebble", Type = NoscorePocketType.Etc, ItemType = ItemType.Main, IsDroppable = true
            });
            context.Add(new I18NItem { Key = "seed", RegionType = RegionType.EN, Text = "seed" });
            context.Add(new I18NItem { Key = "pebble", RegionType = RegionType.EN, Text = "pebble" });
            context.Add(new Item
            {
                VNum = Potion, Name = "potion", Type = NoscorePocketType.Main, ItemType = ItemType.Potion, Hp = PotionHp
            });
            context.Add(new Item
            {
                VNum = Hat, Name = "hat", Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.Hat
            });
            context.Add(new Item
            {
                VNum = Fairy, Name = "fairy", Type = NoscorePocketType.Equipment, ItemType = ItemType.Jewelery,
                EquipmentSlot = EquipmentType.Fairy, Element = ElementType.Fire, ElementRate = FairyElementRate, MaxElementRate = FairyMaxElementRate
            });
            context.Add(new Item
            {
                VNum = CostumeHat, Name = "costumehat", Type = NoscorePocketType.Equipment, ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.CostumeHat
            });
            context.Add(new Item
            {
                VNum = Amulet, Name = "amulet", Type = NoscorePocketType.Equipment, ItemType = ItemType.Jewelery,
                EquipmentSlot = EquipmentType.Amulet, ItemValidTime = AmuletSeconds, LevelMinimum = AmuletLevel, Price = 200
            });
            context.Add(new Item
            {
                VNum = Bow, Name = "bow", Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, AmmunitionVNum = Arrows, MaximumAmmo = BowShots
            });
            context.Add(new Item
            {
                VNum = PetSnack, Name = "petsnack", Type = NoscorePocketType.Main, ItemType = ItemType.Teacher,
                Effect = (ItemEffectType)TeacherItemEffectType.PetFood, EffectValue = PetSnackExperience
            });
            context.Add(new Item
            {
                VNum = GourmetPetFood, Name = "gourmetpetfood", Type = NoscorePocketType.Main, ItemType = ItemType.Teacher,
                Effect = (ItemEffectType)TeacherItemEffectType.PetLevelUp
            });
            context.Add(new Item
            {
                VNum = PremiumPetFood, Name = "premiumpetfood", Type = NoscorePocketType.Main, ItemType = ItemType.Teacher,
                Effect = (ItemEffectType)TeacherItemEffectType.PetLevelUp, EffectValue = 1
            });
            context.Add(new Item
            {
                VNum = SummoningBookRemover, Name = "summoningbookremover", Type = NoscorePocketType.Main, ItemType = ItemType.Teacher,
                Effect = (ItemEffectType)TeacherItemEffectType.MateSummoningBook, EffectValue = 1
            });
            context.Add(new Item
            {
                VNum = PetGuardianAngel, Name = "petguardianangel", Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                Effect = ItemEffectType.PetGuardianAngel, EffectValue = 50
            });
            context.Add(new Item { VNum = Arrows, Name = "arrows", Type = NoscorePocketType.Main, ItemType = ItemType.Main });
            context.Add(new Item
            {
                VNum = MiniPet, Name = "minipet", Type = NoscorePocketType.Equipment, ItemType = ItemType.Jewelery,
                EquipmentSlot = EquipmentType.MiniPet, ItemValidTime = MiniPetSeconds, Price = MiniPetPrice
            });
            context.Add(new Item
            {
                VNum = Box, Name = "box", Type = NoscorePocketType.Main, ItemType = ItemType.Special, Effect = ItemEffectType.BoxEffect
            });
            context.Add(new Item
            {
                VNum = RaidBox, Name = "raidbox", Type = NoscorePocketType.Main, ItemType = ItemType.Special, IsRaidItem = true,
                Effect = ItemEffectType.SimpleRaidBox
            });
            context.Add(new Item
            {
                VNum = ClassBox, Name = "classbox", Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                Effect = ItemEffectType.ClassBox
            });
            context.Add(new Item
            {
                VNum = GroundBox, Name = "groundbox", Type = NoscorePocketType.Main, ItemType = ItemType.Map,
                Effect = ItemEffectType.BoxEffect, IsDroppable = true
            });
            context.Add(new Item
            {
                VNum = SwordsmanBlade, Name = "swordsmanblade", Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, Class = (byte)(1 << (byte)CharacterClassType.Swordsman)
            });
            context.Add(new Item
            {
                VNum = AdventurerBlade, Name = "adventurerblade", Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, Class = (byte)(1 << (byte)CharacterClassType.Adventurer)
            });
            context.Add(new Item
            {
                VNum = Steed, Name = "steed", Type = NoscorePocketType.Mount, ItemType = ItemType.Special, Speed = SteedSpeed,
                Morph = SteedLook, SpeedBoost = SteedBoost, SpeedBoostDuration = SteedBoostSeconds,
                SpeedBoostRestoresHpPerLevel = SteedHpPerLevel, SpeedBoostStartCardId = SteedStartCard, SpeedBoostEndCardId = SteedEndCard
            });
            context.Add(new Item
            {
                VNum = LoneSteed, Name = "lonesteed", Type = NoscorePocketType.Mount, ItemType = ItemType.Special, Speed = SteedSpeed,
                Morph = SteedLook, NoPartyExperienceWhileRidden = true
            });
            context.Add(new Item
            {
                VNum = SpeechBubble, Name = "speechbubble", Type = NoscorePocketType.Etc, ItemType = ItemType.Magical,
                Effect = ItemEffectType.SpeechBubble, EffectValue = SpeechBubbleMinutes
            });
            context.Add(new Item
            {
                VNum = Booster, Name = "booster", Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                Effect = ItemEffectType.SpeedBooster
            });
            context.Add(new Item
            {
                VNum = SpecialistHolder, Name = "spholder", Type = NoscorePocketType.Equipment, ItemType = ItemType.Box,
                Effect = ItemEffectType.Holder, EffectValue = (int)HolderEffectValue.SpecialistCard
            });
            context.Add(new Item
            {
                VNum = ChefCard, Name = "chefcard", Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
                EquipmentSlot = EquipmentType.Sp, Morph = ChefLook
            });
            context.Add(new Item
            {
                VNum = FencerCard, Name = "fencercard", Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
                EquipmentSlot = EquipmentType.Sp, ItemSubType = 1, Class = 2, Morph = 2
            });
            context.Add(new Item
            {
                VNum = Soulstone, Name = "soulstone", Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                Effect = ItemEffectType.SpecialistSoulstone, EffectValue = 4
            });
            context.Add(new Item
            {
                VNum = MasterchefSkin, Name = "masterchefskin", Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                Effect = ItemEffectType.SpecialistSkin, EffectValue = ChefLook, Morph = MasterchefLook
            });
            context.Add(new Item
            {
                VNum = BasicSpPotion, Name = "basicsppotion", Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                Effect = ItemEffectType.CraftedSpRecharger, EffectValue = SpPotionPoints
            });
            context.Add(new Item
            {
                VNum = SpecialistPointPotion, Name = "specialistpointpotion", Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                Effect = ItemEffectType.DroppedSpRecharger, EffectValue = SpPotionPoints
            });
            context.Add(new Item
            {
                VNum = WingsChanger, Name = "wingschanger", Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                Effect = ItemEffectType.ChangeSpecialistWings, EffectValue = SpecialistWingsDesign
            });
            context.Add(new Card { CardId = SpecialistWingsCard, Name = "specialistwings", BuffType = BuffType.Good });
            context.Add(new BCard { ItemVNum = WingsChanger, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = SpecialistWingsCard });
            context.Add(new Card { CardId = BoostCard, Name = "boost" });
            context.Add(new Card { CardId = SteedStartCard, Name = "steedstart", Duration = SteedCardTime });
            context.Add(new Card { CardId = SteedEndCard, Name = "steedend", Duration = SteedCardTime });
            context.Add(new Card { CardId = WeaponCard, Name = "weapon", Duration = 6000 });
            context.Add(new Card { CardId = MainWeaponMark, Name = "mainmark", Duration = 10, BuffType = BuffType.Bad });
            context.Add(new Card { CardId = SecondaryWeaponMark, Name = "secondarymark", Duration = 10, BuffType = BuffType.Bad });
            context.Add(new BCard
            {
                CardId = WeaponCard, Type = BCardType.CardType.SpecialEffects2, SubType = 31, FirstData = 100, SecondData = MainWeaponMark
            });
            context.Add(new BCard
            {
                CardId = WeaponCard, Type = BCardType.CardType.SpecialEffects2, SubType = 41, FirstData = 100, SecondData = SecondaryWeaponMark
            });
            context.Add(new Card { CardId = BurnCard, Name = "burn", Duration = 600, BuffType = BuffType.Bad });
            context.Add(new Card { CardId = MendCard, Name = "mend", Duration = 600, BuffType = BuffType.Good });
            context.Add(new Card { CardId = ManaBurnCard, Name = "manaburn", Duration = 600, BuffType = BuffType.Bad });
            context.Add(new Card { CardId = VigourCard, Name = "vigour", Duration = 600, BuffType = BuffType.Good });
            context.Add(new Card { CardId = LeechCard, Name = "leech", Duration = 600, BuffType = BuffType.Good });
            context.Add(new Card { CardId = FleetingCard, Name = "fleeting", Duration = 20, BuffType = BuffType.Good });
            context.Add(new BCard
            {
                CardId = BurnCard, Type = BCardType.CardType.HealingBurningAndCasting, SubType = 12, FirstData = BurnPerPulse, ThirdData = 1
            });
            context.Add(new BCard
            {
                CardId = MendCard, Type = BCardType.CardType.HealingBurningAndCasting, SubType = 11, FirstData = MendPerPulse, ThirdData = 1
            });
            context.Add(new BCard
            {
                CardId = ManaBurnCard, Type = BCardType.CardType.HealingBurningAndCasting, SubType = 22, FirstData = ManaBurnPerPulse,
                ThirdData = 1
            });
            context.Add(new BCard { CardId = VigourCard, Type = BCardType.CardType.MaxHpmp, SubType = 11, FirstData = VigourHp });
            context.Add(new BCard { CardId = LeechCard, Type = BCardType.CardType.Reflection, SubType = 11, FirstData = LeechPercent });
            context.Add(new Card { CardId = NoRestCard, Name = "no rest", Duration = 600, BuffType = BuffType.Bad });
            context.Add(new BCard { CardId = NoRestCard, Type = BCardType.CardType.Recovery, SubType = 12, FirstData = 10000 });
            context.Add(new BCard { CardId = NoRestCard, Type = BCardType.CardType.Recovery, SubType = 22, FirstData = 10000 });
            context.Add(new Card { CardId = ManaShieldCard, Name = "manashield", Duration = 600, BuffType = BuffType.Good });
            context.Add(new Card { CardId = WardCard, Name = "ward", Duration = 600, BuffType = BuffType.Good });
            context.Add(new Card { CardId = HealBlockCard, Name = "healblock", Duration = 600, BuffType = BuffType.Bad });
            context.Add(new Card { CardId = NumbCard, Name = "numb", Duration = 600, BuffType = BuffType.Good });
            context.Add(new Card { CardId = RefreshCard, Name = "refresh", Duration = 600, BuffType = BuffType.Good });
            context.Add(new Card
            {
                CardId = FadingCard, Name = "fading", Duration = 20, BuffType = BuffType.Good, TimeoutBuff = AftermathCard, TimeoutBuffChance = 100
            });
            context.Add(new Card { CardId = AftermathCard, Name = "aftermath", Duration = 600, BuffType = BuffType.Bad });
            context.Add(new BCard
            {
                CardId = ManaShieldCard, Type = BCardType.CardType.LightAndShadow, SubType = 11, FirstData = ManaShieldPercent
            });
            context.Add(new BCard { CardId = WardCard, Type = BCardType.CardType.DebuffResistance, SubType = 12, FirstData = 5, SecondData = 100 });
            context.Add(new BCard { SkillVNum = DispelSkill, Type = BCardType.CardType.Buff, SubType = 12, FirstData = 100, SecondData = WingsCard });
            context.Add(new BCard { SkillVNum = HasteSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = HasteCard });
            context.Add(new BCard { SkillVNum = SprintSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = SprintCard });
            context.Add(new BCard { SkillVNum = BriefSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = BriefCard });
            context.Add(new BCard { CardId = HealBlockCard, Type = BCardType.CardType.TimeCircleSkills, SubType = 22 });
            context.Add(new BCard { CardId = NumbCard, Type = BCardType.CardType.TimeCircleSkills, SubType = 21 });
            context.Add(new Card { CardId = HasteCard, Name = "haste", Duration = 600, BuffType = BuffType.Good, GroupId = 7 });
            context.Add(new Card { CardId = SprintCard, Name = "sprint", Duration = 600, BuffType = BuffType.Good, GroupId = 7 });
            context.Add(new Card { CardId = BriefCard, Name = "brief", Duration = 20, BuffType = BuffType.Good });
            context.Add(new Card { CardId = NoRecoveryCard, Name = "norecovery", Duration = 600, BuffType = BuffType.Bad });
            context.Add(new BCard { CardId = NoRecoveryCard, Type = BCardType.CardType.SummonedMonsterAttack, SubType = 42 });
            context.Add(SelfSkill(LetterSkill, LetterSkillCastId));
            context.Add(new BCard { SkillVNum = LetterSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = LetterCard });
            context.Add(new Card { CardId = LetterCard, Name = "letter", Duration = 600, BuffType = BuffType.Good });
            context.Add(new BCard { CardId = LetterCard, Type = BCardType.CardType.RaidAttackAndStoredDamage, SubType = 51, FirstData = 1, SecondData = 1 });
            context.Add(new Item
            {
                VNum = FairyBooster, Name = "fairybooster", Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                Effect = ItemEffectType.FairyBooster
            });
            context.Add(new Card { CardId = FairyBoostCard, Name = "fairyboost", Duration = 600, BuffType = BuffType.Good });
            context.Add(new BCard { ItemVNum = FairyBooster, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = FairyBoostCard });
            context.Add(Worn(DesertRobe, EquipmentType.CostumeSuit, ItemType.Fashion));
            context.Add(new BCard { ItemVNum = DesertRobe, Type = BCardType.CardType.Move, SubType = 31, FirstData = DesertRobeSpeed });
            context.Add(new Card { CardId = HideCard, Name = "hide", Duration = 600, BuffType = BuffType.Good });
            context.Add(new Card { CardId = CoupleCard, Name = "couple", BuffType = BuffType.Good, Trigger = CardTrigger.SpouseInGroup });
            context.Add(new Card { CardId = MissionEndedCard, Name = "missionended", BuffType = BuffType.Bad, Duration = 600, Trigger = CardTrigger.MissionEnded });
            context.Add(new Card { CardId = ArenaRevivalCard, Name = "arenarevival", BuffType = BuffType.Good, Duration = 50, Trigger = CardTrigger.ArenaRevival });
            context.Add(new BCard { CardId = HideCard, Type = BCardType.CardType.SpecialActions, SubType = 51 });
            context.Add(SelfSkill(HeatedSkill, HeatedSkillCastId));
            context.Add(new BCard { SkillVNum = HeatedSkill, Type = BCardType.CardType.FullMoonSkills, SubType = 51, FirstData = SprintCard });
            context.Add(new BCard { SkillVNum = HeatedSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = BriefCard });
            context.Add(new Skill
            {
                SkillVNum = TrainingCourse, Name = "skill266", CastId = 60, SkillType = 0, Effect = -1, AttackAnimation = -1, CastAnimation = -1,
                CastEffect = -1
            });
            context.Add(new Skill
            {
                SkillVNum = ChefSwing, Name = "skill267", CastId = 0, SkillType = 1, Class = ChefSkillClass, UpgradeType = ChefLook,
                Type = 0, Range = 1, CastTime = 2, Cooldown = 6, Effect = 200, AttackAnimation = 11, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Skill
            {
                SkillVNum = ChefLevelTwoSkill, Name = "skill268", CastId = 1, SkillType = 1, Class = ChefSkillClass, UpgradeType = ChefLook,
                LevelMinimum = 2, TargetType = 1, Cooldown = 6, Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Skill
            {
                SkillVNum = HealingSkill, IsAdventurerSkill = true, Name = "skill270", CastId = HealingSkillCastId, SkillType = 1, Type = 1,
                Range = 7, Cooldown = 6, Kind = SkillKind.Support, Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new BCard
            {
                SkillVNum = HealingSkill, Type = BCardType.CardType.HealingBurningAndCasting, SubType = 11, FirstData = HealingSkillHp
            });
            context.Add(new Skill
            {
                SkillVNum = ComboSkill, IsAdventurerSkill = true, Name = "skill" + ComboSkill, CastId = ComboSkillCastId, SkillType = 1, Type = 0,
                Range = 1, Cooldown = 6, Effect = 200, AttackAnimation = ComboFirstAnimation, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Skill
            {
                SkillVNum = FireSkill, IsAdventurerSkill = true, Name = "skill" + FireSkill, CastId = FireSkillCastId, SkillType = 1, Type = 0,
                Element = (byte)ElementType.Fire, Range = 7, Cooldown = 6, Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Skill
            {
                SkillVNum = LongReachSkill, IsAdventurerSkill = true, Name = "skill" + LongReachSkill, CastId = LongReachSkillCastId, SkillType = 1,
                Type = 1, Range = 7, Cooldown = 6, Kind = SkillKind.Support, Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new BCard { SkillVNum = LongReachSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = RangeCard });
            // Magical, so its blow never misses.
            context.Add(new Skill
            {
                SkillVNum = HobbleSkill, IsAdventurerSkill = true, Name = "skill" + HobbleSkill, CastId = HobbleSkillCastId, SkillType = 1, Type = 2,
                Range = 7, Cooldown = 6, Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Card { CardId = HobbleCard, Name = "hobble", Duration = 600, BuffType = BuffType.Bad });
            context.Add(new BCard { SkillVNum = HobbleSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = HobbleCard });
            context.Add(new BCard { CardId = HobbleCard, Type = BCardType.CardType.FearSkill, SubType = 32, FirstData = HobbleCells });
            context.Add(new BCard { CardId = HobbleCard, Type = BCardType.CardType.Casting, SubType = 21, FirstData = HobbleManaPercent });
            context.Add(SelfSkill(OfferingSkill, OfferingSkillCastId));
            context.Add(new Skill
            {
                SkillVNum = OfferedSkill, IsAdventurerSkill = true, Name = "skill" + OfferedSkill, CastId = OfferedSkillCastId, SkillType = 1, Type = 2,
                Range = 7, Cooldown = 6, Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Card { CardId = OfferingCard, Name = "offering", Duration = 600, BuffType = BuffType.Good });
            context.Add(new BCard { SkillVNum = OfferingSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = OfferingCard });
            context.Add(new BCard { CardId = OfferingCard, Type = BCardType.CardType.BuffStacks, SubType = 41, FirstData = 1, SecondData = OfferingCard });
            context.Add(new BCard { CardId = OfferingCard, Type = BCardType.CardType.MeditationSkill, SubType = 11, FirstData = 100, SecondData = OfferedSkill });
            context.Add(SelfSkill(ElementWardSkill, ElementWardSkillCastId));
            context.Add(SelfSkill(RangeSkill, RangeSkillCastId));
            context.Add(new Card { CardId = RangeCard, Name = "range", Duration = 20, BuffType = BuffType.Good });
            context.Add(new Card { CardId = ElementWardCard, Name = "elementward", Duration = 600, BuffType = BuffType.Good });
            context.Add(new Combo { SkillVNum = ComboSkill, Hit = 2, Animation = ComboSecondAnimation, Effect = 200 });
            context.Add(new Combo { SkillVNum = ComboSkill, Hit = 3, Animation = ComboThirdAnimation, Effect = 200 });
            context.Add(new BCard { CardId = RangeCard, Type = BCardType.CardType.FearSkill, SubType = 31, FirstData = RangeCardCells });
            context.Add(new BCard { SkillVNum = ElementWardSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = ElementWardCard });
            context.Add(new BCard { SkillVNum = RangeSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = RangeCard });
            context.Add(new BCard
            {
                CardId = ElementWardCard, Type = BCardType.CardType.ElementalDamageChance, SubType = 12, FirstData = 100, SecondData = 100
            });
            context.Add(SelfSkill(DispelSkill, DispelSkillCastId));
            context.Add(SelfSkill(HasteSkill, HasteSkillCastId));
            context.Add(SelfSkill(SprintSkill, SprintSkillCastId));
            context.Add(SelfSkill(BriefSkill, BriefSkillCastId));
            context.Add(new BCard
            {
                CardId = RefreshCard, Type = BCardType.CardType.RecoveryAndDamagePercent, SubType = 11, FirstData = RefreshPercent, ThirdData = 1
            });
            // The card an item gives is the one its buff effect names.
            context.Add(new BCard { ItemVNum = Booster, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = BoostCard });
            context.Add(new Skill
            {
                SkillVNum = WoundSkill, IsAdventurerSkill = true, Name = "skill206", CastId = WoundSkillCastId, SkillType = 1, TargetType = 1, Cooldown = 6,
                Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Skill
            {
                SkillVNum = StopBleedingSkill, IsAdventurerSkill = true, Name = "skill207", CastId = StopBleedingSkillCastId, SkillType = 1, TargetType = 1, Cooldown = 6,
                Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Skill
            {
                SkillVNum = WingsSkill, IsAdventurerSkill = true, Name = "skill208", CastId = WingsSkillCastId, SkillType = 1, TargetType = 1, Cooldown = 6,
                Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Card { CardId = WingsCard, Name = "wings", Level = 1, Duration = WingsCardTime, BuffType = BuffType.Good, HasLastingEffect = true });
            context.Add(new BCard { SkillVNum = WingsSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = WingsCard });
            context.Add(new Card { CardId = LightBleeding, Name = "lightbleeding", Level = 1, Duration = 600, BuffType = BuffType.Bad });
            context.Add(new Card { CardId = HeavyBleeding, Name = "heavybleeding", Level = 3, Duration = 600, BuffType = BuffType.Bad });
            context.Add(new BCard { SkillVNum = WoundSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = LightBleeding });
            context.Add(new BCard { SkillVNum = WoundSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = HeavyBleeding });
            context.Add(new BCard { SkillVNum = StopBleedingSkill, Type = BCardType.CardType.Buff, SubType = 51, FirstData = 0, SecondData = 2 });
            context.Add(new RollGeneratedItem
            {
                OriginalItemVNum = Box, ItemGeneratedVNum = Seed, ItemGeneratedAmount = BoxSeeds, Probability = 1, MaximumOriginalItemRare = 8
            });
            context.Add(new RollGeneratedItem
            {
                OriginalItemVNum = Box, ItemGeneratedVNum = Pebble, ItemGeneratedAmount = BoxPebbles, Probability = 1, MaximumOriginalItemRare = 8
            });
            context.Add(new RollGeneratedItem
            {
                OriginalItemVNum = RaidBox, ItemGeneratedVNum = Seed, ItemGeneratedAmount = BoxSeeds, Probability = 1, MaximumOriginalItemRare = 8
            });
            context.Add(new RollGeneratedItem
            {
                OriginalItemVNum = GroundBox, ItemGeneratedVNum = Pebble, ItemGeneratedAmount = GroundBoxPebbles, Probability = 1,
                MaximumOriginalItemRare = 8
            });
            context.Add(new RollGeneratedItem
            {
                OriginalItemVNum = ClassBox, ItemGeneratedVNum = SwordsmanBlade, ItemGeneratedAmount = 1, Probability = 1,
                MaximumOriginalItemRare = 8, RollGroup = 0
            });
            context.Add(new RollGeneratedItem
            {
                OriginalItemVNum = ClassBox, ItemGeneratedVNum = AdventurerBlade, ItemGeneratedAmount = 1, Probability = 1,
                MaximumOriginalItemRare = 8, RollGroup = 1
            });
            // What a new adventurer is given: its club, its catapult, its clothes, and its three skills.
            context.Add(Worn(1, EquipmentType.MainWeapon, ItemType.Weapon));
            context.Add(Worn(8, EquipmentType.SecondaryWeapon, ItemType.Weapon));
            context.Add(Worn(12, EquipmentType.Armor, ItemType.Armor));
            // What each class wears from the moment it is taken, as world.yml lists it.
            foreach (var (weapon, second, armor) in new[] { (SwordsmanSword, SwordsmanCrossbow, SwordsmanArmor), ((short)32, (short)78, (short)107), ((short)46, (short)86, (short)120) })
            {
                context.Add(Worn(weapon, EquipmentType.MainWeapon, ItemType.Weapon));
                context.Add(Worn(second, EquipmentType.SecondaryWeapon, ItemType.Weapon));
                context.Add(Worn(armor, EquipmentType.Armor, ItemType.Armor));
            }

            foreach (var ammunition in new short[] { 2081, CrossbowBolts, 2083 })
            {
                context.Add(new Item { VNum = ammunition, Name = "item" + ammunition, Type = NoscorePocketType.Etc, ItemType = ItemType.Main });
            }

            // As the client data has them: skill type 1 is an active skill.
            context.Add(new Skill
            {
                SkillVNum = 200, Name = "skill200", IsAdventurerSkill = true, CastId = 0, SkillType = 1, Type = 0, Range = 1, CastTime = 2, Cooldown = 6,
                Effect = 200, AttackAnimation = 11, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Skill
            {
                SkillVNum = 201, Name = "skill201", IsAdventurerSkill = true, CastId = 1, SkillType = 1, Type = 1, Range = 7, CastTime = 6, Cooldown = 6,
                Effect = 201, AttackAnimation = 23, CastAnimation = 26, CastEffect = -1
            });
            context.Add(new Skill
            {
                SkillVNum = 209, Name = "skill209", IsAdventurerSkill = true, CastId = 16, SkillType = 1, CastTime = 6, Cooldown = 150, MpCost = 10,
                UpgradeSkill = 3, LevelMinimum = 1, Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            // What a new martial artist is given, as world.yml lists it: its equipment and its class skills,
            // led by its punch and its kick.
            foreach (var vnum in MartialArtistStarterItems.Where(v => v != MysticalGlacierStone))
            {
                context.Add(new Item { VNum = vnum, Name = "item" + vnum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Armor });
            }

            context.Add(Worn(MartialArtistFist, EquipmentType.MainWeapon, ItemType.Weapon));
            context.Add(Worn(MartialArtistToken, EquipmentType.SecondaryWeapon, ItemType.Weapon));
            context.Add(Worn(MartialArtistUniform, EquipmentType.Armor, ItemType.Armor));
            context.Add(new Item { VNum = MartialArtistStarterPotion, Name = "item" + MartialArtistStarterPotion, Type = NoscorePocketType.Main, ItemType = ItemType.Potion });
            foreach (var vnum in MartialArtistSkills)
            {
                context.Add(new Skill
                {
                    SkillVNum = vnum, Name = "skill" + vnum, Class = (byte)CharacterClassType.MartialArtist, SkillType = 1,
                    CastId = (short)(vnum == MartialArtistPunch ? 0 : vnum == MartialArtistKick ? 1 : vnum - 1520), CpCost = 5,
                    Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
                });
            }

            foreach (var vnum in MartialArtistCourses)
            {
                context.Add(new Skill
                {
                    SkillVNum = vnum, Name = "skill" + vnum, CastId = vnum, CpCost = 5,
                    Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
                });
            }

            context.Add(new BCard { SkillVNum = LifeExtension, Type = BCardType.CardType.MaxHpmp, SubType = 11, FirstData = CourseBonus });
            context.Add(new BCard { SkillVNum = MentalTraining, Type = BCardType.CardType.MaxHpmp, SubType = 21, FirstData = CourseBonus });

            // As the client data has them: skill type 2 is an upgrade of the skill its UpgradeSkill names.
            context.Add(new Skill
            {
                SkillVNum = WeakeningUpgrade, IsAdventurerSkill = true, Name = "skill202", CastId = 0, SkillType = 2, UpgradeSkill = 200, Effect = -1,
                AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Card { CardId = WeakeningCard, Name = "weakening", Duration = 300, BuffType = BuffType.Bad });
            await context.SaveChangesAsync();
            context.Add(new BCard { SkillVNum = WeakeningUpgrade, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = WeakeningCard });
            context.Add(new Skill
            {
                SkillVNum = SlowSkill, IsAdventurerSkill = true, Name = "skill210", CastId = SlowSkillCastId, SkillType = 1, Type = 0, Range = 1, CastTime = (short)(SlowSkillCastTime.TotalMilliseconds / 100 + 1),
                Cooldown = (short)(SlowSkillCooldown.TotalMilliseconds / 100), MpCost = SlowSkillMp, Effect = 200, AttackAnimation = 11, CastAnimation = -1, CastEffect = -1
            });

            context.Add(new Item { VNum = Bandage, Name = "bandage", Type = NoscorePocketType.Etc, ItemType = ItemType.Magical, Effect = ItemEffectType.Bandage });
            context.Add(new Skill
            {
                SkillVNum = BandageSkill, Name = "skill211", CastId = BandageSkillCastId, SkillType = 1, Class = 1, Type = 0, Range = 1,
                CastTime = 2, Cooldown = 6, ItemVNum = Bandage, Effect = 200, AttackAnimation = 11, CastAnimation = -1, CastEffect = -1
            });

            context.Add(new Skill
            {
                SkillVNum = SacrificeSkill, Name = "skill213", CastId = SacrificeSkillCastId, SkillType = 1,
                Class = (byte)CharacterClassType.Swordsman, Type = 0, TargetType = 2, Range = 10, CastTime = 0, Cooldown = 40,
                Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Card { CardId = SacrificeCircleCard, Name = "sacrificecircle", Duration = SacrificeCardTime });
            context.Add(new Card { CardId = SacrificeSpiritCard, Name = "sacrificespirit", Duration = SacrificeCardTime });
            await context.SaveChangesAsync();
            context.Add(new BCard { ItemVNum = Bandage, Type = BCardType.CardType.Buff, SubType = 51, FirstData = 0, SecondData = 2 });
            context.Add(new BCard
            {
                SkillVNum = SacrificeSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = SacrificeCircleCard
            });
            context.Add(new BCard
            {
                SkillVNum = SacrificeSkill, Type = BCardType.CardType.MeditationSkill, SubType = 51, FirstData = 100,
                SecondData = SacrificeSpiritCard
            });

            context.Add(new Skill
            {
                SkillVNum = TauntSkill, Name = "skill230", CastId = TauntSkillCastId, SkillType = 1, Type = 1, Class = 1,
                LevelMinimum = TauntSkillJobLevel, Range = 10, CastTime = 6, Cooldown = 100, MpCost = 30, Kind = SkillKind.Debuff,
                UsesSecondaryWeapon = true, Effect = 528, AttackAnimation = 23, CastAnimation = 26, CastEffect = 527
            });
            context.Add(new Skill
            {
                SkillVNum = ChargeSkill, Name = "skill400", CastId = ChargeSkillCastId, SkillType = 1,
                Class = (byte)CharacterClassType.Swordsman, Type = 4, TargetType = 1, Cooldown = 6,
                Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Skill
            {
                SkillVNum = SwordsmanSwing, Name = "skill401", CastId = 0, SkillType = 1, Class = (byte)CharacterClassType.Swordsman,
                Type = 0, Range = 1, CastTime = 2, Cooldown = 6, Effect = 200, AttackAnimation = 11, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Skill
            {
                SkillVNum = ArcherShot, Name = "skill402", CastId = 0, SkillType = 1, Class = (byte)CharacterClassType.Archer,
                Type = 1, Range = 7, CastTime = 2, Cooldown = 6, Effect = 200, AttackAnimation = 11, CastAnimation = -1, CastEffect = -1
            });
            await context.SaveChangesAsync();
            context.Add(new BCard { SkillVNum = TauntSkill, Type = BCardType.CardType.SpecialEffects2, SubType = 11, FirstData = 1 });
            context.Add(new BCard { SkillVNum = ChargeSkill, Type = BCardType.CardType.AttackPower, SubType = 21, FirstData = ChargeAttack });

            context.Add(new Skill
            {
                SkillVNum = RushSkill, Name = "skill214", CastId = RushSkillCastId, SkillType = 1, Type = 0, Class = 1, Range = 8,
                CastTime = 2, Cooldown = 6, Effect = 200, AttackAnimation = 11, CastAnimation = -1, CastEffect = -1
            });
            await context.SaveChangesAsync();
            context.Add(new BCard { SkillVNum = RushSkill, Type = BCardType.CardType.SpecialActions, SubType = 31, FirstData = 8, SecondData = 13 });
            context.Add(new Skill
            {
                SkillVNum = ShoveSkill, IsAdventurerSkill = true, Name = "skill" + ShoveSkill, CastId = ShoveSkillCastId, SkillType = 1,
                Type = 1, Range = 7, CastTime = 0, Cooldown = 6, Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            await context.SaveChangesAsync();
            context.Add(new BCard { SkillVNum = ShoveSkill, Type = BCardType.CardType.JumpBackPush, SubType = 21, FirstData = 100, SecondData = 2 });
            context.Add(new Skill
            {
                SkillVNum = GroundSkill, IsAdventurerSkill = true, Name = "skill" + GroundSkill, CastId = GroundSkillCastId, SkillType = 1,
                Type = 0, TargetType = 3, HitType = 1, Range = GroundSkillReach, TargetRange = GroundSkillRadius, Cooldown = 6,
                Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            context.Add(new Skill
            {
                SkillVNum = ListSkill, IsAdventurerSkill = true, Name = "skill" + ListSkill, CastId = ListSkillCastId, SkillType = 1,
                Type = 0, TargetType = 0, HitType = 3, Range = ListSkillReach, TargetRange = 0, Cooldown = 6,
                Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });

            // As the client data has them: skill type 5 is a skill for a NosMate's skill bar.
            context.Add(new Skill
            {
                SkillVNum = PetSkill, Name = "skill220", CastId = 3, SkillType = 5, Type = 0, Range = 1, CastTime = 2,
                Cooldown = PetSkillCooldown, MpCost = PetSkillMp, Effect = 220, AttackAnimation = 12, CastAnimation = -1, CastEffect = -1
            });

            // Creatures that stand still on the meadow: one that falls to any hit, one that does
            // not, and one that stays dead for a while.
            context.Add(new NpcMonster { NpcMonsterVNum = WeakVNum, Name = "weak", Level = 1, MaxHp = 1, Xp = 40, JobXp = 10 });
            context.Add(new NpcMonster { NpcMonsterVNum = SturdyVNum, Name = "sturdy", Level = 1, MaxHp = 100000 });
            context.Add(new NpcMonster { NpcMonsterVNum = SlowVNum, Name = "slow", Level = 1, MaxHp = 1, RespawnTime = 6000 });
            await context.SaveChangesAsync();
            context.Add(MonsterOn(WeakMonster, WeakVNum));
            context.Add(MonsterOn(SturdyMonster, SturdyVNum));
            context.Add(MonsterOn(SlowMonster, SlowVNum));
            context.Add(MonsterOn(StoneGuard, SturdyVNum));
            context.Add(new NpcMonster { NpcMonsterVNum = ContestedVNum, Name = "contested", Level = 1, MaxHp = 150, Xp = 90, JobXp = 10 });
            await context.SaveChangesAsync();
            context.Add(MonsterOn(ContestedMonster, ContestedVNum));
            context.Add(new Drop { MonsterVNum = ContestedVNum, VNum = Seed, Amount = ContestedDrop, DropChance = 100000 });

            context.Add(new NpcMonster { NpcMonsterVNum = PreyVNum, Name = "prey", Level = 1, MaxHp = 1, Xp = 40, JobXp = 10 });
            await context.SaveChangesAsync();
            context.Add(MonsterOn(Prey, PreyVNum));
            context.Add(new Drop { MonsterVNum = PreyVNum, VNum = Pebble, Amount = PreyDrop, DropChance = 100000 });
            context.Add(new NpcMonster
            {
                NpcMonsterVNum = BiterVNum, Name = "biter", Level = 1, MaxHp = 100000, DamageMinimum = 150, DamageMaximum = 150,
                Concentrate = 2000, BasicRange = 1, BasicCooldown = 20, BasicHitChance = 5
            });
            await context.SaveChangesAsync();
            context.Add(MonsterOn(Biter, BiterVNum));

            context.Add(new NpcMonster
            {
                NpcMonsterVNum = BruteVNum, Name = "brute", Level = 1, MaxHp = 100000, DamageMinimum = 1, DamageMaximum = 1,
                Concentrate = 2000, BasicRange = 1, BasicCooldown = 20, BasicHitChance = 5
            });
            await context.SaveChangesAsync();
            context.Add(MonsterOn(Brute, BruteVNum));
            context.Add(new NpcMonster
            {
                NpcMonsterVNum = PesterVNum, Name = "pester", Level = 1, MaxHp = 100000, DamageMinimum = 1, DamageMaximum = 1,
                Concentrate = 2000, BasicRange = 1, BasicCooldown = 5, BasicHitChance = 5, IsHostile = true, NoticeRange = 3
            });
            context.Add(new NpcMonster { NpcMonsterVNum = ElderVNum, Name = "elder", Level = 99, MaxHp = 1, NoticeRange = 0 });
            context.Add(new NpcMonster
            {
                NpcMonsterVNum = CasterVNum, Name = "caster", Level = 1, MaxHp = 1, RespawnTime = 6000, DamageMinimum = 1, DamageMaximum = 1,
                Concentrate = 2000, BasicRange = 2, BasicCooldown = 5, BasicHitChance = 5, IsHostile = true, NoticeRange = 3
            });
            // Magical, so its blow never misses.
            context.Add(new Skill
            {
                SkillVNum = CasterSkill, Name = "skill290", CastId = 5, SkillType = 1, Type = 2, Range = 2, CastTime = 20,
                Cooldown = 100, Effect = 200, AttackAnimation = 11, CastAnimation = -1, CastEffect = -1
            });
            await context.SaveChangesAsync();
            context.Add(new NpcMonsterSkill { NpcMonsterVNum = CasterVNum, SkillVNum = CasterSkill, Rate = 100 });
            context.Add(MonsterOn(Caster, CasterVNum));
            context.Add(MonsterOn(SecondCaster, CasterVNum));
            context.Add(MonsterOn(PillarCaster, CasterVNum));
            context.Add(new NpcMonster
            {
                NpcMonsterVNum = ArcherVNum, Name = "archer", Level = 1, MaxHp = 100000, MaxMp = ArcherMp, DamageMinimum = 1, DamageMaximum = 1,
                Concentrate = 2000, BasicRange = ArcherRange, BasicCooldown = 5, BasicHitChance = 5
            });
            context.Add(new Skill
            {
                SkillVNum = ArcherSkill, Name = "skill" + ArcherSkill, CastId = 7, SkillType = 1, Type = 2, Range = ArcherRange,
                Cooldown = 100, MpCost = ArcherSkillMp, Effect = 200, AttackAnimation = 11, CastAnimation = -1, CastEffect = -1
            });
            await context.SaveChangesAsync();
            context.Add(new NpcMonsterSkill { NpcMonsterVNum = ArcherVNum, SkillVNum = ArcherSkill, Rate = 100 });
            context.Add(MonsterOn(Archer, ArcherVNum));
            context.Add(MonsterOn(SecondArcher, ArcherVNum));
            context.Add(new NpcMonster
            {
                NpcMonsterVNum = GuardVNum, Name = "guard", Level = 50, MaxHp = 100000, DamageMinimum = 100, DamageMaximum = 100,
                Concentrate = 2000, BasicRange = 1, BasicCooldown = 5, BasicHitChance = 5, Speed = 10, CanWalk = true, IsHostile = true, NoticeRange = 6
            });
            context.Add(new NpcMonster
            {
                NpcMonsterVNum = CallerVNum, Name = "caller", Level = 1, MaxHp = 100000, DamageMinimum = 1, DamageMaximum = 1,
                Concentrate = 2000, BasicRange = 1, BasicCooldown = 5, BasicHitChance = 5, IsHostile = true, NoticeRange = 8
            });
            context.Add(new NpcMonster { NpcMonsterVNum = HelperVNum, Name = "helper", Level = 1, MaxHp = 1 });
            context.Add(new Skill
            {
                SkillVNum = CallSkill, Name = "skill291", CastId = 6, SkillType = 1, Kind = SkillKind.Support, Cooldown = 3000,
                Effect = 200, AttackAnimation = 11, CastAnimation = -1, CastEffect = -1
            });
            await context.SaveChangesAsync();
            context.Add(new MapNpc { MapNpcId = Guard, MapId = Meadow, MapX = GuardX, MapY = GuardY, VNum = GuardVNum });
            context.Add(new NpcMonsterSkill { NpcMonsterVNum = CallerVNum, SkillVNum = CallSkill, Rate = 100 });
            context.Add(new BCard
            {
                SkillVNum = CallSkill, Type = BCardType.CardType.Summons, SubType = 21, FirstData = HelpersCalled, SecondData = HelperVNum
            });
            context.Add(MonsterOn(Caller, CallerVNum));
            context.Add(MonsterOn(Pester, PesterVNum));
            context.Add(MonsterOn(FirstElder, ElderVNum));
            context.Add(MonsterOn(SecondElder, ElderVNum));
            context.Add(MonsterOn(ThirdElder, ElderVNum));
            context.Add(MonsterOn(FourthElder, ElderVNum));

            context.Add(new NpcMonster { NpcMonsterVNum = AnchoredVNum, Name = "anchored", Level = 1, MaxHp = 100000, CantBeMoved = true });
            await context.SaveChangesAsync();
            context.Add(MonsterOn(Anchored, AnchoredVNum));
            context.Add(MonsterOn(Pushable, SturdyVNum));

            context.Add(new NpcMonster
            {
                NpcMonsterVNum = MaulerVNum, Name = "mauler", Level = 1, MaxHp = 100000, DamageMinimum = 5000, DamageMaximum = 5000,
                Concentrate = 2000, BasicRange = 1, BasicCooldown = 20, BasicHitChance = 5
            });
            await context.SaveChangesAsync();
            context.Add(MonsterOn(Mauler, MaulerVNum));

            context.Add(new NpcMonster
            {
                NpcMonsterVNum = WigglerVNum, Name = "wiggler", Level = 1, MaxHp = 100000, DamageMinimum = 1, DamageMaximum = 1,
                Concentrate = 2000, BasicRange = 1, BasicCooldown = 20, BasicHitChance = 5, AttackClass = 2, DisappearAfterHitting = true
            });
            await context.SaveChangesAsync();
            context.Add(MonsterOn(Wiggler, WigglerVNum));
            context.Add(new BCard
            {
                NpcMonsterVNum = WigglerVNum, Type = BCardType.CardType.SpecialDamageAndExplosions, SubType = 21, FirstData = 2,
                SecondData = WigglerBlast, Recipient = BCardRecipient.Enemy
            });

            context.Add(new NpcMonster
            {
                NpcMonsterVNum = PetVNum, Name = "pet", Level = 1, MaxHp = 100, MaxMp = 100, HpBonus = 100, MpBonus = 100,
                BasicRange = 1, BasicCooldown = PetBasicCooldown, BasicHitChance = 5, ConcentrateBonus = 2000, Speed = 5
            });
            await context.SaveChangesAsync();
            context.Add(new NpcMonsterSkill { NpcMonsterVNum = PetVNum, SkillVNum = PetSkill });

            context.Add(new NpcMonster
            {
                NpcMonsterVNum = PartnerVNum, Name = "partner", Level = 1, MaxHp = 100, MaxMp = 100, HpBonus = 100, MpBonus = 100,
                BasicRange = 1, BasicCooldown = 20, BasicHitChance = 5
            });
            context.Add(new Item
            {
                VNum = PartnerCard, Name = "partnercard", Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
                EquipmentSlot = EquipmentType.Sp, ItemSubType = 4, Morph = PartnerMorph, PartnerSkillSet = PartnerSkillSet
            });
            // As the client data has them: target type 1 centres the skill on its caster.
            context.Add(new Skill
            {
                SkillVNum = PartnerSkill, Name = "skill231", CastId = 0, SkillType = 5, UpgradeType = PartnerSkillSet, TargetType = 1,
                Cooldown = PartnerSkillCooldown, MpCost = PartnerSkillMp, Effect = 230, AttackAnimation = 12, CastAnimation = -1,
                CastEffect = -1
            });
            context.Add(new Card { CardId = PartnerBuff, Name = "partnerbuff", Duration = 600, BuffType = BuffType.Good });
            await context.SaveChangesAsync();
            context.Add(new BCard { SkillVNum = PartnerSkill, Type = BCardType.CardType.Buff, SubType = 11, FirstData = 100, SecondData = PartnerBuff });

            context.Add(new NpcMonster { NpcMonsterVNum = ShopkeeperVNum, Name = "shopkeeper", Level = 1, MaxHp = 100 });
            await context.SaveChangesAsync();

            var shopkeeper = new MapNpc { MapNpcId = Shopkeeper, MapId = Town, MapX = ShopkeeperX, MapY = ShopkeeperY, VNum = ShopkeeperVNum };
            context.Add(shopkeeper);
            var shop = new Shop { MapNpcId = Shopkeeper, MenuType = 0, ShopType = 0 };
            context.Add(shop);
            await context.SaveChangesAsync();
            context.Add(new ShopItem { ShopId = shop.ShopId, ItemVNum = Seed, Slot = 0, Type = 0 });
            context.Add(new NpcTalk { DialogId = BrokerDialog, Name = "broker" });
            context.Add(new NpcMonster { NpcMonsterVNum = BrokerVNum, Name = "broker", Level = 1, MaxHp = 100 });
            await context.SaveChangesAsync();
            context.Add(new MapNpc { MapNpcId = Broker, MapId = Town, MapX = BrokerX, MapY = BrokerY, VNum = BrokerVNum, Dialog = BrokerDialog });
            foreach (var profession in new[] { CharacterClassType.Swordsman, CharacterClassType.Archer, CharacterClassType.Mage })
            {
                context.Add(new NpcTalkButton
                {
                    NpcTalkButtonId = Guid.NewGuid(), DialogId = BrokerDialog, Runner = NrunRunnerType.ChangeClass, Argument = (short)profession
                });
            }

            AddDialogLines(context, BrokerDialog, NrunRunnerType.SetPlaceOfRevival, NrunRunnerType.OpenNosBazaar, NrunRunnerType.OpenBankFacilities);
            await context.SaveChangesAsync();
            await SeedMarketAsync(context);
            await SeedFamilyManagerAsync(context);
            await SeedArchaeologistAsync(context);
            await SeedGamblerAsync(context);
            await SeedBlacksmithAsync(context);
            await SeedAlchemistAsync(context);
            await SeedArenaAsync(context);
            await SeedRaidAsync(context);
            await SeedInstantCombatAsync(context);
            await SeedSheepFarmAsync(context);
            await SeedBushiKingDefenceAsync(context);
            await SeedDodgeMeteorAsync(context);
            await SeedSampleTimeSpaceAsync(context);
            await PlayedTimeSpaces.SeedAsync(context);
            SeedSoundFlower(context);
            await SeedAct4Async(context);
            await SeedMoritiusShipAsync(context);
            await SeedDragonveilAsync(context);
            SeedDignity(context);
            SeedPreyQuest(context);
            await SeedScoreKeeperAsync(context);
            await SeedStorytellerAsync(context);
            await SeedFishermanAsync(context);
            await context.SaveChangesAsync();
            await SeedCubyFieldAsync(context);
            await PlayedRaids.SeedAsync(context);
            context.AddRange(ClientLadders.ReputationLevels().Select(level => new ReputationLevel
            {
                ReputationLevelId = level.ReputationLevelId, MinReputation = level.MinReputation, MaxReputation = level.MaxReputation,
                FirstPlace = level.FirstPlace, LastPlace = level.LastPlace
            }));
            await context.SaveChangesAsync();
        }

        // The Cuby field's other monsters stand in for themselves, unless the world already gives their vnum to another.
        private static async Task SeedCubyFieldAsync(NosCoreContext context)
        {
            var seeded = context.Set<NpcMonster>().Select(m => m.NpcMonsterVNum).ToHashSet();
            foreach (var vnum in new short[] { 4, 7, 11, 13, 14, 17, 36, 37, 40, 45, 48, 82, 100, 103, 104, 208, 271, 340 }.Where(v => !seeded.Contains(v)))
            {
                context.Add(new NpcMonster { NpcMonsterVNum = vnum, Name = "field" + vnum, Level = 30, MaxHp = 1, NoticeRange = 0 });
            }

            await context.SaveChangesAsync();
        }

        private static async Task SeedMarketAsync(NosCoreContext context)
        {
            var market = OpenMap(Market, 100, 100);
            market.ShopAllowed = true;
            context.Add(market);
            context.Add(new Portal
            {
                SourceMapId = Market, SourceX = MarketPortalX, SourceY = MarketPortalY,
                DestinationMapId = Town, DestinationX = 60, DestinationY = 100,
                Type = PortalType.Open
            });
            context.Add(new Item
            {
                VNum = Gem, Name = "gem", Type = NoscorePocketType.Etc, ItemType = ItemType.Main, Price = GemPrice,
                IsDroppable = true, IsSoldable = true, IsTradable = true
            });
            context.Add(new Item
            {
                VNum = Token, Name = "token", Type = NoscorePocketType.Etc, ItemType = ItemType.Main, ReputPrice = TokenReputation,
                IsDroppable = true, IsSoldable = true, IsTradable = true
            });
            context.Add(new Item
            {
                VNum = Keepsake, Name = "keepsake", Type = NoscorePocketType.Etc, ItemType = ItemType.Main, Price = 100, IsDroppable = true
            });
            context.Add(new Item
            {
                VNum = Trinket, Name = "trinket", Type = NoscorePocketType.Etc, ItemType = ItemType.Main, Price = TrinketPrice,
                IsDroppable = true, IsSoldable = true, IsTradable = true
            });
            context.Add(new Item
            {
                VNum = ReputSword, Name = "reputsword", Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, ReputPrice = ReputSwordReputation, IsSoldable = true, IsTradable = true
            });
            context.Add(new NpcMonster { NpcMonsterVNum = GrocerVNum, Name = "grocer", Level = 1, MaxHp = 100 });
            await context.SaveChangesAsync();
            context.Add(new MapNpc { MapNpcId = Grocer, MapId = Market, MapX = GrocerX, MapY = GrocerY, VNum = GrocerVNum });
            var shelves = new Shop { MapNpcId = Grocer, MenuType = 0, ShopType = 0 };
            context.Add(shelves);
            await context.SaveChangesAsync();
            context.Add(new ShopItem { ShopId = shelves.ShopId, ItemVNum = Seed, Slot = 0, Type = 0 });
            context.Add(new ShopItem { ShopId = shelves.ShopId, ItemVNum = Blade, Slot = 1, Type = 0 });
            context.Add(new ShopItem { ShopId = shelves.ShopId, ItemVNum = Token, Slot = 2, Type = 0 });
            context.Add(new ShopItem { ShopId = shelves.ShopId, ItemVNum = Gem, Slot = 3, Type = 0 });
            context.Add(new ShopItem { ShopId = shelves.ShopId, ItemVNum = Trinket, Slot = 4, Type = 1 });
            context.Add(new ShopItem { ShopId = shelves.ShopId, ItemVNum = ReputSword, Slot = 5, Type = 1 });
            await context.SaveChangesAsync();

            context.Add(new Item { VNum = QuestItem, Name = "questitem", Type = NoscorePocketType.Main, ItemType = ItemType.Quest1 });
            context.Add(new Item { VNum = Title, Name = "title", Type = NoscorePocketType.Main, ItemType = ItemType.Title });
            context.Add(new Item { VNum = OtherTitle, Name = "othertitle", Type = NoscorePocketType.Main, ItemType = ItemType.Title });
            await context.SaveChangesAsync();

            context.Add(new NpcMonster { NpcMonsterVNum = TeacherVNum, Name = "teacher", Level = 1, MaxHp = 100 });
            await context.SaveChangesAsync();
            context.Add(new MapNpc { MapNpcId = Teacher, MapId = Market, MapX = TeacherX, MapY = TeacherY, VNum = TeacherVNum });
            var lessons = new Shop { MapNpcId = Teacher, MenuType = 0, ShopType = 0 };
            context.Add(lessons);
            await context.SaveChangesAsync();
            context.Add(new ShopSkill { ShopId = lessons.ShopId, SkillVNum = TaughtSkill, Slot = 0, Type = 0 });
            await context.SaveChangesAsync();

            context.Add(new Item { VNum = Charm, Name = "charm", Type = NoscorePocketType.Etc, ItemType = ItemType.Main, Price = 100 });
            context.Add(new NpcMonster
            {
                NpcMonsterVNum = SmallCampfire, Name = "small campfire", Level = 1, MaxHp = 907, CookingDialog = 10023, EffectIdConstantly = 3015
            });
            context.Add(new Item
            {
                VNum = CampfireWood, Name = "campfire wood", Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                Effect = ItemEffectType.CookingStation, EffectValue = SmallCampfire
            });
            foreach (var ingredient in new[] { FirstIngredient, SecondIngredient, CampfireDish })
            {
                context.Add(new Item { VNum = ingredient, Name = "food", Type = NoscorePocketType.Etc, ItemType = ItemType.Food });
            }
            context.Add(new NpcMonster { NpcMonsterVNum = CrafterVNum, Name = "crafter", Level = 1, MaxHp = 100 });
            await context.SaveChangesAsync();
            context.Add(new MapNpc { MapNpcId = Crafter, MapId = Market, MapX = CrafterX, MapY = CrafterY, VNum = CrafterVNum });
            var charm = new Recipe { ItemVNum = Charm, Amount = 1, MapNpcId = Crafter };
            context.Add(charm);
            var dish = new Recipe { ItemVNum = CampfireDish, Amount = 50, StationVNum = SmallCampfire, StationSlot = 1 };
            context.Add(dish);
            await context.SaveChangesAsync();
            context.Add(new RecipeItem { RecipeId = charm.RecipeId, ItemVNum = Gem, Amount = GemsPerCharm });
            context.Add(new RecipeItem { RecipeId = dish.RecipeId, ItemVNum = FirstIngredient, Amount = 3 });
            context.Add(new RecipeItem { RecipeId = dish.RecipeId, ItemVNum = SecondIngredient, Amount = 10 });
            await context.SaveChangesAsync();
        }

        private static async Task SeedInstantCombatAsync(NosCoreContext context)
        {
            context.Add(OpenMap(InstantCombatArena, 75, 75));
            context.Add(new NpcMonster { NpcMonsterVNum = InstantCombatWaveVNum, Name = "wavemonster", Level = 1, MaxHp = 1 });
            await context.SaveChangesAsync();
            for (byte wave = 0; wave <= 4; wave++)
            {
                context.Add(new InstantCombatMonster
                {
                    InstantCombatMonsterId = NextId<InstantCombatMonster>(context, m => m.InstantCombatMonsterId), LevelMinimum = 1, Wave = wave,
                    NpcMonsterVNum = InstantCombatWaveVNum, Amount = 1
                });
            }

            context.Add(new Item { VNum = InstantCombatPrize, Name = "icprize", Type = NoscorePocketType.Etc, ItemType = ItemType.Main });
            context.Add(new InstantCombatDrop
            {
                InstantCombatDropId = NextId<InstantCombatDrop>(context, d => d.InstantCombatDropId), LevelMinimum = 1, Wave = 0,
                ItemVNum = InstantCombatPrize, Amount = InstantCombatPrizeAmount
            });

            await context.SaveChangesAsync();
        }

        private static async Task SeedDodgeMeteorAsync(NosCoreContext context)
        {
            context.Add(new NpcMonster { NpcMonsterVNum = Meteor, Name = "meteor", Level = 1, MaxHp = 1000, NoticeRange = 0 });
            context.Add(new NpcMonster { NpcMonsterVNum = HeavyMeteor, Name = "heavy meteor", Level = 1, MaxHp = 1000, NoticeRange = 0 });
            await context.SaveChangesAsync();
        }

        // A soldier has twice what one strike takes from it.
        private static async Task SeedBushiKingDefenceAsync(NosCoreContext context)
        {
            context.Add(OpenMap(BushiField, 75, 75));
            context.Add(new NpcMonster { NpcMonsterVNum = BushiKing, Name = "bushi king", Level = 1, MaxHp = 193262, NoticeRange = 0 });
            foreach (var soldier in new short[] { BlueSoldier, 2201, 2202, 2203 })
            {
                context.Add(new NpcMonster { NpcMonsterVNum = soldier, Name = "soldier" + soldier, Level = 1, MaxHp = 384, Speed = 8, NoticeRange = 0 });
            }

            await context.SaveChangesAsync();
        }

        private static async Task SeedSheepFarmAsync(NosCoreContext context)
        {
            context.Add(OpenMap(SheepFarm, 75, 75));
            await context.SaveChangesAsync();
        }

        private static async Task SeedRaidAsync(NosCoreContext context)
        {
            context.Add(OpenMap(JellyEntrance, 60, 60));
            context.Add(OpenMap(JellyField, 170, 170));
            context.Add(OpenMap(JellySquare, 60, 60));
            context.Add(OpenMap(GlacerusEntrance, 60, 60));
            context.Add(OpenMap(GlacerusGrotto, 60, 60));
            context.Add(OpenMap(GlacerusDen, 60, 60));
            context.Add(new Item
            {
                VNum = RaidSeal, Name = "raidseal", Type = NoscorePocketType.Main, ItemType = ItemType.Special, Effect = ItemEffectType.RaidSeal
            });
            context.Add(new Item
            {
                VNum = GlacerusSeal, Name = "glacerusseal", Type = NoscorePocketType.Main, ItemType = ItemType.Special, Effect = ItemEffectType.RaidSeal
            });
            context.Add(new Item
            {
                VNum = DracoSeal, Name = "dracoseal", Type = NoscorePocketType.Main, ItemType = ItemType.Special, Effect = ItemEffectType.RaidSeal
            });
            context.Add(new Item { VNum = RaidReward, Name = "raidreward", Type = NoscorePocketType.Etc, ItemType = ItemType.Main });
            context.Add(new Item { VNum = GlacerusReward, Name = "glacerusreward", Type = NoscorePocketType.Etc, ItemType = ItemType.Main });
            context.Add(Worn(MysticalGlacierStone, EquipmentType.Amulet, ItemType.Jewelery));
            context.Add(new NpcMonster { NpcMonsterVNum = 282, Name = "mothercuby", Level = 40, MaxHp = 1 });
            // A raid's script spawns are hostile whatever their kind and notice whoever stands next to them, so the boss is
            // too weak to kill the raider, whose blows can miss a few times before one lands.
            context.Add(new NpcMonster { NpcMonsterVNum = 2049, Name = "glacerus", Level = 1, MaxHp = 1, NoticeRange = 0 });
            foreach (short vnum in new short[] { 283, 167, 168, 169, 170 })
            {
                context.Add(new NpcMonster { NpcMonsterVNum = vnum, Name = "jelly" + vnum, Level = 30, MaxHp = 1, NoticeRange = 0 });
            }

            await context.SaveChangesAsync();
            context.Add(new ScriptedInstance
            {
                MapId = Meadow, PositionX = StoneX, PositionY = StoneY, Type = ScriptedInstanceType.TimeSpace,
                TimeSpaceId = StoneTimeSpace, LevelMinimum = 1, LevelMaximum = 99
            });
            context.Add(new ScriptedInstance
            {
                MapId = JellyEntrance, PositionX = RaidGateX, PositionY = RaidGateY, Type = ScriptedInstanceType.Raid,
                Script = "raid-mother-cuby", LevelMinimum = 30, LevelMaximum = 49
            });
            context.Add(new ScriptedInstance
            {
                MapId = JellyEntrance, PositionX = RaidGateX + 10, PositionY = RaidGateY, Type = ScriptedInstanceType.Raid,
                Script = "raid-draco", LevelMinimum = 75, LevelMaximum = 99
            });
            context.Add(new ScriptedInstance
            {
                MapId = GlacerusEntrance, PositionX = GlacerusGateX, PositionY = GlacerusGateY, Type = ScriptedInstanceType.Raid,
                Script = "raid-glacerus", LevelMinimum = 80, LevelMaximum = 99
            });
            context.Add(new FamilyQuest
            {
                QuestId = MonthlyExperienceMission, Kind = FamilyQuestKind.Mission, Objective = FamilyQuestObjective.MonthlyExperienceRanking,
                Target = 1, Experience = 100
            });
            context.Add(new FamilyQuest
            {
                QuestId = RaidMissionId, Kind = FamilyQuestKind.Mission, Objective = FamilyQuestObjective.Raid, Parameter = GlacerusRaidId,
                Target = 10, Experience = 100, ResetsDaily = true, OncePerMemberPerDay = true
            });
            context.Add(new FamilyQuest
            {
                QuestId = FirstMessageAchievement, NameItemVNum = FirstMessageAchievementName, Kind = FamilyQuestKind.Achievement,
                Objective = FamilyQuestObjective.DailyMessage, Target = 1, Experience = MessageAchievementExperience
            });
            context.Add(new FamilyQuest
            {
                QuestId = SecondMessageAchievement, NameItemVNum = SecondMessageAchievementName, Kind = FamilyQuestKind.Achievement,
                Objective = FamilyQuestObjective.DailyMessage, Target = 2, PreviousQuestId = FirstMessageAchievement,
                Experience = MessageAchievementExperience
            });
            context.Add(new FamilyQuest
            {
                QuestId = LevelThreeMessageAchievement, NameItemVNum = LevelThreeMessageAchievementName, Kind = FamilyQuestKind.Achievement,
                Objective = FamilyQuestObjective.DailyMessage, Target = 1, FamilyLevelMinimum = MessageAchievementFamilyLevel
            });
            await context.SaveChangesAsync();
        }

        private static void SeedSoundFlower(NosCoreContext context)
        {
            context.Add(new Item
            {
                VNum = WildSoundFlower, Name = "soundflower", Type = NoscorePocketType.Main, ItemType = ItemType.Map, Effect = ItemEffectType.SoundFlower,
                IsDroppable = true
            });
            context.Add(new Quest
            {
                QuestId = FlowerQuest, QuestType = QuestType.FlowerQuest, LevelMin = FlowerQuestLevel, LevelMax = 99,
                QuestLineId = FlowerQuest, Title = "flowerquest", Desc = "flowerquest"
            });
        }

        // The sample's monsters stand still and fall to one blow.
        private static async Task SeedSampleTimeSpaceAsync(NosCoreContext context)
        {
            context.Add(OpenMap(SampleRoomMap, 60, 60));
            foreach (short vnum in new short[] { 58, 59 })
            {
                context.Add(new NpcMonster { NpcMonsterVNum = vnum, Name = "sample" + vnum, Level = 1, MaxHp = 1 });
            }

            context.Add(new NpcMonster { NpcMonsterVNum = 60, Name = "sample60", Level = 1, MaxHp = 1, Xp = 2000 });

            await context.SaveChangesAsync();
            context.Add(new ScriptedInstance
            {
                MapId = Meadow, PositionX = SampleTimeSpaceX, PositionY = SampleTimeSpaceY, Type = ScriptedInstanceType.TimeSpace,
                Script = "timespace-sample", LevelMinimum = 1, LevelMaximum = 99
            });
            await context.SaveChangesAsync();
        }

        private static async Task SeedAct4Async(NosCoreContext context)
        {
            context.Add(OpenMap(AngelCitadel, 60, 60));
            context.Add(OpenMap(DemonCitadel, 60, 60));
            context.Add(OpenMap(Battlefield, 60, 60));
            context.Add(OpenMap(ShipGrid, 60, 60));
            context.Add(OpenMap(ShipDeck, 60, 60));
            context.Add(new MapType { MapTypeId = MapTypeType.Act4, MapTypeName = "act4" });
            foreach (short vnum in new short[] { CaptainVNum, 613 })
            {
                context.Add(new NpcMonster { NpcMonsterVNum = vnum, Name = "crew" + vnum, Level = 1, MaxHp = 100 });
            }

            context.Add(new NpcTalk { DialogId = ShipmasterDialog, Name = "shipmaster" });
            context.Add(new NpcTalk { DialogId = CaptainDialog, Name = "captain" });
            context.Add(new NpcMonster { NpcMonsterVNum = ShipmasterVNum, Name = "shipmaster", Level = 1, MaxHp = 100 });
            foreach (var (vnum, side) in new[] { (AngelGuardianVNum, NosCore.Packets.Enumerations.FactionType.Angel), (DemonGuardianVNum, NosCore.Packets.Enumerations.FactionType.Demon) })
            {
                context.Add(new NpcMonster
                {
                    NpcMonsterVNum = vnum, Name = "guardian" + vnum, Level = 1, MaxHp = 100000, DamageMinimum = 1, DamageMaximum = 1,
                    Concentrate = 2000, BasicRange = 12, BasicCooldown = 5, BasicHitChance = 5, IsHostile = true, NoticeRange = 3, Faction = side
                });
            }

            context.Add(new NpcMonster { NpcMonsterVNum = CritterVNum, Name = "critter", Level = 1, MaxHp = 100, NoticeRange = 0, CanCatch = true });
            context.Add(new NpcMonster { NpcMonsterVNum = AngelCampVNum, Name = "angelcamp", Level = 85, MaxHp = 18000 });
            context.Add(new NpcMonster { NpcMonsterVNum = MukrajuVNum, Name = "mukraju", Level = 1, MaxHp = 1, Role = MonsterRole.FactionGuardian });
            context.Add(new Item
            {
                VNum = AngelBaseFlag, Name = "angelbaseflag", Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                Effect = ItemEffectType.AngelBaseFlag, EffectValue = AngelCampVNum
            });
            context.Add(new Skill
            {
                SkillVNum = CaptureSkill, IsAdventurerSkill = true, Name = "skill269", CastId = CaptureSkillCastId, SkillType = 1, Type = 0,
                TargetType = 0, Range = 5, Cooldown = 6, Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
            });
            await context.SaveChangesAsync();
            context.Add(new BCard { SkillVNum = CaptureSkill, Type = BCardType.CardType.Capture, SubType = 11 });
            context.Add(MonsterOn(AngelGuardian, AngelGuardianVNum));
            context.Add(MonsterOn(DemonGuardian, DemonGuardianVNum));
            context.Add(MonsterOn(CitadelCritter, CritterVNum));
            context.Add(new RespawnMapType { RespawnMapTypeId = RespawnType.Act4Angel, MapId = AngelCitadel, DefaultX = CitadelReviveX, DefaultY = CitadelReviveY, Name = "act4angel" });
            context.Add(new RespawnMapType { RespawnMapTypeId = RespawnType.Act4Demon, MapId = DemonCitadel, DefaultX = CitadelReviveX, DefaultY = CitadelReviveY, Name = "act4demon" });
            context.Add(new MapTypeMap { MapId = AngelCitadel, MapTypeId = MapTypeType.Act4 });
            context.Add(new MapTypeMap { MapId = DemonCitadel, MapTypeId = MapTypeType.Act4 });
            context.Add(new MapTypeMap { MapId = Battlefield, MapTypeId = MapTypeType.Act4 });
            context.Add(new MapSpot { MapSpotType = MapSpotType.Act4ShipLandingAngel, MapId = AngelCitadel, MapX = 10, MapY = 36, Size = 5 });
            context.Add(new MapSpot { MapSpotType = MapSpotType.Act4GuardianDemon, MapId = DemonCitadel, MapX = DemonCampX, MapY = DemonCampY, Size = 1 });
            context.Add(new MapSpot { MapSpotType = MapSpotType.Act4ShipLandingDemon, MapId = DemonCitadel, MapX = 10, MapY = 36, Size = 5 });
            context.Add(new MapNpc
            {
                MapNpcId = Shipmaster, MapId = Town, MapX = ShipmasterX, MapY = ShipmasterY, VNum = ShipmasterVNum, Dialog = ShipmasterDialog
            });
            context.Add(new MapNpc { MapNpcId = CellId(ShipDeck, 31, 28), MapId = ShipDeck, MapX = 31, MapY = 28, VNum = CaptainVNum, Dialog = CaptainDialog });
            AddDialogLines(context, ShipmasterDialog, NrunRunnerType.GoToShipGlacernon);
            AddDialogLines(context, CaptainDialog, NrunRunnerType.CancelShipTravelGlacernon);
            await context.SaveChangesAsync();
        }

        private static async Task SeedMoritiusShipAsync(NosCoreContext context)
        {
            context.Add(OpenMap(MoritiusDeck, 60, 60));
            context.Add(OpenMap(PortMoritius, 60, 60));
            context.Add(new NpcTalk { DialogId = MerchantDialog, Name = "merchant" });
            context.Add(new NpcMonster { NpcMonsterVNum = MerchantVNum, Name = "merchant", Level = 1, MaxHp = 100 });
            await context.SaveChangesAsync();
            context.Add(new MapSpot { MapSpotType = MapSpotType.MoritiusShipLanding, MapId = PortMoritius, MapX = MoritiusLandingX, MapY = MoritiusLandingY, Size = 1 });
            context.Add(new MapNpc
            {
                MapNpcId = Merchant, MapId = Town, MapX = MerchantX, MapY = MerchantY, VNum = MerchantVNum, Dialog = MerchantDialog
            });
            context.Add(new NpcTalkButton
            {
                NpcTalkButtonId = Guid.NewGuid(), DialogId = MerchantDialog, Runner = NrunRunnerType.TravelToMap, Argument = MoritiusDeck
            });
            await context.SaveChangesAsync();
        }

        private static async Task SeedDragonveilAsync(NosCoreContext context)
        {
            context.Add(OpenMap(Dragonveil, 60, 60));
            context.Add(OpenMap(Skytrail, 60, 60));
            context.Add(OpenMap(LandOfLife, 60, 60));
            var walled = OpenMap(WalledMap, 20, 20);
            walled.Data.AsSpan(4).Fill(1);
            walled.Data[4 + OpenCellY * 20 + OpenCellX] = 0;
            context.Add(walled);
            context.Add(new RespawnMapType { RespawnMapTypeId = RespawnType.DefaultAct8, MapId = Town, DefaultX = 80, DefaultY = 116, Name = "act8" });
            context.Add(new NpcTalk { DialogId = EnricoDialog, Name = "enrico" });
            context.Add(new NpcMonster { NpcMonsterVNum = EnricoVNum, Name = "enrico", Level = 1, MaxHp = 100 });
            await context.SaveChangesAsync();
            context.Add(new MapType { MapTypeId = MapTypeType.Act8, MapTypeName = "act8", RespawnMapTypeId = RespawnType.DefaultAct8 });
            context.Add(new MapTypeMap { MapId = Dragonveil, MapTypeId = MapTypeType.Act8 });
            context.Add(new MapTypeMap { MapId = Skytrail, MapTypeId = MapTypeType.Act8 });
            context.Add(new MapType { MapTypeId = MapTypeType.LandOfLife, MapTypeName = "landoflife", RespawnMapTypeId = RespawnType.DefaultAct8 });
            context.Add(new MapTypeMap { MapId = LandOfLife, MapTypeId = MapTypeType.LandOfLife });
            context.Add(new MapNpc { MapNpcId = Enrico, MapId = Dragonveil, MapX = EnricoX, MapY = EnricoY, VNum = EnricoVNum, Dialog = EnricoDialog });
            context.Add(MonsterOn(SkytrailBiter, BiterVNum));
            context.Add(new NpcMonster
            {
                NpcMonsterVNum = SkytrailPreyVNum, Name = "skytrailprey", Level = SkytrailPreyLevel, MaxHp = 1, Xp = SkytrailPreyXp
            });
            await context.SaveChangesAsync();
            context.Add(MonsterOn(SkytrailPrey, SkytrailPreyVNum));
            context.Add(new Teleporter { TeleporterId = NextId<Teleporter>(context, t => t.TeleporterId), MapNpcId = Enrico, MapId = LandOfLife, MapX = 30, MapY = 30 });
            AddDialogLines(context, EnricoDialog, NrunRunnerType.SetPlaceOfRevival, NrunRunnerType.CheckLandOfLifeTime);
            await context.SaveChangesAsync();
        }

        private static void AddDialogLines(NosCoreContext context, short dialog, params NrunRunnerType[] runners) =>
            context.AddRange(runners.Select(runner => new NpcTalkButton
            {
                NpcTalkButtonId = Guid.NewGuid(), DialogId = dialog, Runner = runner, Argument = 0
            }));

        private static async Task SeedArenaAsync(NosCoreContext context)
        {
            var arena = OpenMap(IndividualArena, ArenaSize, ArenaSize);
            arena.Arena = ArenaType.Individual;
            context.Add(arena);
            var familyArena = OpenMap(FamilyArena, ArenaSize, ArenaSize);
            familyArena.Arena = ArenaType.Family;
            context.Add(familyArena);
            context.Add(OpenMap(TalentArenaRing, TalentArenaRingWidth, TalentArenaRingHeight));
            context.Add(new NpcTalk { DialogId = ArenaMasterDialog, Name = "arenamaster" });
            context.Add(new NpcMonster { NpcMonsterVNum = ArenaMasterVNum, Name = "arenamaster", Level = 1, MaxHp = 100 });
            context.Add(new NpcTalk { DialogId = ArenaRegistrarDialog, Name = "arenaregistrar" });
            context.Add(new NpcMonster { NpcMonsterVNum = ArenaRegistrarVNum, Name = "arenaregistrar", Level = 1, MaxHp = 100 });
            context.Add(new Item
            {
                VNum = MasterArenaTicket, Name = "masterarenaticket", Type = NoscorePocketType.Main, ItemType = ItemType.Special,
                Effect = ItemEffectType.ArenaOfMastersTicket
            });
            await context.SaveChangesAsync();
            context.AddRange(
                new NpcTalkButton
                {
                    NpcTalkButtonId = Guid.NewGuid(), DialogId = ArenaMasterDialog, Runner = NrunRunnerType.GoToArena, Argument = 0
                },
                new NpcTalkButton
                {
                    NpcTalkButtonId = Guid.NewGuid(), DialogId = ArenaMasterDialog, Runner = NrunRunnerType.GoToArena, Argument = 1
                });
            AddDialogLines(context, ArenaRegistrarDialog, NrunRunnerType.ArenaRegisterTalent, NrunRunnerType.ArenaRegisterMaster);
            context.Add(new MapNpc
            {
                MapNpcId = ArenaMaster, MapId = Town, MapX = ArenaMasterX, MapY = ArenaMasterY, VNum = ArenaMasterVNum, Dialog = ArenaMasterDialog
            });
            context.Add(new MapNpc
            {
                MapNpcId = ArenaRegistrar, MapId = IndividualArena, MapX = ArenaRegistrarX, MapY = ArenaRegistrarY, VNum = ArenaRegistrarVNum,
                Dialog = ArenaRegistrarDialog
            });
            await context.SaveChangesAsync();
        }

        private static async Task SeedGamblerAsync(NosCoreContext context)
        {
            context.Add(new Item
            {
                VNum = CellaPowder, Name = "cellapowder", Type = NoscorePocketType.Etc, ItemType = ItemType.Main,
                Material = MaterialType.CellaPowder
            });
            context.Add(new Item
            {
                VNum = BlessingAmulet, Name = "blessingamulet", Type = NoscorePocketType.Equipment, ItemType = ItemType.Jewelery,
                EquipmentSlot = EquipmentType.Amulet, Effect = ItemEffectType.RedAmulet
            });
            context.Add(new Item
            {
                VNum = ChampionBlade, Name = "championblade", Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, IsHeroic = true
            });
            foreach (var (amulet, rollsOptions) in new[] { (RandomRisingAmulet, true), (StaticRisingAmulet, false) })
            {
                context.Add(new Item
                {
                    VNum = amulet, Name = "risingamulet" + amulet, Type = NoscorePocketType.Equipment, ItemType = ItemType.Jewelery,
                    EquipmentSlot = EquipmentType.Amulet, Effect = ItemEffectType.HeroicRarityIncreaseAmulet, RollsShellOptions = rollsOptions
                });
            }
            context.Add(new Item
            {
                VNum = EventAmulet, Name = "eventamulet", Type = NoscorePocketType.Equipment, ItemType = ItemType.Jewelery,
                EquipmentSlot = EquipmentType.Amulet, Effect = ItemEffectType.RedAmulet, EffectValue = EventAmuletUses,
                OnlyForBoundItems = true
            });
            context.Add(new Item
            {
                VNum = EquipmentProtectionScroll, Name = "protectionscroll", Type = NoscorePocketType.Etc, ItemType = ItemType.Upgrade,
                Material = MaterialType.EquipmentProtectionScroll, EffectValue = ProtectionScrollMenu
            });
            context.Add(new Item
            {
                VNum = EventEquipmentProtectionScroll, Name = "eventprotectionscroll", Type = NoscorePocketType.Etc, ItemType = ItemType.Upgrade,
                Material = MaterialType.EquipmentProtectionScroll, EffectValue = ProtectionScrollMenu
            });
            context.Add(new NpcTalk { DialogId = GamblerDialog, Name = "gambler" });
            context.Add(new NpcMonster { NpcMonsterVNum = GamblerVNum, Name = "gambler", Level = 1, MaxHp = 100 });
            await context.SaveChangesAsync();
            context.Add(new MapNpc
            {
                MapNpcId = Gambler, MapId = Town, MapX = GamblerX, MapY = GamblerY, VNum = GamblerVNum, Dialog = GamblerDialog
            });
            context.Add(new Shop { MapNpcId = Gambler, MenuType = 0, ShopType = GamblingShop });
            context.Add(new ShopTypeService
            {
                ShopTypeServiceId = NextId<ShopTypeService>(context, s => s.ShopTypeServiceId), ShopType = GamblingShop, Service = NpcService.EquipmentRarify
            });
            var scrollService = NextId<ShopTypeService>(context, s => s.ShopTypeServiceId);
            context.Add(new ShopTypeService
            {
                ShopTypeServiceId = scrollService, ShopType = ProtectionScrollMenu, Service = NpcService.ProtectedEquipmentUpgrade
            });
            context.Add(new ShopTypeService
            {
                ShopTypeServiceId = (short)(scrollService + 1), ShopType = ProtectionScrollMenu, Service = NpcService.ProtectedEquipmentRarify
            });
            var gamble = NextId<UpgradeCost>(context, s => s.UpgradeCostId);
            var protectedGamble = (short)(gamble + 1);
            context.Add(new UpgradeCost { UpgradeCostId = gamble, Kind = UpgradePacketType.RarifyItem, Gold = 500 });
            context.Add(new UpgradeCost { UpgradeCostId = protectedGamble, Kind = UpgradePacketType.RarifyItemProtected, Gold = 500 });
            var material = NextId<UpgradeCostMaterial>(context, s => s.UpgradeCostMaterialId);
            context.Add(new UpgradeCostMaterial { UpgradeCostMaterialId = material, UpgradeCostId = gamble, ItemVNum = CellaPowder, Amount = 5 });
            context.Add(new UpgradeCostMaterial { UpgradeCostMaterialId = (short)(material + 1), UpgradeCostId = protectedGamble, ItemVNum = CellaPowder, Amount = 5 });
            context.Add(new UpgradeCostMaterial
            {
                UpgradeCostMaterialId = (short)(material + 2), UpgradeCostId = protectedGamble, ItemVNum = EquipmentProtectionScroll, Amount = 1
            });
            await context.SaveChangesAsync();
        }

        private static async Task SeedBlacksmithAsync(NosCoreContext context)
        {
            context.Add(new Item
            {
                VNum = SoulGem, Name = "soulgem", Type = NoscorePocketType.Etc, ItemType = ItemType.Main, Material = MaterialType.SoulGem
            });
            context.Add(new Item
            {
                VNum = RiverSand, Name = "riversand", Type = NoscorePocketType.Main, ItemType = ItemType.Main, Material = MaterialType.RiverSand
            });
            context.Add(new Item
            {
                VNum = PlayerSword, Name = "playersword", Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, LevelMinimum = 1, DamageMinimum = PlayerSwordDamageMinimum, DamageMaximum = PlayerSwordDamageMaximum
            });
            context.Add(new Item
            {
                VNum = PartnerSword, Name = "partnersword", Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon,
                EquipmentSlot = EquipmentType.MainWeapon, ItemSubType = PartnerWeaponSubType, IsDroppable = true, IsSoldable = true, IsTradable = true
            });
            context.Add(new NpcTalk { DialogId = BlacksmithDialog, Name = "blacksmith" });
            context.Add(new NpcMonster { NpcMonsterVNum = BlacksmithVNum, Name = "blacksmith", Level = 1, MaxHp = 100 });
            await context.SaveChangesAsync();
            context.Add(new MapNpc
            {
                MapNpcId = Blacksmith, MapId = Town, MapX = BlacksmithX, MapY = BlacksmithY, VNum = BlacksmithVNum, Dialog = BlacksmithDialog
            });
            context.Add(new Shop { MapNpcId = Blacksmith, MenuType = 0, ShopType = BlacksmithShop });
            var service = NextId<ShopTypeService>(context, s => s.ShopTypeServiceId);
            context.Add(new ShopTypeService { ShopTypeServiceId = service, ShopType = BlacksmithShop, Service = NpcService.EquipmentUpgrade });
            context.Add(new ShopTypeService { ShopTypeServiceId = (short)(service + 1), ShopType = BlacksmithShop, Service = NpcService.PartnerEquipment });
            await context.SaveChangesAsync();
        }

        private static async Task SeedAlchemistAsync(NosCoreContext context)
        {
            context.Add(new NpcTalk { DialogId = AlchemistDialog, Name = "alchemist" });
            context.Add(new NpcMonster { NpcMonsterVNum = AlchemistVNum, Name = "alchemist", Level = 1, MaxHp = 100 });
            await context.SaveChangesAsync();
            context.Add(new MapNpc
            {
                MapNpcId = Alchemist, MapId = Town, MapX = AlchemistX, MapY = AlchemistY, VNum = AlchemistVNum, Dialog = AlchemistDialog
            });
            context.Add(new Shop { MapNpcId = Alchemist, MenuType = 0, ShopType = AlchemistShop });
            var service = NextId<ShopTypeService>(context, s => s.ShopTypeServiceId);
            foreach (var (offset, offered) in new[] { NpcService.EquipmentUpgrade, NpcService.SpecialistCardUpgrade, NpcService.SpecialistCardPerfection }
                         .Select((offered, i) => (i, offered)))
            {
                context.Add(new ShopTypeService { ShopTypeServiceId = (short)(service + offset), ShopType = AlchemistShop, Service = offered });
            }

            await context.SaveChangesAsync();
        }

        // The bands of dignity as the client names them, each by the highest value still in it.
        private static void SeedDignity(NosCoreContext context)
        {
            short?[] ceilings = [100, -100, -201, -401, -601, -801];
            for (byte level = 1; level <= ceilings.Length; level++)
            {
                context.Add(new DignityLevel { DignityLevelId = level, MaxDignity = ceilings[level - 1] });
            }
        }

        private static void SeedPreyQuest(NosCoreContext context)
        {
            context.Add(new Quest
            {
                QuestId = PreyQuest, QuestType = QuestType.Hunt, LevelMin = 1, LevelMax = 99,
                QuestLineId = PreyQuest, Title = "preyquest", Desc = "preyquest"
            });
            context.Add(new QuestObjective { QuestObjectiveId = Guid.NewGuid(), QuestId = PreyQuest, FirstData = PreyVNum, SecondData = 1 });
            context.Add(new Quest
            {
                QuestId = RaidBossQuest, QuestType = QuestType.Hunt, LevelMin = 1, LevelMax = 99,
                QuestLineId = RaidBossQuest, Title = "raidbossquest", Desc = "raidbossquest"
            });
            context.Add(new QuestObjective { QuestObjectiveId = Guid.NewGuid(), QuestId = RaidBossQuest, FirstData = 2049, SecondData = 2 });
            context.Add(new Quest
            {
                QuestId = PrizeQuest, QuestType = QuestType.Hunt, LevelMin = 1, LevelMax = 99,
                QuestLineId = PrizeQuest, Title = "prizequest", Desc = "prizequest"
            });
            context.Add(new QuestObjective { QuestObjectiveId = Guid.NewGuid(), QuestId = PrizeQuest, FirstData = PreyVNum, SecondData = 1 });
            context.Add(new QuestReward
            {
                QuestRewardId = PrizeQuestReward, RewardType = QuestRewardType.EtcMainItem, Data = Seed, Amount = PrizeSeeds
            });
            context.Add(new QuestQuestReward { QuestId = PrizeQuest, QuestRewardId = PrizeQuestReward });

            // Quest 219 draws two separate items. Both draws use this world's Etc items.
            context.Add(new Quest
            {
                QuestId = TwoPrizeQuest, QuestType = QuestType.Hunt, LevelMin = 1, LevelMax = 99,
                QuestLineId = TwoPrizeQuest, Title = "twoprizes", Desc = "twoprizes"
            });
            context.Add(new QuestObjective { QuestObjectiveId = Guid.NewGuid(), QuestId = TwoPrizeQuest, FirstData = PreyVNum, SecondData = 1 });
            context.Add(new QuestReward
            {
                QuestRewardId = 603, RewardType = QuestRewardType.EtcMainItem, Data = Seed, SecondData = Gem, Amount = 1
            });
            context.Add(new QuestReward
            {
                QuestRewardId = 604, RewardType = QuestRewardType.EtcMainItem, Data = Trinket, SecondData = InstantCombatPrize, Amount = 3
            });
            context.Add(new QuestQuestReward { Id = Guid.NewGuid(), QuestId = TwoPrizeQuest, QuestRewardId = 603 });
            context.Add(new QuestQuestReward { Id = Guid.NewGuid(), QuestId = TwoPrizeQuest, QuestRewardId = 604, Position = 3 });
        }

        private static async Task SeedScoreKeeperAsync(NosCoreContext context)
        {
            context.Add(new NpcTalk { DialogId = ScoreKeeperDialog, Name = "scorekeeper" });
            context.Add(new NpcMonster { NpcMonsterVNum = ScoreKeeperVNum, Name = "scorekeeper", Level = 1, MaxHp = 100 });
            context.Add(new Quest
            {
                QuestId = AnyLevelScoreQuest, QuestType = QuestType.TsPoint, LevelMin = 1, LevelMax = 99,
                QuestLineId = AnyLevelScoreQuest, OfferedBy = NrunRunnerType.GetQuestHigherTimeSpaceScore, OfferOption = 0,
                Title = "anylevelscorequest", Desc = "anylevelscorequest"
            });
            context.Add(new Quest
            {
                QuestId = HighLevelScoreQuest, QuestType = QuestType.TsPoint, LevelMin = HighLevelScoreQuestLevel, LevelMax = 99,
                QuestLineId = HighLevelScoreQuest, OfferedBy = NrunRunnerType.GetQuestHigherTimeSpaceScore, OfferOption = 1,
                Title = "highlevelscorequest", Desc = "highlevelscorequest"
            });
            await context.SaveChangesAsync();
            context.AddRange(
                new NpcTalkButton
                {
                    NpcTalkButtonId = Guid.NewGuid(), DialogId = ScoreKeeperDialog,
                    Runner = NrunRunnerType.GetQuestHigherTimeSpaceScore, Argument = 0
                },
                new NpcTalkButton
                {
                    NpcTalkButtonId = Guid.NewGuid(), DialogId = ScoreKeeperDialog,
                    Runner = NrunRunnerType.GetQuestHigherTimeSpaceScore, Argument = 1
                });
            context.Add(new MapNpc
            {
                MapNpcId = ScoreKeeper, MapId = Town, MapX = ScoreKeeperX, MapY = ScoreKeeperY, VNum = ScoreKeeperVNum,
                Dialog = ScoreKeeperDialog
            });
            await context.SaveChangesAsync();
        }

        private static async Task SeedStorytellerAsync(NosCoreContext context)
        {
            context.Add(new NpcTalk { DialogId = StorytellerDialog, Name = "storyteller" });
            context.Add(new NpcMonster { NpcMonsterVNum = StorytellerVNum, Name = "storyteller", Level = 1, MaxHp = 100 });
            context.Add(new Script { Id = FirstChapterOpening, ScriptId = FirstChapter, ScriptStepId = ChapterOpeningStep, StepType = "talk" });
            context.Add(new Script { Id = FirstChapterLastStep, ScriptId = FirstChapter, ScriptStepId = ChapterStep, StepType = "target" });
            context.Add(new Script { Id = Guid.NewGuid(), ScriptId = NextChapter, ScriptStepId = ChapterStep, StepType = "talk" });
            context.Add(new Script { Id = RunStep, ScriptId = RunChapter, ScriptStepId = ChapterStep, StepType = "run", Argument1 = Run });
            context.Add(new ScriptRunReward { Id = Guid.NewGuid(), ScriptId = RunStep, ItemVNum = Seed, Amount = RunSeeds });
            context.Add(new Script { Id = HuntStep, ScriptId = HuntChapter, ScriptStepId = ChapterOpeningStep, StepType = "q_complete", Argument1 = PrizeQuest });
            context.Add(new Script { Id = Guid.NewGuid(), ScriptId = HuntChapter, ScriptStepId = ChapterStep, StepType = "talk" });
            context.Add(new ScriptOffer
            {
                ScriptId = FirstChapter, NpcVNum = StorytellerVNum, RequiredScriptId = FirstChapter - 1, LevelMinimum = 1,
                MapId = Town, DialogId = StorytellerDialog
            });
            context.Add(new ScriptOffer
            {
                ScriptId = NextChapter, NpcVNum = StorytellerVNum, RequiredScriptId = FirstChapter, LevelMinimum = NextChapterLevel,
                MapId = Town, DialogId = StorytellerDialog
            });
            await context.SaveChangesAsync();
            context.Add(new MapNpc
            {
                MapNpcId = Storyteller, MapId = Town, MapX = StorytellerX, MapY = StorytellerY, VNum = StorytellerVNum,
                Dialog = StorytellerDialog
            });
            await context.SaveChangesAsync();
        }

        private static async Task SeedFishermanAsync(NosCoreContext context)
        {
            context.Add(new NpcTalk { DialogId = FishermanDialog, Name = "fisherman" });
            context.Add(new NpcMonster { NpcMonsterVNum = FishermanVNum, Name = "fisherman", Level = 1, MaxHp = 100 });
            context.Add(new Quest
            {
                QuestId = FishermanQuest, QuestType = QuestType.Hunt, LevelMin = 1, LevelMax = 99,
                QuestLineId = FishermanQuest, NextQuestId = FishermanNextQuest, Title = "fishermanquest", Desc = "fishermanquest"
            });
            context.Add(new Quest
            {
                QuestId = FishermanNextQuest, QuestType = QuestType.Hunt, LevelMin = 1, LevelMax = 99,
                QuestLineId = FishermanQuest, Title = "fishermannext", Desc = "fishermannext"
            });
            context.Add(new Quest
            {
                QuestId = FishermanNeededQuest, QuestType = QuestType.Needed, LevelMin = 1, LevelMax = 99,
                QuestLineId = FishermanNeededQuest, Title = "fishermanneeded", Desc = "fishermanneeded"
            });
            context.Add(new QuestObjective
            {
                QuestObjectiveId = Guid.NewGuid(), QuestId = FishermanNeededQuest, FirstData = FishermanVNum, SecondData = Seed,
                ThirdData = FishermanNeededSeeds
            });
            context.Add(new Quest
            {
                QuestId = FishermanHandInQuest, QuestType = QuestType.Required, LevelMin = 1, LevelMax = 99,
                QuestLineId = FishermanHandInQuest, NextQuestId = FishermanTalkQuest, Title = "fishermanhandin", Desc = "fishermanhandin"
            });
            context.Add(new QuestObjective
            {
                QuestObjectiveId = Guid.NewGuid(), QuestId = FishermanHandInQuest, FirstData = FishermanVNum, SecondData = Seed, ThirdData = 1
            });
            context.Add(new Quest
            {
                QuestId = FishermanTalkQuest, QuestType = QuestType.Dialog1, LevelMin = 1, LevelMax = 99,
                QuestLineId = FishermanHandInQuest, Title = "fishermantalk", Desc = "fishermantalk"
            });
            context.Add(new QuestObjective
            {
                QuestObjectiveId = Guid.NewGuid(), QuestId = FishermanTalkQuest, FirstData = FishermanVNum
            });
            context.Add(new Quest
            {
                QuestId = FishermanDailyQuest, QuestType = QuestType.Hunt, LevelMin = 1, LevelMax = 99, IsDaily = true,
                OfferedBy = NrunRunnerType.GetQuestFromRagnar, Title = "fishermandaily", Desc = "fishermandaily"
            });
            context.Add(new QuestObjective
            {
                QuestObjectiveId = Guid.NewGuid(), QuestId = FishermanDailyQuest, FirstData = PreyVNum, SecondData = 1
            });
            await context.SaveChangesAsync();
            context.Add(new NpcTalkButton
            {
                NpcTalkButtonId = Guid.NewGuid(), DialogId = FishermanDialog, Runner = NrunRunnerType.GetQuestFromRagnar
            });
            context.Add(new NpcTalkButton
            {
                NpcTalkButtonId = Guid.NewGuid(), DialogId = FishermanDialog,
                Runner = NrunRunnerType.GetQuestTheMerlingsCurse, Argument = FishermanQuest
            });
            context.Add(new MapNpc
            {
                MapNpcId = Fisherman, MapId = Town, MapX = FishermanX, MapY = FishermanY, VNum = FishermanVNum,
                Dialog = FishermanDialog
            });
            await context.SaveChangesAsync();
        }

        private static async Task SeedFamilyManagerAsync(NosCoreContext context)
        {
            context.Add(new Item
            {
                VNum = FamilyWarehouse, Name = "familywarehouse", Type = NoscorePocketType.Etc, ItemType = ItemType.Main,
                Price = FamilyWarehousePrice
            });
            context.Add(new NpcMonster { NpcMonsterVNum = FamilyManagerVNum, Name = "familymanager", Level = 1, MaxHp = 100 });
            await context.SaveChangesAsync();
            context.Add(new FamilyUpgrade
            {
                ItemVNum = FamilyWarehouse, FamilyLevelMinimum = FamilyWarehouseLevel, UpgradeType = FamilyUpgradeType.Warehouse
            });
            context.Add(new MapNpc { MapNpcId = FamilyManager, MapId = Town, MapX = FamilyManagerX, MapY = FamilyManagerY, VNum = FamilyManagerVNum });
            context.Add(new Shop { MapNpcId = FamilyManager, MenuType = 0, ShopType = FamilyShop });
            context.Add(new ShopTypeService
            {
                ShopTypeServiceId = NextId<ShopTypeService>(context, s => s.ShopTypeServiceId), ShopType = FamilyShop, Service = NpcService.FamilyManager
            });
            await context.SaveChangesAsync();
        }

        private static async Task SeedArchaeologistAsync(NosCoreContext context)
        {
            context.Add(new Item
            {
                VNum = Relict, Name = "relict", Type = NoscorePocketType.Main, ItemType = ItemType.Main,
                Effect = ItemEffectType.Relict, EffectValue = RelictFee
            });
            context.Add(new Item { VNum = RelictPiece, Name = "relictpiece", Type = NoscorePocketType.Etc, ItemType = ItemType.Main });
            context.Add(new NpcTalk { DialogId = ArchaeologistDialog, Name = "archaeologist" });
            context.Add(new NpcMonster { NpcMonsterVNum = ArchaeologistVNum, Name = "archaeologist", Level = 1, MaxHp = 100 });
            await context.SaveChangesAsync();
            context.Add(new RollGeneratedItem
            {
                OriginalItemVNum = Relict, ItemGeneratedVNum = RelictPiece, ItemGeneratedAmount = 1, Probability = 1
            });
            context.Add(new MapNpc
            {
                MapNpcId = Archaeologist, MapId = Town, MapX = ArchaeologistX, MapY = ArchaeologistY, VNum = ArchaeologistVNum,
                Dialog = ArchaeologistDialog
            });
            context.Add(new Shop { MapNpcId = Archaeologist, MenuType = 0, ShopType = ArchaeologistShop });
            context.Add(new ShopTypeService
            {
                ShopTypeServiceId = NextId<ShopTypeService>(context, s => s.ShopTypeServiceId), ShopType = ArchaeologistShop, Service = NpcService.RelictExamination
            });
            await context.SaveChangesAsync();
        }

        // As the client data has them: target type 1 centres the skill on its caster.
        private static Skill SelfSkill(short vnum, short castId) => new()
        {
            SkillVNum = vnum, IsAdventurerSkill = true, Name = "skill" + vnum, CastId = castId, SkillType = 1, TargetType = 1, Cooldown = 6,
            Effect = -1, AttackAnimation = -1, CastAnimation = -1, CastEffect = -1
        };

        private static Item Worn(short vnum, EquipmentType slot, ItemType type) => new()
        {
            VNum = vnum, Name = "item" + vnum, Type = NoscorePocketType.Equipment, ItemType = type, EquipmentSlot = slot
        };

        // What a character carries has to be there before it is selected: the bag is read then.
        public static Task GiveAsync(NosCoreContext context, long characterId, short vnum, short amount, short slot,
            NoscorePocketType pocket = NoscorePocketType.Etc) =>
            GiveAsync(context, characterId, new ItemInstance { ItemVNum = vnum, Amount = amount }, slot, pocket);

        public static async Task GiveAsync(NosCoreContext context, long characterId, ItemInstance item, short slot, NoscorePocketType pocket)
        {
            item.Id = Guid.NewGuid();
            item.CharacterId = characterId;
            context.Add(item);
            context.Add(new InventoryItemInstance
            {
                Id = Guid.NewGuid(), CharacterId = characterId, ItemInstanceId = item.Id, Slot = slot, Type = pocket
            });
            await context.SaveChangesAsync();
        }

        public static async Task FillParcelBoxAsync(NosCoreContext context, long characterId)
        {
            for (short number = 0; number < ParcelBoxSize; number++)
            {
                var item = new ItemInstance { Id = Guid.NewGuid(), ItemVNum = Pebble, Amount = 1 };
                context.Add(item);
                context.Add(new Mail
                {
                    ReceiverId = characterId, ItemInstanceId = item.Id, BoxNumber = number, Title = "NOSMALL", Message = "parcel",
                    Date = NodaTime.SystemClock.Instance.GetCurrentInstant()
                });
            }

            await context.SaveChangesAsync();
        }

        // A time-space cleared on an earlier session. It has to be recorded before the character is selected.
        public static async Task CompleteTimeSpaceAsync(NosCoreContext context, long characterId, short timeSpaceId)
        {
            context.Add(new CompletedTimeSpace { Id = Guid.NewGuid(), CharacterId = characterId, TimeSpaceId = timeSpaceId });
            await context.SaveChangesAsync();
        }

        public static async Task GiveQuestAsync(NosCoreContext context, long characterId, short questId)
        {
            context.Add(new CharacterQuest { Id = Guid.NewGuid(), CharacterId = characterId, QuestId = questId });
            await context.SaveChangesAsync();
        }

        // A skill has to be known before the character is selected, like what it carries.
        public static async Task TeachAsync(NosCoreContext context, long characterId, short skillVNum)
        {
            context.Add(new CharacterSkill { Id = Guid.NewGuid(), CharacterId = characterId, SkillVNum = skillVNum });
            await context.SaveChangesAsync();
        }

        // A buff that outlasts a logout is put back when the character is selected.
        public static async Task GiveBuffAsync(NosCoreContext context, long characterId, short cardId, int seconds)
        {
            context.Add(new StaticBuff { CharacterId = characterId, CardId = cardId, RemainingTime = seconds });
            await context.SaveChangesAsync();
        }

        // A pet has to be owned before the character is selected, like what it carries. A team pet comes into
        // the world at its owner's side, and as full as it can be.
        public static async Task GivePetAsync(NosCoreContext context, long characterId, short vnum, bool inTeam = true, byte level = 1,
            short loyalty = 1000)
        {
            context.Add(new Mate
            {
                CharacterId = characterId, VNum = vnum, MateType = MateType.Pet, Level = level, Loyalty = loyalty, Hp = short.MaxValue,
                Mp = short.MaxValue, IsTeamMember = inTeam, IsSummonable = true
            });
            await context.SaveChangesAsync();
        }

        // A partner in the team wearing the partner card. It has to be owned before the character is selected.
        // A partner skill not learned yet is off the skill bar, so a partner that casts needs its card's skills learned.
        public static async Task GivePartnerAsync(NosCoreContext context, long characterId, byte agility = 0,
            SpPartnerRank skillRank = SpPartnerRank.NotIdentifiedYet)
        {
            context.Add(new Mate
            {
                CharacterId = characterId, VNum = PartnerVNum, MateType = MateType.Partner, Level = 1, Loyalty = 1000, Hp = short.MaxValue,
                Mp = short.MaxValue, IsTeamMember = true, IsSummonable = true
            });
            await context.SaveChangesAsync();
            await GiveAsync(context, characterId, new SpecialistInstance
            {
                ItemVNum = PartnerCard, Amount = 1, Agility = agility, FirstPartnerSkillRank = skillRank,
                SecondPartnerSkillRank = skillRank, ThirdPartnerSkillRank = skillRank
            }, (short)EquipmentType.Sp,
                NoscorePocketType.FirstPartnerInventory);
        }

        // An account of its own for every character, so that scenarios never meet on one.
        public static async Task<Player> AddPlayerAsync(NosCoreContext context, string name, short mapId, short x, short y,
            Action<Character>? configure = null, AuthorityType authority = AuthorityType.User)
        {
            var account = new Account
            {
                Name = name.ToLowerInvariant(),
                Password = Convert.ToHexString(SHA512.HashData(Encoding.Default.GetBytes(Password))).ToLowerInvariant(),
                Authority = authority,
                Language = RegionType.EN
            };
            context.Add(account);
            await context.SaveChangesAsync();

            var character = new Character
            {
                AccountId = account.AccountId,
                Name = name,
                Slot = 0,
                MapId = mapId,
                MapX = x,
                MapY = y,
                Level = 1,
                JobLevel = 1,
                Hp = 221,
                Mp = 60,
                State = CharacterState.Active
            };
            configure?.Invoke(character);
            context.Add(character);
            await context.SaveChangesAsync();
            foreach (var skill in new short[] { 200, 201, 209 })
            {
                context.Add(new CharacterSkill { Id = Guid.NewGuid(), CharacterId = character.CharacterId, SkillVNum = skill });
            }

            await context.SaveChangesAsync();
            return new Player(account.Name, name, character.CharacterId, character.Slot);
        }

        public static async Task<FoundedFamily> AddFamilyAsync(NosCoreContext context, string name, Action<Family>? configure,
            Player head, params Player[] members)
        {
            var family = new Family { Name = name, FamilyLevel = 1, MaxSize = FamilySize, FamilyMessage = string.Empty };
            configure?.Invoke(family);
            context.Add(family);
            await context.SaveChangesAsync();
            context.Add(new FamilyCharacter
            {
                FamilyId = family.FamilyId, CharacterId = head.CharacterId, Authority = FamilyAuthority.Head, DailyMessage = string.Empty
            });
            foreach (var member in members)
            {
                context.Add(new FamilyCharacter
                {
                    FamilyId = family.FamilyId, CharacterId = member.CharacterId, Authority = FamilyAuthority.Member,
                    DailyMessage = string.Empty
                });
            }

            await context.SaveChangesAsync();
            return new FoundedFamily(family.FamilyId, name);
        }

        // Map npcs and monsters take their id from the cell they stand on, so two branches that each
        // place one cannot pick the same id: only two rows on the same cell of the same map clash.
        private static int CellId(short mapId, short x, short y) =>
            x is >= 0 and < 256 && y is >= 0 and < 256 && mapId >= 0
                ? mapId * 65536 + x * 256 + y
                : throw new ArgumentOutOfRangeException(nameof(x), $"({mapId}, {x}, {y}) does not fit a cell id");

        // A monster standing on the cell its id was taken from.
        private static MapMonster MonsterOn(int cellId, short vnum) => new()
        {
            MapMonsterId = cellId, MapId = (short)(cellId >> 16), MapX = (short)(cellId >> 8 & 0xFF), MapY = (short)(cellId & 0xFF), VNum = vnum
        };

        // The next free id of a table whose rows no scenario looks up by id, counting rows not saved yet.
        private static short NextId<T>(NosCoreContext context, Func<T, short> id) where T : class
        {
            context.Set<T>().Load();
            var local = context.Set<T>().Local;
            return local.Count == 0 ? (short)1 : (short)(local.Max(id) + 1);
        }

        // Width and height, then one byte a cell; 0 is a cell that can be walked on.
        internal static Map OpenMap(short mapId, short width, short height,
            NosCore.Packets.Enumerations.MapType mapType = NosCore.Packets.Enumerations.MapType.Normal)
        {
            var data = new byte[4 + width * height];
            BitConverter.TryWriteBytes(data.AsSpan(0, 2), width);
            BitConverter.TryWriteBytes(data.AsSpan(2, 2), height);
            return new Map { MapId = mapId, Data = data, Name = "map" + mapId, MapType = mapType };
        }
    }

    public sealed record Player(string Account, string Name, long CharacterId, byte Slot);

    public sealed record FoundedFamily(long FamilyId, string Name);
}
