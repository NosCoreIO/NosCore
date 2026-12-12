//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace NosCore.EcsGenerator;

[Generator]
public class ComponentBundleGenerator : IIncrementalGenerator
{
    private const string ComponentBundleAttributeName = "NosCore.GameObject.Ecs.Attributes.ComponentBundleAttribute";
    private const string MapScopedInterfaceName = "NosCore.GameObject.Ecs.Interfaces.IMapScopedComponent";
    private const string RowMappingAttributeName = "NosCore.GameObject.Ecs.Attributes.RowMappingAttribute";
    private const string RowColumnAttributeName = "NosCore.GameObject.Ecs.Attributes.RowColumnAttribute";

    private static readonly DiagnosticDescriptor UnmappedColumn = new(
        "NOSECS004",
        "Row column has no bundle member",
        "Column {0} of {1} has no member on {2}; add one to a component or name it with [RowColumn]",
        "NosCore.Ecs",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var bundleDeclarations = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (s, _) => IsPartialStruct(s),
                transform: static (ctx, _) => GetBundleInfo(ctx))
            .Where(static m => m is not null);

        var compilationAndBundles = context.CompilationProvider.Combine(bundleDeclarations.Collect());

        context.RegisterSourceOutput(compilationAndBundles,
            static (spc, source) => Execute(source.Left, source.Right, spc));
    }

    private static bool IsPartialStruct(SyntaxNode node)
    {
        return node is StructDeclarationSyntax sds &&
               sds.Modifiers.Any(SyntaxKind.PartialKeyword);
    }

    private static BundleInfo? GetBundleInfo(GeneratorSyntaxContext context)
    {
        var structDeclaration = (StructDeclarationSyntax)context.Node;
        var symbol = context.SemanticModel.GetDeclaredSymbol(structDeclaration);

        if (symbol is null)
            return null;

        var bundleAttr = symbol.GetAttributes()
            .FirstOrDefault(ad => ad.AttributeClass?.ToDisplayString() == ComponentBundleAttributeName);

        if (bundleAttr is null)
            return null;

        var includedComponents = new List<IncludedComponent>();

        // Get component types from attribute constructor arguments
        foreach (var arg in bundleAttr.ConstructorArguments)
        {
            if (arg.Kind == TypedConstantKind.Array)
            {
                foreach (var typeArg in arg.Values)
                {
                    if (typeArg.Value is INamedTypeSymbol componentSymbol)
                    {
                        var component = CreateIncludedComponent(componentSymbol);
                        if (component != null)
                            includedComponents.Add(component);
                    }
                }
            }
        }

        if (includedComponents.Count == 0)
            return null;

        return new BundleInfo(
            symbol.ContainingNamespace.ToDisplayString(),
            symbol.Name,
            includedComponents,
            GetRowMappings(symbol),
            symbol.GetMembers().OfType<IPropertySymbol>()
                .Where(p => !p.IsStatic && p.DeclaredAccessibility == Accessibility.Public && !p.IsIndexer)
                .ToDictionary(p => p.Name, p => p.SetMethod is { DeclaredAccessibility: Accessibility.Public }),
            symbol.Locations.FirstOrDefault() ?? Location.None);
    }

    private static List<RowMapping> GetRowMappings(INamedTypeSymbol bundle)
    {
        var renames = bundle.GetAttributes()
            .Where(a => a.AttributeClass?.ToDisplayString() == RowColumnAttributeName && a.ConstructorArguments.Length == 2)
            .ToDictionary(a => (string)a.ConstructorArguments[0].Value!, a => (string)a.ConstructorArguments[1].Value!);
        var mappings = new List<RowMapping>();
        foreach (var attribute in bundle.GetAttributes().Where(a => a.AttributeClass?.ToDisplayString() == RowMappingAttributeName))
        {
            if (attribute.ConstructorArguments.FirstOrDefault().Value is not INamedTypeSymbol row)
                continue;

            var columns = new List<(string Column, string Member)>();
            var seen = new HashSet<string>();
            for (var type = row; type != null && type.SpecialType != SpecialType.System_Object; type = type.BaseType)
            {
                foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
                {
                    if (property.IsStatic || property.IsIndexer || property.DeclaredAccessibility != Accessibility.Public
                        || property.GetMethod is not { DeclaredAccessibility: Accessibility.Public }
                        || property.SetMethod is not { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false }
                        || !seen.Add(property.Name))
                        continue;

                    columns.Add((property.Name, renames.TryGetValue(property.Name, out var member) ? member : property.Name));
                }
            }

            mappings.Add(new RowMapping(row.ToDisplayString(), row.Name, columns));
        }

        return mappings;
    }

    private static IncludedComponent? CreateIncludedComponent(INamedTypeSymbol componentSymbol)
    {
        var properties = new List<ComponentProperty>();
        var typeNamespaces = new HashSet<string>();

        foreach (var member in componentSymbol.GetMembers())
        {
            if (member is IPropertySymbol { IsStatic: false } prop && prop.DeclaredAccessibility == Accessibility.Public)
            {
                var defaultValue = GetDefaultValue(prop.Type);
                properties.Add(new ComponentProperty(
                    prop.Name,
                    prop.Type.ToDisplayString(),
                    !prop.IsReadOnly,
                    defaultValue));

                CollectNamespaces(prop.Type, typeNamespaces);
            }
        }

        var componentName = componentSymbol.Name;
        var shortName = componentName.EndsWith("Component")
            ? componentName.Substring(0, componentName.Length - "Component".Length)
            : componentName;

        var fieldName = "_" + char.ToLowerInvariant(shortName[0]) + shortName.Substring(1);

        var isMapScoped = componentSymbol.AllInterfaces.Any(i =>
            i.OriginalDefinition.ContainingNamespace.ToDisplayString() + "." + i.OriginalDefinition.Name == MapScopedInterfaceName);

        return new IncludedComponent(
            componentSymbol.ContainingNamespace.ToDisplayString(),
            componentName,
            shortName,
            fieldName,
            properties,
            typeNamespaces,
            isMapScoped);
    }

    private static void CollectNamespaces(ITypeSymbol type, HashSet<string> namespaces)
    {
        if (type is INamedTypeSymbol namedType)
        {
            var containing = namedType.ContainingNamespace;
            if (containing != null && !containing.IsGlobalNamespace)
            {
                var ns = containing.ToDisplayString();
                if (!string.IsNullOrEmpty(ns) && ns != "System" && !ns.StartsWith("System."))
                {
                    namespaces.Add(ns);
                }
            }

            foreach (var typeArg in namedType.TypeArguments)
            {
                CollectNamespaces(typeArg, namespaces);
            }
        }
        else if (type is IArrayTypeSymbol arrayType)
        {
            CollectNamespaces(arrayType.ElementType, namespaces);
        }
    }

    private static void Execute(Compilation compilation, ImmutableArray<BundleInfo?> bundles, SourceProductionContext context)
    {
        if (bundles.IsDefaultOrEmpty)
            return;

        var bundleDict = new Dictionary<string, BundleInfo>();
        foreach (var b in bundles)
        {
            if (b is null) continue;
            var key = $"{b.Namespace}.{b.Name}";
            if (!bundleDict.ContainsKey(key))
            {
                bundleDict[key] = b;
            }
        }

        foreach (var bundle in bundleDict.Values)
        {
            var source = GenerateBundlePartial(bundle, context);
            context.AddSource($"{bundle.Name}.g.cs", SourceText.From(source, Encoding.UTF8));
        }
    }

    private static string GenerateBundlePartial(BundleInfo bundle, SourceProductionContext context)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("#pragma warning disable CS0282 // Field ordering in partial struct");
        sb.AppendLine();
        sb.AppendLine("using Arch.Core;");
        sb.AppendLine("using NosCore.GameObject.Ecs;");

        var namespaces = bundle.Components
            .Select(c => c.Namespace)
            .Concat(bundle.Components.SelectMany(c => c.TypeNamespaces))
            .Distinct()
            .Where(ns => ns != bundle.Namespace && ns != "Arch.Core" && ns != "NosCore.GameObject.Ecs")
            .OrderBy(ns => ns);

        foreach (var ns in namespaces)
        {
            sb.AppendLine($"using {ns};");
        }

        sb.AppendLine();
        sb.AppendLine($"namespace {bundle.Namespace};");
        sb.AppendLine();
        sb.AppendLine($"public partial struct {bundle.Name}");
        sb.AppendLine("{");

        // A bundle with an EntityLocationComponent follows its entity into another world: every
        // copy of it reads where the entity is now. At reads the place once, so a world and an
        // entity from two different moments are never paired.
        var tracked = bundle.Components.Any(c => c.Name == "EntityLocationComponent");
        if (tracked)
        {
            sb.AppendLine("    private readonly Entity __entity;");
            sb.AppendLine("    private readonly MapWorld __world;");
            sb.AppendLine("    private readonly EntityLocation? __location;");
            sb.AppendLine("    public Entity Entity => __location is { } l ? l.Current.Entity : __entity;");
            sb.AppendLine("    public MapWorld World => __location is { } l ? l.Current.World : __world;");
            sb.AppendLine("    // Entity and World read together: read one at a time, a map change between them pairs one world with another's entity.");
            sb.AppendLine("    public (Entity Entity, MapWorld World) At => __location?.Current is { } p ? (p.Entity, p.World) : (__entity, __world);");
            sb.AppendLine();
            sb.AppendLine($"    public {bundle.Name}(Entity entity, MapWorld world)");
            sb.AppendLine("    {");
            sb.AppendLine("        __entity = entity;");
            sb.AppendLine("        __world = world;");
            sb.AppendLine("        __location = world?.Locate(entity);");
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine($"    public {bundle.Name}(EntityLocation location)");
            sb.AppendLine("    {");
            sb.AppendLine("        var place = location.Current;");
            sb.AppendLine("        __entity = place.Entity;");
            sb.AppendLine("        __world = place.World;");
            sb.AppendLine("        __location = location;");
            sb.AppendLine("    }");
        }
        else
        {
            sb.AppendLine("    public readonly Entity Entity;");
            sb.AppendLine("    public readonly MapWorld World;");
            sb.AppendLine("    public (Entity Entity, MapWorld World) At => (Entity, World);");
            sb.AppendLine();
            sb.AppendLine($"    public {bundle.Name}(Entity entity, MapWorld world)");
            sb.AppendLine("    {");
            sb.AppendLine("        Entity = entity;");
            sb.AppendLine("        World = world;");
            sb.AppendLine("    }");
        }
        sb.AppendLine();

        // Find duplicate property names across all components
        var propertyOccurrences = new Dictionary<string, int>();
        foreach (var component in bundle.Components)
        {
            foreach (var prop in component.Properties)
            {
                if (!propertyOccurrences.ContainsKey(prop.Name))
                    propertyOccurrences[prop.Name] = 0;
                propertyOccurrences[prop.Name]++;
            }
        }
        var duplicateProperties = new HashSet<string>(
            propertyOccurrences.Where(kv => kv.Value > 1).Select(kv => kv.Key));

        foreach (var component in bundle.Components)
        {
            sb.AppendLine($"    public static implicit operator {component.Name}({bundle.Name} bundle)");
            sb.AppendLine("    {");
            sb.AppendLine("        var (entity, world) = bundle.At;");
            sb.AppendLine($"        return world.Read<{component.Name}, {component.Name}>(entity, static (in {component.Name} component) => component);");
            sb.AppendLine("    }");
        }
        sb.AppendLine();

        // Several fields of one component changed as a single step.
        sb.AppendLine("    public bool Update<T>(ComponentChange<T> change) where T : struct\n    {\n        var (entity, world) = At;\n        return world.Update(entity, change);\n    }");
        sb.AppendLine();

        // The copy takes both worlds' locks in their fixed order before reading anything.
        sb.AppendLine("    public global::Arch.Core.Entity CopyTo(MapWorld target)");
        sb.AppendLine("    {");
        sb.AppendLine("        var __entity = default(global::Arch.Core.Entity);");
        sb.AppendLine("        var (__from, __world) = At;");
        sb.AppendLine("        MapWorld.Exclusive(__world, target, () => __world.Exclusive(source => target.Exclusive(destination =>");
        sb.AppendLine("        {");
        sb.AppendLine($"            var types = new global::System.Collections.Generic.List<ComponentType>({bundle.Components.Count});");
        foreach (var component in bundle.Components)
        {
            sb.AppendLine($"            if (source.Has<{component.Name}>(__from)) types.Add(Component<{component.Name}>.ComponentType);");
        }
        sb.AppendLine("            __entity = destination.Create(types.ToArray());");
        foreach (var component in bundle.Components)
        {
            var value = component.IsMapScoped ? $"global::{component.Namespace}.{component.Name}.Fresh" : $"source.Get<{component.Name}>(__from)";
            sb.AppendLine($"            if (source.Has<{component.Name}>(__from)) destination.Set(__entity, {value});");
        }
        sb.AppendLine("        })));");
        sb.AppendLine("        return __entity;");
        sb.AppendLine("    }");
        sb.AppendLine();

        // Generate properties using casts
        foreach (var component in bundle.Components)
        {
            sb.AppendLine($"    // From {component.Name}");

            foreach (var prop in component.Properties)
            {
                var memberName = duplicateProperties.Contains(prop.Name)
                    ? $"{component.ShortName}{prop.Name}"
                    : prop.Name;

                if (prop.HasSetter)
                {
                    sb.AppendLine($"    public {prop.Type} {memberName}");
                    sb.AppendLine("    {");
                    sb.AppendLine("        get");
                    sb.AppendLine("        {");
                    sb.AppendLine("            var (entity, world) = At;");
                    sb.AppendLine($"            return world.Read<{component.Name}, {prop.Type}>(entity, static (in {component.Name} component) => component.{prop.Name});");
                    sb.AppendLine("        }");
                    sb.AppendLine("        set");
                    sb.AppendLine("        {");
                    sb.AppendLine("            var (entity, world) = At;");
                    sb.AppendLine($"            world.Write<{component.Name}, {prop.Type}>(entity, value, static (ref {component.Name} component, {prop.Type} value) => component.{prop.Name} = value);");
                    sb.AppendLine("        }");
                    sb.AppendLine("    }");
                }
                else
                {
                    sb.AppendLine($"    public {prop.Type} {memberName}");
                    sb.AppendLine("    {");
                    sb.AppendLine("        get");
                    sb.AppendLine("        {");
                    sb.AppendLine("            var (entity, world) = At;");
                    sb.AppendLine($"            return world.Read<{component.Name}, {prop.Type}>(entity, static (in {component.Name} component) => component.{prop.Name});");
                    sb.AppendLine("        }");
                    sb.AppendLine("    }");
                }
            }
            sb.AppendLine();
        }

        var members = new Dictionary<string, bool>(bundle.HandWrittenMembers);
        foreach (var component in bundle.Components)
        {
            foreach (var prop in component.Properties)
            {
                members[duplicateProperties.Contains(prop.Name) ? $"{component.ShortName}{prop.Name}" : prop.Name] = prop.HasSetter;
            }
        }

        foreach (var row in bundle.RowMappings)
        {
            var unmapped = row.Columns.Where(c => !members.ContainsKey(c.Member)).ToList();
            foreach (var column in unmapped)
            {
                context.ReportDiagnostic(Diagnostic.Create(UnmappedColumn, bundle.Location, column.Column, row.Name, bundle.Name));
            }
            if (unmapped.Count > 0)
                continue;

            sb.AppendLine($"    public void Load(global::{row.FullName} row)");
            sb.AppendLine("    {");
            // A column read through a computed member is saved but never loaded back.
            foreach (var column in row.Columns.Where(c => members[c.Member]))
            {
                sb.AppendLine($"        {column.Member} = row.{column.Column};");
            }
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine($"    public global::{row.FullName} To{row.Name}() => new global::{row.FullName}");
            sb.AppendLine("    {");
            foreach (var column in row.Columns)
            {
                sb.AppendLine($"        {column.Column} = {column.Member},");
            }
            sb.AppendLine("    };");
            sb.AppendLine();
        }

        sb.AppendLine("}");

        return sb.ToString();
    }

    private class BundleInfo
    {
        public string Namespace { get; }
        public string Name { get; }
        public List<IncludedComponent> Components { get; }
        public List<RowMapping> RowMappings { get; }
        public Dictionary<string, bool> HandWrittenMembers { get; }
        public Location Location { get; }

        public BundleInfo(string @namespace, string name, List<IncludedComponent> components, List<RowMapping> rowMappings,
            Dictionary<string, bool> handWrittenMembers, Location location)
        {
            Namespace = @namespace;
            Name = name;
            Components = components;
            RowMappings = rowMappings;
            HandWrittenMembers = handWrittenMembers;
            Location = location;
        }
    }

    private class RowMapping
    {
        public string FullName { get; }
        public string Name { get; }
        public List<(string Column, string Member)> Columns { get; }

        public RowMapping(string fullName, string name, List<(string Column, string Member)> columns)
        {
            FullName = fullName;
            Name = name;
            Columns = columns;
        }
    }

    private class IncludedComponent
    {
        public string Namespace { get; }
        public string Name { get; }
        public string ShortName { get; }
        public string FieldName { get; }
        public List<ComponentProperty> Properties { get; }
        public HashSet<string> TypeNamespaces { get; }
        public bool IsMapScoped { get; }

        public IncludedComponent(string @namespace, string name, string shortName, string fieldName, List<ComponentProperty> properties, HashSet<string> typeNamespaces, bool isMapScoped)
        {
            IsMapScoped = isMapScoped;
            Namespace = @namespace;
            Name = name;
            ShortName = shortName;
            FieldName = fieldName;
            Properties = properties;
            TypeNamespaces = typeNamespaces;
        }
    }

    private static string GetDefaultValue(ITypeSymbol type)
    {
        return type.SpecialType switch
        {
            SpecialType.System_Boolean => "false",
            SpecialType.System_Byte => "0",
            SpecialType.System_SByte => "0",
            SpecialType.System_Int16 => "0",
            SpecialType.System_UInt16 => "0",
            SpecialType.System_Int32 => "0",
            SpecialType.System_UInt32 => "0",
            SpecialType.System_Int64 => "0",
            SpecialType.System_UInt64 => "0",
            SpecialType.System_Single => "0f",
            SpecialType.System_Double => "0d",
            SpecialType.System_String => "string.Empty",
            _ => type.IsValueType
                ? type.NullableAnnotation == NullableAnnotation.Annotated ? "null" : "default"
                : "null!"
        };
    }

    private class ComponentProperty
    {
        public string Name { get; }
        public string Type { get; }
        public bool HasSetter { get; }
        public string DefaultValue { get; }

        public ComponentProperty(string name, string type, bool hasSetter, string defaultValue)
        {
            Name = name;
            Type = type;
            HasSetter = hasSetter;
            DefaultValue = defaultValue;
        }
    }
}
