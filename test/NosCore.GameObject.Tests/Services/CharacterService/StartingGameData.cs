//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Tests.Services.CharacterService
{
    // The client's Item.dat and Skill.dat rows of everything world.yml gives a character, and of every
    // training course that asks for no champion level.
    internal static class StartingGameData
    {
        private const byte Adventurer = 1;
        private const byte Swordsman = 2;
        private const byte Archer = 4;
        private const byte Mage = 8;
        private const byte MartialArtist = 16;

        public static List<ItemDto> Items() =>
        [
            Worn(1, "Wooden Stick", ItemType.Weapon, EquipmentType.MainWeapon, Adventurer, level: 1),
            Worn(8, "Wooden Catapult", ItemType.Weapon, EquipmentType.SecondaryWeapon, Adventurer, level: 1, ammunition: 2081),
            Worn(12, "Clothing", ItemType.Armor, EquipmentType.Armor, Adventurer, level: 1),
            Worn(18, "Beginner's Sword", ItemType.Weapon, EquipmentType.MainWeapon, Swordsman, level: 15),
            Worn(32, "Beginner's Bow", ItemType.Weapon, EquipmentType.MainWeapon, Archer, level: 15, ammunition: 2083),
            Worn(42, "Bow of Courage", ItemType.Weapon, EquipmentType.MainWeapon, Archer, level: 52, ammunition: 2083),
            Worn(46, "Beginner's Wand", ItemType.Weapon, EquipmentType.MainWeapon, Mage, level: 15),
            Worn(68, "Beginner's Crossbow", ItemType.Weapon, EquipmentType.SecondaryWeapon, Swordsman, level: 15, ammunition: 2082),
            Worn(77, "Crossbow of Courage", ItemType.Weapon, EquipmentType.SecondaryWeapon, Swordsman, level: 56, ammunition: 2082),
            Worn(78, "Beginner's Dagger", ItemType.Weapon, EquipmentType.SecondaryWeapon, Archer, level: 15),
            Worn(86, "Beginner's Spell Gun", ItemType.Weapon, EquipmentType.SecondaryWeapon, Mage, level: 15),
            Worn(88, "Magic Spell Gun", ItemType.Weapon, EquipmentType.SecondaryWeapon, Mage, level: 27),
            Worn(94, "Trainee Swordsman's Armour", ItemType.Armor, EquipmentType.Armor, Swordsman, level: 15),
            Worn(107, "Trainee Archer's Tunic", ItemType.Armor, EquipmentType.Armor, Archer, level: 15),
            Worn(120, "Trainee Sorcerer's Robe", ItemType.Armor, EquipmentType.Armor, Mage, level: 15),
            Worn(139, "Katzbalger", ItemType.Weapon, EquipmentType.MainWeapon, Swordsman, level: 49),
            Worn(152, "Loon's Wand", ItemType.Weapon, EquipmentType.MainWeapon, Mage, level: 43),
            Worn(271, "Blue Robe of the Wise", ItemType.Armor, EquipmentType.Armor, Mage, level: 55),
            Worn(289, "Scrammer", ItemType.Weapon, EquipmentType.SecondaryWeapon, Archer, level: 44),
            Worn(294, "Ray Spell Gun", ItemType.Weapon, EquipmentType.SecondaryWeapon, Mage, level: 67),
            Worn(295, "Sentinel Look", ItemType.Armor, EquipmentType.Armor, Archer, level: 55),
            Worn(297, "Brave Defender", ItemType.Armor, EquipmentType.Armor, Swordsman, level: 55),
            Worn(401, "Broken Sword", ItemType.Weapon, EquipmentType.MainWeapon, Swordsman, level: 79),
            Worn(404, "Caipe'ru", ItemType.Weapon, EquipmentType.MainWeapon, Archer, level: 79, ammunition: 2083),
            Worn(407, "Fair'losue", ItemType.Weapon, EquipmentType.MainWeapon, Mage, level: 79),
            Worn(409, "Cai'lander", ItemType.Armor, EquipmentType.Armor, Swordsman, level: 78),
            Worn(411, "Ridy'arce", ItemType.Armor, EquipmentType.Armor, Mage, level: 78),
            Worn(761, "Ballista", ItemType.Weapon, EquipmentType.SecondaryWeapon, Swordsman, level: 72, ammunition: 2082),
            Worn(763, "Shadow Kris", ItemType.Weapon, EquipmentType.SecondaryWeapon, Archer, level: 72),
            Worn(769, "Breezy Tunic", ItemType.Armor, EquipmentType.Armor, Archer, level: 74),
            Worn(884, "Fire Fairy (30%)", ItemType.Jewelery, EquipmentType.Fairy, 0),
            Worn(885, "Water Fairy (30%)", ItemType.Jewelery, EquipmentType.Fairy, 0),
            Worn(886, "Light Fairy (30%)", ItemType.Jewelery, EquipmentType.Fairy, 0),
            Worn(887, "Shadow Fairy (30%)", ItemType.Jewelery, EquipmentType.Fairy, 0),
            Worn(901, "Warrior Specialist Card", ItemType.Specialist, EquipmentType.Sp, Swordsman, jobLevel: 20),
            Worn(902, "Ninja Specialist Card", ItemType.Specialist, EquipmentType.Sp, Swordsman, jobLevel: 35),
            Worn(903, "Ranger Specialist Card", ItemType.Specialist, EquipmentType.Sp, Archer, jobLevel: 20),
            Worn(904, "Assassin Specialist Card", ItemType.Specialist, EquipmentType.Sp, Archer, jobLevel: 35),
            Worn(905, "Red Magician Specialist Card", ItemType.Specialist, EquipmentType.Sp, Mage, jobLevel: 20),
            Worn(906, "Holy Mage Specialist Card", ItemType.Specialist, EquipmentType.Sp, Mage, jobLevel: 35),
            Bag(2024, "Biscuits", ItemType.Snack, NoscorePocketType.Etc),
            Bag(2081, "Catapult Ammo", ItemType.Ammo, NoscorePocketType.Etc),
            Bag(2082, "Crossbow Bolts", ItemType.Ammo, NoscorePocketType.Etc),
            Bag(2083, "Short Bow Arrows", ItemType.Ammo, NoscorePocketType.Etc),
            Worn(4447, "Orc Warchief's Sword", ItemType.Weapon, EquipmentType.MainWeapon, Swordsman, level: 10, isHeroic: true),
            Worn(4450, "Orc Sniper's Bow", ItemType.Weapon, EquipmentType.MainWeapon, Archer, level: 10, isHeroic: true, ammunition: 2083),
            Worn(4453, "Warlock's Divine Staff", ItemType.Weapon, EquipmentType.MainWeapon, Mage, level: 10, isHeroic: true),
            Worn(4456, "Orc Sekraz Gauntlets", ItemType.Weapon, EquipmentType.MainWeapon, MartialArtist, level: 10, isHeroic: true),
            Worn(4459, "Orc Warchief's Crossbow", ItemType.Weapon, EquipmentType.SecondaryWeapon, Swordsman, level: 10, isHeroic: true, ammunition: 2082),
            Worn(4466, "Orc Assassin's Dagger", ItemType.Weapon, EquipmentType.SecondaryWeapon, Archer, level: 10, isHeroic: true),
            Worn(4469, "Orc Spell Gun", ItemType.Weapon, EquipmentType.SecondaryWeapon, Mage, level: 10, isHeroic: true),
            Worn(4472, "Sekraz Jade Token", ItemType.Weapon, EquipmentType.SecondaryWeapon, MartialArtist, level: 10, isHeroic: true),
            Worn(4475, "Sekraz Stone Armour", ItemType.Armor, EquipmentType.Armor, Swordsman, level: 10, isHeroic: true),
            Worn(4478, "Orc Hunter Leather Armour", ItemType.Armor, EquipmentType.Armor, Archer, level: 10, isHeroic: true),
            Worn(4481, "Orc Mage Battle Gear", ItemType.Armor, EquipmentType.Armor, Mage, level: 10, isHeroic: true),
            Worn(4484, "Light Sekraz Armour", ItemType.Armor, EquipmentType.Armor, MartialArtist, level: 10, isHeroic: true),
            Worn(4485, "Mystic Arts Specialist Card", ItemType.Specialist, EquipmentType.Sp, MartialArtist, jobLevel: 20),
            Worn(4486, "Draconic Fist Specialist Card", ItemType.Specialist, EquipmentType.Sp, MartialArtist, jobLevel: 20),
            Worn(4503, "Hero's Amulet of Fire", ItemType.Jewelery, EquipmentType.Amulet, 0, level: 75),
            Worn(4504, "Mystical Glacier Stone", ItemType.Jewelery, EquipmentType.Amulet, 0, level: 80),
            Worn(4735, "Sealed Goddess Fist", ItemType.Weapon, EquipmentType.MainWeapon, MartialArtist, level: 25, isHeroic: true),
            Worn(4753, "Rumial's Holiness", ItemType.Armor, EquipmentType.Armor, MartialArtist, level: 28, isHeroic: true),
            Worn(4756, "Steel Fist", ItemType.Weapon, EquipmentType.MainWeapon, MartialArtist, level: 80),
            Worn(4757, "Trainee Martial Artist's Uniform", ItemType.Armor, EquipmentType.Armor, MartialArtist, level: 80),
            Worn(4833, "Shining Battle Gauntlets (Limited)", ItemType.Fashion, EquipmentType.Gloves, 0, level: 45),
            Worn(4834, "Shining Chain Gauntlets (Limited)", ItemType.Fashion, EquipmentType.Gloves, 0, level: 45),
            Worn(4870, "Shining Fast Gloves (Limited)", ItemType.Fashion, EquipmentType.Gloves, 0, level: 45),
            Worn(4952, "Sealed Hellord Heavy Armour", ItemType.Armor, EquipmentType.Armor, Swordsman, level: 28, isHeroic: true),
            Worn(4953, "Sealed Hellord Robe", ItemType.Armor, EquipmentType.Armor, Mage, level: 28, isHeroic: true),
            Worn(4954, "Sealed Hellord Leather Armour", ItemType.Armor, EquipmentType.Armor, Archer, level: 28, isHeroic: true),
            Worn(4961, "Sealed Hellord Crossbow", ItemType.Weapon, EquipmentType.SecondaryWeapon, Swordsman, level: 25, isHeroic: true, ammunition: 2082),
            Worn(4962, "Sealed Hellord Spell Gun", ItemType.Weapon, EquipmentType.SecondaryWeapon, Mage, level: 25, isHeroic: true),
            Worn(4963, "Sealed Hellord Dagger", ItemType.Weapon, EquipmentType.SecondaryWeapon, Archer, level: 25, isHeroic: true),
            Worn(4964, "Sealed Hellord Sword", ItemType.Weapon, EquipmentType.MainWeapon, Swordsman, level: 25, isHeroic: true),
            Worn(4965, "Sealed Hellord Wand", ItemType.Weapon, EquipmentType.MainWeapon, Mage, level: 25, isHeroic: true),
            Worn(4966, "Sealed Hellord Bow", ItemType.Weapon, EquipmentType.MainWeapon, Archer, level: 25, isHeroic: true, ammunition: 2083),
            Worn(4989, "Shining Resistance Gloves (Limited)", ItemType.Fashion, EquipmentType.Gloves, 0, level: 45),
            Worn(4995, "Shining Protective Boots (Limited)", ItemType.Fashion, EquipmentType.Boots, 0, level: 45),
            Worn(4996, "Shining Heavy Metal Boots (Limited)", ItemType.Fashion, EquipmentType.Boots, 0, level: 45),
            Worn(4997, "Shining Wind Boots (Limited)", ItemType.Fashion, EquipmentType.Boots, 0, level: 45),
            Worn(4998, "Shining Steel Boots (Limited)", ItemType.Fashion, EquipmentType.Boots, 0, level: 45),
            Worn(4999, "One-Horse Bronze Token", ItemType.Weapon, EquipmentType.SecondaryWeapon, MartialArtist, level: 80),
            Bag(9042, "Huge Recovery Potion", ItemType.Potion, NoscorePocketType.Main),
        ];

        public static List<SkillDto> Skills() =>
        [
            Course(20, "[Beginner] Physical Strength Course", kind: 0, level: 4),
            Course(21, "[Intermediate] Physical Strength Course", kind: 0, level: 25),
            Course(22, "[Advanced] Physical Strength Course", kind: 0, level: 50, swordsman: 50, archer: 65, mage: 0),
            Course(24, "[Beginner] Speed Course", kind: 1, level: 4),
            Course(25, "[Intermediate] Speed Course", kind: 1, level: 25),
            Course(26, "[Advanced] Speed Course", kind: 1, level: 50, swordsman: 65, archer: 50, mage: 58),
            Course(28, "[Beginner] Intelligence Course", kind: 2, level: 4),
            Course(29, "[Intermediate] Intelligence Course", kind: 2, level: 25),
            Course(30, "[Advanced] Intelligence Course", kind: 2, level: 50, swordsman: 0, archer: 60, mage: 50),
            Course(32, "[Beginner] Breeding Technique", kind: 3, level: 6),
            Course(33, "[Intermediate] Breeding Technique", kind: 3, level: 18),
            Course(34, "[Advanced] Breeding Technique", kind: 3, level: 30),
            Course(36, "[Beginner] Life Extension", kind: 4, level: 10),
            Course(37, "[Intermediate] Life Extension", kind: 4, level: 30),
            Course(38, "[Advanced] Life Extension", kind: 4, level: 55, swordsman: 55, archer: 57, mage: 67),
            Course(40, "[Beginner] Mental Training", kind: 5, level: 10),
            Course(41, "[Intermediate] Mental Training", kind: 5, level: 30),
            Course(42, "[Advanced] Mental Training", kind: 5, level: 55, swordsman: 0, archer: 58, mage: 55),
            Course(44, "[Beginner] Efficient Attack", kind: 6, level: 15),
            Course(45, "[Intermediate] Efficient Attack", kind: 6, level: 33),
            Course(46, "[Advanced] Effective Attack", kind: 6, level: 49),
            Course(48, "[Beginner] Self-defence Course", kind: 7, level: 15),
            Course(49, "[Intermediate] Self-defence Course", kind: 7, level: 33),
            Course(50, "[Advanced] Self-defence Course", kind: 7, level: 53),
            Course(52, "[Beginner] HP Recovery", kind: 8, level: 1),
            Course(53, "[Intermediate] HP Recovery", kind: 8, level: 35),
            Course(54, "[Advanced] HP Recovery", kind: 8, level: 56, swordsman: 56, archer: 60, mage: 0),
            Course(56, "[Beginner] MP Recovery", kind: 9, level: 7),
            Course(57, "[Intermediate] MP Recovery", kind: 9, level: 35),
            Course(58, "[Advanced] MP Recovery", kind: 9, level: 53, swordsman: 0, archer: 61, mage: 53),
            Course(60, "Natural Healing", kind: 10, level: 42, swordsman: 65, archer: 42, mage: 57),
            Active(200, "Swing", CharacterClassType.Adventurer, castId: 0),
            Active(201, "Slingshot", CharacterClassType.Adventurer, castId: 1),
            Active(202, "Strong Hit", CharacterClassType.Adventurer, castId: 2, jobLevel: 4, points: 2),
            Active(203, "Slingshot", CharacterClassType.Adventurer, castId: 3, jobLevel: 4, points: 2),
            Active(204, "Spinning Hit", CharacterClassType.Adventurer, castId: 4, jobLevel: 8, points: 2),
            Active(205, "Beat-Up", CharacterClassType.Adventurer, castId: 5, jobLevel: 12, points: 2),
            Active(206, "Battle Cry", CharacterClassType.Adventurer, castId: 6, jobLevel: 12, points: 2),
            Active(207, "Shout of Morale", CharacterClassType.Adventurer, castId: 7, jobLevel: 12, points: 2),
            Active(208, "Charged Attack", CharacterClassType.Adventurer, castId: 8, jobLevel: 14, points: 2),
            Active(209, "Capture", CharacterClassType.Adventurer, castId: 16, jobLevel: 1),
            Active(210, "Energy Bolt", CharacterClassType.Adventurer, castId: 9, jobLevel: 4, points: 2),
            Active(220, "Basic Slash", CharacterClassType.Swordsman, castId: 0),
            Active(221, "Crossbow Shot", CharacterClassType.Swordsman, castId: 1),
            Active(222, "Hit of Rage", CharacterClassType.Swordsman, castId: 2, jobLevel: 1, points: 5),
            Active(223, "Counterstrike", CharacterClassType.Swordsman, castId: 3, jobLevel: 4, points: 7),
            Active(224, "Sword Energy", CharacterClassType.Swordsman, castId: 4, jobLevel: 5, points: 8),
            Active(225, "Star Attack", CharacterClassType.Swordsman, castId: 5, jobLevel: 6, points: 8),
            Active(226, "Earth Wave", CharacterClassType.Swordsman, castId: 6, jobLevel: 1, points: 15),
            Active(227, "Blow Wield", CharacterClassType.Swordsman, castId: 7, jobLevel: 9, points: 10),
            Active(228, "Double Attack", CharacterClassType.Swordsman, castId: 8, jobLevel: 3, points: 7),
            Active(229, "Dynamic Shot", CharacterClassType.Swordsman, castId: 9, jobLevel: 2, points: 6),
            Active(230, "Taunting Shot", CharacterClassType.Swordsman, castId: 10, jobLevel: 9, points: 5),
            Active(231, "Charge Power", CharacterClassType.Swordsman, castId: 11, jobLevel: 13, points: 13),
            Active(232, "Blood Oath", CharacterClassType.Swordsman, castId: 12, jobLevel: 6, points: 10),
            Active(233, "Suppress", CharacterClassType.Swordsman, castId: 13, jobLevel: 11, points: 13),
            Active(234, "Dash Attack", CharacterClassType.Swordsman, castId: 14, jobLevel: 12, points: 15),
            Active(235, "Capture", CharacterClassType.Swordsman, castId: 15, jobLevel: 1),
            Active(236, "Capture", CharacterClassType.Archer, castId: 17, jobLevel: 1),
            Active(237, "Capture", CharacterClassType.Mage, castId: 18, jobLevel: 1),
            Active(240, "Archery", CharacterClassType.Archer, castId: 0),
            Active(241, "Dagger Stab", CharacterClassType.Archer, castId: 1),
            Active(242, "Elaborate Shot", CharacterClassType.Archer, castId: 2, jobLevel: 1, points: 5),
            Active(243, "Concentrated Shot", CharacterClassType.Archer, castId: 3, jobLevel: 6, points: 6),
            Active(244, "Piercing Shot", CharacterClassType.Archer, castId: 4, jobLevel: 7, points: 12),
            Active(245, "Target Legs", CharacterClassType.Archer, castId: 5, jobLevel: 5, points: 10),
            Active(246, "Jump Shot", CharacterClassType.Archer, castId: 6, jobLevel: 7, points: 6),
            Active(247, "Fast Shot", CharacterClassType.Archer, castId: 7, jobLevel: 4, points: 5),
            Active(248, "Rain of Arrows", CharacterClassType.Archer, castId: 8, jobLevel: 8, points: 15),
            Active(249, "Short Stab", CharacterClassType.Archer, castId: 9, jobLevel: 3, points: 4),
            Active(250, "Poisonous Dagger", CharacterClassType.Archer, castId: 10, jobLevel: 1, points: 8),
            Active(251, "Turning Count", CharacterClassType.Archer, castId: 11, jobLevel: 1, points: 10),
            Active(252, "Death Charge", CharacterClassType.Archer, castId: 12, jobLevel: 11, points: 12),
            Active(253, "Haste", CharacterClassType.Archer, castId: 13, jobLevel: 12, points: 15),
            Active(254, "Ritual of Hawk", CharacterClassType.Archer, castId: 14, jobLevel: 6, points: 10),
            Active(255, "Detoxification Ritual", CharacterClassType.Archer, castId: 15, jobLevel: 5, points: 5),
            Active(256, "Poisoned Arrowhead", CharacterClassType.Archer, castId: 16, jobLevel: 5, points: 8),
            Active(260, "Energy Bolt", CharacterClassType.Mage, castId: 0),
            Active(261, "Magic Shot", CharacterClassType.Mage, castId: 1),
            Active(262, "Fire Bolt", CharacterClassType.Mage, castId: 2, jobLevel: 1, points: 5),
            Active(263, "Ice Bolt", CharacterClassType.Mage, castId: 3, jobLevel: 1, points: 5),
            Active(264, "Magic Missile", CharacterClassType.Mage, castId: 4, jobLevel: 6, points: 10),
            Active(265, "Stone Cubic", CharacterClassType.Mage, castId: 5, jobLevel: 4, points: 9),
            Active(266, "Fire Column", CharacterClassType.Mage, castId: 6, jobLevel: 11, points: 11),
            Active(267, "Tornado", CharacterClassType.Mage, castId: 7, jobLevel: 1, points: 12),
            Active(268, "Magic Bullet", CharacterClassType.Mage, castId: 8, jobLevel: 2, points: 7),
            Active(269, "Explosive Magic Bullet", CharacterClassType.Mage, castId: 9, jobLevel: 9, points: 10),
            Active(270, "Spell Charge", CharacterClassType.Mage, castId: 10, jobLevel: 14, points: 13),
            Active(271, "Frost Shield", CharacterClassType.Mage, castId: 11, jobLevel: 7, points: 11),
            Active(272, "Recovery Aura", CharacterClassType.Mage, castId: 12, jobLevel: 4, points: 10),
            Active(273, "Light of Protection", CharacterClassType.Mage, castId: 13, jobLevel: 5, points: 9),
            Active(274, "Sleep", CharacterClassType.Mage, castId: 14, jobLevel: 13, points: 8),
            Active(275, "Red Drain", CharacterClassType.Mage, castId: 15, jobLevel: 3, points: 7),
            Active(276, "Blind", CharacterClassType.Mage, castId: 16, jobLevel: 13, points: 8),
            Active(277, "Teleport", CharacterClassType.Mage, castId: 17, jobLevel: 12, points: 18),
            Active(1525, "Standard Punch", CharacterClassType.MartialArtist, castId: 0),
            Active(1526, "Fists of Fury", CharacterClassType.MartialArtist, castId: 2),
            Active(1527, "Karate Chop", CharacterClassType.MartialArtist, castId: 3),
            Active(1528, "Karate Block", CharacterClassType.MartialArtist, castId: 4),
            Active(1529, "Side Kick", CharacterClassType.MartialArtist, castId: 1),
            Active(1530, "Feet of Fury", CharacterClassType.MartialArtist, castId: 5),
            Active(1531, "Roundhouse Kick", CharacterClassType.MartialArtist, castId: 6),
            Active(1532, "Ankle Breaker", CharacterClassType.MartialArtist, castId: 7),
            Active(1533, "Shockwave", CharacterClassType.MartialArtist, castId: 8),
            Active(1534, "Reinvigoration", CharacterClassType.MartialArtist, castId: 9),
            Active(1535, "Durable Body", CharacterClassType.MartialArtist, castId: 10),
            Active(1536, "Nimble Body", CharacterClassType.MartialArtist, castId: 11),
            Active(1537, "Meditation", CharacterClassType.MartialArtist, castId: 12),
            Active(1538, "Rapid Feet", CharacterClassType.MartialArtist, castId: 13),
            Active(1539, "Combat Readiness", CharacterClassType.MartialArtist, castId: 14),
            Active(1565, "Capture", CharacterClassType.MartialArtist, castId: 15, jobLevel: 1),
        ];

        private static Item Worn(short vNum, string name, ItemType type, EquipmentType slot, byte classes, byte level = 0,
            byte jobLevel = 0, bool isHeroic = false, short ammunition = 0) => new()
        {
            VNum = vNum, NameI18NKey = name, Type = NoscorePocketType.Equipment, ItemType = type, EquipmentSlot = slot, Class = classes,
            LevelMinimum = level, LevelJobMinimum = jobLevel, IsHeroic = isHeroic, AmmunitionVNum = ammunition
        };

        private static Item Bag(short vNum, string name, ItemType type, NoscorePocketType pocket) => new()
        {
            VNum = vNum, NameI18NKey = name, Type = pocket, ItemType = type
        };

        // A level of 0 closes the course to that class, unless the three classes have none: then it is open to all.
        private static SkillDto Course(short vNum, string name, short kind, byte level, byte swordsman = 0, byte archer = 0, byte mage = 0) => new()
        {
            SkillVNum = vNum, NameI18NKey = name, CastId = kind, MinimumAdventurerLevel = level,
            MinimumSwordmanLevel = swordsman, MinimumArcherLevel = archer, MinimumMagicianLevel = mage
        };

        private static SkillDto Active(short vNum, string name, CharacterClassType characterClass, short castId, byte jobLevel = 0, byte points = 0) => new()
        {
            SkillVNum = vNum, NameI18NKey = name, CastId = castId, SkillType = 1, Class = (byte)characterClass, LevelMinimum = jobLevel,
            CpCost = points, IsAdventurerSkill = characterClass == CharacterClassType.Adventurer
        };
    }
}
