using System.Reflection;
using System.Runtime.CompilerServices;
using JetBrains.Annotations;

namespace Hypercube.Utilities.Extensions;

/// <summary>
/// This static class provides extension methods for the <see cref="Type"/> class, 
/// enabling easier manipulation and inspection of types in a reflective context.
/// It includes methods for checking type properties, retrieving fields, and exploring the class hierarchy.
/// </summary>
[PublicAPI]
public static class TypeExtension
{
    /// <summary>
    /// A constant for retrieving fields that are accessible (including non-public), instance-level, declared in the type itself, and public.
    /// </summary>
    public const BindingFlags AccessibleInstanceFields = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly | BindingFlags.Public;

    /// <param name="type">The type to check.</param>
    extension(Type type)
    {
        public object? Default
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => type.IsValueType ? Activator.CreateInstance(type) : null;
        }

        public TypeCode TypeCode
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Type.GetTypeCode(type);
        }

        /// <summary>
        /// Checks if the type is a static class.
        /// </summary>
        /// <returns>True if the type is static, false otherwise.</returns>
        public bool Static
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => type is { IsAbstract: true, IsSealed: true };
        }
        
        /// <summary>
        /// Checks if the type is executable, meaning it is neither abstract nor an interface.
        /// </summary>
        /// <returns>True if the type is executable (not abstract or interface), false otherwise.</returns>
        public bool Executable
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => type is { IsAbstract: false, IsInterface: false } || type.Static;
        }

        /// <summary>
        /// Checks if the type is abstract or an interface.
        /// </summary>
        /// <returns>True if the type is abstract or an interface, false otherwise.</returns>
        public bool Abstract
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (type.IsAbstract || type.IsInterface) && !type.Static;
        }

        /// <summary>
        /// Retrieves all fields of the type, including private, readonly, and inherited fields, 
        /// based on the specified <see cref="BindingFlags"/>.
        /// </summary>
        /// <param name="bindingFlags">The flags that control which fields are retrieved, default is <see cref="AccessibleInstanceFields"/>.</param>
        /// <returns>An IEnumerable of <see cref="FieldInfo"/> representing the fields.</returns>
        public IEnumerable<FieldInfo> GetAllFields(BindingFlags bindingFlags = AccessibleInstanceFields) =>
            GetClassHierarchy(type).SelectMany(p => p.GetFields(bindingFlags));

        /// <summary>
        /// Gets the class hierarchy starting from the given type.
        /// </summary>
        /// <returns>An IEnumerable of <see cref="Type"/> representing the type and its base classes.</returns>
        public IEnumerable<Type> GetClassHierarchy()
        {
            yield return type;

            while (type.BaseType is not null)
            {
                type = type.BaseType;
                yield return type;
            }
        }
    }
}