namespace Prism.References;

public interface IReferenceResolver
{
    string ResolveReferencePath(AssemblyIdentity identity, ReadOnlySpan<string> additionalSearchPaths = default);
}
