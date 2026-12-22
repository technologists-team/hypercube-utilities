using JetBrains.Annotations;

namespace Hypercube.Utilities.Configuration;

[PublicAPI]
[AttributeUsage(AttributeTargets.Class)]
public sealed class ConfigAttribute(string fileName) : Attribute
{
    public readonly string FileName = fileName;
}
