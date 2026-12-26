//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Networking.ClientSession
{
    public enum SessionTrigger
    {
        AskForCode,
        SignIn,
        SelectCharacter,
        FinishLoading,
        StartGame,
        ShowMap,
        Arrive,
        Close,
        HandOver,
    }
}
