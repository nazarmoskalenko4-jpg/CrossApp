using Core.Domain;

namespace Core.Tests;

public sealed class ArchitectureTests
{
    private static readonly string[] ForbiddenPrefixes =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.Data.Sqlite",
        "Microsoft.AspNetCore",
        "Scalar.AspNetCore",
        "Infrastructure",
        "Api",
        "Web",
        "Cli"
    ];

    [Fact]
    public void CoreAssembly_MustNotReferenceInfrastructureOrWebFrameworks()
    {
        var referencedAssemblies = typeof(Order).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToList();

        var violations = referencedAssemblies
            .Where(name => ForbiddenPrefixes.Any(prefix =>
                name!.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        Assert.Empty(violations);
    }
}
