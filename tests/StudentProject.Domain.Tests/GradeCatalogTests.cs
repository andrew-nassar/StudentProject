using StudentProject.Domain.ValueObjects;
using Xunit;

namespace StudentProject.Domain.Tests;

public class GradeCatalogTests
{
    [Fact]
    public void Catalog_HasExactlyThe12FixedGrades()
    {
        Assert.Equal(12, GradeCatalog.All.Count);
        Assert.Contains("Primary1", GradeCatalog.All);
        Assert.Contains("Primary6", GradeCatalog.All);
        Assert.Contains("Prep3", GradeCatalog.All);
        Assert.Contains("Secondary3", GradeCatalog.All);
        Assert.Equal(12, GradeCatalog.All.Distinct().Count());
    }

    [Theory]
    [InlineData("Primary1", true)]
    [InlineData("Primary6", true)]
    [InlineData("Prep2", true)]
    [InlineData("Secondary1", true)]
    [InlineData("Primary7", false)]
    [InlineData("Prep4", false)]
    [InlineData("secondary1", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValid_Cases(string? name, bool expected) =>
        Assert.Equal(expected, GradeCatalog.IsValid(name));
}
