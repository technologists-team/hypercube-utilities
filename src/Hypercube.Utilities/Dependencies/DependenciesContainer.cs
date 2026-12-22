using System.Reflection;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Hypercube.Utilities.Dependencies.Exceptions;
using Hypercube.Utilities.Extensions;
using JetBrains.Annotations;

namespace Hypercube.Utilities.Dependencies;

/// <inheritdoc/>
[PublicAPI]
public class DependenciesContainer : IDependenciesContainer
{
    /// <summary>
    /// Binding flags to identify constructors for dependency injection.
    /// </summary>
    private const BindingFlags ConstructorFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    // A shared object can be reached through multiple consumers, including in child containers.
    private static readonly ConditionalWeakTable<object, ConcurrentDictionary<MethodInfo, byte>> InjectedMethods = new();

    /// <summary>
    /// The parent container for cascading dependency resolution.
    /// </summary>
    private readonly IDependenciesContainer? _parent;

    /// <summary>
    /// A dictionary that stores the registered dependencies by their type.
    /// Each type is associated with a <see cref="DependencyRegistration"/> containing
    /// information about how to resolve and instantiate the dependency, along with its lifetime.
    /// </summary>
    private readonly Dictionary<Type, RegistrationState> _registrations = new();
    
    /// <summary>
    /// Tracks types currently being resolved to detect circular dependencies.
    /// </summary>
    private readonly HashSet<Type> _resolutions = [];

    /// <summary>
    /// Lock object to ensure thread safety.
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="DependenciesContainer"/> class.
    /// </summary>
    /// <param name="parent">An optional parent container for cascading resolution.</param>
    public DependenciesContainer(IDependenciesContainer? parent = null)
    {
        _parent = parent;
    }

    #region Register
    
    /// <inheritdoc/>
    public void Register<T>(DependencyLifetime lifetime = DependencyLifetime.Singleton) =>
        Register(typeof(T), lifetime);

    /// <inheritdoc/>
    public void Register(Type type, DependencyLifetime lifetime = DependencyLifetime.Singleton) =>
        Register(type, type, lifetime);

    /// <inheritdoc/>
    public void Register<TType, TImpl>(DependencyLifetime lifetime = DependencyLifetime.Singleton) =>
        Register(typeof(TType), typeof(TImpl), lifetime);

    /// <inheritdoc/>
    public void Register(Type type, Type implementation, DependencyLifetime lifetime = DependencyLifetime.Singleton)
    {
        var constructors = implementation.GetConstructors(ConstructorFlags);
        if (constructors.Length == 0)
            throw new InvalidRegistrationException($"No instance constructor found for {implementation}.");

        Register(type, (_, _) => CreateInstance(implementation, constructors), lifetime);
    }

    /// <inheritdoc/>
    public void Register<T>(Func<IDependenciesContainer, T> factory, DependencyLifetime lifetime = DependencyLifetime.Singleton) =>
        Register(typeof(T), (container, _) => factory.Invoke(container) ?? throw new InvalidOperationException("Factory method returned null."), lifetime);

    /// <inheritdoc/>
    public void Register<T>(Func<IDependenciesContainer, object?, T> factory, DependencyLifetime lifetime = DependencyLifetime.Singleton) =>
        Register(typeof(T), (container, injected) => factory.Invoke(container, injected) ?? throw new InvalidOperationException("Factory method returned null."), lifetime);

    /// <inheritdoc/>
    public void Register(Type type, DependencyFactory factory, DependencyLifetime lifetime = DependencyLifetime.Singleton)
    {
        lock (_lock)
            _registrations[type] = new RegistrationState(new DependencyRegistration(factory, lifetime));
    }

    /// <inheritdoc/>
    public void RegisterSingleton(Type type, object instance) =>
        Register(type, (_, _) => instance, lifetime: DependencyLifetime.Singleton);

    /// <inheritdoc/>
    public void RegisterSingleton<T>(object instance) =>
        Register(typeof(T), (_, _) => instance, lifetime: DependencyLifetime.Singleton);

    #endregion

    #region Resolve

    /// <inheritdoc/>
    public bool IsRegistered(Type type)
    {
        if (type == typeof(IDependenciesContainer) || type == typeof(DependenciesContainer))
            return true;

        lock (_lock)
            return _registrations.ContainsKey(type) || (_parent?.IsRegistered(type) ?? false);
    }
    
    /// <inheritdoc/>
    public T Resolve<T>(object? context = null) =>
        (T) Resolve(typeof(T), context);

    /// <inheritdoc/>
    public object Resolve(Type type, object? context = null) =>
        ResolveInternal(type, context);

    /// <inheritdoc/>
    public List<object> ResolveAll()
    {
        lock (_lock)
        {
            var result = new List<object>();
            foreach (var (type, state) in _registrations)
            {
                if (state.Registration.Lifetime == DependencyLifetime.Transient || state.Instance is not null)
                    continue;

                result.Add(Resolve(type));
            }
            return result;
        }
    }
    
    #endregion

    #region Inject

    /// <inheritdoc/>
    public void Inject(object instance) =>
        Inject(instance, autoInject: false);

    #endregion

    #region Instantiate
    
    /// <inheritdoc/>
    public T Instantiate<T>() =>
        (T) Instantiate(typeof(T));

    /// <inheritdoc/>
    public object Instantiate(Type type) =>
        CreateInstance(type, type.GetConstructors(ConstructorFlags));

    private object CreateInstance(Type type, ConstructorInfo[] constructors)
    {
        var constructor = SelectConstructor(type, constructors);
        var instance = constructor.Invoke(ResolveArguments(constructor));
        Inject(instance, autoInject: true);
        return instance;
    }

    private ConstructorInfo SelectConstructor(Type type, ConstructorInfo[] constructors)
    {
        if (constructors.Length == 1)
        {
            var missing = constructors[0].GetParameters().FirstOrDefault(p => !p.HasDefaultValue && !IsRegistered(p.ParameterType));
            return missing is not null ? throw new TypeNotRegisteredException(missing.ParameterType) : constructors[0];
        }

        foreach (var group in constructors.GroupBy(c => c.GetParameters().Length).OrderByDescending(g => g.Key))
        {
            var applicable = group.Where(c => c.GetParameters().All(p => p.HasDefaultValue || IsRegistered(p.ParameterType))).ToArray();
            switch (applicable.Length)
            {
                case 1:
                    return applicable[0];
                
                case > 1:
                    var signatures = string.Join("; ", applicable.Select(c => c.ToString()));
                    throw new InvalidRegistrationException($"Ambiguous constructors for {type}: {signatures}. Register an explicit factory.");
            }
        }

        throw new InvalidRegistrationException($"No applicable constructor for {type}.");
    }

    private object?[] ResolveArguments(ConstructorInfo constructor) =>
    [
        .. constructor.GetParameters().Select(p => p.HasDefaultValue && !IsRegistered(p.ParameterType)
            ? p.DefaultValue
            : Resolve(p.ParameterType))
    ];

    #endregion
    
    /// <inheritdoc/>
    public void Clear()
    {
        lock (_lock)
        {
            _registrations.Clear();
            _resolutions.Clear();
        }
    }

    /// <summary>
    /// Injects dependencies into an instance and performs post-injection processing.
    /// </summary>
    /// <param name="instance">The object to inject dependencies into.</param>
    /// <param name="autoInject">Whether to perform automatic injection.</param>
    /// <exception cref="InvalidOperationException">Thrown if the instance is null.</exception>
    private void Inject(object instance, bool autoInject)
    {
        const BindingFlags binding = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        
        if (instance is null)
            throw new InvalidOperationException("Instance cannot be null.");

        var type = instance.GetType();
        var injected = 0;

        foreach (var field in type.GetAllFields(binding))
        {
            if (field.GetCustomAttribute<DependencyAttribute>() is not { } dependency)
                continue;

            if (field.GetValue(instance) is not null)
                continue;
            
            var value = LocalResolve(field.FieldType, dependency);
            if (value is null)
                continue;

            field.SetValue(instance, value);
            injected++;
        }

        foreach (var property in type.GetProperties(binding))
        {
            if (property.GetCustomAttribute<DependencyAttribute>() is not { } dependency)
                continue;

            if (!property.CanWrite)
                continue;

            if (property.GetValue(instance) is not null)
                continue;
            
            var value = LocalResolve(property.PropertyType, dependency);
            if (value is null)
                continue;

            property.SetValue(instance, value);
            injected++;
        }

        foreach (var method in type.GetMethods(binding))
        {
            if (method.GetCustomAttribute<DependencyAttribute>() is not { } dependency)
                continue;

            var invoked = InjectedMethods.GetOrCreateValue(instance);
            if (autoInject && invoked.ContainsKey(method))
                continue;

            var parameters = method.GetParameters();
            var parametersResolved = parameters
                .Select(param => LocalResolve(param.ParameterType, dependency))
                .ToArray();
            
            if (dependency.Optional && parametersResolved.Any(value => value is null))
                continue;
            
            var firstCall = invoked.TryAdd(method, 0);
            if (autoInject && !firstCall)
                continue;
            
            try
            {
                method.Invoke(instance, parametersResolved);
                injected++;
            }
            catch
            {
                if (firstCall)
                    invoked.TryRemove(method, out _);
                
                throw;
            }
        }
        
        if (instance is IPostInject postInject && injected > 0)
            postInject.OnPostInject();
        
        return;

        object? LocalResolve(Type localType, DependencyAttribute dependency)
        {
            object resolved;
            
            try
            {
                resolved = ResolveInternal(localType, instance);
            }
            catch (TypeNotRegisteredException error) when (dependency.Optional && error.Type == localType)
            {
                return null;
            }

            if (autoInject)
                Inject(resolved, autoInject: true);
            
            return resolved;
        }
    }

    private object ResolveInternal(Type type, object? injected)
    {
        lock (_lock)
        {
            if (!_resolutions.Add(type))
                throw new CircularDependencyException(type);

            try
            {
                if (type == typeof(IDependenciesContainer) || type == typeof(DependenciesContainer))
                    return this;

                if (!_registrations.TryGetValue(type, out var state))
                    return _parent is not null
                        ? _parent.Resolve(type, injected)
                        : throw new TypeNotRegisteredException(type);
                
                if (state.Instance is not null)
                    return state.Instance;

                var instance = state.Registration.Factory(this, injected);
                if (state.Registration.Lifetime == DependencyLifetime.Singleton)
                    state.Instance = instance;
                
                return instance;
            }
            finally
            {
                _resolutions.Remove(type);
            }
        }
    }
    
    private sealed class RegistrationState(DependencyRegistration registration)
    {
        public DependencyRegistration Registration { get; } = registration;
        public object? Instance { get; set; }
    }
}
