//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Messages;
using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MailService
{
    public interface IParcelRegistry
    {
        Task LoadAsync();
        ConcurrentDictionary<long, MailData> GetMails(long characterId, bool isSenderCopy);
        MailData? GetMail(long characterId, bool isSenderCopy, long mailId);

        // Assigns the next free id of that mailbox to mailData.MailId, unless the mailbox lists that stored mail already.
        MailListing AddMail(long characterId, bool isSenderCopy, MailData mailData);
        bool RemoveMail(long characterId, bool isSenderCopy, long mailId, out MailData? mailData);
        void UpdateMail(long characterId, bool isSenderCopy, long mailId, MailData mailData);
    }
}
