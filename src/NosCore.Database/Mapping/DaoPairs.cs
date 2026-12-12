//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.Database.Mapping;

public sealed record DaoPair(Type DtoType, Type DbType, Type PkType, bool IsStatic);

public interface IDaoPairVisitor
{
    void Visit<TDto, TDb, TPk>(bool isStatic)
        where TDb : class
        where TPk : struct;
}
