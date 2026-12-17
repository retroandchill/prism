# 2. Notation and Terminology

## 2.1 Normative Language

The key words “shall”, “shall not”, “may”, “need not”, and “must” in this specification are to be interpreted as described in this section.

A conforming Prism implementation shall accept all well-formed programs and shall reject all ill-formed programs for which this specification requires a diagnostic.

“Shall” and “shall not” indicate mandatory requirements of either a program or an implementation.

“May” indicates that a behavior or implementation choice is permitted, but not required.

“Need not” indicates that a behavior is not required by this specification.

The word “must” is used only in explanatory text to emphasize a requirement already established by normative wording.

## 2.2 Grammar Notation

The syntactic and lexical grammar of Prism is written using a variant of Extended Backus-Naur Form (EBNF).

In grammar productions:

- a vertical bar `|` separates alternatives,
- parentheses `(` and `)` group subexpressions,
- brackets `[` and `]` denote an optional element,
- braces `{` and `}` denote zero or more repetitions,
- a postfix `*` denotes zero or more repetitions,
- a postfix `+` denotes one or more repetitions.

Terminal symbols are written in fixed-width text. Nonterminal symbols are written in italicized or otherwise distinguished text.

For example, the production

<pre><code>variable-declaration = "var" identifier [ ":" <i>type</i> ] [ "=" <i>expression</i> ] ";"</code></pre>

states that a variable declaration consists of a the var keyword, followed by an identifier, optionally followed by a type specifier and/or an initializer, and terminated by a semicolon.

Unless otherwise specified, the longest possible token is formed during lexical analysis.

## 2.3 Source Text and Tokens

Prism program is written as a sequence of Unicode code points arranged into one or more source files.

A token is the smallest meaningful syntactic element recognized by the lexical grammar. Examples of tokens include identifiers, keywords, literals, operators, and punctuators.

Whitespace and comments are not tokens, but may be used to separate adjacent tokens. Collectively these ignored characters are known as trivia.

When the interpretation of source text depends on tokenization, the lexical grammar takes precedence over any purely textual interpretation.

## 2.4 Names and Declarations

A name is a syntactic designation by which a program refers to an entity.

An identifier is a token that may be used, subject to the rules of the language, as part or all of a name.

A declaration is a syntactic construct that introduces an entity into a program. Examples of entities include variables, functions, types, modules, and type parameters.

A declaration may bind a name to an entity within a particular region of program text known as its scope.

A program is said to reference an entity when it uses a name or other construct that denotes that entity.

## 2.5 Types and Values

A type defines a set of values together with the operations permitted on those values.

A value is the result of evaluating an expression, reading storage, or forming a constant.

An expression has a type, which determines the set of values it may produce and the operations that may be applied to it.

Two occurrences of a type are the same type if and only if this specification defines them to denote the same type.

A value may be copied, moved, borrowed, or otherwise manipulated according to the rules defined in later sections of this specification.

## 2.6 Safety and Correctness Terms

A program is well-formed if it satisfies all syntactic and semantic rules required by this specification.

A program is ill-formed if it violates one or more rules required by this specification.

A diagnostic is a message produced by an implementation to report an error, warning, or other condition of interest.

Safe code is Prism code that is subject to the language's full static and dynamic safety guarantees.

An unsafe context is a region of program text within which certain operations are permitted that are otherwise rejected in safe code.

Undefined behavior is behavior for which this specification imposes no requirements.

Null-safe code is code in which the use of nullable values is restricted such that null is not dereferenced or otherwise used as a non-null value without an appropriate check or proof.

Memory-safe code is code in which the use of memory is restricted such that memory is not accessed outside the bound or lifetime of the memory in question.

## 2.7 Implementation-Defined and Undefined Behavior

Implementation-defined behavior is behavior where a conforming Prism implementation is permitted to choose among two or more possibilities, provided that the choice is documented.

Unspecified behavior is behavior for which this specification permits multiple possible outcomes and imposes no requirement that an implementation document which outcome is chosen in any particular case.

Undefined behavior is behavior for which this specification imposes no requirements on either the program or the implementation.

A conforming implementation may reject a construct whose execution would necessarily result in undefined behavior, but is not required to do so unless explicitly stated by this specification.

## 2.8 Examples and Notes

Examples in this specification are non-normative unless explicitly stated otherwise.

Notes, rationale, and explanatory text are non-normative and do not by themselves impose requirements on either programs or implementations.

Where normative text and an example disagree, the normative text takes precedence.
