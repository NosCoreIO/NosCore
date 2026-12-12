using System;

namespace NosCore.GameObject.Ecs.Attributes;

// The bundle gets Load(row) and To<Row>(), copying every settable column of the row to the
// bundle member of the same name; the build fails on a column with no such member. Load skips a
// column whose member is computed.
[AttributeUsage(AttributeTargets.Struct, AllowMultiple = true)]
public sealed class RowMappingAttribute(Type row) : Attribute
{
    public Type Row { get; } = row;
}

// A column stored under another member name.
[AttributeUsage(AttributeTargets.Struct, AllowMultiple = true)]
public sealed class RowColumnAttribute(string column, string member) : Attribute
{
    public string Column { get; } = column;

    public string Member { get; } = member;
}
