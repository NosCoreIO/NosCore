//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.Packets.Enumerations;
using System.Collections.Generic;

namespace NosCore.Instances.Abstractions
{
    public sealed class InstanceDefinitionBuilder
    {
        private readonly List<InstanceRoom> _rooms = [];
        private readonly List<InstanceGift> _required = [];
        private readonly List<short> _requiredTimeSpaces = [];
        private readonly List<InstanceGift> _gifts = [];
        private readonly List<InstanceGift> _consolations = [];
        private readonly List<InstanceGift> _helperGifts = [];
        private readonly List<InstanceGift> _draws = [];
        private readonly List<InstanceGift> _specials = [];
        private readonly List<BoutSide> _sides = [];
        private readonly List<SideBase> _bases = [];
        private readonly List<InstanceObjective> _objectives = [];
        private readonly List<Spot> _moreStarts = [];
        private readonly Dictionary<short, MonsterStrength> _monsterLevels = [];

        private short _id;
        private string? _label;
        private string? _title;
        private LanguageKey? _titleKey;
        private byte _levelMinimum;
        private byte _levelMaximum;
        private byte _teamSizeMinimum;
        private byte _teamSizeMaximum;
        private short _startX;
        private short _startY;
        private DeckArea? _deck;
        private long _gold;
        private decimal _goldPerKill;
        private long? _recordCost;
        private int _reputation;
        private int _consolationReputation;
        private int _familyExperience;
        private byte _lives;
        private bool _killsAllMonsters;
        private bool _protectsNpc;
        private byte _raidHudValue;
        private short? _bossVNum;
        private bool _isAct6;
        private bool _announcesProtectedNpcFall;
        private bool _usesRaidfPackets;
        private WornRequirement? _requiredWorn;
        private byte _winsPerDay;
        private Game18NConstString? _raidName;
        private short? _winsResetItem;

        public static InstanceDefinitionBuilder Named(short id, string label, string title)
        {
            return new InstanceDefinitionBuilder { _id = id, _label = label, _title = title };
        }

        public static InstanceDefinitionBuilder Named(short id, LanguageKey title)
        {
            return new InstanceDefinitionBuilder { _id = id, _label = title.ToString(), _titleKey = title };
        }

        public InstanceDefinitionBuilder ForLevels(byte minimum, byte maximum)
        {
            _levelMinimum = minimum;
            _levelMaximum = maximum;
            return this;
        }

        public InstanceDefinitionBuilder ForTeams(byte minimum, byte maximum)
        {
            _teamSizeMinimum = minimum;
            _teamSizeMaximum = maximum;
            return this;
        }

        public InstanceDefinitionBuilder StartingAt(short x, short y)
        {
            _startX = x;
            _startY = y;
            return this;
        }

        public InstanceDefinitionBuilder BoardedOn(short x, short y, short width = 1, short height = 1)
        {
            _deck = new DeckArea(x, y, width, height);
            return this;
        }

        // Another cell a raid's members start on: they are dealt in joining order between StartingAt and these.
        public InstanceDefinitionBuilder AlsoStartingAt(short x, short y)
        {
            _moreStarts.Add(new Spot(x, y));
            return this;
        }

        public InstanceDefinitionBuilder WithRoom(short mapVNum, out int key, byte indexX = 0, byte indexY = 0)
        {
            key = _rooms.Count + 1;
            _rooms.Add(new InstanceRoom(key, mapVNum, indexX, indexY));
            return this;
        }

        // A room that comes with the monsters its map has outside the instance, and with those of its
        // NPCs that are named, since a map shared by several instances places all their NPCs.
        public InstanceDefinitionBuilder WithMapRoom(short mapVNum, out int key, params short[] npcVNums)
        {
            key = _rooms.Count + 1;
            _rooms.Add(new InstanceRoom(key, mapVNum, 0, 0, KeepsMapMonsters: true) { MapNpcs = npcVNums });
            return this;
        }

        // The same, for a map the client knows by another id than the grid it is drawn on, such as the
        // Mortaz Desert ship: c_map names shownMapId while the room is built on mapVNum's grid.
        public InstanceDefinitionBuilder WithMapRoom(short mapVNum, short shownMapId, out int key, params short[] npcVNums)
        {
            key = _rooms.Count + 1;
            _rooms.Add(new InstanceRoom(key, mapVNum, 0, 0, KeepsMapMonsters: true) { MapNpcs = npcVNums, ShownMapId = shownMapId });
            return this;
        }

        public InstanceDefinitionBuilder Requiring(short vNum, short amount)
        {
            _required.Add(new InstanceGift(vNum, amount));
            return this;
        }

        // Every member must wear this amulet to take part; refusal is the line a player without it is shown.
        public InstanceDefinitionBuilder RequiringWornAmulet(short vNum, Game18NConstString refusal)
        {
            _requiredWorn = new WornRequirement(vNum, refusal);
            return this;
        }

        public InstanceDefinitionBuilder RequiringCleared(short timeSpaceId)
        {
            _requiredTimeSpaces.Add(timeSpaceId);
            return this;
        }

        // What every player still inside receives when the run succeeds; between two sides, what the winners receive.
        public InstanceDefinitionBuilder WithReward(short vNum, short amount, byte design = 0, bool randomRare = false)
        {
            _gifts.Add(new InstanceGift(vNum, amount, design, randomRare));
            return this;
        }

        // A time-space's reward chest: the gold and reputation it pays, the list one item is drawn
        // from, and the special items given on top of the rewards above.
        public InstanceDefinitionBuilder WithGold(long gold)
        {
            _gold = gold;
            return this;
        }

        public InstanceDefinitionBuilder WithGoldPerKill(decimal gold)
        {
            _goldPerKill = gold;
            return this;
        }

        public InstanceDefinitionBuilder WithRecordCost(long gold)
        {
            _recordCost = gold;
            return this;
        }

        public InstanceDefinitionBuilder WithReputation(int reputation)
        {
            _reputation = reputation;
            return this;
        }

        public InstanceDefinitionBuilder WithFamilyExperience(int experience)
        {
            _familyExperience = experience;
            return this;
        }

        public InstanceDefinitionBuilder WithMonsterLevel(short vNum, byte level, int? maxHp)
        {
            _monsterLevels.Add(vNum, new MonsterStrength(level, maxHp));
            return this;
        }

        public InstanceDefinitionBuilder WithLives(byte lives)
        {
            _lives = lives;
            return this;
        }

        // Each character may win the raid this many times a day; a lost or abandoned run uses none.
        public InstanceDefinitionBuilder LimitedToWinsPerDay(byte wins, Game18NConstString? named = null, short? resetBy = null)
        {
            _winsPerDay = wins;
            _raidName = named;
            _winsResetItem = resetBy;
            return this;
        }

        public InstanceDefinitionBuilder WithBoss(short vNum)
        {
            _bossVNum = vNum;
            return this;
        }

        public InstanceDefinitionBuilder WithRaidHudValue(byte value)
        {
            _raidHudValue = value;
            return this;
        }

        // raidfPackets: false keeps the ordinary team packets, as Erenia's trace shows.
        public InstanceDefinitionBuilder InAct6(bool raidfPackets = true)
        {
            _isAct6 = true;
            _usesRaidfPackets = raidfPackets;
            return this;
        }

        public InstanceDefinitionBuilder WithDraw(short vNum, short amount)
        {
            _draws.Add(new InstanceGift(vNum, amount));
            return this;
        }

        public InstanceDefinitionBuilder WithSpecialReward(short vNum, short amount)
        {
            _specials.Add(new InstanceGift(vNum, amount));
            return this;
        }

        // What the losing side receives when a run between two sides ends.
        public InstanceDefinitionBuilder WithConsolation(short vNum, short amount)
        {
            _consolations.Add(new InstanceGift(vNum, amount));
            return this;
        }

        public InstanceDefinitionBuilder WithConsolationReputation(int reputation)
        {
            _consolationReputation = reputation;
            return this;
        }

        // What a raid helper, a winner above the recommended level, receives instead of the reward, once a day
        // per raid and only when at least three winners were of the recommended level.
        public InstanceDefinitionBuilder WithHelperReward(short vNum, short amount)
        {
            _helperGifts.Add(new InstanceGift(vNum, amount));
            return this;
        }

        // Sides are taken in order: the first is Zenas, the second Erenia.
        public InstanceDefinitionBuilder WithSide(Spot entry, Spot bench, Spot ring, params Spot[] orderTiles)
        {
            _sides.Add(new BoutSide(entry, bench, ring, orderTiles));
            return this;
        }

        public InstanceDefinitionBuilder WithObjective(ObjectiveKind kind, short vNum, short count)
        {
            _objectives.Add(new InstanceObjective(kind, vNum, count));
            return this;
        }

        public InstanceDefinitionBuilder WithObjective(ObjectiveKind kind, short[] vNums, short count)
        {
            _objectives.Add(new InstanceObjective(kind, vNums[0], count) { AlsoCounted = vNums[1..] });
            return this;
        }

        public InstanceDefinitionBuilder WithKillAllMonsters()
        {
            _killsAllMonsters = true;
            return this;
        }

        // With announcesFall, the protected NPC's fall shows the failed-mission line before the failed score.
        public InstanceDefinitionBuilder WithNpcToProtect(bool announcesFall = false)
        {
            _protectsNpc = true;
            _announcesProtectedNpcFall = announcesFall;
            return this;
        }

        // Bases are taken in order: the first is the red team's, the second the blue team's.
        public InstanceDefinitionBuilder WithBase(Spot from, Spot to)
        {
            _bases.Add(new SideBase(from, to));
            return this;
        }

        public ScriptedInstanceDefinition Build()
        {
            return new ScriptedInstanceDefinition
            {
                Id = _id,
                Label = _label,
                Title = _title,
                TitleKey = _titleKey,
                LevelMinimum = _levelMinimum,
                LevelMaximum = _levelMaximum,
                TeamSizeMinimum = _teamSizeMinimum,
                TeamSizeMaximum = _teamSizeMaximum,
                StartX = _startX,
                StartY = _startY,
                Deck = _deck,
                MoreStarts = [.. _moreStarts],
                RequiredItems = [.. _required],
                RequiredTimeSpaces = [.. _requiredTimeSpaces],
                RequiredWorn = _requiredWorn,
                WinsPerDay = _winsPerDay,
                RaidName = _raidName,
                WinsResetItem = _winsResetItem,
                GiftItems = [.. _gifts],
                ConsolationItems = [.. _consolations],
                HelperItems = [.. _helperGifts],
                DrawItems = [.. _draws],
                SpecialItems = [.. _specials],
                Gold = _gold,
                GoldPerKill = _goldPerKill,
                RecordCost = _recordCost,
                Reputation = _reputation,
                ConsolationReputation = _consolationReputation,
                FamilyExperience = _familyExperience,
                Lives = _lives,
                MonsterLevels = _monsterLevels,
                RaidHudValue = _raidHudValue,
                BossVNum = _bossVNum,
                IsAct6 = _isAct6,
                UsesRaidfPackets = _usesRaidfPackets,
                Sides = [.. _sides],
                Bases = [.. _bases],
                Rooms = [.. _rooms],
                Objectives = [.. _objectives],
                KillsAllMonsters = _killsAllMonsters,
                ProtectsNpc = _protectsNpc,
                AnnouncesProtectedNpcFall = _announcesProtectedNpcFall
            };
        }
    }
}
