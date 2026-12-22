from typing import Optional

from tests.compiler_runner import (
    assert_success,
    CompilerConfig,
    run_output_executable,
    assert_exit_code,
    assert_stdout,
)


def _success_case(
    compiler_config: CompilerConfig,
    case_name: str,
    expected_exit_code: Optional[int],
    expected_stdout: Optional[str],
):
    result = compiler_config.run_case(case_name)
    assert_success(result)

    final_executable = compiler_config.artifacts_dir / case_name / f"{case_name}.exe"
    result = run_output_executable(final_executable)

    if expected_stdout is not None:
        assert_stdout(result, expected_stdout)

    if expected_exit_code is not None:
        assert_exit_code(result, expected_exit_code)


def test_hello_world(compiler_config: CompilerConfig):
    _success_case(compiler_config, "hello_world", 0, "Hello world!")


def test_wrapper_classes(compiler_config: CompilerConfig):
    _success_case(compiler_config, "wrapper_classes", 42, None)


def test_generic_wrapper(compiler_config: CompilerConfig):
    _success_case(compiler_config, "generic_wrapper", 42, None)


def test_method_access(compiler_config: CompilerConfig):
    _success_case(compiler_config, "method_access", 59, None)


def test_prefer_reference_overloads(compiler_config: CompilerConfig):
    _success_case(compiler_config, "prefer_reference_overloads", 39, None)


def test_rvalues_use_const_ref_overloads(compiler_config: CompilerConfig):
    _success_case(compiler_config, "rvalues_use_const_ref_overloads", 50, None)


def test_lvalues_can_use_value_overloads(compiler_config: CompilerConfig):
    _success_case(compiler_config, "lvalues_can_use_value_overloads", 210, None)


def test_value_property_getter(compiler_config: CompilerConfig):
    _success_case(compiler_config, "value_property_getter", 210, None)


def test_property_accessors(compiler_config: CompilerConfig):
    _success_case(compiler_config, "property_accessors", 36, None)


def test_conditional(compiler_config: CompilerConfig):
    _success_case(compiler_config, "conditional", 31, None)


def test_loops(compiler_config: CompilerConfig):
    _success_case(compiler_config, "loops", 4294967233, None)


def test_references(compiler_config: CompilerConfig):
    _success_case(compiler_config, "references", 14, None)


def test_print_char_arrays(compiler_config: CompilerConfig):
    _success_case(compiler_config, "print_char_arrays", 0, "Hello World")


def test_indexing(compiler_config: CompilerConfig):
    _success_case(compiler_config, "indexing", 9, None)


def test_nullables(compiler_config: CompilerConfig):
    _success_case(compiler_config, "nullables", 5, "null")


def test_simple_generics(compiler_config: CompilerConfig):
    _success_case(compiler_config, "simple_generics", 4, None)


def test_concepts(compiler_config: CompilerConfig):
    _success_case(compiler_config, "concepts", 0, "Woof!\nMeow!\n")
