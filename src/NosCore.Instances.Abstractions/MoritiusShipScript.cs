//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using NosCore.Packets.Enumerations;
using System;

namespace NosCore.Instances.Abstractions
{
    // The deck of a ship to Moritius: every ten seconds the passenger is told how long is left.
    public abstract class MoritiusShipScript(TimeSpan crossing) : InstanceScript
    {
        private static readonly TimeSpan NoticeEvery = TimeSpan.FromSeconds(10);

        public override void OnFirstEnter(IInstanceRun run)
        {
            for (var left = crossing; left > TimeSpan.Zero; left -= NoticeEvery)
            {
                var seconds = (long)left.TotalSeconds;
                run.At(crossing - left, r => r.Message(Game18NConstString.TransportToMoritiusShortly, seconds));
            }

            run.At(crossing, r => r.Succeed());
        }
    }
}
