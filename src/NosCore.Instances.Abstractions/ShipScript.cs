//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using System;

namespace NosCore.Instances.Abstractions
{
    // A ship's deck: the passengers are warned as the departure nears, and the run succeeds as it sails.
    public abstract class ShipScript : InstanceScript
    {
        private readonly TimeSpan _sails;

        protected ShipScript(TimeSpan sails)
        {
            _sails = sails;
        }

        public override void OnFirstEnter(IInstanceRun run)
        {
            Warn(run, TimeSpan.FromMinutes(4), r => r.Message(Game18NConstString.ShipLeaveInMinutes, 4));
            Warn(run, TimeSpan.FromMinutes(1), r => r.Message(Game18NConstString.ShipLeaveInOneMinute));
            Warn(run, TimeSpan.FromSeconds(30), r => r.Message(Game18NConstString.ShipLeaveInThirtySeconds));
            Warn(run, TimeSpan.FromSeconds(10), r => r.Message(Game18NConstString.ShipLeaveInTenSeconds));
            run.At(_sails, r =>
            {
                r.Message(Game18NConstString.RaiseTheAnchor);
                r.Succeed();
            });
        }

        // A warning whose time has already passed, as when boarding opens later than it, is not given.
        private void Warn(IInstanceRun run, TimeSpan before, Action<IInstanceRun> warning)
        {
            if (_sails - before > run.Elapsed)
            {
                run.At(_sails - before, warning);
            }
        }
    }
}
