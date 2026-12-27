//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Frozen;
using System.Linq;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds
{
    // The rules every map instance of one MapInstanceType follows. A map holds its kind from creation,
    // so a rule is asked of the kind rather than inferred from the type at each call site. The
    // defaults describe a closed instance; each kind overrides what it does differently.
    public abstract class InstanceKind
    {
        private static readonly FrozenDictionary<MapInstanceType, InstanceKind> Kinds = new InstanceKind[]
        {
            new OpenWorldKind(), new NormalInstanceKind(), new LandOfDeathKind(), new TimeSpaceKind(),
            new RaidKind(), new FamilyRaidKind(), new TalentArenaKind(), new Act4RaidKind(), new IceBreakerKind(),
            new RainbowBattleKind(), new ArenaKind(), new InstantCombatKind(), new SheepFarmKind(), new BushiKingDefenceKind(),
            new DodgeMeteorKind(),
        }.ToFrozenDictionary(kind => kind.Type);

        public static InstanceKind Of(MapInstanceType type) => Kinds[type];

        public abstract MapInstanceType Type { get; }

        // The persistent world: where activities start from, and the only place a player's map and
        // position are remembered for the next login.
        public virtual bool IsOpenWorld => false;

        // How long after a portal the next one stays shut.
        public virtual Duration PortalWait => Duration.FromSeconds(4);

        public virtual bool RespawnsMonsters => true;

        public virtual bool DespawnsDroppedItems => true;

        // Whether a drop is reserved for whoever earned it before anyone else may pick it up.
        public virtual bool ReservesDrops => true;

        public virtual bool DropsGold => false;

        // Whether killed monsters leave the items of their own and their map's drop lists.
        public virtual bool DropsItems => true;

        // Whether an idle walker drifts back towards the cell it appeared on.
        public virtual bool WalkersStayNearHome => true;

        public virtual bool AllowsCapture => false;

        public virtual bool AnnouncesPickups => false;

        // Whether a scripted run here counts each player's damage to its monsters.
        public virtual bool CountsRunDamage => false;

        // Whether leaving readies every skill of the player's pet and partner.
        public virtual bool ReadiesMateSkillsOnLeaving => false;

        // Whether the players may use their skills here.
        public virtual bool AllowsSkills => true;

        // Whether the players may put on their specialist card here.
        public virtual bool AllowsTransforming => true;

        // Whether the players may use the items they carry, mounts included.
        public virtual bool AllowsItems => true;

        // Whether players are up against each other here, so that getting ahead is at their cost.
        public virtual bool PlayersCompete => false;

        // Whether the players' pets and partners wait elsewhere.
        public virtual bool KeepsTeamAway => false;

        // The speed every player walks at here whatever they wear, or null when it is their own.
        public virtual byte? WalkingSpeed(byte classSpeed) => null;

        // The map type the client is told, when the kind overrides the map's own.
        public virtual MapType? ShownMapType => null;
    }
}
