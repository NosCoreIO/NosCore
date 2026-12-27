//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.AuthService
{
    public interface IPasswordSignInService
    {
        // The account, or null when it does not exist, the password is wrong or the address has guessed too often.
        // The caller cannot tell these apart, and neither may the player.
        Task<AccountDto?> SignInAsync(string? accountName, string? address, Func<AccountDto, bool> matches);
    }
}
