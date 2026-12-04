from tests.compiler_runner import (
    assert_success,
    CompilerConfig,
    run_output_executable,
    assert_exit_code,
    assert_stdout,
)


def test_hello_world(compiler_config: CompilerConfig):
    result = compiler_config.run_case("hello_world")
    assert_success(result)

    final_executable = compiler_config.artifacts_dir / "hello_world" / "hello_world.exe"
    result = run_output_executable(final_executable)
    assert_stdout(result, "Hello world!")


def test_wrapper_classes(compiler_config: CompilerConfig):
    result = compiler_config.run_case("wrapper_classes")
    assert_success(result)

    final_executable = (
        compiler_config.artifacts_dir / "wrapper_classes" / "wrapper_classes.exe"
    )
    result = run_output_executable(final_executable)
    assert_exit_code(result, 42)
