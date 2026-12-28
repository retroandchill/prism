// @file GeneratedMembers.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text;
using Prism.BoundTree;
using Prism.Codegen;
using Prism.Configuration;
using Prism.Semantic.Constants;
using Prism.Symbols;
using Prism.Syntax;
using ZLinq;
using CharacterConstant = Prism.Semantic.Constants.CharacterConstant;
using FloatConstant = Prism.Semantic.Constants.FloatConstant;
using IntegerConstant = Prism.Semantic.Constants.IntegerConstant;

namespace Prism;

internal static class GeneratedMembers
{
    public static BoundBlock SynthesizeDefaultConstructor(
        NamedTypeSymbol type,
        Compilation compilation,
        CancellationToken cancellationToken
    )
    {
        ImmutableArray<BoundExpression>.Builder? builder = null;

        var hasErrors = false;

        var typeSyntax = type.DeclaringSyntaxReferences[0].Syntax;
        foreach (var member in type.Fields.AsValueEnumerable().Where(v => v.IsInstance))
        {
            var declaringSyntax = GetDeclaringSyntax(member);

            cancellationToken.ThrowIfCancellationRequested();
            builder ??= ImmutableArray.CreateBuilder<BoundExpression>();

            var initializer = member.GetBoundInitializer(cancellationToken);
            hasErrors |= initializer.HasErrors;

            var reference = new BoundVariableAccess(compilation, declaringSyntax, member);
            if (initializer.Initializer is null && !member.Type.IsDefaultConstructible)
                continue;

            var initialValue = initializer.Initializer ?? GetDefaultValue(compilation, declaringSyntax, member.Type);
            var assignment = new BoundAssignmentOperation(
                compilation,
                declaringSyntax,
                reference,
                initialValue,
                AssignmentOperation.Simple
            );
            builder.Add(assignment);
        }

        if (builder is null)
        {
            return new BoundBlock(compilation, typeSyntax, []);
        }

        var mutableReference = compilation.CreateReferenceTypeSymbol(type, true);
        var thisReference = new BoundThisExpression(compilation, typeSyntax, mutableReference);
        var dereferencedThis = new BoundDereference(compilation, typeSyntax, thisReference, type, true);

        var initStatement = new BoundInitStatement(
            compilation,
            typeSyntax,
            dereferencedThis,
            builder.DrainToImmutable()
        );

        return new BoundBlock(compilation, typeSyntax, [initStatement]) { HasErrors = hasErrors };

        static SyntaxNode GetDeclaringSyntax(VariableSymbol member)
        {
            return member.AssociatedSymbol?.DeclaringSyntaxReferences[0].Syntax
                ?? member.DeclaringSyntaxReferences[0].Syntax;
        }
    }

    public static BoundBlock SynthesizeDefaultDestructor(NamedTypeSymbol type, Compilation compilation)
    {
        var typeSyntax = type.DeclaringSyntaxReferences[0].Syntax;
        return new BoundBlock(compilation, typeSyntax, []);
    }

    private static BoundExpression GetDefaultValue(Compilation compilation, SyntaxNode syntax, TypeSymbol type)
    {
        return type switch
        {
            NullableTypeSymbol => new BoundLiteral(compilation, syntax, type, new NullConstant()),
            ArrayTypeSymbol array => GetDefaultForArrayType(compilation, syntax, array),
            _ => GetDefaultForSpecialType(compilation, syntax, type),
        };
    }

    private static BoundCollectionExpression GetDefaultForArrayType(
        Compilation compilation,
        SyntaxNode syntax,
        ArrayTypeSymbol type
    )
    {
        var size = type.Size is ulong s ? s : throw new InvalidOperationException("Array size is not set.");

        var defaultValue = GetDefaultValue(compilation, syntax, type.ElementType);
        var elements = new BoundExpression[size];
        for (var i = 0UL; i < size; i++)
        {
            elements[i] = defaultValue;
        }

        return new BoundCollectionExpression(
            compilation,
            syntax,
            type,
            ImmutableCollectionsMarshal.AsImmutableArray(elements)
        );
    }

    private static BoundExpression GetDefaultForSpecialType(Compilation compilation, SyntaxNode syntax, TypeSymbol type)
    {
        switch (type.SpecialType)
        {
            case SpecialType.None:
            {
                var defaultCtor = type.GetMembers(CommonNames.Ctor)
                    .AsValueEnumerable()
                    .OfType<FunctionSymbol>()
                    .Single(p => p.Parameters.Length == 0);
                return new BoundNewExpression(compilation, syntax, type, defaultCtor, []);
            }
            case SpecialType.Bool:
                return new BoundLiteral(compilation, syntax, type, false);
            case SpecialType.I8:
                return new BoundLiteral(compilation, syntax, type, new IntegerConstant((sbyte)0));
            case SpecialType.I16:
                return new BoundLiteral(compilation, syntax, type, new IntegerConstant((short)0));
            case SpecialType.I32:
                return new BoundLiteral(compilation, syntax, type, new IntegerConstant(0));
            case SpecialType.I64:
                return new BoundLiteral(compilation, syntax, type, new IntegerConstant(0L));
            case SpecialType.I128:
                return new BoundLiteral(compilation, syntax, type, new IntegerConstant(Int128.Zero));
            case SpecialType.ISize:
                return new BoundLiteral(
                    compilation,
                    syntax,
                    type,
                    compilation.Settings.PointerWidth switch
                    {
                        PointerWidth.X32 => new IntegerConstant(0),
                        PointerWidth.X64 => new IntegerConstant(0L),
                        _ => throw new InvalidOperationException("Invalid pointer width"),
                    }
                );
            case SpecialType.U8:
                return new BoundLiteral(compilation, syntax, type, new IntegerConstant((byte)0));
            case SpecialType.U16:
                return new BoundLiteral(compilation, syntax, type, new IntegerConstant((ushort)0));
            case SpecialType.U32:
                return new BoundLiteral(compilation, syntax, type, new IntegerConstant(0U));
            case SpecialType.U64:
                return new BoundLiteral(compilation, syntax, type, new IntegerConstant(0UL));
            case SpecialType.U128:
                return new BoundLiteral(compilation, syntax, type, new IntegerConstant(UInt128.Zero));
            case SpecialType.USize:
                return new BoundLiteral(
                    compilation,
                    syntax,
                    type,
                    compilation.Settings.PointerWidth switch
                    {
                        PointerWidth.X32 => new IntegerConstant(0U),
                        PointerWidth.X64 => new IntegerConstant(0UL),
                        _ => throw new InvalidOperationException("Invalid pointer width"),
                    }
                );
            case SpecialType.F32:
                return new BoundLiteral(compilation, syntax, type, new FloatConstant(0F));
            case SpecialType.F64:
                return new BoundLiteral(compilation, syntax, type, new FloatConstant(0D));
            case SpecialType.Char:
                return new BoundLiteral(compilation, syntax, type, new CharacterConstant(0));
            case SpecialType.Char16:
                return new BoundLiteral(compilation, syntax, type, new CharacterConstant('\0'));
            case SpecialType.Rune:
                return new BoundLiteral(compilation, syntax, type, new CharacterConstant(new Rune('\0')));
            default:
                throw new InvalidOperationException("Not a default constructible type");
        }
    }

    internal static async ValueTask WriteMetadataFileAsync(
        Compilation compilation,
        string filepath,
        CancellationToken cancellationToken
    )
    {
        var emitter = new MetadataEmitter(compilation);
        var fileName = Path.Combine(filepath, $"{compilation.AssemblyName}.prlib");
        await emitter.EmitAsync(fileName, cancellationToken);
    }
}
