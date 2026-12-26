using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Prism.Diagnostics;
using Prism.Syntax.Green;
using Prism.Utils;
using Singulink.Enums;

namespace Prism.Syntax.Parser;

internal sealed class LanguageParser(string text) : SyntaxParser(text)
{
    private readonly struct NamespaceBodyBuilder()
    {
        public readonly GreenSyntaxList<GreenUsingDirective>.Builder Usings = new();
        public readonly GreenSyntaxList<GreenDeclaration>.Builder Members = new();
    }

    private enum PostSkipAction
    {
        Continue,
        Abort,
    }

    private delegate PostSkipAction SkipBadTokens<TNode>(
        LanguageParser parser,
        ref GreenToken openToken,
        GreenSeparatedList<TNode>.Builder builder,
        SyntaxKind expectedKind,
        ReadOnlySpan<SyntaxKind> closeTokenKinds
    )
        where TNode : GreenNode;

    [Flags]
    private enum TerminatorState
    {
        EndOfFile = 0,
        IsNamespaceMemberStartOrStop = 1 << 1,
        IsAttributeTerminator = 1 << 2,
        IsPossibleMemberStartOrStop = 1 << 3,
        IsEndOfParameterList = 1 << 4,
        IsEndOfGenericArgumentList = 1 << 5,
        IsEndOfGenericParameterList = 1 << 6,
    }

    private const int LastTerminatorState = (int)TerminatorState.IsEndOfGenericParameterList;

    private readonly ref struct TerminatorStateScope(LanguageParser parser, TerminatorState oldState) : IDisposable
    {
        public void Dispose()
        {
            parser._terminatorState = oldState;
        }
    }

    private TerminatorState _terminatorState = TerminatorState.EndOfFile;

    [Flags]
    private enum NameOptions
    {
        None = 0,
        InExpression = 1 << 0,
        InGenericArgumentList = 1 << 1,
        PossiblePattern = 1 << 2,
        AfterIs = 1 << 3,
        DefinitePattern = 1 << 4,
        AfterTupleComma = 1 << 5,
        FirstElementOfPossibleTupleLiteral = 1 << 6,
    }

    private enum ScanGenericArgumentListResult : byte
    {
        DefinitelyNo,
        MaybeYes,
        DefinitelyYes,
    }

    private enum ScanGenericKind
    {
        /// <summary>
        /// Definitely not a type
        /// </summary>
        NotValid,

        /// <summary>
        /// Is a literal or a complex expression preceeded by the expr keyword
        /// </summary>
        ConstantExpression,

        /// <summary>
        /// Definitely a type name: either via a predefined type name (i32, str, etc.) or an unsized array type
        /// (ending with []), or a reference type (ending with mut& or 3 or more &amp;s);
        /// </summary>
        MustBeType,

        /// <summary>
        /// Might be a generic (qualified) type name or a function name
        /// </summary>
        GenericTypeOrFunction,

        /// <summary>
        /// Might be a generic (qualified) type name or a function name
        /// </summary>
        GenericTypeOrExpression,

        /// <summary>
        /// Might be a non-generic type name or an expression
        /// </summary>
        NonGenericTypeOrExpression,

        /// <summary>
        /// Nullable type (ending with ?)
        /// </summary>
        NullableType,

        /// <summary>
        /// Might be a reference type or either a bitwise
        /// </summary>
        ReferenceOrAnd,
    }

    private readonly record struct ScanGenericListResult(ScanGenericKind Kind, bool DefinitelyTypeArgumentList);

    [Flags]
    private enum SpecialContext
    {
        None = 0,
        PropertyAccessor = 1 << 0,
    }

    private SpecialContext _specialContext;

    private bool IsParsingPropertyAccessor => _specialContext.HasFlag(SpecialContext.PropertyAccessor);

    private ContextualScope EnterContextualScope(SpecialContext context)
    {
        return new ContextualScope(this, context);
    }

    private PostSkipAction SkipBadSeparatedListTokensWithExpectedKind<T, TNode>(
        ref T startToken,
        GreenSeparatedList<TNode>.Builder list,
        Func<LanguageParser, bool> isNotExpectedFunction,
        Func<LanguageParser, ReadOnlySpan<SyntaxKind>, bool> abortFunction,
        SyntaxKind expected,
        ReadOnlySpan<SyntaxKind> closeKinds = default
    )
        where T : GreenNode
        where TNode : GreenNode
    {
        var (action, trailingTrivia) = SkipBadListTokensWithExpectedKindHelper(
            list.UnderlyingBuilder,
            isNotExpectedFunction,
            abortFunction,
            expected,
            closeKinds
        );
        if (trailingTrivia is not null)
        {
            startToken = AddTrailingSkippedSyntax(startToken, trailingTrivia);
        }

        return action;
    }

    private (PostSkipAction, GreenNode?) SkipBadTokensWithExpectedKind(
        Func<LanguageParser, bool> isNotExpected,
        Func<LanguageParser, ReadOnlySpan<SyntaxKind>, bool> abort,
        SyntaxKind expected,
        ReadOnlySpan<SyntaxKind> closeKinds
    )
    {
        var nodes = GreenSyntaxList.CreateBuilder<GreenNode>();
        var first = true;
        var action = PostSkipAction.Continue;
        while (isNotExpected(this))
        {
            if (abort(this, closeKinds) || IsTerminator())
            {
                action = PostSkipAction.Abort;
                break;
            }

            var token = (first && !CurrentToken.ContainsDiagnostics) ? ExpectToken(expected) : ConsumeToken();
            first = false;
            nodes.Add(token);
        }

        var trailingTrivia = nodes.BuildAndClear();
        return (action, trailingTrivia.Node);
    }

    private (PostSkipAction, GreenNode?) SkipBadListTokensWithExpectedKindHelper(
        GreenListNode.Builder list,
        Func<LanguageParser, bool> isNotExpectedFunction,
        Func<LanguageParser, ReadOnlySpan<SyntaxKind>, bool> abortFunction,
        SyntaxKind expected,
        ReadOnlySpan<SyntaxKind> closeKinds
    )
    {
        if (list.Count == 0)
        {
            return SkipBadTokensWithExpectedKind(isNotExpectedFunction, abortFunction, expected, closeKinds);
        }

        var (action, lastItemTrailingTrivia) = SkipBadTokensWithExpectedKind(
            isNotExpectedFunction,
            abortFunction,
            expected,
            closeKinds
        );
        if (lastItemTrailingTrivia is not null)
        {
            AddTrailingSkippedSyntax(list, lastItemTrailingTrivia);
        }

        return (action, null);
    }

    private PostSkipAction SkipBadListTokensWithDiagnostic<T, TNode>(
        ref T startToken,
        GreenSyntaxList<TNode>.Builder list,
        Func<LanguageParser, bool> isNotExpectedFunction,
        Func<LanguageParser, bool> abortFunction,
        Func<DiagnosticInfo> diagnostic
    )
        where T : GreenNode
        where TNode : GreenNode
    {
        var (action, trailingTrivia) = SkipBadTokensWithDiagnosticHelper(
            list,
            isNotExpectedFunction,
            abortFunction,
            diagnostic
        );
        if (trailingTrivia is not null)
        {
            startToken = AddTrailingSkippedSyntax(startToken, trailingTrivia);
        }

        return action;
    }

    private (PostSkipAction, GreenNode?) SkipBadTokensWithDiagnosticHelper<TNode>(
        GreenSyntaxList<TNode>.Builder list,
        Func<LanguageParser, bool> isNotExpectedFunction,
        Func<LanguageParser, bool> abortFunction,
        Func<DiagnosticInfo> diagnostic
    )
        where TNode : GreenNode
    {
        if (list.Count == 0)
        {
            return SkipBadTokensWithDiagnostic(isNotExpectedFunction, abortFunction, diagnostic);
        }

        var (action, lastItemTrailingTrivia) = SkipBadTokensWithDiagnostic(
            isNotExpectedFunction,
            abortFunction,
            diagnostic
        );
        if (lastItemTrailingTrivia is not null)
        {
            AddTrailingSkippedSyntax(list, lastItemTrailingTrivia);
        }
        return (action, null);
    }

    private (PostSkipAction, GreenNode?) SkipBadTokensWithDiagnostic(
        Func<LanguageParser, bool> isNotExpectedFunction,
        Func<LanguageParser, bool> abortFunction,
        Func<DiagnosticInfo> diagnostic
    )
    {
        var nodes = new GreenListNode.Builder();
        var first = true;
        var action = PostSkipAction.Continue;
        while (isNotExpectedFunction(this))
        {
            if (abortFunction(this))
            {
                action = PostSkipAction.Abort;
                break;
            }

            var token =
                first && !CurrentToken.ContainsDiagnostics ? ConsumeTokenWithDiagnostic(diagnostic()) : ConsumeToken();
            first = false;
            nodes.Add(token);
        }

        return (action, nodes.BuildAndClear());
    }

    public T ConsumeUnexpectedTokens<T>(T node)
        where T : GreenNode
    {
        var token = CurrentToken;
        if (token.Kind == SyntaxKind.EofToken)
            return node;

        var builder = GreenSyntaxList.CreateBuilder<GreenToken>();
        while (token.Kind != SyntaxKind.EofToken)
        {
            builder.Add(ConsumeToken());
        }

        var list = builder.BuildAndClear();
        var copy = Unsafe.As<T>(
            node.WithDiagnostics(
                node.Diagnostics.Add(new SyntaxDiagnosticInfo(DiagnosticInfo.UnexpectedToken(list[0].ToString())))
            )
        );
        Debug.Assert(list.Node is not null);
        return AddTrailingSkippedSyntax(copy, list.Node);
    }

    private TerminatorStateScope EnterTerminatorStateScope(TerminatorState state)
    {
        var oldState = _terminatorState;
        _terminatorState |= state;
        return new TerminatorStateScope(this, oldState);
    }

    private bool IsTerminator()
    {
        if (AtEnd)
        {
            return true;
        }

        for (var i = 1; i < LastTerminatorState; i <<= 1)
        {
            // ReSharper disable once SwitchStatementMissingSomeEnumCasesNoDefault
            switch (_terminatorState & (TerminatorState)i)
            {
                case TerminatorState.IsNamespaceMemberStartOrStop when IsNamespaceMemberStartOrStop():
                case TerminatorState.IsAttributeTerminator when IsAttributeTerminator():
                case TerminatorState.IsPossibleMemberStartOrStop when IsPossibleMemberStartOrStop():
                case TerminatorState.IsEndOfParameterList when IsEndOfParameterList():
                case TerminatorState.IsEndOfGenericArgumentList when IsEndOfGenericArgumentList():
                case TerminatorState.IsEndOfGenericParameterList when IsEndOfGenericParameterList():
                    return true;
            }
        }

        return false;
    }

    private bool IsTrueIdentifier()
    {
        return CurrentToken.Kind == SyntaxKind.IdentifierToken;
    }

    private GreenSeparatedList<TNode> ParseCommaSeparatedSyntaxList<TNode>(
        ref GreenToken openToken,
        SyntaxKind closeTokenKind,
        Func<LanguageParser, bool> isPossibleElement,
        Func<LanguageParser, TNode> parseElement,
        SkipBadTokens<TNode> skipBadTokens,
        bool allowTrailingSeparator,
        bool requireOneElement,
        bool allowSemicolonAsSeparator
    )
        where TNode : GreenNode
    {
        return ParseCommaSeparatedSyntaxList(
            ref openToken,
            [closeTokenKind],
            isPossibleElement,
            parseElement,
            null,
            skipBadTokens,
            allowTrailingSeparator,
            requireOneElement,
            allowSemicolonAsSeparator
        );
    }

    private GreenSeparatedList<TNode> ParseCommaSeparatedSyntaxList<TNode>(
        ref GreenToken openToken,
        ReadOnlySpan<SyntaxKind> closeTokenKinds,
        Func<LanguageParser, bool> isPossibleElement,
        Func<LanguageParser, TNode> parseElement,
        SkipBadTokens<TNode> skipBadTokens,
        bool allowTrailingSeparator,
        bool requireOneElement,
        bool allowSemicolonAsSeparator
    )
        where TNode : GreenNode
    {
        return ParseCommaSeparatedSyntaxList(
            ref openToken,
            closeTokenKinds,
            isPossibleElement,
            parseElement,
            null,
            skipBadTokens,
            allowTrailingSeparator,
            requireOneElement,
            allowSemicolonAsSeparator
        );
    }

    private GreenSeparatedList<TNode> ParseCommaSeparatedSyntaxList<TNode>(
        ref GreenToken openToken,
        ReadOnlySpan<SyntaxKind> closeTokenKinds,
        Func<LanguageParser, bool> isPossibleElement,
        Func<LanguageParser, TNode> parseElement,
        Func<TNode, bool>? immediatelyAbort,
        SkipBadTokens<TNode> skipBadTokens,
        bool allowTrailingSeparator,
        bool requireOneElement,
        bool allowSemicolonAsSeparator
    )
        where TNode : GreenNode
    {
        return ParseSeparatedSyntaxList(
            ref openToken,
            SyntaxKind.CommaToken,
            closeTokenKinds,
            isPossibleElement,
            parseElement,
            immediatelyAbort,
            skipBadTokens,
            allowTrailingSeparator,
            requireOneElement,
            allowSemicolonAsSeparator
        );
    }

    private GreenSeparatedList<TNode> ParseSeparatedSyntaxList<TNode>(
        ref GreenToken openToken,
        SyntaxKind separatorKind,
        ReadOnlySpan<SyntaxKind> closeTokenKinds,
        Func<LanguageParser, bool> isPossibleElement,
        Func<LanguageParser, TNode> parseElement,
        SkipBadTokens<TNode> skipBadTokens,
        bool allowTrailingSeparator,
        bool requireOneElement,
        bool allowSemicolonAsSeparator
    )
        where TNode : GreenNode
    {
        return ParseSeparatedSyntaxList(
            ref openToken,
            separatorKind,
            closeTokenKinds,
            isPossibleElement,
            parseElement,
            null,
            skipBadTokens,
            allowTrailingSeparator,
            requireOneElement,
            allowSemicolonAsSeparator
        );
    }

    private GreenSeparatedList<TNode> ParseSeparatedSyntaxList<TNode>(
        ref GreenToken openToken,
        SyntaxKind separatorKind,
        ReadOnlySpan<SyntaxKind> closeTokenKinds,
        Func<LanguageParser, bool> isPossibleElement,
        Func<LanguageParser, TNode> parseElement,
        Func<TNode, bool>? immediatelyAbort,
        SkipBadTokens<TNode> skipBadTokens,
        bool allowTrailingSeparator,
        bool requireOneElement,
        bool allowSemicolonAsSeparator
    )
        where TNode : GreenNode
    {
        var nodes = GreenSeparatedList.CreateBuilder<TNode>();

        tryAgain:
        while (true)
        {
            if (!requireOneElement && closeTokenKinds.Contains(CurrentToken.Kind))
            {
                break;
            }

            if (requireOneElement || ShouldParseSeparatorOrElement())
            {
                var node = parseElement(this);
                nodes.AddItem(node);

                requireOneElement = false;

                var lastTokenPosition = -1;

                while (immediatelyAbort?.Invoke(node) is not true || IsMakingProgress(ref lastTokenPosition))
                {
                    if (closeTokenKinds.Contains(CurrentToken.Kind))
                        break tryAgain;

                    if (ShouldParseSeparatorOrElement())
                    {
                        nodes.AddSeparator(
                            CurrentToken.Kind == SyntaxKind.SemicolonToken
                                ? ConsumeTokenEvenIfWrong(separatorKind)
                                : ConsumeToken()
                        );

                        if (allowTrailingSeparator)
                        {
                            if (closeTokenKinds.Contains(CurrentToken.Kind))
                                break tryAgain;

                            if (!isPossibleElement(this))
                            {
                                continue tryAgain;
                            }
                        }

                        node = parseElement(this);
                        nodes.AddItem(node);
                        continue;
                    }

                    if (
                        skipBadTokens(this, ref openToken, nodes, separatorKind, closeTokenKinds)
                        == PostSkipAction.Abort
                    )
                    {
                        break;
                    }
                }
            }
            else if (
                skipBadTokens(this, ref openToken, nodes, SyntaxKind.IdentifierToken, closeTokenKinds)
                == PostSkipAction.Continue
            )
            {
                continue;
            }

            break;
        }

        return nodes.Build();

        bool ShouldParseSeparatorOrElement()
        {
            if (CurrentToken.Kind == separatorKind)
                return true;

            if (allowSemicolonAsSeparator && CurrentToken.Kind is SyntaxKind.SemicolonToken)
                return true;

            return isPossibleElement(this);
        }
    }

    public GreenCompilationUnit ParseCompilationUnit()
    {
        GreenToken? tmp = null;
        var body = new NamespaceBodyBuilder();
        var initialBadNodes = new GreenListNode.Builder();
        ParseNamespaceBody(ref tmp, ref body, ref initialBadNodes);

        var eof = ExpectToken(SyntaxKind.EofToken);
        var result = new GreenCompilationUnit(body.Usings.BuildAndClear(), body.Members.BuildAndClear(), eof);

        var skippedSyntax = initialBadNodes.BuildAndClear();
        if (skippedSyntax is not null)
        {
            result = AddLeadingSkippedSyntax(result, skippedSyntax);
        }

        return result;
    }

    public GreenDeclaration? ParseTopLevelDeclaration()
    {
        var attributes = ParseAttributes();
        var modifiers = ParseModifiers();
        return CurrentToken.Kind switch
        {
            SyntaxKind.NamespaceKeyword => ParseNamespaceDeclaration(attributes, modifiers),
            SyntaxKind.VarKeyword or SyntaxKind.ConstKeyword => ParseGlobalVariableDeclaration(
                attributes,
                modifiers,
                ConsumeToken()
            ),
            SyntaxKind.FuncKeyword => ParseFunctionDeclaration(attributes, modifiers),
            SyntaxKind.AttributeKeyword => ParseAttributeDeclaration(attributes, modifiers),
            SyntaxKind.ClassKeyword => ParseClassDeclaration(attributes, modifiers),
            SyntaxKind.ConceptKeyword => ParseConceptDeclaration(attributes, modifiers),
            SyntaxKind.EnumKeyword => ParseEnumDeclaration(attributes, modifiers),
            SyntaxKind.TypeKeyword => ParseTypeAliasDeclaration(attributes, modifiers),
            _ => ParseIncompleteDeclaration(attributes, modifiers),
        };
    }

    private static GreenIncompleteDeclaration? ParseIncompleteDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers
    )
    {
        if (attributes.Count == 0 && modifiers.Count == 0)
            return null;

        return new GreenIncompleteDeclaration(attributes, modifiers);
    }

    private GreenDeclaration? ParseClassLevelDeclaration()
    {
        var attributes = ParseAttributes();
        var modifiers = ParseModifiers();
        return CurrentToken.Kind switch
        {
            SyntaxKind.ConstKeyword or SyntaxKind.IdentifierToken => ParseFieldOrSpecialMemberDeclaration(
                attributes,
                modifiers
            ),
            SyntaxKind.FuncKeyword => ParseFunctionDeclaration(attributes, modifiers),
            SyntaxKind.AttributeKeyword => ParseAttributeDeclaration(attributes, modifiers),
            SyntaxKind.ClassKeyword => ParseClassDeclaration(attributes, modifiers),
            SyntaxKind.ConceptKeyword => ParseConceptDeclaration(attributes, modifiers),
            SyntaxKind.EnumKeyword => ParseEnumDeclaration(attributes, modifiers),
            SyntaxKind.TypeKeyword => ParseTypeAliasDeclaration(attributes, modifiers),
            SyntaxKind.ThisKeyword => ParseIndexerDeclaration(attributes, modifiers),
            _ => ParseIncompleteDeclaration(attributes, modifiers),
        };
    }

    private bool IsPossibleMemberStartOrStop()
    {
        return IsPossibleMemberStart() || CurrentToken.Kind == SyntaxKind.CloseBraceToken;
    }

    private bool IsPossibleMemberStart()
    {
        return CanStartMember(CurrentToken.Kind);
    }

    private static bool CanStartMember(SyntaxKind kind)
    {
        return kind
            is SyntaxKind.PublicKeyword
                or SyntaxKind.InternalKeyword
                or SyntaxKind.ProtectedKeyword
                or SyntaxKind.PrivateKeyword
                or SyntaxKind.ExternKeyword
                or SyntaxKind.StaticKeyword
                or SyntaxKind.FuncKeyword
                or SyntaxKind.IdentifierToken
                or SyntaxKind.ClassKeyword
                or SyntaxKind.AttributeKeyword
                or SyntaxKind.EnumKeyword
                or SyntaxKind.TypeKeyword
                or SyntaxKind.ConstKeyword
                or SyntaxKind.OpenBracketToken
                or SyntaxKind.ThisKeyword;
    }

    private GreenNamespaceDeclaration ParseNamespaceDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers
    )
    {
        var namespaceKeyword = ExpectToken(SyntaxKind.NamespaceKeyword);
        var identifier = ParseName();
        var semicolon = MatchToken(SyntaxKind.SemicolonToken);
        if (semicolon is not null)
        {
            var body = new NamespaceBodyBuilder();
            var initialBadNodes = new GreenListNode.Builder();
            ParseNamespaceBody(ref semicolon, ref body, ref initialBadNodes);
            return new GreenFileScopedNamespaceDeclaration(
                attributes,
                modifiers,
                namespaceKeyword,
                identifier,
                semicolon,
                body.Usings.BuildAndClear(),
                body.Members.BuildAndClear()
            );
        }
        else
        {
            var openBrace = ExpectToken(SyntaxKind.OpenBraceToken);
            var body = new NamespaceBodyBuilder();
            var initialBadNodes = new GreenListNode.Builder();
            ParseNamespaceBody(ref openBrace, ref body, ref initialBadNodes);
            Debug.Assert(initialBadNodes.Count == 0);
            return new GreenBlockNamespaceDeclaration(
                attributes,
                modifiers,
                namespaceKeyword,
                identifier,
                openBrace,
                body.Usings.BuildAndClear(),
                body.Members.BuildAndClear(),
                ExpectToken(SyntaxKind.CloseBraceToken)
            );
        }
    }

    private GreenGlobalVariableDeclaration ParseGlobalVariableDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers,
        GreenToken keyword
    )
    {
        return new GreenGlobalVariableDeclaration(
            attributes,
            modifiers,
            keyword,
            ExpectToken(SyntaxKind.IdentifierToken),
            ParseRequiredTypeSpecifier(),
            ParseInitializer(),
            ExpectToken(SyntaxKind.SemicolonToken)
        );
    }

    private GreenLocalVariableDeclaration? ParseLocalVariableDeclaration()
    {
        GreenSyntaxList<GreenToken> modifiers;
        GreenToken keyword;
        switch (CurrentToken.Kind)
        {
            case SyntaxKind.MutKeyword:
                modifiers = ParseModifiers();
                keyword = ExpectToken(SyntaxKind.VarKeyword);
                break;
            case SyntaxKind.VarKeyword:
            case SyntaxKind.ConstKeyword:
                modifiers = new GreenSyntaxList<GreenToken>();
                keyword = ConsumeToken();
                break;
            default:
                return null;
        }

        return new GreenLocalVariableDeclaration(
            [],
            modifiers,
            keyword,
            ExpectToken(SyntaxKind.IdentifierToken),
            ParseTypeSpecifier(),
            ParseInitializer()
        );
    }

    private GreenDeclaration ParseFieldOrSpecialMemberDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers
    )
    {
        var constKeyword = MatchToken(SyntaxKind.ConstKeyword);
        if (constKeyword is not null)
        {
            return new GreenFieldDeclaration(
                attributes,
                modifiers,
                constKeyword,
                ExpectToken(SyntaxKind.IdentifierToken),
                ParseRequiredTypeSpecifier(),
                ParseInitializer(),
                ExpectToken(SyntaxKind.SemicolonToken)
            );
        }

        if (MatchToken(SyntaxKind.ConstructorKeyword) is { } constructor)
        {
            return ParseConstructorDeclaration(attributes, modifiers, constructor);
        }

        if (MatchToken(SyntaxKind.DestructorKeyword) is { } destructor)
        {
            return ParseDestructorDeclaration(attributes, modifiers, destructor);
        }

        var identifier = ExpectToken(SyntaxKind.IdentifierToken);
        var type = ParseRequiredTypeSpecifier();

        switch (CurrentToken.Kind)
        {
            case SyntaxKind.ArrowToken:
            {
                using var scope = EnterContextualScope(SpecialContext.PropertyAccessor);
                return new GreenPropertyDeclaration(
                    attributes,
                    modifiers,
                    identifier,
                    type,
                    null,
                    ParseExpressionBody(),
                    null,
                    ExpectToken(SyntaxKind.SemicolonToken)
                );
            }
            case SyntaxKind.OpenBraceToken:
            {
                var accessors = ParseAccessorList();
                var initializer = ParseInitializer();
                return new GreenPropertyDeclaration(
                    attributes,
                    modifiers,
                    identifier,
                    type,
                    accessors,
                    null,
                    initializer,
                    initializer is not null ? ExpectToken(SyntaxKind.SemicolonToken) : null
                );
            }
            default:
                return new GreenFieldDeclaration(
                    attributes,
                    modifiers,
                    null,
                    identifier,
                    type,
                    ParseInitializer(),
                    ExpectToken(SyntaxKind.SemicolonToken)
                );
        }
    }

    private GreenIndexerDeclaration ParseIndexerDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers
    )
    {
        var thisKeyword = ExpectToken(SyntaxKind.ThisKeyword);
        var parameters = ParseBracketedParameterList();
        var type = ParseRequiredTypeSpecifier();

        if (CurrentToken.Kind == SyntaxKind.ArrowToken)
        {
            return new GreenIndexerDeclaration(
                attributes,
                modifiers,
                thisKeyword,
                parameters,
                type,
                null,
                ParseExpressionBody(),
                ExpectToken(SyntaxKind.SemicolonToken)
            );
        }

        return new GreenIndexerDeclaration(
            attributes,
            modifiers,
            thisKeyword,
            parameters,
            type,
            ParseAccessorList(PropertyType.Indexer),
            null,
            null
        );
    }

    private enum PropertyType
    {
        Normal,
        Indexer,
    }

    private GreenAccessorList ParseAccessorList(PropertyType propertyType = PropertyType.Normal)
    {
        var openBrace = ExpectToken(SyntaxKind.OpenBraceToken);

        if (openBrace.IsMissing && IsTerminator())
            return new GreenAccessorList(openBrace, [], ExpectToken(SyntaxKind.CloseBraceToken));
        var builder = GreenSyntaxList.CreateBuilder<GreenAccessorDeclaration>();

        while (true)
        {
            if (CurrentToken.Kind == SyntaxKind.CloseBraceToken)
            {
                break;
            }

            if (IsPossibleAccessor())
            {
                builder.Add(ParseAccessorDeclaration(propertyType));
            }
            else if (
                SkipBadAccessorListTokens(ref openBrace, builder, DiagnosticInfo.GetSetTakeExpected)
                == PostSkipAction.Abort
            )
            {
                break;
            }
        }

        return new GreenAccessorList(openBrace, builder.BuildAndClear(), ExpectToken(SyntaxKind.CloseBraceToken));
    }

    private bool IsPossibleAccessor()
    {
        return CurrentToken.Kind == SyntaxKind.IdentifierToken
            || IsPossibleAttribute()
            || CurrentToken.ContextualKind.IsAccessorDeclarator
            || CurrentToken.Kind == SyntaxKind.OpenBraceToken // for accessor blocks w/ missing keyword
            || CurrentToken.Kind == SyntaxKind.SemicolonToken // for empty body accessors w/ missing keyword
            || IsPossibleAccessorModifier();
    }

    private PostSkipAction SkipBadAccessorListTokens(
        ref GreenToken openBrace,
        GreenSyntaxList<GreenAccessorDeclaration>.Builder list,
        Func<DiagnosticInfo> error
    )
    {
        return this.SkipBadListTokensWithDiagnostic(
            ref openBrace,
            list,
            static p => p.CurrentToken.Kind != SyntaxKind.CloseBraceToken && !p.IsPossibleAccessor(),
            static p => p.IsTerminator(),
            error
        );
    }

    private bool IsPossibleAccessorModifier()
    {
        if (GetModifier(CurrentToken) == DeclarationModifiers.None)
        {
            return false;
        }

        var peekIndex = 1;
        while (GetModifier(PeekToken(peekIndex)) != DeclarationModifiers.None)
        {
            peekIndex++;
        }

        var token = PeekToken(peekIndex);
        if (token.Kind is SyntaxKind.CloseBraceToken or SyntaxKind.EofToken)
        {
            // If we see "{ get { } public }
            // then we will think that "public" likely starts an accessor.
            return true;
        }

        return token.ContextualKind.IsAccessorDeclarator;
    }

    private GreenAccessorDeclaration ParseAccessorDeclaration(PropertyType propertyType)
    {
        using var scope = EnterContextualScope(
            propertyType switch
            {
                PropertyType.Normal => SpecialContext.PropertyAccessor,
                PropertyType.Indexer => SpecialContext.None,
                _ => throw new ArgumentOutOfRangeException(nameof(propertyType), propertyType, null),
            }
        );

        var attributes = ParseAttributes();
        var modifiers = ParseModifiers();

        var accessorName = ExpectToken(SyntaxKind.IdentifierToken);
        if (accessorName.ContextualKind.IsAccessorDeclarator)
        {
            accessorName = ConvertToKeyword(accessorName);
        }
        else
        {
            accessorName = accessorName.WithDiagnostics([
                new SyntaxDiagnosticInfo(DiagnosticInfo.GetSetTakeExpected()),
            ]);
        }

        GreenToken? refQualifier;
        if (accessorName.Kind == SyntaxKind.GetKeyword)
        {
            refQualifier = MatchToken(SyntaxKind.RefKeyword) ?? MatchToken(SyntaxKind.MutKeyword);
        }
        else
        {
            refQualifier = null;
        }

        return CurrentToken.Kind switch
        {
            SyntaxKind.OpenBraceToken => new GreenAccessorDeclaration(
                attributes,
                modifiers,
                accessorName,
                refQualifier,
                ParseBlock(),
                null,
                null
            ),
            SyntaxKind.ArrowToken => new GreenAccessorDeclaration(
                attributes,
                modifiers,
                accessorName,
                refQualifier,
                null,
                ParseExpressionBody(),
                ExpectToken(SyntaxKind.SemicolonToken)
            ),
            _ => new GreenAccessorDeclaration(
                attributes,
                modifiers,
                accessorName,
                refQualifier,
                null,
                null,
                ExpectToken(SyntaxKind.SemicolonToken)
            ),
        };
    }

    private GreenFunctionDeclaration ParseFunctionDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers
    )
    {
        var funcKeyword = ExpectToken(SyntaxKind.FuncKeyword);
        var name = ExpectToken(SyntaxKind.IdentifierToken);
        var genericParameters = TryParseGenericParameterList();
        var parameters = ParseParameterList();
        var refQualifier = ParseRefQualifier();
        var returnType = ParseTypeSpecifier();
        var constraints = ParseConstraintList();

        var (block, expressionBody, semicolon) = CurrentToken.Kind switch
        {
            SyntaxKind.OpenBraceToken => (ParseBlock(), (GreenExpressionBody?)null, (GreenToken?)null),
            SyntaxKind.ArrowToken => (null, ParseExpressionBody(), ExpectToken(SyntaxKind.SemicolonToken)),
            _ => (null, null, ExpectToken(SyntaxKind.SemicolonToken)),
        };

        return new GreenFunctionDeclaration(
            attributes,
            modifiers,
            funcKeyword,
            name,
            genericParameters,
            parameters,
            refQualifier,
            returnType,
            constraints,
            block,
            expressionBody,
            semicolon
        );
    }

    private GreenGenericParameterList ParseGenericParameterList()
    {
        var open = ExpectToken(SyntaxKind.LessToken);

        GreenSeparatedList<GreenGenericParameter> parameters;
        using (EnterTerminatorStateScope(TerminatorState.IsEndOfGenericParameterList))
        {
            parameters = ParseCommaSeparatedSyntaxList(
                ref open,
                SyntaxKind.GreaterToken,
                static @this => @this.IsPossibleGenericParameter(),
                static @this => @this.ParseGenericParameter(),
                SkipBadGenericParameterListTokens,
                allowTrailingSeparator: false,
                requireOneElement: false,
                allowSemicolonAsSeparator: false
            );
        }

        return new GreenGenericParameterList(open, parameters, ExpectToken(SyntaxKind.GreaterToken));

        static PostSkipAction SkipBadGenericParameterListTokens(
            LanguageParser @this,
            ref GreenToken open,
            GreenSeparatedList<GreenGenericParameter>.Builder list,
            SyntaxKind expectedKind,
            ReadOnlySpan<SyntaxKind> closeKinds
        )
        {
            return @this.SkipBadSeparatedListTokensWithExpectedKind(
                ref open,
                list,
                static p => p.CurrentToken.Kind != SyntaxKind.CommaToken && !p.IsPossibleGenericParameter(),
                static (p, closeKinds) => closeKinds.Contains(p.CurrentToken.Kind),
                expectedKind,
                closeKinds
            );
        }
    }

    private GreenGenericParameterList? TryParseGenericParameterList()
    {
        return CurrentToken.Kind == SyntaxKind.LessToken ? ParseGenericParameterList() : null;
    }

    private bool IsEndOfGenericParameterList()
    {
        return CurrentToken.Kind is SyntaxKind.OpenParenToken or SyntaxKind.ColonToken or SyntaxKind.OpenBraceToken;
    }

    private bool IsPossibleGenericParameter()
    {
        return CurrentToken.Kind switch
        {
            SyntaxKind.OpenBracketToken or SyntaxKind.ConstKeyword => true,
            SyntaxKind.IdentifierToken => IsTrueIdentifier(),
            _ => false,
        };
    }

    private GreenGenericParameter ParseGenericParameter()
    {
        var attributes = ParseAttributes();

        if (CurrentToken.Kind == SyntaxKind.ConstKeyword)
        {
            return ParseConstGenericParameter(attributes);
        }

        return ParseTypeParameter(attributes);
    }

    private GreenConstantParameter ParseConstGenericParameter(GreenSyntaxList<GreenAttributeList> attributes)
    {
        return new GreenConstantParameter(
            attributes,
            ExpectToken(SyntaxKind.ConstKeyword),
            ExpectToken(SyntaxKind.IdentifierToken),
            ParseRequiredTypeSpecifier()
        );
    }

    private GreenTypeParameter ParseTypeParameter(GreenSyntaxList<GreenAttributeList> attributes)
    {
        return new GreenTypeParameter(attributes, ExpectToken(SyntaxKind.IdentifierToken));
    }

    private GreenConstraintList? ParseConstraintList()
    {
        var whereKeyword = MatchToken(SyntaxKind.WhereKeyword);
        if (whereKeyword is null)
            return null;

        var constraints = ParseCommaSeparatedSyntaxList(
            ref whereKeyword,
            [SyntaxKind.OpenBraceToken, SyntaxKind.ArrowToken, SyntaxKind.SemicolonToken],
            static p => p.IsPossibleConstraint(),
            static p => p.ParseConstraint(),
            SkipBadConstraintListTokens,
            allowTrailingSeparator: true,
            requireOneElement: true,
            allowSemicolonAsSeparator: false
        );
        return new GreenConstraintList(whereKeyword, constraints);

        static PostSkipAction SkipBadConstraintListTokens(
            LanguageParser @this,
            ref GreenToken open,
            GreenSeparatedList<GreenConstraintClause>.Builder list,
            SyntaxKind expectedKind,
            ReadOnlySpan<SyntaxKind> closeKinds
        )
        {
            return @this.SkipBadSeparatedListTokensWithExpectedKind(
                ref open,
                list,
                static p => p.CurrentToken.Kind != SyntaxKind.CommaToken && !p.IsPossibleGenericParameter(),
                static (p, closeKinds) => closeKinds.Contains(p.CurrentToken.Kind),
                expectedKind,
                closeKinds
            );
        }
    }

    private bool IsPossibleConstraint()
    {
        return IsTrueIdentifier();
    }

    private GreenConstraintClause ParseConstraint()
    {
        var type = ExpectToken(SyntaxKind.IdentifierToken);
        var colon = ExpectToken(SyntaxKind.ColonToken);
        var constraints = ParseSeparatedSyntaxList(
            ref colon,
            SyntaxKind.PlusToken,
            [SyntaxKind.OpenBraceToken, SyntaxKind.ArrowToken, SyntaxKind.SemicolonToken, SyntaxKind.CommaToken],
            static p => p.IsPossibleTypeParamConstraint(),
            static p => p.ParseTypeParamConstraint(),
            SkipBadConstraintTokens,
            allowTrailingSeparator: false,
            requireOneElement: true,
            allowSemicolonAsSeparator: false
        );

        return new GreenTypeConstraintClause(type, colon, constraints);

        static PostSkipAction SkipBadConstraintTokens(
            LanguageParser @this,
            ref GreenToken open,
            GreenSeparatedList<GreenTypeParameterConstraint>.Builder list,
            SyntaxKind expectedKind,
            ReadOnlySpan<SyntaxKind> closeKinds
        )
        {
            return @this.SkipBadSeparatedListTokensWithExpectedKind(
                ref open,
                list,
                static p => p.CurrentToken.Kind != SyntaxKind.CommaToken && !p.IsPossibleGenericParameter(),
                static (p, closeKinds) => closeKinds.Contains(p.CurrentToken.Kind),
                expectedKind,
                closeKinds
            );
        }
    }

    private bool IsPossibleTypeParamConstraint()
    {
        return IsTrueIdentifier();
    }

    private GreenTypeParameterConstraint ParseTypeParamConstraint()
    {
        return new GreenTypeConstraint(ParseNamedType());
    }

    private GreenConstructorDeclaration ParseConstructorDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers,
        GreenToken constructorKeyword
    )
    {
        var parameters = ParseParameterList();
        var (block, expressionBody, equalSign, defaultKeyword, semicolon) = CurrentToken.Kind switch
        {
            SyntaxKind.OpenBraceToken => (
                ParseBlock(),
                (GreenExpressionBody?)null,
                (GreenToken?)null,
                (GreenToken?)null,
                (GreenToken?)null
            ),
            SyntaxKind.ArrowToken => (null, ParseExpressionBody(), null, null, ExpectToken(SyntaxKind.SemicolonToken)),
            _ => (
                null,
                null,
                ExpectToken(SyntaxKind.EqualToken),
                ExpectToken(SyntaxKind.DefaultKeyword),
                ExpectToken(SyntaxKind.SemicolonToken)
            ),
        };

        return new GreenConstructorDeclaration(
            attributes,
            modifiers,
            constructorKeyword,
            parameters,
            block,
            expressionBody,
            equalSign,
            defaultKeyword,
            semicolon
        );
    }

    private GreenDestructorDeclaration ParseDestructorDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers,
        GreenToken destructorKeyword
    )
    {
        var (block, expressionBody, equalSign, defaultKeyword, semicolon) = CurrentToken.Kind switch
        {
            SyntaxKind.OpenBraceToken => (
                ParseBlock(),
                (GreenExpressionBody?)null,
                (GreenToken?)null,
                (GreenToken?)null,
                (GreenToken?)null
            ),
            SyntaxKind.ArrowToken => (null, ParseExpressionBody(), null, null, ExpectToken(SyntaxKind.SemicolonToken)),
            _ => (
                null,
                null,
                ExpectToken(SyntaxKind.EqualToken),
                ExpectToken(SyntaxKind.DefaultKeyword),
                ExpectToken(SyntaxKind.SemicolonToken)
            ),
        };

        return new GreenDestructorDeclaration(
            attributes,
            modifiers,
            destructorKeyword,
            block,
            expressionBody,
            equalSign,
            defaultKeyword,
            semicolon
        );
    }

    private GreenAttributeDeclaration ParseAttributeDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers
    )
    {
        var keyword = ExpectToken(SyntaxKind.AttributeKeyword);
        var identifier = ExpectToken(SyntaxKind.IdentifierToken);
        var parameters = CurrentToken.Kind == SyntaxKind.OpenParenToken ? ParseParameterList() : null;
        var semicolon = ExpectToken(SyntaxKind.SemicolonToken);

        return new GreenAttributeDeclaration(attributes, modifiers, keyword, identifier, parameters, semicolon);
    }

    private GreenClassDeclaration ParseClassDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers
    )
    {
        return ParseClassLikeDeclaration<GreenClassDeclaration>(SyntaxKind.ClassKeyword, attributes, modifiers);
    }

    private GreenConceptDeclaration ParseConceptDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers
    )
    {
        return ParseClassLikeDeclaration<GreenConceptDeclaration>(SyntaxKind.ConceptKeyword, attributes, modifiers);
    }

    private T ParseClassLikeDeclaration<T>(
        SyntaxKind kind,
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers
    )
        where T : GreenTypeDeclaration, IGreenClassLikeDeclaration<T>
    {
        var keyword = ExpectToken(kind);
        var identifier = ExpectToken(SyntaxKind.IdentifierToken);
        var genericParameters = TryParseGenericParameterList();
        var baseList = ParseBaseList();
        var constraints = ParseConstraintList();

        if (MatchToken(SyntaxKind.SemicolonToken) is { } semicolon)
        {
            return T.Create(
                attributes,
                modifiers,
                keyword,
                identifier,
                genericParameters,
                baseList,
                constraints,
                null,
                [],
                null,
                semicolon
            );
        }

        var openBrace = ExpectToken(SyntaxKind.OpenBraceToken);

        var parseMembers = !openBrace.IsMissing;

        var members = ParseClassLevelMembers(parseMembers, openBrace);

        var closeBrace = openBrace.IsMissing
            ? GreenToken.GetMissing(SyntaxKind.CloseBraceToken)
            : ExpectToken(SyntaxKind.CloseBraceToken);

        return T.Create(
            attributes,
            modifiers,
            keyword,
            identifier,
            genericParameters,
            baseList,
            constraints,
            openBrace,
            members,
            closeBrace,
            null
        );
    }

    private GreenSyntaxList<GreenDeclaration> ParseClassLevelMembers(bool parseMembers, GreenToken openBrace)
    {
        var members = GreenSyntaxList.CreateBuilder<GreenDeclaration>();
        if (!parseMembers)
            return members.BuildAndClear();
        while (true)
        {
            var kind = CurrentToken.Kind;
            if (CanStartMember(kind))
            {
                using var scope = EnterTerminatorStateScope(TerminatorState.IsPossibleMemberStartOrStop);

                var member = ParseClassLevelDeclaration();
                if (member is not null)
                {
                    members.Add(member);
                }
                else
                {
                    SkipBadMemberListTokens(ref openBrace, ref members);
                }
            }
            else if (kind is SyntaxKind.CloseBraceToken or SyntaxKind.EofToken || IsTerminator())
            {
                break;
            }
            else
            {
                SkipBadMemberListTokens(ref openBrace, ref members);
            }
        }

        return members.BuildAndClear();
    }

    private GreenBaseList? ParseBaseList()
    {
        var colon = MatchToken(SyntaxKind.ColonToken);
        if (colon is null)
            return null;

        var builder = GreenSeparatedList.CreateBuilder<GreenType>();

        var fistType = ParseBaseType();
        builder.AddItem(fistType);

        while (true)
        {
            var next = CurrentToken;
            if (next.Kind is SyntaxKind.OpenBraceToken or SyntaxKind.SemicolonToken)
                break;

            if (next.Kind == SyntaxKind.CommaToken)
            {
                builder.AddSeparator(ConsumeToken());
                builder.AddItem(ParseBaseType());
                continue;
            }

            // If we see a modifier it's likely that we may have encountered an incomplete declaration
            if (GetModifier(CurrentToken) != DeclarationModifiers.None)
                break;

            if (IsPossibleType())
            {
                builder.AddSeparator(ExpectToken(SyntaxKind.CommaToken));
                builder.AddItem(ParseBaseType());
                continue;
            }

            if (SkipBadBaseListTokens() == PostSkipAction.Abort)
            {
                break;
            }
        }

        return new GreenBaseList(colon, builder.BuildAndClear());

        PostSkipAction SkipBadBaseListTokens()
        {
            return SkipBadSeparatedListTokensWithExpectedKind(
                ref colon,
                builder,
                static p => p.CurrentToken.Kind != SyntaxKind.CommaToken && !p.IsPossibleAttribute(),
                static (p, _) => p.CurrentToken.Kind is SyntaxKind.OpenBraceToken or SyntaxKind.SemicolonToken,
                SyntaxKind.CommaToken
            );
        }
    }

    private bool IsPossibleType()
    {
        return CurrentToken.Kind.IsBuiltInType || IsTrueIdentifier();
    }

    private GreenEnumDeclaration ParseEnumDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers
    )
    {
        var keyword = ExpectToken(SyntaxKind.EnumKeyword);
        var identifier = ExpectToken(SyntaxKind.IdentifierToken);
        var genericParameters = TryParseGenericParameterList();
        if (genericParameters is not null)
        {
            identifier = AddTrailingSkippedSyntax(
                identifier,
                genericParameters.AddDiagnostic(DiagnosticInfo.GenericEnumDeclaration())
            );
        }

        var baseList = ParseBaseList();

        if (MatchToken(SyntaxKind.SemicolonToken) is { } semicolon)
        {
            return new GreenEnumDeclaration(
                attributes,
                modifiers,
                keyword,
                identifier,
                baseList,
                null,
                [],
                null,
                [],
                null,
                semicolon
            );
        }

        var openBrace = ExpectToken(SyntaxKind.OpenBraceToken);

        var parseMembers = !openBrace.IsMissing;

        GreenSeparatedList<GreenEnumOrdinalDeclaration> ordinals;
        GreenToken? ordinalBreakSemicolon;
        var members = GreenSyntaxList.CreateBuilder<GreenDeclaration>();
        if (parseMembers)
        {
            ordinals = ParseCommaSeparatedSyntaxList(
                ref openBrace,
                [SyntaxKind.CloseBraceToken, SyntaxKind.SemicolonToken],
                static @this => @this.IsPossibleEnumMember(),
                static @this => @this.ParseEnumOrdinalDeclaration(),
                SkipBadOrdinalTokens,
                allowTrailingSeparator: true,
                requireOneElement: false,
                allowSemicolonAsSeparator: false
            );

            ordinalBreakSemicolon = MatchToken(SyntaxKind.SemicolonToken);
            if (ordinalBreakSemicolon is not null)
            {
                ParseRegularMembers();
            }
        }
        else
        {
            ordinals = [];
            ordinalBreakSemicolon = null;
        }

        var closeBrace = openBrace.IsMissing
            ? GreenToken.GetMissing(SyntaxKind.CloseBraceToken)
            : ExpectToken(SyntaxKind.CloseBraceToken);

        return new GreenEnumDeclaration(
            attributes,
            modifiers,
            keyword,
            identifier,
            baseList,
            openBrace,
            ordinals,
            ordinalBreakSemicolon,
            members.BuildAndClear(),
            closeBrace,
            null
        );

        static PostSkipAction SkipBadOrdinalTokens(
            LanguageParser @this,
            ref GreenToken openBrace,
            GreenSeparatedList<GreenEnumOrdinalDeclaration>.Builder list,
            SyntaxKind expectedKind,
            ReadOnlySpan<SyntaxKind> closeKinds
        )
        {
            return @this.SkipBadSeparatedListTokensWithExpectedKind(
                ref openBrace,
                list,
                static p => p.CurrentToken.Kind != SyntaxKind.CommaToken && !p.IsPossibleEnumMember(),
                static (p, closeKinds) => closeKinds.Contains(p.CurrentToken.Kind),
                expectedKind,
                closeKinds
            );
        }

        void ParseRegularMembers()
        {
            while (true)
            {
                var kind = CurrentToken.Kind;
                if (CanStartMember(kind))
                {
                    using var scope = EnterTerminatorStateScope(TerminatorState.IsPossibleMemberStartOrStop);

                    var member = ParseClassLevelDeclaration();
                    if (member is not null)
                    {
                        members.Add(member);
                    }
                    else
                    {
                        SkipBadMemberListTokens(ref openBrace, ref members);
                    }
                }
                else if (kind is SyntaxKind.CloseBraceToken or SyntaxKind.EofToken || IsTerminator())
                {
                    break;
                }
                else
                {
                    SkipBadMemberListTokens(ref openBrace, ref members);
                }
            }
        }
    }

    private bool IsPossibleEnumMember()
    {
        return IsPossibleAttributeList() || CurrentToken.Kind == SyntaxKind.IdentifierToken;
    }

    private GreenEnumOrdinalDeclaration ParseEnumOrdinalDeclaration()
    {
        return new GreenEnumOrdinalDeclaration(
            ParseAttributes(),
            [],
            ExpectToken(SyntaxKind.IdentifierToken),
            ParseInitializer()
        );
    }

    private void SkipBadMemberListTokens(
        [NotNullIfNotNull(nameof(openBrace))] ref GreenToken? openBrace,
        ref GreenSyntaxList<GreenDeclaration>.Builder members
    )
    {
        if (members.Count > 0)
        {
            var tmp = members[^1];
            SkipBadMemberListTokens(ref tmp);
            members[^1] = tmp;
        }
        else
        {
            Debug.Assert(openBrace is not null);
            var tmp = openBrace;
            SkipBadMemberListTokens(ref tmp);
            openBrace = tmp;
        }
    }

    private void SkipBadMemberListTokens<TNode>(ref TNode previousNode)
        where TNode : GreenNode
    {
        var curlyCount = 0;
        var tokens = new GreenListNode.Builder();

        var done = false;

        var token = ConsumeToken();
        token = token.WithDiagnostics(
            token.Diagnostics.Add(new SyntaxDiagnosticInfo(DiagnosticInfo.InvalidMemberDeclaration(token.Text)))
        );
        tokens.Add(token);

        while (!done)
        {
            var kind = CurrentToken.Kind;

            if (CanStartMember(kind))
            {
                done = true;
                continue;
            }

            switch (kind)
            {
                case SyntaxKind.OpenBraceToken:
                    curlyCount++;
                    break;
                case SyntaxKind.CloseBraceToken:
                    if (curlyCount-- == 0)
                    {
                        done = true;
                        continue;
                    }

                    break;
                case SyntaxKind.EofToken:
                    done = true;
                    continue;
            }

            tokens.Add(ConsumeToken());
        }

        var skippedSyntax = tokens.BuildAndClear();
        if (skippedSyntax is not null)
        {
            previousNode = AddTrailingSkippedSyntax(previousNode, skippedSyntax);
        }
    }

    private GreenTypeAliasDeclaration ParseTypeAliasDeclaration(
        GreenSyntaxList<GreenAttributeList> attributes,
        GreenSyntaxList<GreenToken> modifiers
    )
    {
        var token = ExpectToken(SyntaxKind.TypeKeyword);
        var name = ExpectToken(SyntaxKind.IdentifierToken);

        var equalsSign = MatchToken(SyntaxKind.EqualToken);
        return equalsSign is null
            ? new GreenTypeAliasDeclaration(
                attributes,
                modifiers,
                token,
                name,
                null,
                null,
                ExpectToken(SyntaxKind.SemicolonToken)
            )
            : new GreenTypeAliasDeclaration(
                attributes,
                modifiers,
                token,
                name,
                equalsSign,
                ParseType(),
                ExpectToken(SyntaxKind.SemicolonToken)
            );
    }

    public GreenStatement ParseStatement()
    {
        var variableDeclaration = ParseVariableDeclarationStatement();
        if (variableDeclaration is not null)
            return variableDeclaration;

        return CurrentToken.Kind switch
        {
            SyntaxKind.ReturnKeyword => ParseReturnStatement(),
            SyntaxKind.OpenBraceToken => ParseBlock(),
            SyntaxKind.SemicolonToken => new GreenEmptyStatement(ConsumeToken()),
            SyntaxKind.IfKeyword => ParseIfStatement(),
            SyntaxKind.BreakKeyword => ParseBreakStatement(),
            SyntaxKind.ContinueKeyword => ParseContinueStatement(),
            SyntaxKind.WhileKeyword => ParseWhileStatement(),
            SyntaxKind.LoopKeyword => ParseLoopStatement(),
            SyntaxKind.ForKeyword => ParseForStatement(),
            SyntaxKind.IdentifierToken when PeekToken(1).Kind == SyntaxKind.ColonToken =>
                ParseIdentifierStartedStatement(),
            _ => ParseExpressionStatement(),
        };
    }

    private GreenReturnStatement ParseReturnStatement()
    {
        var returnKeyword = ExpectToken(SyntaxKind.ReturnKeyword);

        var semicolon = MatchToken(SyntaxKind.SemicolonToken);
        if (semicolon is not null)
        {
            return new GreenReturnStatement(returnKeyword, null, semicolon);
        }

        return new GreenReturnStatement(returnKeyword, ParseExpression(), ExpectToken(SyntaxKind.SemicolonToken));
    }

    private GreenVariableDeclarationStatement? ParseVariableDeclarationStatement()
    {
        var local = ParseLocalVariableDeclaration();
        if (local is null)
        {
            return null;
        }

        return new GreenVariableDeclarationStatement(local, ExpectToken(SyntaxKind.SemicolonToken));
    }

    private GreenExpressionStatement ParseExpressionStatement()
    {
        return new GreenExpressionStatement(ParseExpression(), ExpectToken(SyntaxKind.SemicolonToken));
    }

    private GreenBlock ParseBlock()
    {
        var builder = GreenSyntaxList.CreateBuilder<GreenStatement>();
        var start = ExpectToken(SyntaxKind.OpenBraceToken);

        while (!AtEnd && CurrentToken.Kind != SyntaxKind.CloseBraceToken)
        {
            builder.Add(ParseStatement());
        }

        return new GreenBlock(start, builder.BuildAndClear(), ExpectToken(SyntaxKind.CloseBraceToken));
    }

    private GreenIfStatement ParseIfStatement()
    {
        return new GreenIfStatement(
            ExpectToken(SyntaxKind.IfKeyword),
            ExpectToken(SyntaxKind.OpenParenToken),
            ParseExpression(),
            ExpectToken(SyntaxKind.CloseParenToken),
            ParseBlock(),
            ParseElseClause()
        );
    }

    private GreenWhileStatement ParseWhileStatement()
    {
        return new GreenWhileStatement(
            ExpectToken(SyntaxKind.WhileKeyword),
            ExpectToken(SyntaxKind.OpenParenToken),
            ParseExpression(),
            ExpectToken(SyntaxKind.CloseParenToken),
            ParseBlock()
        );
    }

    private GreenLoopStatement ParseLoopStatement()
    {
        return new GreenLoopStatement(ExpectToken(SyntaxKind.LoopKeyword), ParseBlock());
    }

    private GreenForStatement ParseForStatement()
    {
        var forKeyword = ExpectToken(SyntaxKind.ForKeyword);
        var openKeyword = ExpectToken(SyntaxKind.OpenParenToken);
        var declaration = ParseLocalVariableDeclaration();
        var initializers = GreenSeparatedList.CreateBuilder<GreenExpression>();
        if (declaration is null)
        {
            while (CurrentToken.Kind != SyntaxKind.SemicolonToken)
            {
                initializers.AddItem(ParseExpression());

                var comma = MatchToken(SyntaxKind.CommaToken);
                if (comma is null)
                    break;

                initializers.AddSeparator(comma);
            }
        }

        var firstSemicolon = ExpectToken(SyntaxKind.SemicolonToken);
        var condition = CurrentToken.Kind != SyntaxKind.SemicolonToken ? ParseExpression() : null;
        var secondSemicolon = ExpectToken(SyntaxKind.SemicolonToken);
        var incrementors = GreenSeparatedList.CreateBuilder<GreenExpression>();
        while (CurrentToken.Kind != SyntaxKind.CloseParenToken)
        {
            incrementors.AddItem(ParseExpression());

            var comma = MatchToken(SyntaxKind.CommaToken);
            if (comma is null)
                break;

            incrementors.AddSeparator(comma);
        }

        return new GreenForStatement(
            forKeyword,
            openKeyword,
            declaration,
            initializers.BuildAndClear(),
            firstSemicolon,
            condition,
            secondSemicolon,
            incrementors.BuildAndClear(),
            ExpectToken(SyntaxKind.CloseParenToken),
            ParseBlock()
        );
    }

    private GreenBreakStatement ParseBreakStatement()
    {
        return new GreenBreakStatement(
            ExpectToken(SyntaxKind.BreakKeyword),
            MatchToken(SyntaxKind.IdentifierToken),
            ExpectToken(SyntaxKind.SemicolonToken)
        );
    }

    private GreenContinueStatement ParseContinueStatement()
    {
        return new GreenContinueStatement(
            ExpectToken(SyntaxKind.ContinueKeyword),
            MatchToken(SyntaxKind.IdentifierToken),
            ExpectToken(SyntaxKind.SemicolonToken)
        );
    }

    private GreenStatement ParseIdentifierStartedStatement()
    {
        var token = ExpectToken(SyntaxKind.IdentifierToken);

        if (token.ContextualKind == SyntaxKind.InitKeyword)
        {
            return new GreenInitStatement(
                ConvertToKeyword(token),
                CurrentToken.Kind == SyntaxKind.OpenBraceToken ? ParseObjectInitializer() : null,
                ExpectToken(SyntaxKind.SemicolonToken)
            );
        }

        return new GreenLabeledStatement(token, ExpectToken(SyntaxKind.ColonToken), ParseStatement());
    }

    private bool IsPossibleExpression()
    {
        var kind = CurrentToken.Kind;
        return kind switch
        {
            SyntaxKind.TrueKeyword
            or SyntaxKind.FalseKeyword
            or SyntaxKind.NullKeyword
            or SyntaxKind.SizeOfKeyword
            or SyntaxKind.OpenBracketToken
            or SyntaxKind.OpenParenToken
            or SyntaxKind.IntegerLiteralToken
            or SyntaxKind.FloatingPointLiteralToken
            or SyntaxKind.CharacterLiteralToken
            or SyntaxKind.StringLiteralToken
            or { IsPrefixOperator: true } => true,
            SyntaxKind.IdentifierToken => IsTrueIdentifier(),
            _ => false,
        };
    }

    public GreenExpression ParseExpression()
    {
        return ParseExpression(ParseCastExpression(), 0);
    }

    private GreenExpression ParseExpression(GreenExpression left, int minPrecedence)
    {
        var next = CurrentToken;
        var precedence = next.Kind.OperatorPrecedence;
        var lastIndex = -1;
        while (precedence >= minPrecedence && IsMakingProgress(ref lastIndex) && !IsTerminator())
        {
            if (next.Kind == SyntaxKind.QuestionToken)
            {
                left = ParseTernaryExpression(left);
            }
            else
            {
                var op = ParseBinaryOperatorToken();
                var right = ParseCastExpression();
                next = CurrentToken;
                var innerPrecedence = next.Kind.OperatorPrecedence;
                while (innerPrecedence >= precedence)
                {
                    right = ParseExpression(right, innerPrecedence > precedence ? precedence + 1 : precedence);
                    innerPrecedence = right.Kind.OperatorPrecedence;
                }

                if (op.Kind.IsAssignmentOperator)
                {
                    left = new GreenAssignmentExpression(left, op, right);
                }
                else
                {
                    left = new GreenBinaryExpression(left, op, right);
                }
            }

            next = CurrentToken;
            precedence = next.Kind.OperatorPrecedence;
        }

        return left;
    }

    private GreenToken ParseBinaryOperatorToken()
    {
        var token1 = ConsumeToken();
        return token1.Kind switch
        {
            SyntaxKind.GreaterToken => GetGreaterThanStartedToken(),
            SyntaxKind.AmpToken => GetAmpStartedToken(),
            _ => token1,
        };

        GreenToken GetGreaterThanStartedToken()
        {
            switch (CurrentToken)
            {
                case { Kind: SyntaxKind.GreaterToken } token2 when NoTriviaBetween(token1, token2):
                    ConsumeToken();
                    switch (CurrentToken)
                    {
                        case { Kind: SyntaxKind.GreaterToken } token3 when NoTriviaBetween(token2, token3):
                            ConsumeToken();
                            switch (CurrentToken)
                            {
                                case { Kind: SyntaxKind.EqualToken } token4 when NoTriviaBetween(token3, token4):
                                    ConsumeToken();
                                    return GreenToken
                                        .From(SyntaxKind.GreaterGreaterGreaterEqualToken)
                                        .RequireNonNull()
                                        .Update(token1.LeadingTrivia, token4.TrailingTrivia);
                                default:
                                    return GreenToken
                                        .From(SyntaxKind.GreaterGreaterGreaterToken)
                                        .RequireNonNull()
                                        .Update(token1.LeadingTrivia, token2.TrailingTrivia);
                            }
                        case { Kind: SyntaxKind.EqualToken } token3 when NoTriviaBetween(token2, token3):
                            ConsumeToken();
                            return GreenToken
                                .From(SyntaxKind.GreaterGreaterEqualToken)
                                .RequireNonNull()
                                .Update(token1.LeadingTrivia, token3.TrailingTrivia);
                        default:
                            return GreenToken
                                .From(SyntaxKind.GreaterGreaterToken)
                                .RequireNonNull()
                                .Update(token1.LeadingTrivia, token2.TrailingTrivia);
                    }
                case { Kind: SyntaxKind.EqualToken } token2 when NoTriviaBetween(token1, token2):
                {
                    ConsumeToken();
                    return GreenToken
                        .From(SyntaxKind.GreaterEqualToken)
                        .RequireNonNull()
                        .Update(token1.LeadingTrivia, token2.TrailingTrivia);
                }
                default:
                    return token1;
            }
        }

        GreenToken GetAmpStartedToken()
        {
            switch (CurrentToken)
            {
                case { Kind: SyntaxKind.AmpToken } token2 when NoTriviaBetween(token1, token2):
                    ConsumeToken();
                    switch (CurrentToken)
                    {
                        case { Kind: SyntaxKind.EqualToken } token3 when NoTriviaBetween(token2, token3):
                            ConsumeToken();
                            return GreenToken
                                .From(SyntaxKind.AmpAmpEqualToken)
                                .RequireNonNull()
                                .Update(token1.LeadingTrivia, token3.TrailingTrivia);
                        default:
                            return GreenToken
                                .From(SyntaxKind.AmpAmpToken)
                                .RequireNonNull()
                                .Update(token1.LeadingTrivia, token2.TrailingTrivia);
                    }
                case { Kind: SyntaxKind.EqualEqualToken } token2 when NoTriviaBetween(token1, token2):
                    ConsumeToken();
                    return GreenToken
                        .From(SyntaxKind.AmpEqualToken)
                        .RequireNonNull()
                        .Update(token1.LeadingTrivia, token2.TrailingTrivia);
                default:
                    return token1;
            }
        }
    }

    private static bool NoTriviaBetween(GreenToken token1, GreenToken token2)
    {
        return token1.TrailingTriviaWidth == 0 && token2.LeadingTriviaWidth == 0;
    }

    private GreenTernaryExpression ParseTernaryExpression(GreenExpression condition)
    {
        return new GreenTernaryExpression(
            condition,
            ExpectToken(SyntaxKind.QuestionToken),
            ParseExpression(),
            ExpectToken(SyntaxKind.ColonToken),
            ParseExpression()
        );
    }

    private GreenExpression ParsePrimaryExpression()
    {
        return CurrentToken.Kind switch
        {
            SyntaxKind.FalseKeyword
            or SyntaxKind.TrueKeyword
            or SyntaxKind.IntegerLiteralToken
            or SyntaxKind.FloatingPointLiteralToken
            or SyntaxKind.CharacterLiteralToken
            or SyntaxKind.StringLiteralToken => new GreenLiteralExpression(ConsumeToken()),
            SyntaxKind.NullKeyword => new GreenNullLiteralExpression(ConsumeToken()),
            SyntaxKind.ThisKeyword => new GreenThisExpression(ConsumeToken()),
            SyntaxKind.SizeOfKeyword => ParseSizeOfExpression(),
            SyntaxKind.DefaultKeyword => ParseDefaultExpression(),
            SyntaxKind.OpenParenToken => ParseParenthesizedExpression(),
            SyntaxKind.OpenBracketToken => ParseCollectionExpression(),
            _ => ParseIdentifierWithInitializer(),
        };
    }

    private GreenExpression ParseIdentifierWithInitializer()
    {
        if (IsParsingPropertyAccessor && CurrentToken.ContextualKind == SyntaxKind.FieldKeyword)
        {
            return new GreenFieldExpression(ConvertToKeyword(ConsumeToken()));
        }

        var name = ParseName(NameOptions.InExpression);

        var arguments = CurrentToken.Kind == SyntaxKind.OpenParenToken ? ParseArgumentList() : null;

        var next = CurrentToken.Kind;
        if (next != SyntaxKind.OpenBraceToken)
        {
            var identifier = new GreenIdentifierExpression(name);
            if (arguments is not null)
            {
                return new GreenInvocationExpression(identifier, arguments);
            }

            return identifier;
        }

        var initializer = ParseObjectInitializer();
        return new GreenObjectCreationExpression(new GreenNamedType(name), arguments, initializer);
    }

    private GreenExpression ParseCastExpression()
    {
        var expr = ParsePrefixExpression();

        while (CurrentToken.Kind == SyntaxKind.AsKeyword)
        {
            expr = new GreenCastExpression(expr, ConsumeToken(), ParseType());
        }

        return expr;
    }

    private GreenExpression ParsePrefixExpression()
    {
        var nextTokenKind = CurrentToken.Kind;
        if (!nextTokenKind.IsPrefixOperator)
            return ParsePostfixExpression();

        if (nextTokenKind == SyntaxKind.AmpToken)
        {
            return new GreenAddressOfExpression(
                ConsumeToken(),
                MatchToken(SyntaxKind.MutKeyword),
                ParsePrefixExpression()
            );
        }

        return new GreenPrefixExpression(ConsumeToken(), ParsePrefixExpression());
    }

    private GreenExpression ParsePostfixExpression()
    {
        var expression = ParsePrimaryExpression();

        var index = -1;
        loop:
        while (IsMakingProgress(ref index))
        {
            var kind = CurrentToken.Kind;
            switch (kind)
            {
                case SyntaxKind.OpenParenToken:
                    expression = new GreenInvocationExpression(expression, ParseArgumentList());
                    break;
                case { IsPostfixOperator: true }:
                    expression = new GreenPostfixExpression(expression, ConsumeToken());
                    break;
                case SyntaxKind.PeriodToken:
                    expression = new GreenMemberAccessExpression(
                        expression,
                        ConsumeToken(),
                        ParseSimpleName(NameOptions.InExpression)
                    );
                    break;
                case SyntaxKind.OpenBracketToken:
                    expression = new GreenIndexExpression(
                        expression,
                        ConsumeToken(),
                        ParseExpression(),
                        ExpectToken(SyntaxKind.CloseBracketToken)
                    );
                    break;
                default:
                    break loop;
            }
        }

        return expression;
    }

    private GreenSizeOfExpression ParseSizeOfExpression()
    {
        return new GreenSizeOfExpression(
            ExpectToken(SyntaxKind.SizeOfKeyword),
            ExpectToken(SyntaxKind.OpenParenToken),
            ParseType(),
            ExpectToken(SyntaxKind.CloseParenToken)
        );
    }

    private GreenDefaultExpression ParseDefaultExpression()
    {
        var keyword = ExpectToken(SyntaxKind.DefaultKeyword);

        var openParen = MatchToken(SyntaxKind.OpenParenToken);
        return openParen is null
            ? new GreenDefaultExpression(keyword, null, null, null)
            : new GreenDefaultExpression(keyword, openParen, ParseType(), ExpectToken(SyntaxKind.CloseParenToken));
    }

    private GreenParenthesizedExpression ParseParenthesizedExpression()
    {
        return new GreenParenthesizedExpression(
            ExpectToken(SyntaxKind.OpenParenToken),
            ParseExpression(),
            ExpectToken(SyntaxKind.CloseParenToken)
        );
    }

    private GreenCollectionExpression ParseCollectionExpression()
    {
        var openBracket = ExpectToken(SyntaxKind.OpenBracketToken);
        var elements = ParseCommaSeparatedSyntaxList(
            ref openBracket,
            SyntaxKind.CloseBracketToken,
            static @this => @this.IsPossibleExpression(),
            static @this => @this.ParseExpression(),
            SkipBadCollectionElementTokens,
            allowTrailingSeparator: false,
            requireOneElement: true,
            allowSemicolonAsSeparator: false
        );

        return new GreenCollectionExpression(openBracket, elements, ExpectToken(SyntaxKind.CloseBracketToken));

        static PostSkipAction SkipBadCollectionElementTokens(
            LanguageParser @this,
            ref GreenToken openBracket,
            GreenSeparatedList<GreenExpression>.Builder list,
            SyntaxKind expectedKind,
            ReadOnlySpan<SyntaxKind> closeKinds
        )
        {
            return @this.SkipBadSeparatedListTokensWithExpectedKind(
                ref openBracket,
                list,
                static p => p.CurrentToken.Kind != SyntaxKind.CommaToken && !p.IsPossibleExpression(),
                static (p, closeKinds) => closeKinds.Contains(p.CurrentToken.Kind),
                expectedKind,
                closeKinds
            );
        }
    }

    private GreenObjectInitializer ParseObjectInitializer()
    {
        var openBraceToken = ExpectToken(SyntaxKind.OpenBraceToken);
        var initializer = ParseCommaSeparatedSyntaxList(
            ref openBraceToken,
            SyntaxKind.CloseBraceToken,
            static @this => @this.IsInitializerMember(),
            static @this => @this.ParseObjectInitializerMember(),
            SkipBadInitializerListTokens,
            allowTrailingSeparator: true,
            requireOneElement: false,
            allowSemicolonAsSeparator: true
        );
        return new GreenObjectInitializer(openBraceToken, initializer, ExpectToken(SyntaxKind.CloseBraceToken));
    }

    private bool IsInitializerMember()
    {
        return IsTrueIdentifier() && PeekToken(1).Kind == SyntaxKind.EqualToken;
    }

    private GreenObjectInitializerItem ParseObjectInitializerMember()
    {
        return new GreenObjectInitializerItem(
            new GreenObjectInitializerPropertyName(ExpectToken(SyntaxKind.IdentifierToken)),
            ExpectToken(SyntaxKind.EqualToken),
            ParseExpression()
        );
    }

    private static PostSkipAction SkipBadInitializerListTokens<T>(
        LanguageParser @this,
        ref GreenToken startToken,
        GreenSeparatedList<T>.Builder list,
        SyntaxKind expectedKind,
        ReadOnlySpan<SyntaxKind> closeKinds
    )
        where T : GreenNode
    {
        return @this.SkipBadSeparatedListTokensWithExpectedKind(
            ref startToken,
            list,
            static p => p.CurrentToken.Kind != SyntaxKind.CommaToken,
            static (p, closeKinds) => closeKinds.Contains(p.CurrentToken.Kind),
            expectedKind,
            closeKinds
        );
    }

    private void ParseNamespaceBody(
        [NotNullIfNotNull(nameof(openBraceOrSemicolon))] ref GreenToken? openBraceOrSemicolon,
        ref NamespaceBodyBuilder body,
        ref GreenListNode.Builder initialBadNodes
    )
    {
        var isGlobal = openBraceOrSemicolon is null;

        var pendingIncompleteMembers = GreenSyntaxList.CreateBuilder<GreenDeclaration>();
        var seen = NamespaceParts.None;
        var reportUnexpectedToken = true;

        try
        {
            using var scope = EnterTerminatorStateScope(TerminatorState.IsNamespaceMemberStartOrStop);

            while (true)
            {
                switch (CurrentToken.Kind)
                {
                    case SyntaxKind.NamespaceKeyword:
                        AddIncompleteMembers(ref pendingIncompleteMembers, ref body);

                        body.Members.Add(AdjustState(ref seen, ParseNamespaceDeclaration([], [])));
                        reportUnexpectedToken = true;
                        break;
                    case SyntaxKind.EofToken:
                        return;

                    case SyntaxKind.CloseBraceToken:
                        if (!isGlobal)
                            return;

                        ReduceIncompleteMembers(
                            ref pendingIncompleteMembers,
                            ref openBraceOrSemicolon,
                            ref body,
                            ref initialBadNodes
                        );

                        var token = ConsumeToken();
                        token = token.WithDiagnostics(
                            token.Diagnostics.Add(new SyntaxDiagnosticInfo(DiagnosticInfo.ExpectedEOF()))
                        );

                        AddSkippedNamespaceText(ref openBraceOrSemicolon, ref body, ref initialBadNodes, token);
                        reportUnexpectedToken = true;
                        break;
                    case SyntaxKind.UsingKeyword:
                    {
                        ReduceIncompleteMembers(
                            ref pendingIncompleteMembers,
                            ref openBraceOrSemicolon,
                            ref body,
                            ref initialBadNodes
                        );

                        var @using = ParseUsingDirective();
                        if (seen > NamespaceParts.Usings)
                        {
                            @using = @using.WithDiagnostics(
                                @using.Diagnostics.Add(new SyntaxDiagnosticInfo(DiagnosticInfo.UsingAfterElements()))
                            );
                            AddSkippedNamespaceText(ref openBraceOrSemicolon, ref body, ref initialBadNodes, @using);
                        }
                        else
                        {
                            body.Usings.Add(@using);
                            seen = NamespaceParts.Usings;
                        }

                        break;
                    }

                    default:
                        var member = ParseTopLevelDeclaration();
                        if (member is null)
                        {
                            ReduceIncompleteMembers(
                                ref pendingIncompleteMembers,
                                ref openBraceOrSemicolon,
                                ref body,
                                ref initialBadNodes
                            );

                            var skippedToken = ConsumeToken();
                            if (reportUnexpectedToken && !skippedToken.ContainsDiagnostics)
                            {
                                skippedToken = skippedToken.WithDiagnostics(
                                    skippedToken.Diagnostics.Add(new SyntaxDiagnosticInfo(DiagnosticInfo.ExpectedEOF()))
                                );
                                reportUnexpectedToken = false;
                            }

                            AddSkippedNamespaceText(
                                ref openBraceOrSemicolon,
                                ref body,
                                ref initialBadNodes,
                                skippedToken
                            );
                        }
                        else if (member.Kind == SyntaxKind.IncompleteDeclaration && seen < NamespaceParts.Members)
                        {
                            pendingIncompleteMembers.Add(member);
                            reportUnexpectedToken = true;
                        }
                        else
                        {
                            AddIncompleteMembers(ref pendingIncompleteMembers, ref body);
                            body.Members.Add(AdjustState(ref seen, member));
                            reportUnexpectedToken = true;
                        }

                        break;
                }
            }
        }
        finally
        {
            AddIncompleteMembers(ref pendingIncompleteMembers, ref body);
        }

        static GreenDeclaration AdjustState(ref NamespaceParts seen, GreenDeclaration declaration)
        {
            switch (declaration.Kind)
            {
                case SyntaxKind.BlockNamespaceDeclaration:
                case SyntaxKind.FileScopedNamespaceDeclaration:
                case SyntaxKind.ClassDeclaration:
                case SyntaxKind.GlobalVariableDeclaration:
                case SyntaxKind.FunctionDeclaration:
                    if (seen < NamespaceParts.Members)
                    {
                        seen = NamespaceParts.Members;
                    }
                    break;
            }

            return declaration;
        }
    }

    private static void AddIncompleteMembers(
        ref GreenSyntaxList<GreenDeclaration>.Builder incompleteMembers,
        ref NamespaceBodyBuilder body
    )
    {
        if (incompleteMembers.Count > 0)
        {
            body.Members.AddRange(incompleteMembers.BuildAndClear());
        }
    }

    private void ReduceIncompleteMembers(
        ref GreenSyntaxList<GreenDeclaration>.Builder incompleteMembers,
        ref GreenToken? openBraceOrSemicolon,
        ref NamespaceBodyBuilder body,
        ref GreenListNode.Builder initialBadNodes
    )
    {
        for (var i = 0; i < incompleteMembers.Count; i++)
        {
            AddSkippedNamespaceText(ref openBraceOrSemicolon, ref body, ref initialBadNodes, incompleteMembers[i]);
        }

        incompleteMembers.Clear();
    }

    private enum NamespaceParts
    {
        None = 0,
        Usings = 1,
        Members = 2,
    }

    private void AddSkippedNamespaceText(
        [NotNullIfNotNull(nameof(openBraceOrSemicolon))] ref GreenToken? openBraceOrSemicolon,
        ref NamespaceBodyBuilder body,
        ref GreenListNode.Builder initialBadNodes,
        GreenNode skippedSyntax
    )
    {
        if (body.Members.Count > 0)
        {
            AddTrailingSkippedSyntax(body.Members, skippedSyntax);
        }
        else if (body.Usings.Count > 0)
        {
            AddTrailingSkippedSyntax(body.Usings, skippedSyntax);
        }
        else if (openBraceOrSemicolon is not null)
        {
            openBraceOrSemicolon = AddTrailingSkippedSyntax(openBraceOrSemicolon, skippedSyntax);
        }
        else
        {
            initialBadNodes.AddRange(skippedSyntax);
        }
    }

    private bool IsNamespaceMemberStartOrStop()
    {
        return IsEndOfNamespace() || IsPossibleNamespaceMemberDeclaration();
    }

    private bool IsPossibleNamespaceMemberDeclaration()
    {
        switch (CurrentToken.Kind)
        {
            case SyntaxKind.NamespaceKeyword:
            case SyntaxKind.UsingKeyword:
                return true;
            default:
                return IsPossibleStartOfTopLevelDeclaration(CurrentToken.Kind);
        }
    }

    private static bool IsPossibleStartOfTopLevelDeclaration(SyntaxKind kind)
    {
        return IsTopLevelModifierOrKeyword(kind) || kind == SyntaxKind.OpenBracketToken;
    }

    private static bool IsTopLevelModifierOrKeyword(SyntaxKind kind)
    {
        return kind
            is SyntaxKind.ClassKeyword
                or SyntaxKind.AttributeKeyword
                or SyntaxKind.VarKeyword
                or SyntaxKind.FuncKeyword
                or SyntaxKind.ConstKeyword
                or SyntaxKind.PublicKeyword
                or SyntaxKind.InternalKeyword
                or SyntaxKind.ProtectedKeyword
                or SyntaxKind.PrivateKeyword
                or SyntaxKind.ExternKeyword;
    }

    private bool IsEndOfNamespace()
    {
        return CurrentToken.Kind == SyntaxKind.CloseBraceToken;
    }

    private GreenUsingDirective ParseUsingDirective()
    {
        return new GreenUsingDirective(
            ExpectToken(SyntaxKind.UsingKeyword),
            ParseName(),
            ExpectToken(SyntaxKind.SemicolonToken)
        );
    }

    private GreenSyntaxList<GreenAttributeList> ParseAttributes()
    {
        var builder = GreenSyntaxList.CreateBuilder<GreenAttributeList>();
        using (EnterTerminatorStateScope(TerminatorState.IsAttributeTerminator))
        {
            while (IsPossibleAttributeList())
            {
                var next = CurrentToken;
                if (next.Kind != SyntaxKind.OpenBracketToken)
                    break;

                builder.Add(ParseAttributeList());
            }
        }

        return builder.BuildAndClear();
    }

    private GreenAttributeList ParseAttributeList()
    {
        var openBracket = ExpectToken(SyntaxKind.OpenBracketToken);
        var attributes = ParseCommaSeparatedSyntaxList(
            ref openBracket,
            SyntaxKind.CloseBracketToken,
            static @this => @this.IsPossibleAttribute(),
            static @this => @this.ParseAttribute(),
            SkipBadAttributeListTokens,
            allowTrailingSeparator: false,
            requireOneElement: true,
            allowSemicolonAsSeparator: false
        );

        return new GreenAttributeList(openBracket, attributes, ExpectToken(SyntaxKind.CloseBracketToken));

        static PostSkipAction SkipBadAttributeListTokens(
            LanguageParser @this,
            ref GreenToken openBracket,
            GreenSeparatedList<GreenAttribute>.Builder list,
            SyntaxKind expectedKind,
            ReadOnlySpan<SyntaxKind> closeKinds
        )
        {
            return @this.SkipBadSeparatedListTokensWithExpectedKind(
                ref openBracket,
                list,
                static p => p.CurrentToken.Kind != SyntaxKind.CommaToken && !p.IsPossibleAttribute(),
                static (p, closeKinds) => closeKinds.Contains(p.CurrentToken.Kind),
                expectedKind,
                closeKinds
            );
        }
    }

    private bool IsAttributeTerminator()
    {
        return CurrentToken.Kind == SyntaxKind.CloseBracketToken || IsPossibleAttributeList();
    }

    private bool IsPossibleAttributeList()
    {
        return CurrentToken.Kind == SyntaxKind.OpenBracketToken;
    }

    private bool IsPossibleAttribute()
    {
        return IsTrueIdentifier();
    }

    private GreenAttribute ParseAttribute()
    {
        var type = ParseNamedType();
        var arguments = CurrentToken.Kind == SyntaxKind.OpenParenToken ? ParseArgumentList() : null;
        return new GreenAttribute(type, arguments);
    }

    private GreenSyntaxList<GreenToken> ParseModifiers()
    {
        var builder = GreenSyntaxList.CreateBuilder<GreenToken>();
        loop:
        while (!AtEnd)
        {
            var newModifier = GetModifier(CurrentToken);

            GreenToken? modifierToken;
            switch (newModifier)
            {
                case DeclarationModifiers.File:
                    if (!ParseAsModifier(out modifierToken))
                        break loop;

                    break;
                case DeclarationModifiers.None:
                    break loop;
                default:
                    modifierToken = ConsumeToken();
                    break;
            }

            builder.Add(modifierToken);
        }

        return builder.BuildAndClear();

        bool ParseAsModifier([NotNullWhen(true)] out GreenToken? modifier)
        {
            if (!ShouldContextualKeywordBeTreatedAsModifier())
            {
                modifier = null;
                return false;
            }

            modifier = ConvertToKeyword(ConsumeToken());
            return true;
        }
    }

    private bool ShouldContextualKeywordBeTreatedAsModifier()
    {
        Debug.Assert(
            CurrentToken.Kind == SyntaxKind.IdentifierToken && GetModifier(CurrentToken) != DeclarationModifiers.None
        );

        var next = PeekToken(1);
        if (IsNonContextualModifier(next) || next.Kind.IsMemberDeclarationStarter)
            return true;

        // If we see one of these it's likely that we're looking at a field declaration that may or may not have omitted
        // the type declaration.
        if (next.Kind is SyntaxKind.ColonToken or SyntaxKind.EqualToken or SyntaxKind.SemicolonToken)
            return false;

        return next.Kind is SyntaxKind.EofToken or SyntaxKind.CloseBraceToken or SyntaxKind.NamespaceKeyword;
    }

    private static bool IsNonContextualModifier(GreenToken token)
    {
        return token.ContextualKind.IsContextual && GetModifier(token) != DeclarationModifiers.None;
    }

    private static GreenToken ConvertToKeyword(GreenToken token)
    {
        return token.Kind == SyntaxKind.IdentifierToken ? ReplaceWithContextualKeyword(token) : token;
    }

    private static DeclarationModifiers GetModifier(GreenToken token)
    {
        return GetModifier(token.Kind, token.ContextualKind);
    }

    private static DeclarationModifiers GetModifier(SyntaxKind kind, SyntaxKind contextualKind)
    {
        return kind switch
        {
            SyntaxKind.PublicKeyword => DeclarationModifiers.Public,
            SyntaxKind.InternalKeyword => DeclarationModifiers.Internal,
            SyntaxKind.ProtectedKeyword => DeclarationModifiers.Protected,
            SyntaxKind.PrivateKeyword => DeclarationModifiers.Private,
            SyntaxKind.ExternKeyword => DeclarationModifiers.Extern,
            SyntaxKind.StaticKeyword => DeclarationModifiers.Static,
            SyntaxKind.MutKeyword => DeclarationModifiers.Mutable,
            SyntaxKind.OpenKeyword => DeclarationModifiers.Open,
            SyntaxKind.AbstractKeyword => DeclarationModifiers.Abstract,
            SyntaxKind.VirtualKeyword => DeclarationModifiers.Virtual,
            SyntaxKind.OverrideKeyword => DeclarationModifiers.Override,
            SyntaxKind.FinalKeyword => DeclarationModifiers.Final,
            SyntaxKind.NewKeyword => DeclarationModifiers.New,
            SyntaxKind.IdentifierToken => contextualKind switch
            {
                SyntaxKind.FileKeyword => DeclarationModifiers.File,
                SyntaxKind.FlagsKeyword => DeclarationModifiers.Flags,
                SyntaxKind.RequiredKeyword => DeclarationModifiers.Required,
                SyntaxKind.PartialKeyword => DeclarationModifiers.Partial,
                SyntaxKind.ClosedKeyword => DeclarationModifiers.Closed,
                _ => DeclarationModifiers.None,
            },
            _ => DeclarationModifiers.None,
        };
    }

    private GreenTypeSpecifier? ParseTypeSpecifier()
    {
        var colon = MatchToken(SyntaxKind.ColonToken);
        if (colon is null)
            return null;

        return new GreenTypeSpecifier(colon, ParseType());
    }

    private GreenTypeSpecifier ParseRequiredTypeSpecifier()
    {
        return new GreenTypeSpecifier(ExpectToken(SyntaxKind.ColonToken), ParseType());
    }

    private GreenType ParseType(NameOptions options = NameOptions.None)
    {
        var type = ParseBaseType(options);

        while (!AtEnd)
        {
            switch (CurrentToken.Kind)
            {
                case SyntaxKind.AmpToken:
                    type = new GreenReferenceType(type, null, ConsumeToken());
                    break;
                case SyntaxKind.MutKeyword:
                    type = new GreenReferenceType(type, ConsumeToken(), ExpectToken(SyntaxKind.AmpToken));
                    break;
                case SyntaxKind.OpenBracketToken:
                {
                    var openBracket = ConsumeToken();
                    var expression = CurrentToken.Kind != SyntaxKind.CloseBracketToken ? ParseExpression() : null;
                    type = new GreenArrayType(type, openBracket, expression, ExpectToken(SyntaxKind.CloseBracketToken));
                    break;
                }
                case SyntaxKind.QuestionToken:
                    type = new GreenNullableType(type, ConsumeToken());
                    break;
                default:
                    return type;
            }
        }

        return type;
    }

    private GreenType ParseBaseType(NameOptions options = NameOptions.None)
    {
        return CurrentToken.Kind.IsBuiltInType ? new GreenPredefinedType(ConsumeToken()) : ParseNamedType(options);
    }

    private GreenNamedType ParseNamedType(NameOptions options = NameOptions.None)
    {
        return new GreenNamedType(ParseName(options));
    }

    private GreenName ParseName(NameOptions options = NameOptions.None)
    {
        GreenName name = CurrentToken.Kind switch
        {
            SyntaxKind.DoubleColonToken => new GreenGloballyQualifiedName(
                ExpectToken(SyntaxKind.DoubleColonToken),
                ParseSimpleName(options)
            ),
            { IsBuiltInType: true } when PeekToken(1).Kind is SyntaxKind.DoubleColonToken =>
                new GreenPrimitiveQualifiedName(
                    ConsumeToken(),
                    ExpectToken(SyntaxKind.DoubleColonToken),
                    ParseSimpleName(options)
                ),
            _ => ParseSimpleName(options),
        };

        while (!AtEnd)
        {
            var separator = MatchToken(SyntaxKind.DoubleColonToken);
            if (separator is null)
                break;

            name = new GreenQualifiedName(name, separator, ParseSimpleName(options));
        }

        return name;
    }

    private GreenSimpleName ParseSimpleName(NameOptions options)
    {
        return new GreenSimpleName(ExpectToken(SyntaxKind.IdentifierToken), ParseGenericArguments(options));
    }

    private bool IsEndOfGenericArgumentList()
    {
        return CurrentToken.Kind == SyntaxKind.GreaterToken;
    }

    private GreenGenericArgumentList? ParseGenericArguments(NameOptions options)
    {
        if (CurrentToken.Kind != SyntaxKind.LessToken)
            return null;

        ScanGenericArgumentListResult scanResult;
        using (new ResetPoint(this))
        {
            scanResult = ScanGenericArgumentList(options);
        }

        if (
            scanResult != ScanGenericArgumentListResult.DefinitelyYes
            && (
                scanResult != ScanGenericArgumentListResult.MaybeYes
                || !options.HasFlag(NameOptions.InGenericArgumentList)
            )
        )
        {
            return null;
        }

        Debug.Assert(CurrentToken.Kind == SyntaxKind.LessToken);
        return ParseGenericArgumentList();
    }

    private ScanGenericArgumentListResult ScanGenericArgumentList(NameOptions options)
    {
        if (CurrentToken.Kind != SyntaxKind.LessToken)
        {
            return ScanGenericArgumentListResult.DefinitelyNo;
        }

        // We really only have ambiguity issues in an expression context
        if (!options.HasFlag(NameOptions.InExpression))
        {
            return ScanGenericArgumentListResult.DefinitelyYes;
        }

        var (kind, isDefinitelyTypeArgumentList) = ScanPossibleGenericArgumentList();
        if (kind == ScanGenericKind.NotValid)
        {
            return ScanGenericArgumentListResult.DefinitelyNo;
        }

        if (isDefinitelyTypeArgumentList)
        {
            return ScanGenericArgumentListResult.DefinitelyYes;
        }

        return CurrentToken.Kind switch
        {
            SyntaxKind.OpenParenToken
            or SyntaxKind.CloseParenToken
            or SyntaxKind.CloseBracketToken
            or SyntaxKind.CloseBraceToken
            or SyntaxKind.ColonToken
            or SyntaxKind.SemicolonToken
            or SyntaxKind.PeriodToken
            or SyntaxKind.QuestionToken
            or SyntaxKind.EqualEqualToken
            or SyntaxKind.BangEqualToken
            or SyntaxKind.PipeToken
            or SyntaxKind.CaretToken
            or SyntaxKind.AmpAmpToken // e is A<B> && e
            or SyntaxKind.PipePipeToken // e is A<B> || e
            or SyntaxKind.LessToken // e is A<B> < C
            or SyntaxKind.LessEqualToken // e is A<B> <= C
            or SyntaxKind.GreaterEqualToken // e is A<B> >= C
            or SyntaxKind.AsKeyword // e is A<B> as C
            or SyntaxKind.OpenBraceToken // A<B> { } (used for aggregate construction)
            => ScanGenericArgumentListResult.DefinitelyYes,
            SyntaxKind.AmpToken
                when PeekToken(1).Kind
                    == SyntaxKind.AmpToken // e is A<B> & e
            => ScanGenericArgumentListResult.DefinitelyYes,
            SyntaxKind.GreaterToken
                when options.HasFlag(NameOptions.AfterIs) && PeekToken(1).Kind != SyntaxKind.GreaterToken =>
            // The form `e is A<B> > C` is valid. We want to scan 1 more token ahead because it may collapse that
            // into a right shift operator (>>) which creates an ambiguity.
            ScanGenericArgumentListResult.DefinitelyYes,
            SyntaxKind.IdentifierToken when IsPossiblePatternVariable() => ScanGenericArgumentListResult.DefinitelyYes,
            SyntaxKind.IdentifierToken => ScanGenericArgumentListResult.MaybeYes,
            SyntaxKind.EofToken =>
            // Useful for parsing expressions in isolation
            ScanGenericArgumentListResult.DefinitelyYes,
            SyntaxKind.ArrowToken =>
            // For switch expressions `e switch { A<B> => 1 }`
            ScanGenericArgumentListResult.DefinitelyYes,
            _ => ScanGenericArgumentListResult.MaybeYes,
        };

        bool IsPossiblePatternVariable()
        {
            return options.HasAnyFlag(NameOptions.AfterIs | NameOptions.DefinitePattern)
                || (
                    options.HasFlag(NameOptions.AfterTupleComma)
                    && PeekToken(1).Kind is SyntaxKind.CommaToken or SyntaxKind.CloseParenToken
                )
                || (
                    options.HasFlag(NameOptions.FirstElementOfPossibleTupleLiteral)
                    && PeekToken(1).Kind is SyntaxKind.CommaToken
                );
        }
    }

    private ScanGenericListResult ScanPossibleGenericArgumentList()
    {
        var isDefinitelyTypeArgumentList = false;
        Debug.Assert(CurrentToken.Kind == SyntaxKind.LessToken);

        var kind = ScanGenericKind.GenericTypeOrExpression;

        do
        {
            ConsumeToken();

            if (CurrentToken.Kind == SyntaxKind.GreaterToken)
            {
                return new ScanGenericListResult(kind, isDefinitelyTypeArgumentList);
            }

            if (CurrentToken.Kind == SyntaxKind.CommaToken)
            {
                continue;
            }

            var lastScannedGeneric = ScanGenericArg();
            switch (lastScannedGeneric)
            {
                case ScanGenericKind.NotValid:
                    return new ScanGenericListResult(kind, isDefinitelyTypeArgumentList);
                case ScanGenericKind.MustBeType:
                case ScanGenericKind.ConstantExpression:
                    isDefinitelyTypeArgumentList =
                        isDefinitelyTypeArgumentList
                        || CurrentToken.Kind is SyntaxKind.CommaToken or SyntaxKind.GreaterToken;
                    kind = ScanGenericKind.GenericTypeOrFunction;
                    break;

                case ScanGenericKind.NullableType:
                    isDefinitelyTypeArgumentList =
                        isDefinitelyTypeArgumentList
                        || CurrentToken.Kind is SyntaxKind.CommaToken or SyntaxKind.GreaterToken;
                    if (isDefinitelyTypeArgumentList)
                    {
                        kind = ScanGenericKind.GenericTypeOrFunction;
                    }

                    // If we fall through we want to not set 'kind' to handle ternaries and null coallsesne
                    break;
                case ScanGenericKind.GenericTypeOrFunction:
                    kind = ScanGenericKind.GenericTypeOrFunction;
                    break;
                case ScanGenericKind.GenericTypeOrExpression:
                    if (!isDefinitelyTypeArgumentList)
                    {
                        isDefinitelyTypeArgumentList = CurrentToken.Kind == SyntaxKind.CommaToken;
                        kind = ScanGenericKind.GenericTypeOrFunction;
                    }
                    break;
                case ScanGenericKind.NonGenericTypeOrExpression:
                    // Explicitly keeping this case despite the fact it does nothing.
                    break;
            }
        } while (CurrentToken.Kind == SyntaxKind.CommaToken);

        if (CurrentToken.Kind != SyntaxKind.GreaterToken)
        {
            if (CurrentToken.Kind is SyntaxKind.IdentifierToken)
            {
                return new ScanGenericListResult(kind, isDefinitelyTypeArgumentList);
            }

            return new ScanGenericListResult(ScanGenericKind.NotValid, isDefinitelyTypeArgumentList);
        }

        ConsumeToken();

        isDefinitelyTypeArgumentList = isDefinitelyTypeArgumentList || CurrentToken.Kind is SyntaxKind.CloseParenToken;
        if (isDefinitelyTypeArgumentList)
        {
            kind = ScanGenericKind.GenericTypeOrFunction;
        }

        return new ScanGenericListResult(kind, isDefinitelyTypeArgumentList);
    }

    private ScanGenericKind ScanGenericArg()
    {
        if (CurrentToken.Kind.IsLiteral)
        {
            ConsumeToken();
            return ScanGenericKind.ConstantExpression;
        }

        if (CurrentToken.Kind is SyntaxKind.MinusToken or SyntaxKind.PlusToken && PeekToken(1).Kind.IsNumericLiteral)
        {
            ConsumeToken();
            ConsumeToken();
            return ScanGenericKind.ConstantExpression;
        }

        if (
            CurrentToken.ContextualKind is not SyntaxKind.ExprKeyword
            || PeekToken(1).Kind is SyntaxKind.CommaToken or SyntaxKind.GreaterToken
        )
        {
            return ScanTypeArgument();
        }

        ConsumeToken();
        ScanGenericExpression();
        return ScanGenericKind.ConstantExpression;

        void ScanGenericExpression()
        {
            var parenDepth = 0;
            while (true)
            {
                switch (CurrentToken.Kind)
                {
                    case SyntaxKind.CommaToken or SyntaxKind.GreaterToken when parenDepth == 0:
                        return;
                    case SyntaxKind.OpenParenToken:
                        parenDepth++;
                        break;
                    case SyntaxKind.CloseParenToken:
                        // If we see a close parenthesis this may mean we broke out of a nested context
                        if (parenDepth == 0)
                        {
                            return;
                        }

                        parenDepth--;
                        break;
                }

                ConsumeToken();
            }
        }
    }

    private ScanGenericKind ScanTypeArgument()
    {
        ScanGenericKind result = default;

        if (CurrentToken.Kind is SyntaxKind.IdentifierToken)
        {
            result = ScanNamedTypePart();
            if (result == ScanGenericKind.NotValid)
                return result;

            while (CurrentToken.Kind is SyntaxKind.DoubleColonToken)
            {
                ConsumeToken();
                result = ScanNamedTypePart();
                if (result == ScanGenericKind.NotValid)
                    return result;
            }
        }
        else if (CurrentToken.Kind.IsBuiltInType)
        {
            ConsumeToken();
            return ScanGenericKind.MustBeType;
        }

        var lastTokenPosition = -1;
        loop:
        while (IsMakingProgress(ref lastTokenPosition))
        {
            switch (CurrentToken.Kind)
            {
                case SyntaxKind.QuestionToken:
                    ConsumeToken();
                    result = ScanGenericKind.MustBeType;
                    break;
                case SyntaxKind.MutKeyword when PeekToken(1).Kind is SyntaxKind.AmpToken:
                    ConsumeToken();
                    ConsumeToken();
                    result = ScanGenericKind.MustBeType;
                    break;
                case SyntaxKind.AmpToken:
                    switch (result)
                    {
                        case ScanGenericKind.GenericTypeOrExpression or ScanGenericKind.NonGenericTypeOrExpression:
                            ConsumeToken();
                            result = ScanGenericKind.ReferenceOrAnd;
                            break;
                        case ScanGenericKind.GenericTypeOrFunction:
                            ConsumeToken();
                            result = ScanGenericKind.MustBeType;
                            break;
                    }

                    break;

                case SyntaxKind.OpenBracketToken:
                    ConsumeToken();
                    if (CurrentToken.Kind != SyntaxKind.CloseBracketToken)
                    {
                        ScanArraySizeExpression();
                    }

                    if (CurrentToken.Kind != SyntaxKind.CloseBracketToken)
                    {
                        return ScanGenericKind.NotValid;
                    }

                    ConsumeToken();
                    result = ScanGenericKind.MustBeType;
                    break;
                default:
                    break loop;
            }
        }

        return result;

        void ScanArraySizeExpression()
        {
            var bracketDepth = 0;
            while (true)
            {
                switch (CurrentToken.Kind)
                {
                    case SyntaxKind.CommaToken or SyntaxKind.GreaterToken when bracketDepth == 0:
                        return;
                    case SyntaxKind.OpenBracketToken:
                        bracketDepth++;
                        break;
                    case SyntaxKind.CloseBracketToken:
                        // If we see a close parenthesis this may mean we broke out of a nested context
                        if (bracketDepth == 0)
                        {
                            return;
                        }

                        bracketDepth--;
                        break;
                }

                ConsumeToken();
            }
        }
    }

    private ScanGenericKind ScanNamedTypePart()
    {
        if (CurrentToken.Kind != SyntaxKind.IdentifierToken || !IsTrueIdentifier())
        {
            return ScanGenericKind.NotValid;
        }

        ConsumeToken();
        if (CurrentToken.Kind != SyntaxKind.LessToken)
            return ScanGenericKind.NonGenericTypeOrExpression;
        var (kind, _) = ScanPossibleGenericArgumentList();
        return kind;
    }

    private GreenGenericArgumentList ParseGenericArgumentList()
    {
        var open = ExpectToken(SyntaxKind.LessToken);

        var builder = GreenSeparatedList.CreateBuilder<GreenGenericArgument>();
        using var scope = EnterTerminatorStateScope(TerminatorState.IsEndOfGenericArgumentList);

        builder.AddItem(ParseGenericArgument());
        while (true)
        {
            if (CurrentToken.Kind == SyntaxKind.GreaterToken)
                break;

            if (TokenBreaksArgumentList(CurrentToken))
            {
                break;
            }

            if (CurrentToken.Kind is SyntaxKind.IdentifierToken && TokenBreaksArgumentList(PeekToken(1)))
            {
                break;
            }

            if (CurrentToken.Kind is SyntaxKind.IdentifierToken && PeekToken(1).Kind is SyntaxKind.CloseBracketToken)
            {
                break;
            }

            if (CurrentToken.Kind == SyntaxKind.CommaToken || IsPossibleGenericArgument())
            {
                builder.AddSeparator(ExpectToken(SyntaxKind.CommaToken));
                builder.AddItem(ParseGenericArgument());
            }
            else if (SkipBadGenericArgumentListTokens(builder, SyntaxKind.CommaToken) == PostSkipAction.Abort)
            {
                break;
            }
        }

        var close = ExpectToken(SyntaxKind.GreaterToken);

        return new GreenGenericArgumentList(open, builder.BuildAndClear(), close);

        static bool TokenBreaksArgumentList(GreenToken token)
        {
            return token.Kind
                is SyntaxKind.OpenParenToken
                    or SyntaxKind.LessToken
                    or SyntaxKind.CloseParenToken
                    or SyntaxKind.SemicolonToken
                    or SyntaxKind.OpenBraceToken
                    or SyntaxKind.CloseBraceToken
                    or SyntaxKind.EqualToken
                    or SyntaxKind.ArrowToken
                    or SyntaxKind.ThisKeyword;
        }
    }

    private PostSkipAction SkipBadGenericArgumentListTokens(
        GreenSeparatedList<GreenGenericArgument>.Builder list,
        SyntaxKind expectedKind
    )
    {
        GreenToken temp = null!;
        Debug.Assert(list.Count > 0);
        return SkipBadSeparatedListTokensWithExpectedKind(
            ref temp,
            list,
            static p => p.CurrentToken.Kind != SyntaxKind.CommaToken && !p.IsPossibleGenericArgument(),
            static (p, _) => p.CurrentToken.Kind == SyntaxKind.GreaterToken,
            expectedKind
        );
    }

    private bool IsPossibleGenericArgument()
    {
        return IsPossibleType()
            || CurrentToken.Kind.IsLiteral
            || (
                CurrentToken.Kind is SyntaxKind.MinusToken or SyntaxKind.PlusToken && PeekToken(1).Kind.IsNumericLiteral
            )
            || CurrentToken.ContextualKind == SyntaxKind.ExprKeyword;
    }

    private GreenGenericArgument ParseGenericArgument()
    {
        if (CurrentToken.Kind.IsLiteral || CurrentToken.Kind is SyntaxKind.MinusToken or SyntaxKind.PlusToken)
        {
            return new GreenExpressionArgument(null, ParsePrimaryExpression());
        }

        if (CurrentToken.ContextualKind == SyntaxKind.ExprKeyword)
        {
            return new GreenExpressionArgument(ReplaceWithContextualKeyword(ConsumeToken()), ParseExpression());
        }

        var type = ParseType(NameOptions.InGenericArgumentList);
        // If we have an unqualified generic name, then we may have either a type or a constant identitifer
        if (type is GreenNamedType { Identifier: var identifier } && IsPossibleAmbiguousName(identifier))
        {
            return new GreenIdentifierGenericArgument(identifier);
        }

        return new GreenTypeArgument(type);

        static bool IsPossibleAmbiguousName(GreenName name)
        {
            return name.GenericArguments is null;
        }
    }

    private GreenInitializer? ParseInitializer()
    {
        var equal = MatchToken(SyntaxKind.EqualToken);
        return equal is not null ? new GreenInitializer(equal, ParseExpression()) : null;
    }

    private GreenParameterList ParseParameterList()
    {
        var open = ExpectToken(SyntaxKind.OpenParenToken);

        GreenSeparatedList<GreenParameter> parameters;

        using (EnterTerminatorStateScope(TerminatorState.IsEndOfParameterList))
        {
            parameters = ParseCommaSeparatedSyntaxList(
                ref open,
                SyntaxKind.CloseParenToken,
                static @this => @this.IsPossibleParameter(),
                static @this => @this.ParseParameter(),
                SkipBadParameterListTokens,
                allowTrailingSeparator: false,
                requireOneElement: false,
                allowSemicolonAsSeparator: false
            );
        }

        return new GreenParameterList(open, parameters, ExpectToken(SyntaxKind.CloseParenToken));

        static PostSkipAction SkipBadParameterListTokens(
            LanguageParser @this,
            ref GreenToken open,
            GreenSeparatedList<GreenParameter>.Builder list,
            SyntaxKind expectedKind,
            ReadOnlySpan<SyntaxKind> closeKinds
        )
        {
            return @this.SkipBadSeparatedListTokensWithExpectedKind(
                ref open,
                list,
                static p => p.CurrentToken.Kind != SyntaxKind.CommaToken && !p.IsPossibleParameter(),
                static (p, closeKinds) => closeKinds.Contains(p.CurrentToken.Kind),
                expectedKind,
                closeKinds
            );
        }
    }

    private bool IsEndOfParameterList()
    {
        return CurrentToken.Kind
            is SyntaxKind.CloseParenToken
                or SyntaxKind.CloseBracketToken
                or SyntaxKind.SemicolonToken;
    }

    private GreenBracketedParameterList ParseBracketedParameterList()
    {
        var open = ExpectToken(SyntaxKind.OpenBracketToken);

        GreenSeparatedList<GreenParameter> parameters;

        using (EnterTerminatorStateScope(TerminatorState.IsEndOfParameterList))
        {
            parameters = ParseCommaSeparatedSyntaxList(
                ref open,
                SyntaxKind.CloseBracketToken,
                static @this => @this.IsPossibleParameter(),
                static @this => @this.ParseParameter(),
                SkipBadParameterListTokens,
                allowTrailingSeparator: false,
                requireOneElement: false,
                allowSemicolonAsSeparator: false
            );
        }

        return new GreenBracketedParameterList(open, parameters, ExpectToken(SyntaxKind.CloseBracketToken));

        static PostSkipAction SkipBadParameterListTokens(
            LanguageParser @this,
            ref GreenToken open,
            GreenSeparatedList<GreenParameter>.Builder list,
            SyntaxKind expectedKind,
            ReadOnlySpan<SyntaxKind> closeKinds
        )
        {
            return @this.SkipBadSeparatedListTokensWithExpectedKind(
                ref open,
                list,
                static p => p.CurrentToken.Kind != SyntaxKind.CommaToken && !p.IsPossibleParameter(),
                static (p, closeKinds) => closeKinds.Contains(p.CurrentToken.Kind),
                expectedKind,
                closeKinds
            );
        }
    }

    private bool IsPossibleParameter()
    {
        return CurrentToken.Kind switch
        {
            SyntaxKind.OpenBracketToken or SyntaxKind.MutKeyword => true,
            SyntaxKind.IdentifierToken => IsTrueIdentifier(),
            _ => false,
        };
    }

    private GreenParameter ParseParameter()
    {
        return new GreenParameter(
            ParseAttributes(),
            MatchToken(SyntaxKind.MutKeyword),
            ExpectToken(SyntaxKind.IdentifierToken),
            ParseRequiredTypeSpecifier(),
            ParseInitializer()
        );
    }

    private GreenToken? ParseRefQualifier()
    {
        return MatchToken(SyntaxKind.RefKeyword)
            ?? MatchToken(SyntaxKind.MutKeyword)
            ?? MatchToken(SyntaxKind.ValueKeyword);
    }

    private GreenExpressionBody ParseExpressionBody()
    {
        return new GreenExpressionBody(ExpectToken(SyntaxKind.ArrowToken), ParseExpression());
    }

    private GreenArgumentList ParseArgumentList()
    {
        var openParen = ExpectToken(SyntaxKind.OpenParenToken);
        var args = ParseCommaSeparatedSyntaxList(
            ref openParen,
            SyntaxKind.CloseParenToken,
            static @this => @this.IsPossibleArgument(),
            static @this => @this.ParseArgument(),
            SkipBadArgumentTokens,
            allowTrailingSeparator: false,
            requireOneElement: false,
            allowSemicolonAsSeparator: false
        );

        return new GreenArgumentList(openParen, args, ExpectToken(SyntaxKind.CloseParenToken));

        static PostSkipAction SkipBadArgumentTokens(
            LanguageParser @this,
            ref GreenToken openBracket,
            GreenSeparatedList<GreenArgument>.Builder list,
            SyntaxKind expectedKind,
            ReadOnlySpan<SyntaxKind> closeKinds
        )
        {
            return @this.SkipBadSeparatedListTokensWithExpectedKind(
                ref openBracket,
                list,
                static p => p.CurrentToken.Kind != SyntaxKind.CommaToken && !p.IsPossibleArgument(),
                static (p, closeKinds) => closeKinds.Contains(p.CurrentToken.Kind),
                expectedKind,
                closeKinds
            );
        }
    }

    private bool IsPossibleArgument()
    {
        return CurrentToken.Kind == SyntaxKind.IdentifierToken || IsPossibleExpression();
    }

    private GreenArgument ParseArgument()
    {
        return new GreenArgument(ParseNamedParameter(), ParseExpression());
    }

    private GreenNamedParameter? ParseNamedParameter()
    {
        if (CurrentToken.Kind != SyntaxKind.IdentifierToken || PeekToken(1).Kind != SyntaxKind.ColonToken)
            return null;

        return new GreenNamedParameter(ExpectToken(SyntaxKind.IdentifierToken), ExpectToken(SyntaxKind.ColonToken));
    }

    private GreenElseClause? ParseElseClause()
    {
        var elseToken = MatchToken(SyntaxKind.ElseKeyword);
        if (elseToken is null)
            return null;

        return CurrentToken.Kind == SyntaxKind.IfKeyword
            ? new GreenElseClause(elseToken, ParseIfStatement())
            : new GreenElseClause(elseToken, ParseBlock());
    }

    private readonly ref struct ResetPoint(LanguageParser parser) : IDisposable
    {
        private readonly int _position = parser.Position;
        private readonly TerminatorState _terminatorState = parser._terminatorState;
        private readonly SpecialContext _previousContext = parser._specialContext;

        private void Reset()
        {
            parser.Reset(_position);
            parser._terminatorState = _terminatorState;
            parser._specialContext = _previousContext;
        }

        public void Dispose()
        {
            Reset();
        }
    }

    private readonly ref struct ContextualScope : IDisposable
    {
        private readonly LanguageParser _parser;
        private readonly SpecialContext _previousContext;

        public ContextualScope(LanguageParser parser, SpecialContext context)
        {
            _parser = parser;
            _previousContext = parser._specialContext;
            parser._specialContext |= context;
        }

        public void Dispose()
        {
            _parser._specialContext = _previousContext;
        }
    }
}
