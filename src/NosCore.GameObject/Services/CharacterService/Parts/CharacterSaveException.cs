//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public sealed class CharacterSaveException(string operation)
    : Exception($"{operation} failed; character save rolled back.");

public static class CharacterSaveChecks
{
    // The DAOs swallow their own exceptions and report failure through their return value.
    public static async Task OrFailAsync(this Task<bool> write, string operation)
    {
        if (!await write)
        {
            throw new CharacterSaveException(operation);
        }
    }

    public static async Task OrFailAsync<T>(this Task<T> write, string operation)
    {
        if (await write is null)
        {
            throw new CharacterSaveException(operation);
        }
    }
}
