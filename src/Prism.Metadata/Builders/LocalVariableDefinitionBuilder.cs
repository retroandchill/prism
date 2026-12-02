using Prism.Metadata.Symbols;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Builders;

public sealed class LocalVariableDefinitionBuilder
{
    internal LocalVariableDefinitionBuilder(
        LocalVariableHandle handle,
        string name,
        TypeDescriptorBuilder type,
        FunctionDefinitionBuilder builder
    )
    {
        Handle = handle;
        Name = name;
        Type = type;
        Function = builder;
    }

    public LocalVariableHandle Handle { get; }

    public string Name { get; }

    public TypeDescriptorBuilder Type { get; }

    public FunctionDefinitionBuilder Function { get; }

    public LocalVariableDefinition ToDefinition(IReferenceHandler handler)
    {
        return LocalVariableDefinition.Mapper.Map(this, handler);
    }
}
