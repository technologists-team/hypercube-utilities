using Hypercube.Utilities.Dependencies;
using Hypercube.Utilities.Dependencies.Exceptions;

namespace Hypercube.Utilities.UnitTests.Dependencies;

[TestFixture(false)]
[TestFixture(true)]
public sealed class ConstructorSelectionTests(bool instantiate)
{
    private T Create<T>(IDependenciesContainer services) =>
        instantiate ? services.Instantiate<T>() : services.Resolve<T>();

    [Test]
    public void ChoosesLongestApplicableOverloadUsingCurrentRegistrations()
    {
        var parent = new DependenciesContainer();
        var services = new DependenciesContainer(parent);
        services.Register<Overloaded>(DependencyLifetime.Transient);
        var calls = 0;
        parent.Register<Marker>(_ =>
        {
            calls++;
            return new Marker();
        }, DependencyLifetime.Transient);

        Assert.That(Create<Overloaded>(services).Value, Is.Null);
        Assert.That(calls, Is.Zero);
        services.RegisterSingleton<string>("local");
        Assert.That(Create<Overloaded>(services).Value, Is.EqualTo("local"));
        Assert.That(calls, Is.EqualTo(1));
    }

    [Test]
    public void UsesDeclaredDefaultsUnlessAnArgumentIsRegistered()
    {
        var services = new DependenciesContainer();
        services.Register<Defaults>(DependencyLifetime.Transient);
        var result = Create<Defaults>(services);
        Assert.That(result.Services, Is.SameAs(services));
        Assert.That(result.Label, Is.Null);
        Assert.That(result.Count, Is.EqualTo(7));

        services.RegisterSingleton<int>(23);
        Assert.That(Create<Defaults>(services).Count, Is.EqualTo(23));
    }

    [Test]
    public void ReportsTiedSignaturesWithoutRunningFactories()
    {
        var services = new DependenciesContainer();
        services.Register<Tied>();
        services.Register<string>(_ => throw new AssertionException("Unexpected string activation."));
        services.Register<Marker>(_ => throw new AssertionException("Unexpected marker activation."));
        var error = Assert.Throws<InvalidRegistrationException>(() => Create<Tied>(services));
        Assert.That(error!.Message, Does.Contain(nameof(Marker)).And.Contain(nameof(String)));
    }

    [Test]
    public void PropagatesFailuresFromTheSelectedDependency()
    {
        var services = new DependenciesContainer();
        services.Register<Overloaded>();
        services.RegisterSingleton<string>("available");
        services.Register<Marker>(container =>
        {
            container.Resolve<Missing>();
            return new Marker();
        });
        var error = Assert.Throws<TypeNotRegisteredException>(() => Create<Overloaded>(services));
        Assert.That(error!.Type, Is.EqualTo(typeof(Missing)));
    }

    [Test]
    public void RejectsOverloadsWithNoApplicableSignature()
    {
        var services = new DependenciesContainer();
        services.Register<Tied>();
        Assert.Throws<InvalidRegistrationException>(() => Create<Tied>(services));
    }

    private sealed class Marker;
    private sealed class Missing;

    private sealed class Overloaded
    {
        public string? Value { get; }
        private Overloaded() { }
        internal Overloaded(Marker marker, string value) => Value = value;
    }

    private sealed class Defaults(IDependenciesContainer services, string? label = null, int count = 7)
    {
        public IDependenciesContainer Services { get; } = services;
        public string? Label { get; } = label;
        public int Count { get; } = count;
    }

    private sealed class Tied
    {
        public Tied(string value) { }
        public Tied(Marker marker) { }
    }
}
