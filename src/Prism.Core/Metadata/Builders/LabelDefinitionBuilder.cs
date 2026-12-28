using Prism.Metadata.Symbols;

namespace Prism.Metadata.Builders;

public sealed class LabelDefinitionBuilder
{
    internal LabelDefinitionBuilder(LabelHandle handle, string name, FunctionDefinitionBuilder function)
    {
        Handle = handle;
        Name = name;
        Function = function;
    }

    public LabelHandle Handle { get; }

    public string Name { get; }

    public FunctionDefinitionBuilder Function { get; }
}
