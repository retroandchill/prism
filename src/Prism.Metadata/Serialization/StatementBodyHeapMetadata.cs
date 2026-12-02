using JetBrains.Annotations;
using Prism.Metadata.BoundTree.Serialized;

namespace Prism.Metadata.Serialization;

[MustDisposeResource]
internal sealed class StatementBodyHeapBuilder()
    : SerializedHeapBuilder<StatementBodyHandle, MetadataStatementEntry>(StatementBodyHeapMetadata.HandleShift);

internal static class StatementBodyHeapMetadata
{
    public const int HandleShift = 1;
}
