import pytest

from tests.compiler_runner import assert_success, CompilerConfig, run_output_executable


@pytest.mark.parametrize(
    "data_type",
    [
        "i8",
        "i16",
        "i32",
        "i64",
        "isize",
        "u8",
        "u16",
        "u32",
        "u64",
        "usize",
        "f32",
        "f64",
    ],
)
def test_add(
    compiler_config: CompilerConfig, clang_config: CompilerConfig, data_type: str
):
    result = compiler_config.run_case(f"abi/add_{data_type}", "--kind", "static-lib")
    assert_success(result)

    target_dir = compiler_config.artifacts_dir / f"add_{data_type}"
    lib_file = target_dir / f"add_{data_type}.lib"
    final_executable = target_dir / "final.exe"
    result = clang_config.run_clang(
        f"abi/add_{data_type}", str(lib_file), f"/Fe{final_executable}"
    )
    assert_success(result)

    result = run_output_executable(final_executable)
    assert_success(result)
