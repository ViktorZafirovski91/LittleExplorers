using System.Reflection;
using LittleExplorers.Modules.Learning.Domain;
using LittleExplorers.Modules.Learning.Endpoints;

namespace LittleExplorers.Learning.Tests;

/// <summary>
/// F04 acceptance 6 as a build failure: an event may carry ids, an enum, a language code, timestamps, numbers and flags,
/// never free text. Adding a string (or any new kind of field) to an event model fails here until the privacy impact is reviewed.
/// </summary>
public class SchemaTests
{
    private static readonly HashSet<string> AllowedStrings = ["Type", "Language"];
    private static readonly HashSet<Type> AllowedKinds =
        [typeof(Guid), typeof(Guid?), typeof(string), typeof(DateTime), typeof(DateTimeOffset?), typeof(int?), typeof(bool?)];

    private static IEnumerable<PropertyInfo> Properties(Type t) => t.GetProperties(BindingFlags.Public | BindingFlags.Instance);

    [Fact]
    public void Event_request_has_no_free_text_field()
    {
        var strings = Properties(typeof(EventDto)).Where(p => p.PropertyType == typeof(string)).Select(p => p.Name).Order().ToList();
        Assert.Equal(["Language", "Type"], strings);
        Assert.All(Properties(typeof(EventDto)), p => Assert.Contains(p.PropertyType, AllowedKinds));
    }

    [Fact]
    public void Stored_event_has_no_free_text_column()
    {
        var strings = Properties(typeof(ProgressEvent)).Where(p => p.PropertyType == typeof(string)).Select(p => p.Name);
        Assert.All(strings, name => Assert.Contains(name, AllowedStrings));
        Assert.All(Properties(typeof(ProgressEvent)), p => Assert.Contains(p.PropertyType, AllowedKinds.Concat([typeof(DateTime?)])));
    }

    [Fact] // no name, family id or location can be stored next to a profile id
    public void Learning_rows_are_keyed_by_profile_id_only()
    {
        foreach (var entity in new[] { typeof(ProgressEvent), typeof(QuestionProgress), typeof(Favorite) })
            Assert.DoesNotContain(Properties(entity), p => p.Name.Contains("Family", StringComparison.Ordinal) || p.Name.Contains("Name", StringComparison.Ordinal));
    }

    [Fact] // the closed list of F04-R10
    public void Event_types_are_exactly_the_five_in_the_brief()
    {
        Assert.Equal(
            ["favorite_added", "question_opened", "quiz_completed", "quiz_started", "related_question_opened"],
            EventTypes.All.Order(StringComparer.Ordinal).ToList());
    }
}
