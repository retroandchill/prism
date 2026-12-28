// @file GenericParameterDefinition.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Prism.Metadata.Builders;
using Prism.Metadata.Serialization;
using Riok.Mapperly.Abstractions;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Symbols;

public readonly union GenericContainerDefinition(FunctionDefinition, TypeDefinition)
{
    public GenericContainerDefHandle Handle =>
        this switch
        {
            FunctionDefinition definition => definition.Handle,
            TypeDefinition typeDefinition => typeDefinition.Handle,
        };
}

public interface IGenericContainerDefinition
{
    ImmutableArray<GenericParameterDefinition> GenericParameters { get; }
}

public closed partial class GenericParameterDefinition : IAttributeHolderDefinition
{
    private protected MetadataReader? MetadataReader { get; }

    public GenericParameterHandle Handle => GetHandle();

    private protected GenericParameterDefinition(
        string name,
        int ordinal,
        GenericContainerDefHandle parent,
        MetadataReader reader
    )
    {
        Name = name;
        Ordinal = ordinal;
        ParentHandle = parent;
        MetadataReader = reader;
    }

    protected GenericParameterDefinition(string name, int ordinal)
    {
        Name = name;
        Ordinal = ordinal;
    }

    public string Name { get; }

    public int Ordinal { get; }

    public GenericContainerDefHandle ParentHandle { get; private set; }

    public GenericContainerDefinition Parent
    {
        get;
        protected set
        {
            field = value;
            ParentHandle = value.Handle;
        }
    }

    protected abstract GenericParameterHandle GetHandle();

    public ImmutableArray<CustomAttributeDefinition> CustomAttributes { get; protected set; }

    [Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseReferenceHandling = true)]
    [UseStaticMapper(typeof(TypeParameterDefinition.Mapper))]
    [UseStaticMapper(typeof(ConstantParameterDefinition.Mapper))]
    internal static partial class Mapper
    {
        [MapDerivedType<TypeParameterDefinitionBuilder, TypeParameterDefinition>]
        [MapDerivedType<ConstantParameterDefinitionBuilder, ConstantParameterDefinition>]
        public static partial GenericParameterDefinition Map(
            GenericParameterDefinitionBuilder builder,
            [ReferenceHandler] IReferenceHandler referenceHandler
        );

        public static GenericContainerDefinition Map(
            GenericContainerDefinitionBuilder builder,
            [ReferenceHandler] IReferenceHandler referenceHandler
        )
        {
            return builder switch
            {
                FunctionDefinitionBuilder function => function.ToDefinition(referenceHandler),
                TypeDefinitionBuilder type => type.ToDefinition(referenceHandler),
            };
        }
    }
}
