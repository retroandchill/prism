# 4. Type System

## 4.1 Overview

A type system is a set of rules that defines the types of values that can be used in a programming language. It helps ensure that the code is correct and can be executed without errors. Prism is a statically typed language, which means that the type of a variable is determined at compile time and cannot be changed during runtime.

Most types have a fixed size determined by at compile-time, however there are a small subset of types that have no fixed size. These types are called unsized types, and are generally only accessible through some manner of indirection.

The basic syntax for defining a type is as follows:

<pre><code>
built-in-type = "void" | "bool" | "i8" | "i16" | "i32" | "i64" | "i128" | "isize" | "u8" | "u16" | "u32" | "u64" | "u128" | "usize"  | "f32" | "f64" | "char" | "char16" | "rune" | "str"

generic-argument = <i>type</i> | [ ( "+" | "-" ) ] literal | <i>name</i>i> | "expr" <i>expression</i>

generic-argument-list = "<" <i>generic-parameter</i> ("," <i>generic-parameter</i> )* ">"

simple-name = identifier [ <i>generic-argument-list</i> ]

qualified-name = <i>name</i> "::" <i>simple-name</i>

globally-qualified-name = "::" <i>name</i>

primitive-qualified-name = <i>built-in-type</i> "::" <i>name</i>

name = <i>simple-name</i> | <i>qualified-name</i> | <i>globally-qualified-name</i> | <i>primitive-qualified-name</i>

named-type = <i>built-in-type</i> | <i>name</i>

array-type = <i>type</i> "[" [ <i>expression</i> ] "]"

reference-type = <i>type</i> [ "mut" ] "&"

nullable-type = <i>type</i> "?"

type = <i>built-in-type</i> | <i>named-type</i> | <i>array-type</i> | <i>reference-type</i> | <i>nullable-type</i>
</code></pre>

### 4.1.1 Size and Alignment

All sized types have a fixed size and alignment. The represents how much space is needed to store a value of that type, while the alignment defines what number the physical address must be divisible by. A type shall have a size no smaller than 0, and an alignment no smaller than 1.

This spec will also make mention of certain types being pointer-sized. This means that the type has the same size and alignment as a pointer on the host system, which is defined as the number of bytes that represent an address. This will usually match the number of bytes that fit within a single register on the host system.

## 4.2 Built-In Types

The compiler recognizes a set of built-in types that are predefined and are the basic units upon which all other types are built. Internally, while their size and alignment are determined at compile-time, their keywords shall actually be aliases for specific fully qualified types within the standard library.

The mapping is as follows:

| Keyword | Full Name |
|---------|----------------|
| `void` | `std::Void` |
| `bool` | `std::Boolean` |
| `i8` | `std::Int8` |
| `i16` | `std::Int16` |
| `i32` | `std::Int32` |
| `i64` | `std::Int64` |
| `i128` | `std::Int128` |
| `isize` | `std::ISize` |
| `u8` | `std::UInt8` |
| `u16` | `std::UInt16` |
| `u32` | `std::UInt32` |
| `u64` | `std::UInt64` |
| `u128` | `std::UInt128` |
| `usize` | `std::USize` |
| `f32` | `std::Float32` |
| `f64` | `std::Float64` |
| `char` | `std::Char` |
| `char16`| `std::Char16` |
| `rune`| `std::Rune` |
| `str` | `std::Str` |

### 4.2.1 void

The `void` type actually represents the absence of a value and is used to indicate that a function does not return a value. It is special in that no value shall ever have a type of `void` and an expression that has a `void` type shall no be used on the right side of an assignment.

### 4.2.2 bool

A boolean value (or `bool`) is a value that can be either `true` or `false`. It shall be represented by a single byte (size and alignment of `1`) with either a value of `0` (`false`) or `1` (`true`). Any other value is invalid, and may result in undefined behavior.

### 4.2.3 Integer Types

The types `i8`, `i16`, `i32`, `i64`, `i128`, `u8`, `u16`, `u32`, `u64`, `u128`, `isize`, and `usize` are integer types. They represent whole numbers and can be used for counting, indexing, and other purposes. The size of these types is determined by the architecture of the system they are running on, and they can be signed or unsigned. All integer values shall be represented using 2s complement.

They shall be defined as follows:

| Type | Size (bytes) | Alignment (bytes) | Signed |
|---------|---------------|-------------------|--------|
| `i8` | 1 | 1| true |
| `i16` | 2 | 2| true |
| `i32` | 4 | 4| true |
| `i64` | 8 | 8| true |
| `i128` | 16 | 16| true |
| `isize` | pointer-width | pointer-width| true |
| `u8` | 1 | 1| false |
| `u16` | 2 | 2| false |
| `u32` | 4 | 4| false |
| `u64` | 8 | 8| false |
| `u128` | 16 | 16| false |
| `usize` | pointer-width | pointer-width| false |

### 4.2.4 Floating Point Types

The floating-point types `f32` and `f64` are used to represent real numbers. They shall shall be defined according to the IEEE-754 floating point standard with `f32` representing a single-precision value, and `f64` representing a double precision value.

Their size and alignment is as follows:

| Type | Size (bytes) | Alignment (bytes) |
|---------|---------------|-------------------|
| `f32` | 4 | 4 |
| `f64` | 8 | 8 |

### 4.2.5 Character Types

The types `char`, `char16`, and `rune` represent a single unicode codepoint for the encodings of UTF-8, UTF-16, and UTF-32 respectively. This means that `rune` shall always represent a full logical character, while `char` and `char16` may represent a single codepoint or part of a surrogate group for their encoding.

They shall be defined as follows:
| Type | Size (bytes) | Alignment (bytes) | Encoding |
|---------|---------------|-------------------|----------|
| `char` | 1 | 1 | UTF-8 |
| `char16` | 2 | 2 | UTF-16 |
| `rune` | 4 | 4 | UTF-32 |

### 4.2.6 String Types

The type `str` shall represent a dynamically sized type that represents a sequence of UTF-8 encoded characters. Due to its nature as a dynamic type it cannot be stored or used as a variable directly, requiring indirection to access.

## 4.3 User-Defined Types

In addition to the built-in types, Prism allows the user to define their own types, in order to create custom data structures and abstractions. They are broken into several distinct categories, each with their own set of rules and restrictions.

### 4.3.1 Classes

A class represents a user defined data structure that stores multiple other types in distinct locations known as fields. Each field has a unique name that can be used to access it. Classes may also couple their data with behaviors, known as methods.

Additionally, a class may extend at most one (1) other class to inherit all of its fields and methods. However, the extended class must indicate that it is open to inheritance. A class may also note that certain behaviors are able to be overridden by its subclasses. These are known as virtual methods. Furthermore, a class may also mark itself, or its behaviors as abstract, meaning they have no base implementation, and must be overridden.
Finally, a class my choose to implement any number of interfaces and concepts, the mechanics of which are defined below.

The size and layout of a class is determined by the size and layout of its fields. The size of a class at a minimum the sum of the fields rounded up to the nearest multiple of the alignment of the largest field. Each field must be aligned to the alignment of its type thus the compiler shall insert padding bytes to ensure that alignment. By default, the compiler may reorder fields from their declaration order to attempt to minimize the amount of padding bytes necessary to conform to the above rule. Attributes may be used to disable this feature if a stable layout is desired.

Reordering cannot rearrange the fields of a base class, and each additional field shall be optimized internally and placed after the base class fields.

Additionally, a type that declares any virtual methods or implements any interfaces, shall have a single pointer to a virtual dispatch table (vtable) in order to facilitate virtual dispatch through a reference to a base type or interface. This member is always placed as the first member of a class, unless it inherits from a base class that does not declare a vtable, in which case the vtable will be the first member after the base-class fields. A class with no data members and no vtable, takes up no space, and has no bearing on the class layout.

### 4.3.2 Interfaces

An interface represents a user defined contract for a set of behaviors that an implementing type must conform to. By declaring it inherits from an interface, an implementor shall implement all the behaviors as specified by the interface. The one exception to this is that interfaces may choose to provide default implementations for some of these behaviors. Most notably interface behaviors shall be defined that they can be dispatchable at runtime. Since an interface is only a contract, rather than an actual representation of data, an interface is considered unsized, and must be accessed through some degree of indirection.

### 4.3.3 Concepts

A concept is similar to an interface, but is a contract that is meant to be resolved and dispatched at compile-time, rather than at runtime. This provides concepts with far more freedom to define behavior contracts that cannot be resolved at runtime. Since concepts are meant to be resolved at compile-time, they must be accessed through a generic type parameter or some other mechanism.

### 4.3.4 Enums

An enum represents a user defined set of integer values. It is considered a discrete set of values, and shall have the same size an alignment as the integer type chosen to back it. If no integer type is specified, then the underlying type shall be `i32`. As they are essentially wrapper around an integer type, enums cannot define fields, but they may define methods. If an enum is coerced into a value outside its defined range, the behavior shall be undefined.

There are three kinds of enums: normal and flags. A regular enum is the discrete set of values described above. Flags on the other hand represent a set of integer values, representable by a single 1 bit in any position, that may be combined using bitwise operations.

Furthermore, an enum may be marked as `open` which relaxes the requirement that an enum only have a fixed set of values. This is useful for handling cases when interoping with external libraries that may allow for enums to define values outside the known range, at the expense of some of the optimizations for values defined below.

Enums may also implement concepts, but are not allowed to implement interfaces.

### 4.3.5 Variants

A variant is similar to an enum, in that it represents a discrete set of values. However, unlike enums, variants may have associated data, and may be used to represent a union of types. Due to this the mechanism that allows for flag or open representations shall not be applicable to variants. A variant shall only have one value active at time, and only the data associated with that value shall be accessible. Trying to coerce a variant to another alternative may result in undefined behavior.

Variants may implement both concepts and interfaces.

The layout of a variant shall involve overlaying the data of each value, so that the size is based on the largest value rather than the sum of all the values. The storage of the values is subject to the same alignment rules as class fields, and the compiler may rearrange these values to optimize that layout. Typically these values are accompanied by an additional tag field to indicate which value is active, however, the compiler may, if able, fold this into the underlying layout if it is able to find invalid values in the overlapped data to eliminate the extra tag.

Additionally, if a variant implements an interface, the compiler shall place the vtable pointer at the start of the variant, to ensure stable interface access behavior to that of classes.

### 4.3.6 Attributes

An attribute is a piece of metadata that can be attached to a declaration. Attributes can be used to provide additional information about a declaration, such as its purpose, its usage, or its behavior. Attributes can also be used to control the behavior of the compiler, such as enabling or disabling certain optimizations, or specifying the layout of a struct. Additionally, attributes on declarations shall be made visible to tooling by the compiler for usage by those tools. Since attributes are defined as compile-time metadata they may only be created and accessed at compile-time, with no ability to use them at runtime.

Attributes shall not be allowed implement interface or concepts.

### 4.3.7 Type Aliases

A type alias is a declaration that creates a new name for an existing type. Type aliases are useful for providing more descriptive names for types, or for creating shorter names for types that are used frequently. Type aliases are considered semantically the same as their referred type by the type system and may be used interchangeably with each other.

### 4.3.8 Generic Types

A generic type is a type that can be parameterized with either types or compile-time values. Generic types are useful for creating reusable code that can be used with different types or values. A generic type is not a distinct category of type, but rather a feature accessible to other types. All user defined types, except enums, are allowed to carry generic parameters. In order to be used outside a generic context, all the parameters must be specified to both concrete types and known constants respectively.

Generic parameters are specified by the following syntax at the end of a type's name:

<pre><code>generic-argument = <i>type</i> | [ ( "+" | "-" ) ] literal | <i>name</i>i> | "expr" <i>expression</i>

generic-argument-list = "<" <i>generic-parameter</i> ("," <i>generic-parameter</i> )* ">"</code></pre>

A type argument means that a type is substituted for a generic parameter in a generic type. Whereas a constant argument means that a compile-time value is substituted for a generic parameter in a generic type.

## 4.4 Derived Types

### 4.4.1 Arrays

An array is a type that represents a sequence of elements of the same type. Arrays are useful for storing and manipulating collections of data. An array can either be defined with a fixed size or a dynamic size. A fixed size array is considered a sized type, and the size may be defined as any expression, so long as it results in a value that can be determined at compile time. If a size is omitted the type shall be unsized, requiring indirection to access it.

The syntax used for an array type is:

<pre><code>array-type = <i>type</i> "[" [ <i>expression</i> ] "]"</code></pre>

The following are examples of array fixed types
```prism
i32[4] // Fixed size array of integers
String[x] // Fixed size array of user-defined type string (provided x is a constant)
bool[x + 1] // Fixed size array of bools using a compound expression (provided x is a constant))

char[] // Dynamic size array of characters
```

The memory representation of an array shall lay the data out contiguously in memory, with an alignment matching that of a single element, and a size represented by `T * N` where T represents the size of a single element and N represents the number of elements.


### 4.4.2 Nullable Types

A nullable type is a type that may or may not contain a value. Nullable types are useful for representing optional values, such as when a function may return a value or not. Nullable types are denoted by appending a question mark (?) to the end of the type.

The formal syntax for a nullable type is :

<pre><code>nullable-type = <i>type</i> "?"</code></pre>

The layout of a nullable type shall be of a pair of a boolean value indicating whether the value is present, and the value itself if it is present. Not that when in the null state, the underlying data may be uninitialized. Accessing the value of a nullable type that is null may result in undefined behavior.

Additionally, for types that have a fixed set of values (for example, enums, or references), the nullable type may be represented as the same as an underlying type, by using an available invalid representation to indicate the null state. This process is known as niche filling.

### 4.4.3 Reference Types

A reference type is a type that represents a reference to another value. It is denoted by appending an ampersand (&) to the end of the type. Optionally the `mut` keyword shall be used to indicate that the underlying data can be mutated. Otherwise, the underlying data shall only be readable.

The formal syntax for a reference type is:

<pre><code>reference-type = <i>type</i> [ "mut" ] "&"</code></pre>

Normally a reference type is laid out in memory as a single non-null (not 0) pointer to the underlying data, however, for types that are dynamically sized, a second pointer width value shall be used to represent either the size or the identity of the type, depending on the context.

For the following unsized types, this is how the reference type is laid out in memory. Note while this table only mentions immutable references, the same layout applies to mutable references.

| Type | Description | Layout |
|------|--------------------------|---------------------------------------------------------------------------------------------------------|
| A[]& | Array of an unknown size | A pointer to the start of the array, the length of the array (of type `usize`) |
| str& | A primitive string | A pointer to the start of the string, the length (in UTF-8 code points) of the string (of type `usize`) |

References to a class or a variant shall always be a pointer to the start of the class. The same rules apply to interfaces, unless it is involved in an inheritance hierarchy, in which there is a non-virtual base class, in which case the reference shall be a pointer to the offset location of the vtable to ensure predictable runtime behavior.

## 4.5 Reading Complex Type Specifications

The way a type is read is always done from right to left, with the rightmost type being the most significant. For example, the type `A[]&` is read as "a reference to an array of unknown size of type A".
