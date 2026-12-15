#if (!SharedPackages)
using System.Reflection;
using System.Reflection.Emit;
using Vertical_Slice_Clean_Architecture.Infrastructure.Versioning;

namespace Vertical_Slice_Clean_Architecture.Tests.UnitTests;

/// <summary>
/// Unit tests for <see cref="ApplicationVersion"/> parsing.
/// </summary>
[TestFixture]
public class ApplicationVersionTests
{
    /// <summary>
    /// Build metadata after <c>+</c> is split from the semantic version.
    /// </summary>
    [Test]
    public void FromInformationalVersion_Should_SplitBuildMetadata()
    {
        var version = ApplicationVersion.FromInformationalVersion("1.4.1-alpha.0.3+2057147a69");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(version.SemanticVersion, Is.EqualTo("1.4.1-alpha.0.3"));
            Assert.That(version.BuildMetadata, Is.EqualTo("2057147a69"));
            Assert.That(version.IsPreRelease, Is.True);
            Assert.That(version.ToString(), Is.EqualTo("1.4.1-alpha.0.3"));
        }
    }

    /// <summary>
    /// A release version has no pre-release suffix and no build metadata.
    /// </summary>
    [Test]
    public void FromInformationalVersion_Should_RecognizeAReleaseVersion()
    {
        var version = ApplicationVersion.FromInformationalVersion("2.0.0");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(version.SemanticVersion, Is.EqualTo("2.0.0"));
            Assert.That(version.BuildMetadata, Is.Null);
            Assert.That(version.IsPreRelease, Is.False);
        }
    }

    /// <summary>
    /// The running build's version is stamped by MinVer, so it is never empty.
    /// </summary>
    [Test]
    public void Current_Should_ReportTheBuildsVersion()
    {
        Assert.That(ApplicationVersion.Current.SemanticVersion, Is.Not.Empty);
    }

    /// <summary>
    /// An assembly without an informational version falls back to its assembly version (major.minor.patch).
    /// </summary>
    [Test]
    public void FromAssembly_Should_FallBackToTheAssemblyVersion()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("NoInformationalVersion") { Version = new Version(3, 1, 4, 1) },
            AssemblyBuilderAccess.Run);

        var version = ApplicationVersion.FromAssembly(assembly);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(version.SemanticVersion, Is.EqualTo("3.1.4"));
            Assert.That(version.InformationalVersion, Is.EqualTo("3.1.4"));
            Assert.That(version.BuildMetadata, Is.Null);
        }
    }

    /// <summary>
    /// An assembly's informational version is used as is, build metadata included.
    /// </summary>
    [Test]
    public void FromAssembly_Should_ReadTheInformationalVersion()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("WithInformationalVersion") { Version = new Version(9, 9, 9, 9) },
            AssemblyBuilderAccess.Run,
            [new CustomAttributeBuilder(
                typeof(AssemblyInformationalVersionAttribute).GetConstructor([typeof(string)])!,
                ["1.2.3-rc.1+abc123"])]);

        var version = ApplicationVersion.FromAssembly(assembly);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(version.SemanticVersion, Is.EqualTo("1.2.3-rc.1"));
            Assert.That(version.BuildMetadata, Is.EqualTo("abc123"));
        }
    }

    /// <summary>
    /// A version with an empty build-metadata section keeps the semantic version and has empty metadata.
    /// </summary>
    [Test]
    public void FromInformationalVersion_Should_HandleATrailingPlus()
    {
        var version = ApplicationVersion.FromInformationalVersion("1.0.0+");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(version.SemanticVersion, Is.EqualTo("1.0.0"));
            Assert.That(version.BuildMetadata, Is.Empty);
        }
    }

    /// <summary>
    /// Missing input is rejected rather than turned into an empty version.
    /// </summary>
    [Test]
    public void Factories_Should_RejectMissingInput()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(() => ApplicationVersion.FromAssembly(null!), Throws.ArgumentNullException);
            Assert.That(() => ApplicationVersion.FromInformationalVersion(null!), Throws.ArgumentNullException);
            Assert.That(() => ApplicationVersion.FromInformationalVersion("  "), Throws.ArgumentException);
        }
    }
}
#endif
