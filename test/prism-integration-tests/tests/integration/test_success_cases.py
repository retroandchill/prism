from typing import Optional

import pytest

from tests.compiler_runner import (
    assert_success,
    CompilerConfig,
    run_output_executable,
    assert_exit_code,
    assert_stdout,
)


@pytest.mark.parametrize(
    ("case_name", "expected_exit_code", "expected_stdout"),
    [
        pytest.param("hello_world", 0, "Hello world!", id="hello_world"),
        pytest.param("wrapper_classes", 42, None, id="wrapper_classes"),
        pytest.param("method_access", 59, None, id="method_access"),
        pytest.param(
            "prefer_reference_overloads",
            39,
            None,
            id="prefer_reference_overloads",
        ),
        pytest.param(
            "rvalues_use_const_ref_overloads",
            50,
            None,
            id="rvalues_use_const_ref_overloads",
        ),
        pytest.param(
            "lvalues_can_use_value_overloads",
            210,
            None,
            id="lvalues_can_use_value_overloads",
        ),
        pytest.param(
            "value_property_getter",
            210,
            None,
            id="value_property_getter",
        ),
        pytest.param(
            "property_accessors",
            36,
            None,
            id="property_accessors",
        ),
        pytest.param(
            "conditional",
            31,
            None,
            id="conditional",
        ),
        pytest.param(
            "loops",
            4294967233,
            None,
            id="loops",
        ),
        pytest.param(
            "references",
            14,
            None,
            id="loops",
        ),
        pytest.param(
            "print_char_arrays",
            0,
            "Hello World",
            id="print_char_arrays",
        ),
        pytest.param(
            "indexing",
            9,
            None,
            id="indexing",
        ),
        pytest.param(
            "nullables",
            5,
            "null",
            id="nullables",
        ),
        pytest.param(
            "simple_generics",
            4,
            None,
            id="simple_generics",
        ),
        pytest.param(
            "concepts",
            0,
            "Woof!\nMeow!\n",
            id="concepts",
        ),
    ],
)
def test_success_case(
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
