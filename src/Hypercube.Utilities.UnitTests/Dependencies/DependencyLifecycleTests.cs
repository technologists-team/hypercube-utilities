using Hypercube.Utilities.Dependencies;

namespace Hypercube.Utilities.UnitTests.Dependencies;

[TestFixture]
public sealed class DependencyLifecycleTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void ConstructorFinishesBeforeMemberInjectionAndPostInject(bool instantiate)
    {
        var services = new DependenciesContainer();
        var marker = new Marker();
        services.RegisterSingleton<Marker>(marker);
        services.Register<Ordered>();

        var result = instantiate ? services.Instantiate<Ordered>() : services.Resolve<Ordered>();
        Assert.That(result.ConstructedAtCallback, Is.True);
        Assert.That(result.Value, Is.SameAs(marker));
        Assert.That(result.ValueAtCallback, Is.SameAs(marker));
    }

    [Test]
    public void MethodOnlyInjectionCallsPostInjectAfterSuccessfulInvocation()
    {
        var services = new DependenciesContainer();
        services.Register<Marker>();
        var target = new MethodOnly();

        services.Inject(target);
        Assert.That(target.Events, Is.EqualTo(new[] { "injected", "ready" }));
    }

    [Test]
    public void SkippedOptionalMethodDoesNotCallPostInject()
    {
        var services = new DependenciesContainer();
        var target = new MethodOnly();

        services.Inject(target);
        Assert.That(target.Events, Is.Empty);
    }

    [Test]
    public void ResolvingTwoConsumersInitializesSharedDependencyOnce()
    {
        var services = new DependenciesContainer();
        services.Register<Marker>();
        services.Register<MethodOnly>();
        var first = services.Instantiate<Consumer>();
        var second = services.Instantiate<Consumer>();

        Assert.That(first.Dependency, Is.SameAs(second.Dependency));
        Assert.That(first.Dependency!.Events, Is.EqualTo(new[] { "injected", "ready" }));
    }

    [Test]
    public void ReplacingCachedSingletonUsesTheNewRegistrationAndLifetime()
    {
        var services = new DependenciesContainer();
        services.Register<Marker>();
        var first = services.Resolve<Marker>();
        var replacement = new Marker();
        services.RegisterSingleton<Marker>(replacement);
        Assert.That(services.ResolveAll(), Does.Contain(replacement));
        Assert.That(services.Resolve<Marker>(), Is.SameAs(replacement));

        services.Register<Marker>(DependencyLifetime.Transient);
        var transient = services.Resolve<Marker>();
        Assert.That(transient, Is.Not.SameAs(first));
        Assert.That(transient, Is.Not.SameAs(replacement));
        Assert.That(services.Resolve<Marker>(), Is.Not.SameAs(transient));
    }

    [Test]
    public void ReplacingRegistrationDuringActivationDoesNotCacheSupersededInstance()
    {
        var services = new DependenciesContainer();
        var replacement = new Marker();
        services.Register<Marker>(container =>
        {
            container.RegisterSingleton<Marker>(replacement);
            return new Marker();
        });

        Assert.That(services.Resolve<Marker>(), Is.Not.SameAs(replacement));
        Assert.That(services.Resolve<Marker>(), Is.SameAs(replacement));
    }

    [Test]
    public void AncestorFactoryReceivesOriginalMemberInjectionTarget()
    {
        var parent = new DependenciesContainer();
        var leaf = new DependenciesContainer(new DependenciesContainer(parent));
        var consumer = new Consumer();
        parent.Register<MethodOnly>((owner, target) =>
        {
            Assert.That(owner, Is.SameAs(parent));
            Assert.That(target, Is.SameAs(consumer));
            return new MethodOnly();
        });

        leaf.Inject(consumer);
        Assert.That(consumer.Dependency, Is.Not.Null);
    }

    private sealed class Marker;

    private sealed class Ordered : IPostInject
    {
        private readonly bool _constructed;
        [Dependency] public Marker? Value { get; private set; }
        public bool ConstructedAtCallback { get; private set; }
        public Marker? ValueAtCallback { get; private set; }

        public Ordered()
        {
            Value = null;
            _constructed = true;
        }

        public void OnPostInject()
        {
            ConstructedAtCallback = _constructed;
            ValueAtCallback = Value;
        }
    }

    private sealed class MethodOnly : IPostInject
    {
        public List<string> Events { get; } = [];

        [Dependency(Optional = true)]
        private void Initialize(Marker marker) => Events.Add("injected");

        public void OnPostInject() => Events.Add("ready");
    }

    private sealed class Consumer
    {
        [Dependency] public MethodOnly? Dependency { get; private set; }
    }
}
