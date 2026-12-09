namespace Metaphor.Core.Settings;

/// <summary>The language of the game's text: its menus, its message files and the movie subtitles (#1178). The hook
/// layer reads it from the game, as it reads the <see cref="VoiceLanguage"/>.</summary>
public enum TextLanguage
{
    Unknown,
    Japanese,
    English,
    French,
    Italian,
    German,
    Spanish,
    BrazilianPortuguese,
    Russian,
    Korean,
    SimplifiedChinese,
    TraditionalChinese,
    LatinAmericanSpanish,
}

/// <summary>The game's own text-language value as a <see cref="TextLanguage"/> (#1178).</summary>
public static class GameTextLanguage
{
    /// <summary>The language the game's text-language global names, 1 to 12, in the order of the game's folder table:
    /// <c>JP</c>, <c>EN</c>, <c>FR</c>, <c>IT</c>, <c>DE</c>, <c>ES</c>, <c>PT-BR</c>, <c>RU</c>, <c>KO</c>,
    /// <c>ZH-CN</c>, <c>ZH-TW</c>, <c>ES-419</c> (docs/findings/text-language-global-static.md, game build 548ddc95…,
    /// Steam build 18330018). 2 as English was read in game session 1; the rest is static, <c>[NEEDS VERIFICATION]</c>
    /// by a run in another language. Any other value, or null for a failed read, is <see cref="TextLanguage.Unknown"/>.
    /// </summary>
    public static TextLanguage FromGameValue(int? value) => value switch
    {
        1 => TextLanguage.Japanese,
        2 => TextLanguage.English,
        3 => TextLanguage.French,
        4 => TextLanguage.Italian,
        5 => TextLanguage.German,
        6 => TextLanguage.Spanish,
        7 => TextLanguage.BrazilianPortuguese,
        8 => TextLanguage.Russian,
        9 => TextLanguage.Korean,
        10 => TextLanguage.SimplifiedChinese,
        11 => TextLanguage.TraditionalChinese,
        12 => TextLanguage.LatinAmericanSpanish,
        _ => TextLanguage.Unknown,
    };

    /// <summary>The language, or English when it is unknown: the game's default and the mod's fallback (ADR 0025).
    /// </summary>
    public static TextLanguage OrEnglish(this TextLanguage language) =>
        language == TextLanguage.Unknown ? TextLanguage.English : language;

    /// <summary>Whether the voice speaks the text's language: English with English, Japanese with Japanese. An unknown
    /// text language counts as English; an unknown voice matches nothing.</summary>
    public static bool Speaks(this VoiceLanguage voice, TextLanguage text) => (voice, text.OrEnglish()) switch
    {
        (VoiceLanguage.English, TextLanguage.English) => true,
        (VoiceLanguage.Japanese, TextLanguage.Japanese) => true,
        _ => false,
    };
}
