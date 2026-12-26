//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.Services.CatchUpService;

public sealed class CatchUpInterruptedException(Exception innerException)
    : Exception("The master or the database did not answer while the players were brought up to date.", innerException);
