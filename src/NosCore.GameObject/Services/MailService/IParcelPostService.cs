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
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.MailService
{
    // A parcel whose sending is not finished. The options of a weapon are null until they could be read from OptionsOf,
    // and StoredMailId is null until the parcel and its mail are stored.
    public sealed record HeldParcel(long CharacterId, IItemInstance Parcel, Guid OptionsOf, MailDto Mail, long? StoredMailId = null)
    {
        internal (Guid? Id, DepartureSave Save, ItemPayment Payment)? WaitingForSession { get; init; }
        internal bool EndedWithoutSave => WaitingForSession is { } owner && owner.Save.Ended && !owner.Save.Succeeded && !owner.Payment.Saved;
    }

    public interface IParcelPostService
    {
        IReadOnlyCollection<HeldParcel> Held { get; }

        // How many parcels wait for the character, those still held included.
        Task<int> CountAsync(long characterId);

        // A prize can be stored on its own if a map cannot wait for the character save.
        Task SendAsync(PlayerComponentBundle player, IItemInstance item, short amount);

        // A refund needs the save that took the items out of the bag.
        Task RefundAsync(PlayerComponentBundle player, IItemInstance item, short amount, ItemPayment? payment = null);

        // For an item a stored row still owes the player: settle marks that row, in the transaction that stores the parcel.
        // False when neither was stored, so the row can be tried again. The player itself is not saved.
        Task<bool> TrySendAsync(PlayerComponentBundle player, IItemInstance item, string sender, Func<Task<bool>> settle);

        Task RetryAsync(bool storageOnly = false);
    }
}
