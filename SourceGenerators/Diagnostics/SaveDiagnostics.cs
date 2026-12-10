using Microsoft.CodeAnalysis;

namespace Hozon.Generators.Diagnostics;

internal static class SaveDiagnostics
{
    private const string Category = "Hozon";

    private static DiagnosticDescriptor Error(string id, string title, string message)
        => new(id, title, message, Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor MustBePartial = Error(
        "PER001", "[Savable] type must be partial",
        "Type '{0}' is marked [Savable] but not every declaration is 'partial'. Add 'partial' so the generator can add members.");

    public static readonly DiagnosticDescriptor UnsupportedMemberType = Error(
        "PER002", "Unsupported [Save] member type",
        "Member '{0}' on '{1}' has type '{2}', which is not Variant-compatible and not a saveable type. Use a Variant-compatible type, or a type marked [Savable] / implementing ISaveObject.");

    public static readonly DiagnosticDescriptor MissingParameterlessCtor = Error(
        "PER003", "Saveable type needs a public parameterless constructor",
        "Type '{0}' (used by member '{1}') needs a public parameterless constructor so it can be created when loading.");

    public static readonly DiagnosticDescriptor DuplicateKey = Error(
        "PER004", "Duplicate storage key",
        "Member '{0}' on '{1}' uses storage key '{2}', which another [Save] member already uses. Give one an explicit [Save(\"...\")] key.");

    public static readonly DiagnosticDescriptor InvalidMember = Error(
        "PER005", "[Save] member must be assignable",
        "Member '{0}' on '{1}' is marked [Save] but is static, const, readonly, an indexer, or a property without a readable getter and an assignable (non-init) setter.");

    public static readonly DiagnosticDescriptor UnsupportedTypeShape = Error(
        "PER006", "Unsupported [Savable] type shape",
        "Type '{0}' is generic, nested, a record, a readonly struct, or not a class/struct. [Savable] currently supports non-generic, top-level classes and structs.");

    public static readonly DiagnosticDescriptor InheritanceNotSupported = Error(
        "PER007", "Inheriting from a saveable type is not supported yet",
        "Type '{0}' derives from saveable type '{1}'. Its generated Serialize/Deserialize would hide the base ones.");

    public static readonly DiagnosticDescriptor SaveWithoutSavable = Error(
        "PER008", "[Save] used on a type that is not [Savable]",
        "Member '{0}' is marked [Save] but type '{1}' is not marked [Savable], so nothing will be generated.");

    public static readonly DiagnosticDescriptor InvalidVersion = Error(
        "PER009", "Invalid save version",
        "Type '{0}' has [Savable(Version = {1})]. Versions must be 1 or greater.");

    public static readonly DiagnosticDescriptor NoSaveMembers = new(
        "PER010", "[Savable] type has no [Save] members",
        "Type '{0}' is marked [Savable] but has no [Save] members. Only your OnSerialize/OnDeserialize hooks will run.",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedDictionaryKey = Error(
        "PER012", "Unsupported dictionary key type",
        "Member '{0}' on '{1}' has a Dictionary key type '{2}' that is not Variant-compatible. Keys must be string, int, enum, or a Godot value type.");

    public static readonly DiagnosticDescriptor RuntimeTypesMissing = Error(
        "PER011", "Hozon runtime types not found",
        "[Savable] was found, but ISaveObject, ISavable, [Save], [Migrate] or SaveData could not be resolved. The generator and the Hozon runtime library are out of sync.");
    
    public static readonly DiagnosticDescriptor MissingMigration = Error(
        "PER013", "Missing migration",
        "Type '{0}' is at version {1} but has no [Migrate(From = {2})]. Add a migration for {2} -> {3} (it may be empty if the data did not change).");
    
    public static readonly DiagnosticDescriptor DuplicateMigration = Error(
        "PER014", "Duplicate migration",
        "Type '{0}' has more than one [Migrate(From = {1})]. Each version needs exactly one migration.");
    
    public static readonly DiagnosticDescriptor InvalidMigrationSignature = Error(
        "PER015", "Invalid migration method",
        "Migration method '{0}' must be declared as 'static void {0}(SaveData data)'.");
    
    public static readonly DiagnosticDescriptor InvalidMigrationRange = Error(
        "PER016", "Invalid migration version",
        "Migration method '{0}' has From = {1}, but From must be at least 1 and below the type's version ({2}).");
    
    public static readonly DiagnosticDescriptor ReservedKey = Error(
        "PER017", "Reserved storage key",
        "Member '{0}' on '{1}' uses the storage key '__v', which is reserved for the save version.");
    
    public static readonly DiagnosticDescriptor MigrateWithoutSavable = Error(
        "PER018", "[Migrate] used on a type that is not [Savable]",
        "Method '{0}' is marked [Migrate] but type '{1}' is not marked [Savable], so it will never run.");
}
