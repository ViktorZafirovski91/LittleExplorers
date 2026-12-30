using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LittleExplorers.Modules.Content.Domain;

namespace LittleExplorers.Modules.Content.Services;

/// <summary>Finding kinds (ADR-0006 decision 2). The last two are reserved for later engine checks and never emitted.</summary>
public static class FindingKinds
{
    public const string NumberUnit = "number_unit";
    public const string Glossary = "glossary";
    public const string Structure = "structure";
    public const string SourceChanged = "source_changed";
    public const string BackTranslationDrift = "back_translation_drift";
    public const string EngineDisagreement = "engine_disagreement";
}

public static class Severities
{
    public const string Error = "error";
    public const string Warning = "warning";
    public const string Info = "info";

    /// <summary>Errors and warnings need an acknowledgement before check/approve; info never gates.</summary>
    public static bool Gates(string severity) => severity is Error or Warning;

    public static int Rank(string severity) => severity switch { Error => 3, Warning => 2, Info => 1, _ => 0 };
}

/// <summary>One reason to look closer at a translation: what is wrong, where, and both excerpts.</summary>
public sealed record Finding(string Kind, string Code, string Severity, string Field, string Message, string SourceExcerpt, string TargetExcerpt);

/// <summary>An active glossary term: <paramref name="Prefix"/> matches Macedonian inflections (the term as the start of a word).</summary>
public sealed record GlossaryEntry(string MkTerm, string[] EnAccepted, bool Prefix);

/// <summary>The checkable text of one translation.</summary>
public sealed record TextSet(
    string Title, string ShortAnswer, string Level5To7, string Level8To10, string Level11To12, string LearningObjective, QuizItem[] Quiz)
{
    public static TextSet From(QuestionTranslation t) => new(
        t.Title, t.ShortAnswer, t.Level5To7, t.Level8To10, t.Level11To12, t.LearningObjective,
        JsonSerializer.Deserialize<QuizItem[]>(t.QuizJson, TranslationWorkflow.Json) ?? []);

    internal IEnumerable<(string Field, string Text)> Fields()
    {
        yield return ("title", Title);
        yield return ("shortAnswer", ShortAnswer);
        yield return ("level5To7", Level5To7);
        yield return ("level8To10", Level8To10);
        yield return ("level11To12", Level11To12);
        yield return ("learningObjective", LearningObjective);
        for (var i = 0; i < Quiz.Length; i++)
        {
            yield return ($"quiz[{i}].prompt", Quiz[i].Prompt);
            for (var j = 0; j < (Quiz[i].Options?.Length ?? 0); j++) yield return ($"quiz[{i}].options[{j}]", Quiz[i].Options[j]);
        }
    }
}

/// <summary>
/// Rule-based checks of a translation against its Macedonian source (ADR-0006): numbers and units, glossary, structure and
/// "source changed". Pure and deterministic: no I/O, no ML, same input gives the same findings in the same order.
/// </summary>
public static class TranslationChecker
{
    private static readonly (string Field, Func<TextSet, string> Get)[] Levels =
    [
        ("level5To7", t => t.Level5To7), ("level8To10", t => t.Level8To10), ("level11To12", t => t.Level11To12),
    ];

    /// <summary>
    /// <paramref name="source"/> is null when checking the source language itself (only empty levels are reported).
    /// <paramref name="sourceRevision"/> is the source's current revision, <paramref name="sourceRevisionSeen"/> the one the target was last saved against.
    /// </summary>
    public static IReadOnlyList<Finding> Check(
        TextSet? source, TextSet target, IReadOnlyList<GlossaryEntry> glossary, int? sourceRevision = null, int? sourceRevisionSeen = null)
    {
        var findings = new List<Finding>();
        foreach (var (field, get) in Levels)
            if (string.IsNullOrWhiteSpace(get(target)))
                findings.Add(new Finding(FindingKinds.Structure, "level_empty", Severities.Error, field,
                    $"The {field} text is empty.", source is null ? "" : Excerpt(get(source)), ""));
        if (source is null) return findings;

        CheckQuizStructure(source, target, findings);

        var targetFields = target.Fields().ToDictionary(f => f.Field, f => f.Text);
        foreach (var (field, srcText) in source.Fields())
        {
            if (!targetFields.TryGetValue(field, out var tgtText)) continue; // quiz shape differences are reported above
            if (string.IsNullOrWhiteSpace(srcText) || string.IsNullOrWhiteSpace(tgtText)) continue;
            CompareQuantities(field, srcText, tgtText, findings);
            CompareGlossary(field, srcText, tgtText, glossary, findings);
        }

        // A null "seen" with a source present means the translation was saved before the source existed: it is behind too.
        if (sourceRevision is { } current && current > (sourceRevisionSeen ?? 0))
            findings.Add(new Finding(FindingKinds.SourceChanged, "source_changed", Severities.Warning, "source",
                "The Macedonian source was edited after this translation was last saved. Check that the translation still matches.",
                $"Macedonian revision {current}",
                sourceRevisionSeen is { } seen ? $"Translated from revision {seen}" : "Saved before the Macedonian text existed"));
        return findings;
    }

    /// <summary>SHA-256 over the sorted gating findings, so an acknowledgement only covers exactly what the reviewer saw.</summary>
    public static string Fingerprint(IEnumerable<Finding> findings)
    {
        var lines = findings.Where(f => Severities.Gates(f.Severity))
            .Select(f => $"{f.Kind}|{f.Code}|{f.Field}|{f.SourceExcerpt}|{f.TargetExcerpt}").OrderBy(l => l, StringComparer.Ordinal);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines)))).ToLowerInvariant();
    }

    // ---- structure

    private static void CheckQuizStructure(TextSet source, TextSet target, List<Finding> findings)
    {
        void Add(string code, string field, string message, string src, string tgt) =>
            findings.Add(new Finding(FindingKinds.Structure, code, Severities.Error, field, message, src, tgt));

        if (source.Quiz.Length == 0 != (target.Quiz.Length == 0))
        {
            Add("quiz_presence", "quiz", "The quiz exists in only one language.", $"{source.Quiz.Length} quiz item(s)", $"{target.Quiz.Length} quiz item(s)");
            return;
        }
        if (source.Quiz.Length != target.Quiz.Length)
        {
            Add("quiz_count", "quiz", "The number of quiz items differs.", $"{source.Quiz.Length} quiz item(s)", $"{target.Quiz.Length} quiz item(s)");
            return; // items cannot be paired up reliably
        }
        for (var i = 0; i < source.Quiz.Length; i++)
        {
            var (s, t) = (source.Quiz[i], target.Quiz[i]);
            var sOptions = s.Options ?? [];
            var tOptions = t.Options ?? [];
            if (s.Layer != t.Layer) // advisory (ADR-0011): the layer is a teaching choice, not a translation error
                findings.Add(new Finding(FindingKinds.Structure, "quiz_layer", Severities.Warning, $"quiz[{i}]",
                    "The quiz item is shown at a different layer.", $"Layer {s.Layer}", $"Layer {t.Layer}"));
            if (s.Kind != t.Kind)
                Add("quiz_kind", $"quiz[{i}]", "The quiz item type differs.", s.Kind, t.Kind);
            if (sOptions.Length != tOptions.Length)
                Add("quiz_options", $"quiz[{i}]", "The number of answer options differs.", $"{sOptions.Length} option(s)", $"{tOptions.Length} option(s)");
            else if (s.CorrectIndex != t.CorrectIndex)
                Add("quiz_correct_index", $"quiz[{i}]", "The correct answer is a different option.",
                    $"Option {s.CorrectIndex + 1}: {Excerpt(Pick(sOptions, s.CorrectIndex))}", $"Option {t.CorrectIndex + 1}: {Excerpt(Pick(tOptions, t.CorrectIndex))}");
        }
    }

    private static string Pick(string[] options, int index) => index >= 0 && index < options.Length ? options[index] : "";

    // ---- numbers and units

    private enum QuantityKind { Digits, Word }

    private sealed record Quantity(string Value, string? Unit, QuantityKind Kind, string Excerpt)
    {
        public string Key => $"{Value}|{Unit}";
        public string Label => Unit is null ? Value : $"{Value} {Unit}";
    }

    private static void CompareQuantities(string field, string srcText, string tgtText, List<Finding> findings)
    {
        var src = ExtractQuantities(srcText);
        var tgt = ExtractQuantities(tgtText);
        if (src.Count == 0 && tgt.Count == 0) return;

        var srcGroups = src.GroupBy(q => q.Key).ToDictionary(g => g.Key, g => g.ToList());
        var tgtGroups = tgt.GroupBy(q => q.Key).ToDictionary(g => g.Key, g => g.ToList());
        var srcLeft = new List<Quantity>();
        var tgtLeft = new List<Quantity>();
        foreach (var key in srcGroups.Keys.Union(tgtGroups.Keys))
        {
            srcGroups.TryGetValue(key, out var s);
            tgtGroups.TryGetValue(key, out var t);
            var (sn, tn) = (s?.Count ?? 0, t?.Count ?? 0);
            if (sn > tn) srcLeft.AddRange(s!.Skip(tn));
            if (tn > sn) tgtLeft.AddRange(t!.Skip(sn));
        }

        // Same value but another unit (or a unit on one side only): one finding for the pair.
        foreach (var s in srcLeft.ToList())
        {
            var match = tgtLeft.FirstOrDefault(t => t.Value == s.Value);
            if (match is null) continue;
            srcLeft.Remove(s);
            tgtLeft.Remove(match);
            if ((s.Unit is null) != (match.Unit is null) && TimeUnits.Contains(s.Unit ?? match.Unit!)) continue;
            Add("unit_mismatch", s, match,
                $"The number matches but the unit differs: Macedonian has \"{s.Label}\", English has \"{match.Label}\".");
        }
        foreach (var s in srcLeft)
            Add("number_missing", s, null, $"The Macedonian text has \"{s.Label}\" but the English does not.", Excerpt(tgtText));
        foreach (var t in tgtLeft)
            Add("number_extra", null, t, $"The English text has \"{t.Label}\" but the Macedonian does not.", Excerpt(srcText));

        void Add(string code, Quantity? s, Quantity? t, string message, string? otherSide = null) =>
            findings.Add(new Finding(FindingKinds.NumberUnit, code,
                (s?.Kind ?? QuantityKind.Word) == QuantityKind.Word && (t?.Kind ?? QuantityKind.Word) == QuantityKind.Word ? Severities.Warning : Severities.Error,
                field, message, s?.Excerpt ?? otherSide ?? "", t?.Excerpt ?? otherSide ?? ""));
    }

    private static readonly Regex NumberToken = new(@"\d+(?:[ \u00A0\u202F.,]\d+)*", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex WordToken = new(@"\p{L}+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly char[] SpaceChars = [' ', '\u00A0', '\u202F'];
    private static readonly char[] DecimalChars = ['.', ','];
    private static readonly Regex GroupOfThree = new(@"^\d{3}(?:[.,]\d+)*$", RegexOptions.Compiled);
    private static readonly Regex WordConnector = new(@"^(?:[\s-]+|\s+(?:and|и)\s+)$", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static List<Quantity> ExtractQuantities(string text)
    {
        var result = new List<Quantity>();
        foreach (Match m in NumberToken.Matches(text))
        {
            var values = ParseNumberToken(m.Value);
            // A minus sign directly before the number ("-5 °C", "−18 °C") is part of the value; a hyphen in a range ("2-3") is not.
            var negative = m.Index > 0 && text[m.Index - 1] is '-' or '\u2212'
                && (m.Index == 1 || char.IsWhiteSpace(text[m.Index - 2]) || text[m.Index - 2] is '(' or '[');
            var start = negative ? m.Index - 1 : m.Index;
            if (negative) values[0] = Normalize("-" + values[0]);
            // "150 милиони" / "2 million": the scale word multiplies the last number, so 2 million and 2 billion differ.
            var end = m.Index + m.Length;
            if (ScaleAfter(text, end) is { } scale)
            {
                if (decimal.TryParse(values[^1], NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var d)
                    && Math.Abs(d) < 1_000_000_000_000m)
                    values[^1] = Normalize((d * scale.Factor).ToString(CultureInfo.InvariantCulture));
                else
                    values[^1] += scale.Factor == 1_000_000m ? "e6" : "e9";
                end = scale.End;
            }
            var (unit, unitEnd) = UnitAfter(text, end);
            for (var i = 0; i < values.Count; i++)
            {
                var last = i == values.Count - 1;
                result.Add(new Quantity(values[i], last ? unit : null, QuantityKind.Digits, Context(text, start, (last ? unitEnd : m.Index + m.Length) - start)));
            }
        }
        result.AddRange(ExtractNumberWords(text));
        return result;
    }

    /// <summary>
    /// A token is digits joined by spaces, points or commas. A space joins a group of exactly three digits to a short leading group
    /// (12 345); otherwise it separates numbers. A lone point/comma followed by exactly three digits is a thousands separator
    /// (1.500), a repeated one too; when both occur the last one is the decimal separator; otherwise it is the decimal separator (3,5).
    /// </summary>
    private static List<string> ParseNumberToken(string token)
    {
        var pieces = token.Split(SpaceChars);
        var merged = new List<string>();
        var current = pieces[0];
        var groupable = current.Length <= 3 && current.All(char.IsAsciiDigit);
        for (var i = 1; i < pieces.Length; i++)
        {
            if (groupable && GroupOfThree.IsMatch(pieces[i]))
            {
                current += pieces[i];
                groupable = pieces[i].Length == 3;
            }
            else
            {
                merged.Add(current);
                current = pieces[i];
                groupable = current.Length <= 3 && current.All(char.IsAsciiDigit);
            }
        }
        merged.Add(current);

        var values = new List<string>();
        foreach (var piece in merged) values.AddRange(ParseSeparated(piece));
        return values;
    }

    private static string[] ParseSeparated(string s)
    {
        var parts = s.Split(DecimalChars);
        if (parts.Length == 1) return [Normalize(s)];
        if (s.Contains('.') && s.Contains(','))
        {
            // "1,234.56": the last separator is the decimal one, the others group thousands.
            var last = s.LastIndexOfAny(DecimalChars);
            return [Normalize(new string(s[..last].Where(char.IsAsciiDigit).ToArray()) + "." + s[(last + 1)..])];
        }
        if (parts.Length == 2)
        {
            var thousands = parts[1].Length == 3 && parts[0] != "0";
            return [Normalize(thousands ? parts[0] + parts[1] : parts[0] + "." + parts[1])];
        }
        // Same separator repeated: thousands if every later group has three digits ("1.000.000"), else separate numbers ("3.2.1").
        return parts.Skip(1).All(p => p.Length == 3) ? [Normalize(string.Concat(parts))] : parts.Select(Normalize).ToArray();
    }

    private static string Normalize(string number) =>
        decimal.TryParse(number, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var d)
            ? d.ToString("0.############################", CultureInfo.InvariantCulture)
            : number.TrimStart('0');

    // Units: canonical name -> spellings (regex fragments). Mk Cyrillic, Latin and en forms.
    private static readonly (string Canonical, string[] Spellings)[] UnitTable =
    [
        ("km/h", ["km/h", "kph", "км/ч", "км/час", "километри на час", "kilometres per hour", "kilometers per hour"]),
        ("km", ["km", "км", "километар", "километри", "километра", "kilometres", "kilometre", "kilometers", "kilometer"]),
        ("cm", ["cm", "см", "сантиметар", "сантиметри", "сантиметра", "centimetres", "centimetre", "centimeters", "centimeter"]),
        ("m", ["m", "м", "метар", "метри", "метра", "metres", "metre", "meters", "meter"]),
        ("kg", ["kg", "кг", "килограм", "килограми", "килограма", "kilograms", "kilogram"]),
        ("g", ["g", @"г(?!\.)", "грам", "грама", "грамови", "grams", "gram"]),
        ("l", ["l", "л", "литар", "литри", "литра", "litres", "litre", "liters", "liter"]),
        ("°C", ["°C", "°С", "степени целзиусови", "степен целзиусов", "degrees celsius", "degree celsius"]),
        ("%", ["%", "процент", "проценти", "percent", "per cent"]),
        // Time units. Single letters only directly attached to a digit ("5s", "2h"), so "5 s" / "5 h" prose stays untouched.
        ("second", [@"(?<=\d)s", "sec", "secs", "second", "seconds", "секунда", "секунди"]),
        ("minute", ["min", "mins", "minute", "minutes", "минута", "минути"]),
        ("hour", [@"(?<=\d)h", "hr", "hrs", "hour", "hours", "час", "часа", "часови"]),
        ("day", ["day", "days", "ден", "дена", "денови"]),
        ("week", ["week", "weeks", "недела", "недели"]),
        ("month", ["month", "months", "месец", "месеци", "месеца"]),
        ("year", ["year", "years", "година", "години"]),
        // Units that only make sense in an English text (a unit changed in translation):
        ("mi", ["miles", "mile"]),
        ("mph", ["mph", "miles per hour"]),
        ("°F", ["°F", "degrees fahrenheit", "degree fahrenheit"]),
        ("lb", ["lbs", "lb", "pounds", "pound"]),
        ("ft", ["feet", "foot", "ft"]),
        ("inch", ["inches", "inch"]),
        ("oz", ["ounces", "ounce", "oz"]),
        ("gal", ["gallons", "gallon"]),
    ];

    // A time unit on one side only is not flagged: "На 5 години" / "At age 5", "Во 2024 година" / "In 2024", "во 5 часот" / "at 5 o'clock".
    private static readonly HashSet<string> TimeUnits = ["second", "minute", "hour", "day", "week", "month", "year"];

    private static readonly (string Canonical, Regex Pattern)[] UnitPatterns = UnitTable
        .SelectMany(u => u.Spellings.Select(s => (u.Canonical, Spelling: s)))
        .OrderByDescending(x => x.Spelling.Length)
        .Select(x => (x.Canonical, new Regex(@"\G(?:" + (x.Spelling.Contains('(') ? x.Spelling : Regex.Escape(x.Spelling)) + @")(?![\p{L}\d])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)))
        .ToArray();

    private static readonly Regex ScalePattern = new(@"\G(?:(?<m>милион(?:а|и)?|million)|(?<b>милијард(?:а|и)|billion))(?![\p{L}\d])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static (decimal Factor, int End)? ScaleAfter(string text, int position)
    {
        var start = position < text.Length && text[position] is ' ' or '\u00A0' ? position + 1 : position;
        var m = ScalePattern.Match(text, start);
        if (!m.Success) return null;
        return (m.Groups["m"].Success ? 1_000_000m : 1_000_000_000m, start + m.Length);
    }

    private static (string? Unit, int End) UnitAfter(string text, int position)
    {
        var start = position < text.Length && text[position] is ' ' or '\u00A0' ? position + 1 : position;
        foreach (var (canonical, pattern) in UnitPatterns)
        {
            var m = pattern.Match(text, start);
            if (m.Success) return (canonical, start + m.Length);
        }
        return (null, position);
    }

    // Number words 0-20, tens, hundreds, thousand (ADR-0006 founder decision 4). Latin and Cyrillic never collide.
    private static readonly Dictionary<string, int> Words = BuildWords();
    private static readonly HashSet<string> Multipliers = ["hundred", "thousand", "илјада", "илјади"];
    private static readonly HashSet<string> Ones = ["one", "еден", "една", "едно"];

    private static Dictionary<string, int> BuildWords()
    {
        var d = new Dictionary<string, int>(StringComparer.Ordinal);
        void Add(int value, params string[] words) { foreach (var w in words) d[w] = value; }
        Add(0, "zero", "нула");
        Add(1, "one", "еден", "една", "едно");
        Add(2, "two", "два", "две");
        Add(3, "three", "три");
        Add(4, "four", "четири");
        Add(5, "five", "пет");
        Add(6, "six", "шест");
        Add(7, "seven", "седум");
        Add(8, "eight", "осум");
        Add(9, "nine", "девет");
        Add(10, "ten", "десет");
        Add(11, "eleven", "единаесет");
        Add(12, "twelve", "дванаесет");
        Add(13, "thirteen", "тринаесет");
        Add(14, "fourteen", "четиринаесет");
        Add(15, "fifteen", "петнаесет");
        Add(16, "sixteen", "шеснаесет");
        Add(17, "seventeen", "седумнаесет");
        Add(18, "eighteen", "осумнаесет");
        Add(19, "nineteen", "деветнаесет");
        Add(20, "twenty", "дваесет");
        Add(30, "thirty", "триесет");
        Add(40, "forty", "четириесет");
        Add(50, "fifty", "педесет");
        Add(60, "sixty", "шеесет");
        Add(70, "seventy", "седумдесет");
        Add(80, "eighty", "осумдесет");
        Add(90, "ninety", "деведесет");
        Add(100, "hundred", "сто");
        Add(200, "двесте");
        Add(300, "триста");
        Add(400, "четиристотини");
        Add(500, "петстотини");
        Add(600, "шестотини");
        Add(700, "седумстотини");
        Add(800, "осумстотини");
        Add(900, "деветстотини");
        Add(1000, "thousand", "илјада", "илјади");
        return d;
    }

    private static List<Quantity> ExtractNumberWords(string text)
    {
        var result = new List<Quantity>();
        var matches = WordToken.Matches(text);
        var i = 0;
        while (i < matches.Count)
        {
            var first = matches[i].Value.ToLowerInvariant();
            if (!Words.ContainsKey(first)) { i++; continue; }

            // Gather a run of number words joined by space, hyphen, "and" or "и" that reads as one number.
            long total = 0, current = 0;
            var prev = first;
            Accumulate(first, ref total, ref current);
            var end = i;
            while (true)
            {
                var nextIndex = end + 1;
                // "and" / "и" between number words is a connector, not a word of its own.
                if (nextIndex + 1 < matches.Count && matches[nextIndex].Value.ToLowerInvariant() is "and" or "и") nextIndex++;
                if (nextIndex >= matches.Count) break;
                var next = matches[nextIndex].Value.ToLowerInvariant();
                var gapStart = matches[end].Index + matches[end].Length;
                var between = text[gapStart..matches[nextIndex].Index];
                if (!Words.ContainsKey(next) || !WordConnector.IsMatch(between) || !Continues(prev, next)) break;
                Accumulate(next, ref total, ref current);
                prev = next;
                end = nextIndex;
            }
            var stop = matches[end].Index + matches[end].Length;
            var (unit, unitEnd) = UnitAfter(text, stop);
            var single = end == i && Ones.Contains(first);
            if (!(single && unit is null)) // a lone "one" is usually a pronoun ("one of them"), not a quantity
                result.Add(new Quantity(Normalize((total + current).ToString(CultureInfo.InvariantCulture)), unit, QuantityKind.Word,
                    Context(text, matches[i].Index, (unit is null ? stop : unitEnd) - matches[i].Index)));
            i = end + 1;
        }
        return result;
    }

    private static void Accumulate(string word, ref long total, ref long current)
    {
        var value = Words[word];
        if (word == "hundred") current = (current == 0 ? 1 : current) * 100;
        else if (Multipliers.Contains(word)) { total += (current == 0 ? 1 : current) * value; current = 0; }
        else current += value;
    }

    /// <summary>Whether <paramref name="next"/> can continue the number that ends in <paramref name="prev"/> ("twenty" + "five", "two" + "hundred").</summary>
    private static bool Continues(string prev, string next)
    {
        var (p, n) = (Words[prev], Words[next]);
        if (prev is "thousand" or "илјада" or "илјади") return n < 1000 && !Multipliers.Contains(next);
        if (Multipliers.Contains(next)) return true;                       // "two hundred", "hundred thousand"
        if (prev == "hundred") return n is > 0 and < 100;                   // "hundred and five"
        return (p is >= 20 and < 100 && p % 10 == 0 && n is >= 1 and <= 9) // "twenty five"
            || (p >= 100 && p % 100 == 0 && n is > 0 and < 100);           // "сто и пет", "двесте педесет"
    }

    // ---- glossary

    private static void CompareGlossary(string field, string srcText, string tgtText, IReadOnlyList<GlossaryEntry> glossary, List<Finding> findings)
    {
        foreach (var term in glossary)
        {
            var inSource = Regex.Match(srcText, @"(?<![\p{L}\d])" + Regex.Escape(term.MkTerm) + (term.Prefix ? "" : @"(?![\p{L}\d])"),
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!inSource.Success) continue;
            var rendered = term.EnAccepted.Any(r => !string.IsNullOrWhiteSpace(r) &&
                Regex.IsMatch(tgtText, @"(?<![\p{L}\d])" + Regex.Escape(r.Trim()) + @"s?(?![\p{L}\d])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
            if (rendered) continue;
            findings.Add(new Finding(FindingKinds.Glossary, "glossary_term_missing", Severities.Warning, field,
                $"The Macedonian text uses the glossary term \"{term.MkTerm}\" but the English text has none of: {string.Join(", ", term.EnAccepted.Select(a => $"\"{a}\""))}.",
                Context(srcText, inSource.Index, inSource.Length), Excerpt(tgtText)));
        }
    }

    // ---- excerpts

    private const int ExcerptLength = 100;
    private const int ContextChars = 25;

    private static string Excerpt(string text)
    {
        var t = text.Trim();
        return t.Length <= ExcerptLength ? t : t[..ExcerptLength] + "…";
    }

    /// <summary>The matched span with a little text on both sides, so a reviewer sees it in context.</summary>
    private static string Context(string text, int index, int length)
    {
        var lo = Math.Max(0, index - ContextChars);
        var hi = Math.Min(text.Length, index + length + ContextChars);
        return (lo > 0 ? "…" : "") + text[lo..hi].Trim() + (hi < text.Length ? "…" : "");
    }
}
