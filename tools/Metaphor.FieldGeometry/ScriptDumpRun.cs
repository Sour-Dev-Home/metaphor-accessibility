using System.Globalization;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>Prints a field script's functions instruction by instruction, or every call by name across the archive's
/// scripts, so a finding's reading of a script reproduces (#2186). Opcode names are the ones
/// docs/raw-sources/squirrel-3-opcodes-2026-12-05.md records, plus <c>LOADFLOAT</c> and <c>LOADBOOL</c> as
/// <see cref="ScriptCallArgs"/> reads them; any other opcode prints as its number. Prints to the console only, never
/// to a file: the output is the game's code. On game build 548ddc95… (Steam build 18330018).</summary>
public static class ScriptDumpRun
{
    /// <summary>The usage line.</summary>
    public const string Usage =
        "usage: field-geometry --script-dump <cpk> <script> <function>...\n" +
        "       field-geometry --script-calls <cpk> <name>[,<name>...] [<value>[,<value>...]]";

    private const string ScriptFolder = "COMMON/field/source/script/";

    private static readonly string?[] Names = Table();

    private static string?[] Table()
    {
        var names = new string?[256];
        (int Op, string Name)[] known =
        [
            (1, "LOAD"), (2, "LOADINT"), (3, "LOADFLOAT"), (4, "DLOAD"), (5, "TAILCALL"), (6, "CALL"), (8, "PREPCALLK"), (9, "GETK"),
            (10, "MOVE"), (15, "EQ"), (16, "NE"), (23, "RETURN"), (26, "LOADBOOL"), (28, "JMP"), (29, "JCMP"),
            (30, "JZ"), (34, "APPENDARRAY"), (43, "AND"), (44, "OR"), (46, "NOT"),
        ];
        foreach (var (op, name) in known)
        {
            names[op] = name;
        }
        return names;
    }

    /// <summary>A script's path in the archive from its short name (<c>door/door_0153_010</c>); a full path is kept.
    /// </summary>
    public static string ScriptPath(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.StartsWith("COMMON/", StringComparison.Ordinal) ? name : ScriptFolder + name + ".cnut";
    }

    /// <summary>Each instruction of <paramref name="function"/>: its index, opcode, the four arguments, then the
    /// constant a load or lookup names, or where a jump lands.</summary>
    public static IEnumerable<string> Dump(SquirrelFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        string Const(int i) => i >= 0 && i < function.Constants.Count
            ? function.Constants[i] switch { long n => Inv($"0x{n:x}"), string s => $"\"{s}\"", var o => o?.ToString() ?? "null" }
            : "?";
        for (var i = 0; i < function.Code.Count; i++)
        {
            var c = function.Code[i];
            var extra = c.Op switch
            {
                1 or 8 or 9 => Const(c.Arg1),
                4 => Const(c.Arg1) + ", " + Const(c.Arg3),
                28 or 29 or 30 or 43 or 44 => Inv($"-> {i + 1 + c.Arg1}"),
                _ => "",
            };
            var name = Names[c.Op] ?? Inv($"op {c.Op}");
            yield return Inv($"{i,4} {name,-11} a0={c.Arg0} a1={c.Arg1} a2={c.Arg2} a3={c.Arg3}  {extra}").TrimEnd();
        }
    }

    /// <summary>Every call named in <paramref name="names"/> (<c>*</c> for any) among <paramref name="scripts"/>, with
    /// one of <paramref name="values"/> among its constant arguments when any are given, as
    /// <c>script function: Name(args)</c>.</summary>
    public static IEnumerable<string> Calls(IEnumerable<string> scripts, Func<string, byte[]?> read,
        IReadOnlyCollection<string> names, IReadOnlyCollection<object> values)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(values);
        foreach (var path in scripts)
        {
            if (read(path) is not { } bytes || SquirrelScript.Read(bytes) is not { } functions)
            {
                continue;
            }
            var shortName = path.StartsWith(ScriptFolder, StringComparison.Ordinal) ? path[ScriptFolder.Length..^".cnut".Length] : path;
            foreach (var (f, found) in ScriptCallArgs.ReadScript(functions))
            {
                foreach (var call in found)
                {
                    if ((names.Contains("*") || names.Contains(call.Name)) &&
                        (values.Count == 0 || call.Args.Any(a => a is not null && values.Contains(a))))
                    {
                        yield return $"{shortName} {f.Name}: {call.Name}({string.Join(", ", call.Args.Select(Arg))})";
                    }
                }
            }
        }
    }

    /// <summary>Runs <c>--script-dump</c> or <c>--script-calls</c> (<paramref name="args"/> after the archive) over
    /// <paramref name="read"/>; 0 done, 1 a script or function not found, 2 a usage error.</summary>
    public static int Run(string mode, IReadOnlyList<string> args, Func<string, byte[]?> read, IEnumerable<string> scripts,
        TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (mode == "--script-calls" && args.Count is 1 or 2)
        {
            var values = args.Count == 2 ? args[1].Split(',').Select(Value).ToList() : [];
            foreach (var line in Calls(scripts, read, args[0].Split(','), values))
            {
                output.WriteLine(line);
            }
            return 0;
        }
        if (mode != "--script-dump" || args.Count < 2)
        {
            error.WriteLine(Usage);
            return 2;
        }
        if (read(ScriptPath(args[0])) is not { } bytes || SquirrelScript.Read(bytes) is not { } functions)
        {
            error.WriteLine($"{args[0]}: no such script in the archive");
            return 1;
        }
        foreach (var name in args.Skip(1))
        {
            // The first function of a name is the field's own; a shared library copied in later comes after it.
            if (functions.FirstOrDefault(f => f.Name == name) is not { } function)
            {
                error.WriteLine($"{args[0]}: no function {name}");
                return 1;
            }
            output.WriteLine(Inv($"== {name} ({function.Parameters} parameters with this)"));
            foreach (var line in Dump(function))
            {
                output.WriteLine(line);
            }
        }
        return 0;
    }

    // A value to find: 0x-hex or decimal as an integer, else the text.
    private static object Value(string text) =>
        text.StartsWith("0x", StringComparison.Ordinal) && long.TryParse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex) ? hex
        : long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n
        : text;

    private static string Arg(object? a) => a switch
    {
        long n => Inv($"0x{n:x}"),
        null => "_",
        var o => Convert.ToString(o, CultureInfo.InvariantCulture) ?? "_",
    };

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
