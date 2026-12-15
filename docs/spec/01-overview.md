# 1. Overview

## 1.1 Purpose and Scope

This specification defines the core rules that govern the behavior of the programming language. This document is interested only in the high-level aspects of the language, such as syntax, semantics, and type system. It does not cover implementation details for the compiler, not does it detail the public API for compiler libraries.

## 1.2 Design Philosophy

As a low-level language, Prism is designed to be compiled to native machine code, with no need for any external runtime in order to execute programs. In terms of semantics, the language will be designed to be the most similar to languages like C++ and Rust. This means that the user will be mostly able to avoid needing to manually manage memory, relying on deterministic cleanup of memory and other resources, instead of relying on automated garbage collection. However, the ability to manually manage memory will still be available for usage in performance critical contexts.

The language is also intended to be memory safe and null safe, with a focus on ensuring that all referenced memory is valid and that the nullability of values and references  must be checked for null before being used. This will be primarily achieved through compile-time checks and any program that cannot be verified to be safe will be rejected. However, there are always cases in programs that are more complex, that these static rules may reject a program that is perfectly safe. For that purpose, the language will allow users to create an unsafe context which will allow for the usage of constructs that can bypass these rules, at the risk of causing undefined behavior if misused.

In terms of syntax, the language is intended to be familiar to users of languages like C++, C#, and Java, with C# being the primary influence. To that end the intent it to provide the user with language features to enable the writing of concise and expressive code, while still maintaining the high performance. The language is also intended to have a context-free grammar, meaning a program's syntax can be parsed without knowing what any of the referenced symbols actually mean. This means that things like the C-preprocessor are not going to be a feature in this language, although there will be constructs in the language to replace the most common uses of it, such as conditional compilation.
