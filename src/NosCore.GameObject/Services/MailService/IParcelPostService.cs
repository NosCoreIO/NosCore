//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.MailService
{
    // A parcel whose sending is not finished. The options of a weapon are null until they could be read from OptionsOf,
    // and StoredMailId is null until the parcel and its mail are stored.
    public sealed record HeldParcel(long CharacterId, IItemInstance Parcel, Guid OptionsOf, MailDto Mail, long? StoredMailId = null)
    {
        internal (Guid? Id, DepartureSave Save)? WaitingForSession { get; init; }
        internal bool EndedWithoutSave => WaitingForSession is { } owner && owner.Save.Ended && !owner.Save.Succeeded;
    }

    public interface IParcelPostService
    {
        IReadOnlyCollection<HeldParcel> Held { get; }

        // How many parcels wait for the character, those still held included.
        Task<int> CountAsync(long characterId);

        // Puts a copy of the item in the player's parcel box and saves the player, both in one transaction. What cannot be
        // stored, or shown by the master server, is held for a retry.
        Task SendAsync(PlayerComponentBundle player, IItemInstance item, short amount);

        // For an item a stored row still owes the player: settle marks that row, in the transaction that stores the parcel.
        // False when neither was stored, so the row can be tried again. The player itself is not saved.
        Task<bool> TrySendAsync(PlayerComponentBundle player, IItemInstance item, string sender, Func<Task<bool>> settle);

        Task RetryAsync(bool waitingOnly = false);
    }
}
