using JetBrains.Annotations;
using Prism.Metadata.BoundTree;
using Prism.Metadata.BoundTree.Serialized;

namespace Prism.Metadata.Serialization;

[MustDisposeResource]
internal sealed class LooseExpressionHeapBuilder()
    : SerializedHeapBuilder<LooseExpressionHandle, MetadataExpression>(
        LooseExpressionHeapMetadata.HandleShift
    );

internal static class LooseExpressionHeapMetadata
{
    public const int HandleShift = 1;
}
