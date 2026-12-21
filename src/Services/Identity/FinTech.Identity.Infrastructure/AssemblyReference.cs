using System.Reflection;

namespace FinTech.Identity.Infrastructure;

/// <summary>
/// Stable handle to this assembly for scanning (handlers, validators, EF configurations)
/// and for architecture tests.
/// </summary>
public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
