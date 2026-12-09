using System.Reflection;
using LittleExplorers.Modules.Billing;
using LittleExplorers.Modules.Content;
using LittleExplorers.Modules.Identity;
using LittleExplorers.Modules.Learning;
using LittleExplorers.Modules.Media;
using LittleExplorers.SharedKernel;

namespace LittleExplorers.Architecture.Tests;

/// <summary>Enforces the modular-monolith rule (ADR-0001): modules talk through the host or shared kernel, never by direct reference.</summary>
public class ModuleBoundaryTests
{
    private static readonly Assembly[] Modules =
    [
        typeof(IdentityModule).Assembly, typeof(ContentModule).Assembly, typeof(LearningModule).Assembly,
        typeof(BillingModule).Assembly, typeof(MediaModule).Assembly,
    ];

    public static IEnumerable<object[]> ModulePairs() =>
        from a in Modules from b in Modules where a != b select new object[] { a.GetName().Name!, b.GetName().Name! };

    [Theory]
    [MemberData(nameof(ModulePairs))]
    public void Modules_do_not_reference_each_other(string from, string to)
    {
        var assembly = Modules.Single(m => m.GetName().Name == from);
        var referenced = assembly.GetReferencedAssemblies().Select(r => r.Name);
        Assert.DoesNotContain(to, referenced);
    }

    [Fact]
    public void SharedKernel_does_not_depend_on_any_module()
    {
        var referenced = typeof(Result).Assembly.GetReferencedAssemblies().Select(r => r.Name!);
        Assert.DoesNotContain(referenced, n => n.StartsWith("LittleExplorers.Modules", StringComparison.Ordinal));
    }
}
