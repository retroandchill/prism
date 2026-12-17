# 3. Lexical Structure

## 3.1 Source Text

Source text is defined as a sequence of Unicode code points arranged into one or more source files. A source file is stored on disk as a sequence of bytes, which are interpreted as UTF-8 encoded Unicode code points. Additionally compilers and build systems are allowed to allow for the usage of user-created programs that can generate additional source file, those will also encode unicode code points stored in whatever format the implementing compiler uses. Any source text that is later saved back to disk or is otherwise serialized into a binary format shall use UTF-8 encoding as the outbound result.

## 3.2 Whitespace and Comments

Whitespace is used to separate tokens and improve readability. Whitespace characters include spaces, tabs, and newlines.

Comments are used to provide additional information about the code and are ignored by the compiler. Single-line comments start with `//` and continue until the end of the line. Multi-line comments start with `/*` and end with `*/`. Any additional `/*` within a multi-line comment shall be ignored until a `*/` is found.

Additionally, a multi-line comment beginning with a `/**` may be interpreted as a documentation comment and may be used to generate documentation for the code. These comments shall have no bearing on the behavior of the resulting program.

A multi-line comment that does not end with a `*/` (i.e. reaches the end of file) shall produce a lexical error.

## 3.3 Tokens

Tokens are the smallest units of meaning in the source text. They are used to construct the abstract syntax tree (AST) of the program. Tokens include keywords, identifiers, literals, operators, and punctuation.

## 3.4 Keywords

Keywords are reserved words that have special meaning in the language. They cannot be used as identifiers, unless escaped (see section 3.5). Keywords are case-sensitive.

The following is the list of keywords:
- `namespace`
- `using`
- `public`
- `internal`
- `private`
- `var`
- `const`
- `sizeof`
- `func`
- `attribute`
- `class`
- `interface`
- `concept`
- `enum`
- `variant`
- `type`
- `extern`
- `return`
- `ref`
- `mut`
- `as`
- `if`
- `else`
- `while`
- `loop`
- `for`
- `break`
- `continue`
- `this`
- `null`
- `true`
- `false`
- `void`
- `bool`
- `i8`
- `i16`
- `i32`
- `i64`
- `i128`
- `isize`
- `u8`
- `u16`
- `u32`
- `u64`
- `u128`
- `usize`
- `f32`
- `f64`
- `char`
- `char16`
- `rune`
- `str`
- `default`
- `open`
- `virtual`
- `abstract`
- `override`
- `final`
- `new`
- `delete`

### 3.4.1 Contextual Keywords

Some keywords are only treated as such in certain contexts. These keywords are not reserved in all contexts and may be used as identifiers outside of those contexts.

The following keywords are contextual keywords:

| keyword | context(s) |
| ------- | ----------|
| `file` | declaration modifiers |
| `value` | reference qualifier |
| `constructor` | declarations |
| `expr` | generic arguments |
| `get` | property accessor declaration |
| `take` | property accessor declaration|
| `set` | property accessor declaration |
| `field` | property accessor body |
| `flags` | declaration modifiers |
| `partial` | declaration modifiers |
| `closed` | declaration modifiers |
| `where` | generic constraints |

## 3.5 Identifiers

An identifier is a sequence of one or more characters that denotes a name. An identifier shall begin with either an ACII letter or an underscore and is followed by zero or more ASCII letters, digits, or underscores. Identifiers are used to name variables, functions, types, and other program elements.

Additionally, an identifier can be escaped with `@`, by doing so it allows the identifier to share the same text as a keyword or contextual keyword. Any escaped identifier is treated as an identifier, and it is not erroneous to escape an identifier that is not a keyword or contextual keyword.

If outside a context where a contextual keyword is treated as a keyword, an identifier does not need to be escaped.

The following are examples of valid identifiers:
```prism
identifier
_prefixed
trailing1
multi_word
_123
@default
@take
@normal_word
```

The following examples are ill-formed:
```prism
1number
class
$unknown_character
@1number
@@only_one_please
@@@also_only_one
```

## 3.6 Literals

### 3.6.1 Numeric Literals

A numeric literal is a sequence of digits that represents a number. Numeric literals can be written in decimal, hexadecimal, or binary notation. Decimal literals are written as a sequence of digits. Hexadecimal literals are written as a sequence of digits and letters (0-9, A-F), prefixed with `0x` or `0X`. Binary literals are written as a sequence of digits (0 or 1), prefixed with `0b` or `0B`. Additionally, the digits can be separated using at most a single underscore (`_`), a numeric literal with more than one consecutive underscore shall not be treated as a valid number. An underscore shall have a valid digit on both sides of itself.

At numeric literal, can also have at most one (1) decimal point (`.`) to separate the whole number from the fractional part. This is known as a floating-point literal. This decimal point shall be allowed to not require any preceding digits. Thus making `.5` a valid literal. Floating point literals shall only be a sequence of decimal digits, the usage of a hexadecimal or binary prefix is incompatible with floating point literals.

A series of specific suffixes may also be used to indicate the specific numeric type of the literal. Those suffixes share the names with their underlying types ([See Sections 4.2.3 and 4.2.4](04-type-system.md#423-integer-types)), except `isize` and `usize`, which are written as `iz` and `uz` respectively. Floating point literals can only use suffixes associated with floating point types.

A floating point literal may also have either the `e` or `E` character, which indicates the start of the exponent part of the literal. The exponent part is a sequence of digits that represents the power of 10 to which the mantissa is raised. The exponent part may be preceded by a `+` or `-` sign to indicate whether the exponent is positive or negative. For example, `1.23e4` represents the number `1.23` multiplied by 10 raised to the power of 4, which is equal to `12300`. This may also be coupled with a type suffix, for instance `1.23e4f32` is a valid literal.

A floating point literal with an `e` or `E` as well as the optional sign, that fails to then supply a number is invalid, and shall emit an error.

### 3.6.2 Character Literals

A character literal represents a single encoding unit of text. They are written as a single character enclosed in single quotes (`'`). For example, `'a'` represents the character `a`. A character literal shall only contain a single character, no more or less.

A character literal may also be allowed also contain an escape sequence prefixed by a `\` character. For example `'\n'` is a valid character literal pertaining to a newline character.

Additionally, character literals may also allow for one of two prefixes before the leading `'` to be used to control encoding. The prefixes are `u` and `U`, which indicate that the character literal is encoded in UTF-16 and UTF-32 respectively. With no prefix, the character is treated as a UTF-8 unit.

A character literal shall contain a valid encoding unit of text. That unit may also fit within a single unit of the encoded type. For example, `'é'` is malformed, as the character `é` is spread across two UTF-8 units, however it is valid in UTF-16 and UTF-32.

#### 3.6.2.1 Valid Escape Sequences

The following escape sequences are valid within character literals. The minimum encoding indicates the lowest possible encoding that the sequence can be represented in. If the sequence cannot be represented in the specified encoding, the compiler shall emit an error.
An invalid escape sequence is one that is not listed in the table below. The compiler shall emit an error if an invalid escape sequence is encountered.

| Sequence| Meaning  | Minimum Encoding |
|----------|------------------|------------------|
| `\n`     | New Line | UTF-8            |
| `\t`     | Tab      | UTF-8            |
| `\r`     | Carriage Return | UTF-8            |
| `\\`     | Backslash (\) | UTF-8            |
| `\'`     | Single Quote (') | UTF-8            |
| `\"`     | Double Quote (") | UTF-8            |
| `\b`     | Backspace | UTF-8            |
| `\v`     | Vertical Tab | UTF-8            |
| `\0`     | Null terminator | UTF-8            |

### 3.6.3 String Literals

A string literal shall contain a valid sequence of encoding units of text. It is contained within two double quotes (`"`), and represents a sequence of UTF-8 units. A conforming compiler shall always treat string literals as UTF-8 encoded text, regardless of how the underlying text is stored. For instance a compiler written in C#, may use it's native UTF-16 string type, but shall always use UTF-8 when serializing the value of a string literal. If the length of the literal is requested, the output shall be in UTF-8.

Similar to character literals, string literals may also allow for any valid escape sequences to be used. Invalid escape sequences are ones that are not listed in the table above. The compiler shall emit an error if an invalid escape sequence is encountered. If an encountered character or escape sequence requires more than one UTF-8 byte to represent, the compiler shall split it into its corresponding code points and accept the program as valid.

A string literal shall not contain any unescaped newline characters. The presence of one results in a diagnostic that the string is unterminated, which is the same if the end of file is reached before the closing quote is encountered.

## 3.7 Operators and Punctuation

rism defines a set of operator and punctuator tokens that are recognized by the lexical grammar.

Operator tokens denote operations or participate in expression syntax.

Punctuator tokens delimit, separate, or otherwise structure program text.

The meaning of individual operator and punctuator tokens is defined in the relevant syntactic and semantic sections of this specification.

### 3.7.1 Primitive Tokens

The lexical grammar recognizes the following primitive operator and punctuator tokens:

- `[`
- `]`
- `(`
- `)`
- `{`
- `}`
- `.`
- `...`
- `&`
- `*`
- `*=`
- `+`
- `++`
- `+=`
- `-`
- `--`
- `-=`
- `~`
- `!`
- `!=`
- `/`
- `/=`
- `%`
- `%=`
- `<`
- `<<`
- `<<=`
- `<=>`
- `>`
- `^`
- `^=`
- `|`
- `||`
- `|=`
- `||=`
- `?`
- `??`
- `??=`
- `?.`
- `:`
- `::`
- `;`
- `=`
- `=>`
- `==`
- `,`


### 3.7.2 Composite Tokens

The following composite tokens are formed from adjacent primitives when within contexts where these tokens are requested. These contexts are primarily scoped to the handling of operator expressions. The primitive tokens that make up these composites, shall not contain any trivia between them. They are as follows:
- `&&`
- `&=`
- `&&=`
- `>>`
- `>>>`
- `>=`
- `>>=`
- `>>>=`
