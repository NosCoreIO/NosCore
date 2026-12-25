//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.Packets.Enumerations;

namespace NosCore.Instances.Abstractions
{
    // A time-space, won by reaching its exit.
    public abstract class TimeSpaceScript : RoomScript
    {
        protected TimeSpaceScript(short id, LanguageKey title) : base(InstanceDefinitionBuilder.Named(id, title))
        {
        }

        protected void Lives(byte lives) => Builder.WithLives(lives);

        // Every monster of that kind the script brings in, unless it is given a level of its own.
        protected void MonsterLevel(short vNum, byte level, int? maxHp = null) => Builder.WithMonsterLevel(vNum, level, maxHp);

        // Entered alone: a player still in a group is refused.
        protected void Solo() => Builder.ForTeams(1, 1);

        protected void RecordCost(long gold) => Builder.WithRecordCost(gold);

        protected void KillAllMonsters() => Builder.WithKillAllMonsters();

        protected void ProtectNpc(bool announcesFall = false) => Builder.WithNpcToProtect(announcesFall);

        protected void Draw(short vNum, short amount) => Builder.WithDraw(vNum, amount);

        // The chest's gold for each monster the run killed, and the reputation it pays.
        protected void GoldPerKill(decimal gold) => Builder.WithGoldPerKill(gold);

        // Reaching the way out is how a time-space is won, at once or once the exit's talk is closed.
        private protected override void ExitReached(IInstanceRun run, int room)
        {
            run.Message(Game18NConstString.PleaseWait);
            if (RoomOf(room)?.ExitReached(run) ?? true)
            {
                run.Succeed();
            }
        }
    }
}
