//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Services.MailService;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class RetryHeldParcelsHandler(IParcelPostService parcelPost)
    {
        [UsedImplicitly]
        public Task Handle(RetryHeldParcelsMessage _) => parcelPost.RetryAsync();
    }
}
