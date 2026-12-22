using Hypercube.Utilities.Dependencies.Exceptions;

namespace Hypercube.Utilities.Dependencies;

/// <summary>
/// Implements an IoC (Inversion of Control) container for dependency injection.
/// </summary>
/// <remarks>
/// <para>
/// If a dependency is registered in this container with a type already declared in the parent container,
/// this will override it. When resolving the dependency, the value from this container will be returned.
/// </para>
/// <para>
/// For type registrations and direct instantiation, the container selects the longest instance constructor
/// whose parameters have registrations or declared defaults. Equally long applicable constructors are ambiguous.
/// A registered argument takes precedence over its default.
/// </para>
/// </remarks>
/// <seealso cref="DependencyAttribute"/>
public interface IDependenciesContainer
{
    #region Register
    
    /// <summary>
    /// Registers a type for dependency injection using itself as the implementation.
    /// </summary>
    /// <typeparam name="T">The type to register.</typeparam>
    /// <param name="lifetime">The lifetime of the registered dependency.</param>
    void Register<T>(DependencyLifetime lifetime = DependencyLifetime.Singleton);

    /// <summary>
    /// Registers a type for dependency injection using itself as the implementation.
    /// </summary>
    /// <param name="type">The type to register.</param>
    /// <param name="lifetime">The lifetime of the registered dependency.</param>
    void Register(Type type, DependencyLifetime lifetime = DependencyLifetime.Singleton);

    /// <summary>
    /// Registers a type and its implementation for dependency injection.
    /// </summary>
    /// <typeparam name="TType">The service type to register.</typeparam>
    /// <typeparam name="TImpl">The implementation type of the service.</typeparam>
    /// <param name="lifetime">The lifetime of the registered dependency.</param>
    void Register<TType, TImpl>(DependencyLifetime lifetime = DependencyLifetime.Singleton);

    /// <summary>
    /// Registers a type with a specific implementation for dependency injection.
    /// </summary>
    /// <param name="type">The service type to register.</param>
    /// <param name="implementation">The implementation type of the service.</param>
    /// <param name="lifetime">The lifetime of the registered dependency.</param>
    void Register(Type type, Type implementation, DependencyLifetime lifetime = DependencyLifetime.Singleton);

    /// <summary>
    /// Registers a factory method for creating an instance of a type.
    /// </summary>
    /// <typeparam name="T">The service type to register.</typeparam>
    /// <param name="factory">The factory method used to create an instance of the service.</param>
    /// <param name="lifetime">The lifetime of the registered dependency.</param>
    void Register<T>(Func<IDependenciesContainer, T> factory, DependencyLifetime lifetime = DependencyLifetime.Singleton);

    /// <summary>
    /// Registers a factory method for creating an instance of a type.
    /// </summary>
    /// <typeparam name="T">The service type to register.</typeparam>
    /// <param name="factory">The factory method used to create an instance of the service.</param>
    /// <param name="lifetime">The lifetime of the registered dependency.</param>
    void Register<T>(Func<IDependenciesContainer, object?, T> factory, DependencyLifetime lifetime = DependencyLifetime.Singleton);
    
    /// <summary>
    /// Registers a factory method for creating an instance of a type.
    /// </summary>
    /// <param name="type">The service type to register.</param>
    /// <param name="factory">The factory delegate used to create an instance of the service.</param>
    /// <param name="lifetime">The lifetime of the registered dependency.</param>
    void Register(Type type, DependencyFactory factory, DependencyLifetime lifetime = DependencyLifetime.Singleton);

    /// <summary>
    /// Registers a specific instance of a type for dependency injection.
    /// </summary>
    /// <param name="type">The service type to register.</param>
    /// <param name="instance">The instance to bind to the service type.</param>
    void RegisterSingleton(Type type, object instance);

    /// <summary>
    /// Registers a specific instance of a type for dependency injection.
    /// </summary>
    /// <typeparam name="T">The service type to register.</typeparam>
    /// <param name="instance">The instance to bind to the service type.</param>
    void RegisterSingleton<T>(object instance);

    #endregion

    #region Resolve

    /// <summary>
    /// Checks whether the type is provided by this container or a parent without invoking its factory.
    /// Includes the container itself.
    /// </summary>
    bool IsRegistered(Type type);

    /// <summary>
    /// Resolves a type to its registered instance or creates a new instance.
    /// </summary>
    /// <typeparam name="T">The type to resolve.</typeparam>
    /// <returns>The resolved instance.</returns>
    T Resolve<T>(object? context = null);

    /// <summary>
    /// Resolves a type to its registered instance or creates a new instance.
    /// </summary>
    /// <param name="type">The type to resolve.</param>
    /// <param name="context"></param>
    /// <returns>The resolved instance.</returns>
    /// <exception cref="CircularDependencyException">Thrown if circular dependencies are detected.</exception>
    /// <exception cref="TypeNotRegisteredException">Thrown if the type is not registered.</exception>
    object Resolve(Type type, object? context = null);

    /// <summary>
    /// Resolves all registered types that have not yet been resolved.
    /// </summary>
    /// <remarks>
    /// Completely ignores <see cref="DependencyLifetime.Transient"/> dependencies.
    /// </remarks>
    List<object> ResolveAll();
    
    #endregion

    #region Inject

    /// <summary>
    /// Injects dependencies into the fields of an existing object.
    /// </summary>
    /// <param name="instance">The object to inject dependencies into.</param>
    void Inject(object instance);

    #endregion
    
    #region Instantiate

    /// <summary>
    /// Instantiates a specific type by resolving its constructor and dependencies.
    /// </summary>
    /// <typeparam name="T">The type to instantiate.</typeparam>
    /// <returns>The instantiated object of type <typeparamref name="T"/>.</returns>
    /// <remarks>
    /// This method resolves the constructor of the specified type <typeparamref name="T"/> and 
    /// injects its dependencies automatically. If the constructor has parameters, they will be resolved 
    /// from the container. If no constructor parameters are required, the type will be instantiated directly.
    /// </remarks>
    T Instantiate<T>();

    /// <summary>
    /// Instantiates a specific type by resolving its constructor and dependencies.
    /// </summary>
    /// <param name="type">The type to instantiate.</param>
    /// <returns>The instantiated object of the specified <paramref name="type"/>.</returns>
    /// <remarks>
    /// This method resolves the constructor of the specified type and injects its dependencies automatically. 
    /// If the constructor has parameters, they will be resolved from the container. If no constructor parameters 
    /// are required, the type will be instantiated directly. This method is used for generic instantiation.
    /// </remarks>
    object Instantiate(Type type);
    
    #endregion

    /// <summary>
    /// Clears all registered factories and instances in the container.
    /// </summary>
    public void Clear();
}
