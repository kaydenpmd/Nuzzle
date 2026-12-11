// Compares every stand-in in checks/sandbox/App/WindowsStubs.cs with the real
// type it stands in for: that the type exists and is the same kind of thing,
// and that each member the stand-in declares is there with the same types,
// the same enum values and nothing the real one refuses (a setter, a public
// constructor, deriving from it).
//
// The stand-ins were written from memory, and the real compiler only checks
// the app's code, not them. On 29 Nov 2026 this found TitleBarTheme's values
// one out, which the build could never have shown.
//
// On Windows, from the repository's root, after both builds it reads:
//
//     bash checks/sandbox/run.sh
//     dotnet build windows/Tuner.sln
//     dotnet run --project checks/stubcheck
//
// It prints each difference and exits 1 if there are any. A "note" is the
// real type having more than the stand-in, which is how they are meant to be.

using System.Reflection;

const BindingFlags Declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
const BindingFlags Any = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;

var root = AppContext.BaseDirectory;
while (root is not null && !File.Exists(Path.Combine(root, "windows", "Tuner.sln")))
    root = Path.GetDirectoryName(root);
if (root is null)
{
    Console.Error.WriteLine("Can't find the repository: no windows/Tuner.sln above " + AppContext.BaseDirectory);
    return 2;
}
var stubDir = args.Length > 0 ? args[0] : Path.Combine(root, "checks", "sandbox", "App", "bin", "Debug", "net10.0");
var realDir = args.Length > 1 ? args[1] : Path.Combine(root, "windows", "src", "Tuner", "bin", "Debug", "net9.0-windows10.0.22621.0", "win-x64");
var stubPath = Path.Combine(stubDir, "Tuner.dll");
if (!File.Exists(stubPath))
{
    Console.Error.WriteLine("The stand-ins aren't built: no " + stubPath + ". Run: bash checks/sandbox/run.sh");
    return 2;
}
if (!File.Exists(Path.Combine(realDir, "Microsoft.WinUI.dll")))
{
    Console.Error.WriteLine("The app isn't built: no Microsoft.WinUI.dll in " + realDir + ". Run: dotnet build windows/Tuner.sln");
    return 2;
}

// The app is self-contained, so its folder has the whole .NET runtime in it
// and every reference resolves there. Its Tuner.Core.dll is left out, and so
// is a Tuner.dll from a build made before the app was named Nuzzle, because
// the stand-ins are in assemblies of those names. The app's own Nuzzle.dll
// stays, because no stand-in has its name.
var realFiles = Directory.GetFiles(realDir, "*.dll")
    .Where(file => !Path.GetFileName(file).StartsWith("Tuner", StringComparison.OrdinalIgnoreCase)).ToList();
using var context = new MetadataLoadContext(
    new PathAssemblyResolver(realFiles.Concat([stubPath, Path.Combine(stubDir, "Tuner.Core.dll")])), "System.Private.CoreLib");

var stub = context.LoadFromAssemblyPath(stubPath);
var real = new List<Assembly>();
foreach (var file in realFiles)
{
    // Everything that isn't .NET itself: the Windows and WinUI projections.
    var name = Path.GetFileName(file);
    if (name.StartsWith("System.", StringComparison.Ordinal) || name.StartsWith("Microsoft.CSharp", StringComparison.Ordinal)
        || name.StartsWith("Microsoft.VisualBasic", StringComparison.Ordinal) || name.StartsWith("Microsoft.Win32", StringComparison.Ordinal)
        || name is "mscorlib.dll" or "netstandard.dll" or "WindowsBase.dll")
        continue;
    try
    {
        real.Add(context.LoadFromAssemblyPath(file));
    }
    catch (BadImageFormatException)
    {
        // A native .dll.
    }
}

var differences = new List<string>();
var notes = new List<string>();
int types = 0, members = 0;

// A type's name without its assembly, so a stand-in and the real type of the
// same name compare equal. Generic parameters go by position.
string Name(Type type)
{
    if (type.IsGenericParameter)
        return (type.DeclaringMethod is not null ? "!!" : "!") + type.GenericParameterPosition;
    if (type.IsArray)
        return Name(type.GetElementType()!) + "[]";
    if (type.IsByRef)
        return Name(type.GetElementType()!) + "&";
    if (type.IsGenericType)
    {
        var definition = type.GetGenericTypeDefinition();
        return definition.Namespace + "." + definition.Name + "<" + string.Join(",", type.GetGenericArguments().Select(Name)) + ">";
    }
    return type.FullName ?? type.Name;
}

string Parameters(MethodBase method) =>
    "(" + string.Join(", ", method.GetParameters().Select(parameter => (parameter.IsOut ? "out " : "") + Name(parameter.ParameterType))) + ")";

string Signature(MethodInfo method) =>
    (method.IsStatic ? "static " : "") + Name(method.ReturnType) + " " + method.Name + Parameters(method);

string Kind(Type type) =>
    type.IsEnum ? "enum"
    : type.IsInterface ? "interface"
    : type.BaseType?.FullName == "System.MulticastDelegate" ? "delegate"
    : type.IsValueType ? "struct"
    : type.IsAbstract && type.IsSealed ? "static class"
    : "class";

Type? FindReal(string fullName) =>
    real.Select(assembly => assembly.GetType(fullName, throwOnError: false)).FirstOrDefault(found => found is { IsPublic: true });

IEnumerable<string> BaseNames(Type type)
{
    for (var parent = type.BaseType; parent is not null; parent = parent.BaseType)
        yield return Name(parent);
}

bool IsFlags(Type type) => type.GetCustomAttributesData().Any(attribute => attribute.AttributeType.FullName == "System.FlagsAttribute");

Dictionary<string, long> EnumValues(Type type) =>
    type.GetFields(BindingFlags.Public | BindingFlags.Static).ToDictionary(field => field.Name, field => Convert.ToInt64(field.GetRawConstantValue()));

foreach (var s in stub.GetExportedTypes().OrderBy(type => type.FullName))
{
    var space = s.Namespace ?? "";
    // Everything the sandbox's Tuner.dll exports outside Tuner's own
    // namespaces is a stand-in, so a new one is compared without a word here.
    var isStandIn = !(space == "Tuner" || space.StartsWith("Tuner.", StringComparison.Ordinal));
    if (!isStandIn || s.IsNested)
        continue;
    types++;
    if (FindReal(s.FullName!) is not { } r)
    {
        differences.Add($"{s.FullName}: no such public type in the real assemblies");
        continue;
    }
    var where = $"{s.FullName} [{r.Assembly.GetName().Name}]";
    if (Kind(s) != Kind(r))
    {
        differences.Add($"{where}: the stand-in is a {Kind(s)}, the real one a {Kind(r)}");
        continue;
    }

    if (s.IsEnum)
    {
        if (Name(s.GetEnumUnderlyingType()) != Name(r.GetEnumUnderlyingType()))
            differences.Add($"{where}: the stand-in's values are {Name(s.GetEnumUnderlyingType())}, the real ones {Name(r.GetEnumUnderlyingType())}");
        if (IsFlags(s) != IsFlags(r))
            differences.Add($"{where}: [Flags] is on one and not the other");
        var realValues = EnumValues(r);
        foreach (var (name, value) in EnumValues(s))
        {
            members++;
            if (!realValues.Remove(name, out var realValue))
                differences.Add($"{where}.{name}: the real enum has no such member");
            else if (realValue != value)
                differences.Add($"{where}.{name}: the stand-in is {value}, the real one {realValue}");
        }
        if (realValues.Count > 0)
            notes.Add($"{where}: the real enum also has {string.Join(", ", realValues.Keys)}");
        continue;
    }

    if (Kind(s) == "delegate")
    {
        members++;
        MethodInfo standIn = s.GetMethod("Invoke")!, realInvoke = r.GetMethod("Invoke")!;
        if (Signature(standIn) != Signature(realInvoke))
            differences.Add($"{where}: the stand-in is {Signature(standIn)}, the real one {Signature(realInvoke)}");
        continue;
    }

    // What it derives from, implements, and lets its users make or derive.
    if (s.BaseType is { } parent && Name(parent) is not ("System.Object" or "System.ValueType") && !BaseNames(r).Contains(Name(parent)))
        differences.Add($"{where}: the stand-in derives from {Name(parent)}, the real one from {string.Join(" : ", BaseNames(r))}");
    foreach (var contract in s.GetInterfaces())
    {
        if (!r.GetInterfaces().Any(realContract => Name(realContract) == Name(contract)))
            differences.Add($"{where}: the stand-in implements {Name(contract)}, the real one doesn't");
    }
    if (s.IsClass && !s.IsSealed && r.IsSealed)
        differences.Add($"{where}: the stand-in can be derived from, the real one is sealed");
    foreach (var constructor in s.GetConstructors(PublicInstance))
    {
        members++;
        if (!r.GetConstructors(PublicInstance).Any(realConstructor => Parameters(realConstructor) == Parameters(constructor)))
        {
            var realOnes = r.GetConstructors(PublicInstance);
            differences.Add($"{where}: the stand-in allows new{Parameters(constructor)}, the real one has "
                + (realOnes.Length > 0 ? string.Join(" ", realOnes.Select(realOne => "new" + Parameters(realOne))) : "no public constructor"));
        }
    }

    foreach (var field in s.GetFields(Declared))
    {
        members++;
        if (r.GetField(field.Name, Any) is not { } realField)
            differences.Add($"{where}.{field.Name}: no such public field");
        else if (Name(realField.FieldType) != Name(field.FieldType))
            differences.Add($"{where}.{field.Name}: the stand-in is {Name(field.FieldType)}, the real one {Name(realField.FieldType)}");
    }

    foreach (var property in s.GetProperties(Declared))
    {
        members++;
        // An interface's inherited properties aren't in its own list.
        var realProperty = r.GetProperties(Any).FirstOrDefault(candidate => candidate.Name == property.Name)
            ?? r.GetInterfaces().SelectMany(contract => contract.GetProperties()).FirstOrDefault(candidate => candidate.Name == property.Name);
        if (realProperty is null)
        {
            differences.Add($"{where}.{property.Name}: no such public property");
            continue;
        }
        if (Name(realProperty.PropertyType) != Name(property.PropertyType))
            differences.Add($"{where}.{property.Name}: the stand-in is {Name(property.PropertyType)}, the real one {Name(realProperty.PropertyType)}");
        bool standInSets = property.SetMethod is { IsPublic: true }, realSets = realProperty.SetMethod is { IsPublic: true };
        if (standInSets && !realSets)
            differences.Add($"{where}.{property.Name}: the stand-in can be set, the real one can't");
        if (!standInSets && realSets)
            notes.Add($"{where}.{property.Name}: the real one can also be set");
        if ((property.GetMethod ?? property.SetMethod)!.IsStatic != (realProperty.GetMethod ?? realProperty.SetMethod)!.IsStatic)
            differences.Add($"{where}.{property.Name}: static on one and not the other");
    }

    foreach (var @event in s.GetEvents(Declared))
    {
        members++;
        if (r.GetEvent(@event.Name, Any) is not { } realEvent)
            differences.Add($"{where}.{@event.Name}: no such public event");
        else if (Name(realEvent.EventHandlerType!) != Name(@event.EventHandlerType!))
            differences.Add($"{where}.{@event.Name}: the stand-in's handler is {Name(@event.EventHandlerType!)}, the real one's {Name(realEvent.EventHandlerType!)}");
    }

    // Public methods, and the protected ones a class is meant to override (OnLaunched).
    foreach (var method in s.GetMethods(Declared | BindingFlags.NonPublic).Where(method => !method.IsSpecialName && (method.IsPublic || method.IsFamily)))
    {
        members++;
        var named = r.GetMethods(Any | BindingFlags.NonPublic)
            .Where(candidate => candidate.Name == method.Name && (candidate.IsPublic || candidate.IsFamily || candidate.IsFamilyOrAssembly)).ToList();
        var same = named.FirstOrDefault(candidate =>
            Parameters(candidate) == Parameters(method) && candidate.GetGenericArguments().Length == method.GetGenericArguments().Length);
        if (same is null)
        {
            differences.Add($"{where}: the stand-in has {Signature(method)}, the real one has "
                + (named.Count == 0 ? "no method of that name" : string.Join(" | ", named.Select(Signature))));
            continue;
        }
        if (Signature(same) != Signature(method))
            differences.Add($"{where}: the stand-in has {Signature(method)}, the real one {Signature(same)}");
        if (method.IsPublic != same.IsPublic)
            differences.Add($"{where}.{method.Name}: public on one and protected on the other");
        if (method.IsVirtual && !same.IsVirtual)
            differences.Add($"{where}.{method.Name}: the stand-in can be overridden, the real one can't");
    }
}

Console.WriteLine($"{types} stand-in types and {members} of their members, compared with the {real.Count} real assemblies in {realDir}");
Console.WriteLine(differences.Count == 0 ? "No differences." : $"Differences: {differences.Count}");
foreach (var difference in differences)
    Console.WriteLine("  DIFF  " + difference);
if (notes.Count > 0)
    Console.WriteLine($"Notes: {notes.Count}");
foreach (var note in notes)
    Console.WriteLine("  note  " + note);
return differences.Count == 0 ? 0 : 1;
