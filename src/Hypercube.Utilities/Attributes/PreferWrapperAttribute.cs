using JetBrains.Annotations;

namespace Hypercube.Utilities.Attributes;

/// <summary>
/// Marks a wrapper for calls through a property on the current instance of a derived type.
/// </summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public sealed class PreferWrapperAttribute(string receiverProperty, Type methodType, string methodName) : Attribute
{
    public string ReceiverProperty { get; } = receiverProperty;
    public Type MethodType { get; } = methodType;
    public string MethodName { get; } = methodName;
}
