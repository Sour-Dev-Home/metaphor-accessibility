using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Metaphor.Architecture.Tests;

/// <summary>What a string in the mod's source is, for the localisation inventory (#962,
/// docs/contributors/reference/mod-strings-inventory.md).</summary>
internal enum StringKind
{
    /// <summary>Text with a space or a placeholder that starts with a capital or a placeholder ("Guiding to {name}",
    /// "{name}, {n} steps"): a line or template in the mod's own words.</summary>
    Sentence,

    /// <summary>The same, starting in lower case (", and ", "the protagonist", "probe: {answer}"): a spoken piece
    /// joined in code, or a diagnostic in the "area: message" style. The syntax can't tell which.</summary>
    Fragment,

    /// <summary>One capitalised word ("Chest", "Off"): a candidate for a label the game already has. Lower-case,
    /// PascalCase and all-capital single words are left as <see cref="Other"/>, since most are keys and names in
    /// code; button names ("LB") go with them.</summary>
    Word,

    /// <summary>A setting's spoken name or description, in a <c>[SettingKey]</c> attribute. Other attributes' strings
    /// (<c>[SuppressMessage]</c> justifications, <c>[DllImport]</c> names) are <see cref="Other"/>.</summary>
    Setting,

    /// <summary>A capitalised word or a sentence matched against other text (<c>==</c>, a case label,
    /// <c>StartsWith</c>): English the code expects to read. Matched keys and tokens are <see cref="Other"/>.</summary>
    Compare,

    /// <summary>A log line or an exception's message, which stays English.</summary>
    Log,

    /// <summary>Not words: keys, paths, formats, separators.</summary>
    Other,
}

/// <summary><paramref name="Member"/> is the name of the method, constructor or local function the string is in, or
/// empty for a property, a field, an attribute or a type's own level (the speech linter reads it for what fires a
/// line, #1949).</summary>
internal sealed record ModString(string Project, string File, int Line, StringKind Kind, string Text, string Member = "");

/// <summary>Lists the string literals in the mod's C# source by kind, from the syntax alone. A heuristic, not a
/// gate: it reads code as written, with no preprocessor symbols set (so dev-only <c>#if DEBUG</c> code is left out),
/// and a concatenation or interpolation counts once, with each non-literal part shown as <c>{expression}</c>.</summary>
internal static class ModStrings
{
    private static readonly Regex LogName = new(@"^_?(log|Log|logger|Logger)([A-Z]\w*)?$|^(Fail|Assert|Write|WriteLine)$");
    private static readonly Regex CompareName = new("^(Equals|StartsWith|EndsWith|Contains|IndexOf)$");
    // Capitalised, no capitals after the first: "Chest" and "Half-full", not "TravelMap", "ITEM" or "LB".
    private static readonly Regex OneWord = new(@"^[A-Z][a-z]+(['’-][a-z]+)*[.:!?]?$");
    private static readonly Regex Hole = new(@"\{[^{}]*\}");

    // A whitespace-separated token that is a word, so "{path}.tmp" and "{name}+0x{offset}" hold none.
    private static readonly Regex WordToken = new(@"^\(?\p{L}+(['’-]\p{L}+)*[.,;:!?)]*$");

    /// <summary>Every <c>.cs</c> file under <paramref name="srcFolder"/>, outside build output, scanned.</summary>
    public static IEnumerable<ModString> ScanFolder(string srcFolder) =>
        Directory.GetFiles(srcFolder, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(srcFolder, path).Replace('\\', '/'))
            .Where(relative => !relative.Contains("/obj/", StringComparison.Ordinal)
                && !relative.Contains("/bin/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .SelectMany(relative => Scan(relative, File.ReadAllText(Path.Combine(srcFolder, relative))));

    /// <summary>The strings in one file; <paramref name="file"/>'s first folder is taken as its project.</summary>
    public static IEnumerable<ModString> Scan(string file, string source)
    {
        var project = file.Split('/')[0];
        var root = CSharpSyntaxTree.ParseText(source).GetRoot();
        var seen = new HashSet<SyntaxNode>();
        foreach (var node in root.DescendantNodes())
        {
            if (node is not (LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression }
                or InterpolatedStringExpressionSyntax))
            {
                continue;
            }
            // A literal in another string's hole is already in that string's text: $"{(full ? "Full" : "Brief")}, saved."
            if (node.Ancestors().Any(ancestor => ancestor is InterpolationSyntax))
            {
                continue;
            }
            var whole = Whole((ExpressionSyntax)node);
            if (!seen.Add(whole))
            {
                continue;
            }
            var text = Text(whole);
            var line = whole.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
            yield return new ModString(project, file, line, Classify(whole, text), text, MemberName(whole));
        }
    }

    // The nearest enclosing method-like member's name; a lambda belongs to the member that holds it.
    private static string MemberName(SyntaxNode whole)
    {
        foreach (var ancestor in whole.Ancestors())
        {
            switch (ancestor)
            {
                case MethodDeclarationSyntax method:
                    return method.Identifier.ValueText;
                case LocalFunctionStatementSyntax local:
                    return local.Identifier.ValueText;
                case ConstructorDeclarationSyntax constructor:
                    return constructor.Identifier.ValueText;
                case MemberDeclarationSyntax:
                    return "";
            }
        }
        return "";
    }

    // The top of a concatenation chain, so "Page " + n + " of " + m is one string.
    private static ExpressionSyntax Whole(ExpressionSyntax expression)
    {
        while (expression.Parent is ParenthesizedExpressionSyntax
            or BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression })
        {
            expression = (ExpressionSyntax)expression.Parent;
        }
        return expression;
    }

    private static string Text(ExpressionSyntax expression) => expression switch
    {
        LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression } literal => literal.Token.ValueText,
        InterpolatedStringExpressionSyntax interpolated => string.Concat(interpolated.Contents.Select(part => part switch
        {
            InterpolatedStringTextSyntax piece => piece.TextToken.ValueText,
            InterpolationSyntax hole => "{" + hole.Expression + "}",
            _ => "",
        })),
        ParenthesizedExpressionSyntax inner => Text(inner.Expression),
        BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression } add => Text(add.Left) + Text(add.Right),
        _ => "{" + expression + "}",
    };

    private static StringKind Classify(ExpressionSyntax whole, string text)
    {
        var words = Hole.Replace(text, " ").Trim();
        var hasLetters = words.Any(char.IsLetter);
        if (whole.FirstAncestorOrSelf<AttributeSyntax>() is { } attribute)
        {
            return attribute.Name.ToString() is "SettingKey" or "SettingKeyAttribute"
                && hasLetters && (words.Any(char.IsWhiteSpace) || char.IsUpper(words[0]))
                    ? StringKind.Setting
                    : StringKind.Other;
        }
        if (IsLog(whole))
        {
            return StringKind.Log;
        }
        var kind = TextKind(text, words, hasLetters);
        return IsCompare(whole) ? kind is StringKind.Sentence or StringKind.Word ? StringKind.Compare : StringKind.Other : kind;
    }

    private static StringKind TextKind(string text, string words, bool hasLetters)
    {
        if (!hasLetters || text.Contains('=', StringComparison.Ordinal))
        {
            return StringKind.Other;
        }
        if ((Hole.IsMatch(text) || text.Any(char.IsWhiteSpace))
            && Hole.Replace(text, "\u0001").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Any(WordToken.IsMatch))
        {
            var first = text.TrimStart()[0];
            return first == '{' || char.IsUpper(first) ? StringKind.Sentence : StringKind.Fragment;
        }
        return OneWord.IsMatch(words) ? StringKind.Word : StringKind.Other;
    }

    // A log call, an exception, or a ToString (debug text).
    private static bool IsLog(SyntaxNode whole)
    {
        if (whole.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { Identifier.ValueText: "ToString" })
        {
            return true;
        }
        foreach (var ancestor in whole.Ancestors())
        {
            switch (ancestor)
            {
                case ThrowStatementSyntax or ThrowExpressionSyntax:
                    return true;
                case ObjectCreationExpressionSyntax creation
                    when creation.Type.ToString().EndsWith("Exception", StringComparison.Ordinal):
                    return true;
                case InvocationExpressionSyntax invocation when LogName.IsMatch(CalledName(invocation))
                    || (invocation.Expression is MemberAccessExpressionSyntax access
                        && LogName.IsMatch(LastName(access.Expression))):
                    return true;
                case StatementSyntax or MemberDeclarationSyntax:
                    return false;
            }
        }
        return false;
    }

    private static bool IsCompare(ExpressionSyntax whole) => whole.Parent switch
    {
        BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression or (int)SyntaxKind.NotEqualsExpression } => true,
        ConstantPatternSyntax or CaseSwitchLabelSyntax => true,
        ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax invocation } =>
            CompareName.IsMatch(CalledName(invocation)),
        _ => false,
    };

    // The method's name, or for a delegate's Invoke (log?.Invoke("...")) the delegate's.
    private static string CalledName(InvocationExpressionSyntax invocation)
    {
        var (name, receiver) = invocation.Expression switch
        {
            IdentifierNameSyntax identifier => (identifier.Identifier.ValueText, null),
            MemberAccessExpressionSyntax access => (access.Name.Identifier.ValueText, access.Expression),
            MemberBindingExpressionSyntax binding =>
                (binding.Name.Identifier.ValueText, (invocation.Parent as ConditionalAccessExpressionSyntax)?.Expression),
            _ => ("", (ExpressionSyntax?)null),
        };
        return name == "Invoke" && receiver is not null ? LastName(receiver) : name;
    }

    private static string LastName(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
        _ => "",
    };

    /// <summary>Tab-separated: project, file, line, kind, text (tabs and line breaks in the text escaped).</summary>
    public static string ToTsv(IEnumerable<ModString> strings)
    {
        var tsv = new StringBuilder("project\tfile\tline\tkind\ttext\n");
        foreach (var s in strings)
        {
            var text = s.Text.Replace("\t", "\\t", StringComparison.Ordinal)
                .Replace("\r", "\\r", StringComparison.Ordinal)
                .Replace("\n", "\\n", StringComparison.Ordinal);
            tsv.Append(FormattableString.Invariant($"{s.Project}\t{s.File}\t{s.Line}\t{s.Kind}\t{text}\n"));
        }
        return tsv.ToString();
    }
}
