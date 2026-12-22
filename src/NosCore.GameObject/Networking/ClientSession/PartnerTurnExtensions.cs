//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading;
using System.Threading.Tasks;
using NosCore.GameObject.Services.MapInstanceGenerationService;

namespace NosCore.GameObject.Networking.ClientSession
{
    public static class PartnerTurnExtensions
    {
        public static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Changes both players at once: runs a change by the player whose packet is being handled in the partner's turn
        /// too, so no packet of either runs meanwhile. False when the partner stayed busy too long and nothing ran.
        /// </summary>
        public static async Task<bool> TryWithPartnerAsync(this ClientSession partner, Func<Task> change)
        {
            SessionPacketLock.Scope partnersTurn;
            try
            {
                using var timeout = new CancellationTokenSource(Wait);
                // Asked for here so this flow records the hold; the map is let go while it is waited for, as a
                // packet of the partner's holding that lock waits for this map.
                var acquiring = partner.PacketLock.AcquireAsync(timeout.Token).AsTask();
                partnersTurn = await MapExecutor.StepAwayAsync(() => acquiring);
            }
            catch (OperationCanceledException)
            {
                return false;
            }

            using (partnersTurn)
            {
                await change();
                return true;
            }
        }
    }
}
