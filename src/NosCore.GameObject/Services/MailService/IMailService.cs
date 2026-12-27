//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Json.Patch;
using NosCore.Data.Dto;
using System.Collections.Generic;
using System.Threading.Tasks;
using MailData = NosCore.GameObject.InterChannelCommunication.Messages.MailData;

namespace NosCore.GameObject.Services.MailService
{
    public interface IMailService
    {
        List<MailData> GetMails(long id, long characterId, bool senderCopy);

        Task<bool> DeleteMailAsync(long id, long characterId, bool senderCopy);

        // Shows a mail that a channel stored by itself. False when the receiver's box can hold no more.
        Task<bool> ShowStoredMailAsync(long storedMailId);

        // Shows the mails whose channel went down before it could ask for them to be shown.
        Task ShowMissedAsync();

        // Takes a mail that a channel removed from the database out of the box, unless its number went to another mail since.
        bool StopShowingMail(long id, long characterId, long storedMailId);

        Task<MailData?> EditMailAsync(long id, JsonPatch mailData);

        Task<bool> SendMailAsync(MailDto mail, short? vNum, short? amount, sbyte? rare, byte? upgrade);
    }
}
