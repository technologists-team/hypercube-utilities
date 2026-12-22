using JetBrains.Annotations;

namespace Hypercube.Utilities;

[Flags]
[PublicAPI]
public enum Permissions
{
    None    = 0,
    Read    = 1 << 0,
    Write   = 1 << 1,
    Execute = 1 << 2,
    
    /// <summary>
    /// Allows assigning a member in an object initializer when creating an instance.
    /// </summary>
    Init    = 1 << 3,

    ReadWrite        = Read  | Write,
    ReadExecute      = Read  | Execute,
    WriteExecute     = Write | Execute,
    ReadWriteExecute = Read  | Write | Execute,
    
    All = Read | Write | Execute | Init
}
