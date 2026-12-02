from tests.compiler_runner import assert_success, CompilerConfig


def test_hello_world(compiler_config: CompilerConfig):
    result = compiler_config.run_case("hello_world")
    assert_success(result)
