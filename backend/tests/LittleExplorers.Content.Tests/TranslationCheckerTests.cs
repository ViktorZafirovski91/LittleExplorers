using LittleExplorers.Modules.Content.Services;

namespace LittleExplorers.Content.Tests;

/// <summary>F02-R4 / ADR-0006: the pure rule-based checker, table-driven.</summary>
public sealed class TranslationCheckerTests
{
    private static TextSet Text(string level = "x", QuizItem[]? quiz = null, string title = "x") =>
        new(title, "x", level, "x", "x", "x", quiz ?? []);

    private static string Summary(IEnumerable<Finding> findings) => string.Join(",", findings.Select(f => $"{f.Code}:{f.Severity}"));

    /// <summary>The number/unit findings for one text pair (placed in the 5-7 level).</summary>
    private static string Numbers(string mk, string en) =>
        Summary(TranslationChecker.Check(Text(mk), Text(en), []).Where(f => f.Kind == FindingKinds.NumberUnit && f.Field == "level5To7"));

    [Theory]
    [InlineData("Има 3,5 км", "It is 3.5 km", "")]                                    // decimal comma = decimal point
    [InlineData("1.500 метри", "1,500 metres", "")]                                   // thousands separator, both styles
    [InlineData("1 500 м", "1500 m", "")]                                             // space as thousands separator
    [InlineData("1\u00A0500 м", "1500 m", "")]                                        // NBSP as thousands separator
    [InlineData("12 345 кг", "12,345 kg", "")]
    [InlineData("0,123 л", "0.123 l", "")]                                            // leading zero: a decimal, not thousands
    [InlineData("1.000.000 g", "1,000,000 g", "")]                                    // repeated separator
    [InlineData("1,234.56 м", "1.234,56 m", "")]                                      // both separators: the last is decimal
    [InlineData("5 км", "5 kilometres", "")]                                          // Cyrillic vs spelled-out unit
    [InlineData("5 километри", "5 km", "")]
    [InlineData("5 cm", "5 см", "")]                                                  // Latin vs Cyrillic spelling
    [InlineData("20 °С", "20 °C", "")]                                                // Cyrillic С in °С
    [InlineData("20 степени Целзиусови", "20 degrees Celsius", "")]
    [InlineData("50%", "50 percent", "")]
    [InlineData("50 проценти", "50%", "")]
    [InlineData("60 км/ч", "60 km/h", "")]                                            // km/h is not km
    [InlineData("пет километри", "5 km", "")]                                         // number word vs digits
    [InlineData("дваесет и пет", "twenty-five", "")]
    [InlineData("двесте", "two hundred", "")]
    [InlineData("илјада и сто", "one thousand one hundred", "")]
    [InlineData("една од нив", "one of them", "")]                                    // false-positive guard: "one" as a pronoun
    [InlineData("1 километар", "one kilometre", "")]                                  // "one" with a unit is a quantity
    [InlineData("во 2024 г.", "in 2024", "")]                                         // "г." is "year", not grams
    [InlineData("Нема броеви", "No numbers", "")]
    [InlineData("5 км", "6 km", "number_missing:error,number_extra:error")]           // different value
    [InlineData("5 км", "5 miles", "unit_mismatch:error")]                            // different unit
    [InlineData("5 км", "5", "unit_mismatch:error")]                                  // unit lost
    [InlineData("5", "5 miles", "unit_mismatch:error")]                               // unit only in en
    [InlineData("20 °C", "20 °F", "unit_mismatch:error")]
    [InlineData("1 кг", "1 lb", "unit_mismatch:error")]
    [InlineData("60 км/ч", "60 km", "unit_mismatch:error")]
    [InlineData("3,5", "3", "number_missing:error,number_extra:error")]
    [InlineData("5", "5 and 7", "number_extra:error")]                                // an extra number
    [InlineData("5 и 7", "5", "number_missing:error")]                                // a lost number
    [InlineData("пет", "six", "number_missing:warning,number_extra:warning")]         // word-only differences are warnings
    [InlineData("5 деца", "six children", "number_missing:error,number_extra:warning")] // a digit is involved: error
    // QA re-run (F02): a dropped minus sign and a changed scale word used to pass silently.
    [InlineData("-18 °C", "-18 °C", "")]
    [InlineData("−18 °C", "-18 °C", "")]                                              // Unicode minus = hyphen-minus
    [InlineData("-18 °C", "18 °C", "number_missing:error,number_extra:error")]        // sign lost: a different temperature
    [InlineData("Од 2-3 дена", "From 2-3 days", "")]                                  // a range hyphen is not a minus
    [InlineData("150 милиони км", "150 million km", "")]
    [InlineData("1,5 милијарди луѓе", "1.5 billion people", "")]
    [InlineData("2 милиони", "2 billion", "number_missing:error,number_extra:error")] // scale changed
    [InlineData("2 милиони", "2", "number_missing:error,number_extra:error")]         // scale lost
    // Time units (F02-R4 gap L1): spelling variants are fine, another unit is an error, a one-sided time unit is not flagged.
    [InlineData("5 минути", "5 minutes", "")]
    [InlineData("5 минути", "5 min", "")]
    [InlineData("1 час", "1 hour", "")]
    [InlineData("2 часа", "2 hrs", "")]
    [InlineData("2 часови", "2h", "")]
    [InlineData("10 секунди", "10 sec", "")]
    [InlineData("10 секунди", "10s", "")]
    [InlineData("3 дена", "3 days", "")]
    [InlineData("2 недели", "2 weeks", "")]
    [InlineData("6 месеци", "6 months", "")]
    [InlineData("7 години", "7 years", "")]
    [InlineData("пет минути", "5 minutes", "")]
    [InlineData("5 минути", "5 hours", "unit_mismatch:error")]
    [InlineData("3 дена", "3 weeks", "unit_mismatch:error")]
    [InlineData("2 месеци", "2 years", "unit_mismatch:error")]
    [InlineData("10 секунди", "10 minutes", "unit_mismatch:error")]
    [InlineData("5 минути", "6 minutes", "number_missing:error,number_extra:error")]
    [InlineData("На 5 години", "At age 5", "")]                                       // one-sided time unit: not flagged
    [InlineData("Во 2024 година", "In 2024", "")]
    [InlineData("5 часот", "5 o'clock", "")]
    [InlineData("5 км", "5 hours", "unit_mismatch:error")]                            // a distance is not a time
    [InlineData("60 км/час", "60 km/h", "")]                                          // km/h unchanged by the "час"/"h" units
    [InlineData("60 km/h", "60 km/h", "")]
    [InlineData("5 m", "5 min", "unit_mismatch:error")]                               // metre is not minute
    [InlineData("5s", "5 m", "unit_mismatch:error")]
    public void Numbers_and_units_are_compared_as_multisets(string mk, string en, string expected) =>
        Assert.Equal(expected, Numbers(mk, en));

    [Fact]
    public void A_number_finding_carries_both_excerpts_and_a_readable_reason()
    {
        var f = Assert.Single(TranslationChecker.Check(Text("Висок е 5 км."), Text("It is 7 km high."), []).Where(x => x.Code == "number_missing"));
        Assert.Contains("5 км", f.SourceExcerpt);
        Assert.Contains("5 km", f.Message); // the reason names the quantity with its canonical unit
        Assert.False(string.IsNullOrWhiteSpace(f.TargetExcerpt));
        Assert.Equal("level5To7", f.Field);
    }

    private static readonly GlossaryEntry[] Gravity = [new("гравитација", ["gravity"], true)];

    [Theory]
    [InlineData("Гравитацијата ја држи Земјата", "Gravity holds the Earth", 0)]        // prefix match of an inflected term, en rendering present
    [InlineData("Гравитацијата ја држи Земјата", "Gravitation holds the Earth", 1)]   // wrong rendering
    [InlineData("Гравитацијата ја држи Земјата", "GRAVITY holds the Earth", 0)]       // case-insensitive
    [InlineData("Нема термин", "Nothing to see", 0)]                                  // term not in mk: nothing required
    [InlineData("Антигравитација", "Antigravity", 0)]                                 // prefix means start of word only
    public void Glossary_terms_need_an_accepted_rendering(string mk, string en, int warnings)
    {
        var found = TranslationChecker.Check(Text(mk), Text(en), Gravity).Where(f => f.Kind == FindingKinds.Glossary).ToList();
        Assert.Equal(warnings, found.Count);
        Assert.All(found, f => Assert.Equal(Severities.Warning, f.Severity));
    }

    [Fact]
    public void Exact_glossary_terms_do_not_match_inflections_and_plurals_are_accepted()
    {
        GlossaryEntry[] exact = [new("планета", ["planet"], false)];
        Assert.Empty(TranslationChecker.Check(Text("Планетата е голема"), Text("It is big"), exact)); // inflected: exact does not fire
        Assert.Empty(TranslationChecker.Check(Text("Една планета"), Text("Several planets"), exact));  // plural -s accepted
        Assert.Single(TranslationChecker.Check(Text("Една планета"), Text("A world"), exact));
    }

    private static QuizItem Item(string kind = "multiple_choice", string prompt = "x", string[]? options = null, int correct = 0, int layer = 1) =>
        new(kind, prompt, options ?? ["a", "b", "c"], correct, layer);

    [Fact]
    public void Quiz_structure_must_match_the_source()
    {
        string Run(QuizItem[] mk, QuizItem[] en) => Summary(TranslationChecker.Check(Text(quiz: mk), Text(quiz: en), []).Where(f => f.Kind == FindingKinds.Structure));

        Assert.Equal("", Run([Item()], [Item()]));
        Assert.Equal("quiz_presence:error", Run([Item()], []));
        Assert.Equal("quiz_presence:error", Run([], [Item()]));
        Assert.Equal("quiz_count:error", Run([Item()], [Item(), Item()]));
        Assert.Equal("quiz_kind:error,quiz_options:error", Run([Item("multiple_choice")], [Item("true_false", options: ["a", "b"])]));
        Assert.Equal("quiz_options:error", Run([Item()], [Item(options: ["a", "b"])]));
        Assert.Equal("quiz_correct_index:error", Run([Item(correct: 0)], [Item(correct: 1)]));
    }

    [Fact] // ADR-0011: advisory only
    public void A_quiz_layer_that_differs_from_the_source_is_a_warning()
    {
        var findings = TranslationChecker.Check(Text(quiz: [Item(layer: 1)]), Text(quiz: [Item(layer: 2)]), []).ToArray();
        Assert.Equal("quiz_layer:warning", Summary(findings));
        Assert.Equal("quiz[0]", findings[0].Field);
        Assert.Empty(TranslationChecker.Check(Text(quiz: [Item(layer: 2)]), Text(quiz: [Item(layer: 2)]), []));
    }

    [Fact]
    public void Numbers_in_quiz_prompts_and_options_are_compared_too()
    {
        var mk = Text(quiz: [Item(prompt: "Колку има?", options: ["5 км", "7 км"], correct: 0)]);
        var en = Text(quiz: [Item(prompt: "How many?", options: ["5 km", "8 km"], correct: 0)]);
        var findings = TranslationChecker.Check(mk, en, []);
        Assert.Contains(findings, f => f.Field == "quiz[0].options[1]" && f.Code == "number_missing");
        Assert.DoesNotContain(findings, f => f.Field == "quiz[0].options[0]");
    }

    [Fact]
    public void An_empty_level_is_an_error_and_the_source_is_only_checked_for_empty_levels()
    {
        var empty = Text("");
        var f = Assert.Single(TranslationChecker.Check(Text("5 км"), empty, []));
        Assert.Equal(("structure", "level_empty", "error", "level5To7"), (f.Kind, f.Code, f.Severity, f.Field));
        Assert.Equal("level_empty:error", Summary(TranslationChecker.Check(null, empty, [])));
        Assert.Empty(TranslationChecker.Check(null, Text("5 км"), Gravity)); // no comparison without a source
    }

    [Theory]
    [InlineData(3, 2, 1)]
    [InlineData(3, 3, 0)]
    [InlineData(2, 3, 0)]
    public void A_newer_source_revision_adds_one_source_changed_warning(int current, int seen, int expected)
    {
        var found = TranslationChecker.Check(Text(), Text(), [], current, seen).Where(f => f.Kind == FindingKinds.SourceChanged).ToList();
        Assert.Equal(expected, found.Count);
        Assert.All(found, f => Assert.Equal(Severities.Warning, f.Severity));
        // Saved before the source existed (never seen): behind by definition, so it is flagged. No source revision: nothing to compare.
        Assert.Single(TranslationChecker.Check(Text(), Text(), [], current, null), f => f.Kind == FindingKinds.SourceChanged);
        Assert.Empty(TranslationChecker.Check(Text(), Text(), [], null, seen));
    }

    [Fact]
    public void The_checker_is_deterministic_and_its_fingerprint_covers_exactly_the_gating_findings()
    {
        var a = TranslationChecker.Check(Text("5 км и 7 кг"), Text("6 km and 8 kg"), Gravity);
        var b = TranslationChecker.Check(Text("5 км и 7 кг"), Text("6 km and 8 kg"), Gravity);
        Assert.Equal(a, b);
        Assert.Equal(TranslationChecker.Fingerprint(a), TranslationChecker.Fingerprint(b));
        Assert.Equal(TranslationChecker.Fingerprint(a), TranslationChecker.Fingerprint(a.Reverse().ToList())); // order-independent
        Assert.NotEqual(TranslationChecker.Fingerprint(a), TranslationChecker.Fingerprint(a.Skip(1).ToList()));
        Assert.Equal(TranslationChecker.Fingerprint([]), TranslationChecker.Fingerprint([new Finding("structure", "x", Severities.Info, "f", "m", "s", "t")])); // info never counts
        Assert.NotEqual(TranslationChecker.Fingerprint(a), TranslationChecker.Fingerprint(TranslationChecker.Check(Text("5 км и 7 кг"), Text("5 km and 8 kg"), Gravity)));
    }
}
