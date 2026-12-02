import os
from pathlib import Path
import shutil

import pytest

from tests.compiler_runner import CompilerConfig


@pytest.fixture(scope="session")
def compiler_config() -> CompilerConfig:
    compiler_path = Path(
        os.environ.get("PRISM_COMPILER_PATH", "../../build/bin/prismc.exe")
    )
    return construct_compiler_config(compiler_path)


@pytest.fixture(scope="session")
def clang_config() -> CompilerConfig:
    program_path = shutil.which("clang-cl")
    if program_path is None:
        raise RuntimeError("clang-cl not found")

    return construct_compiler_config(Path(program_path))


def construct_compiler_config(compiler_path: Path) -> CompilerConfig:
    file_root = Path(__file__).parent.resolve()
    if not compiler_path.is_absolute():
        compiler_path = file_root / compiler_path

    project_root = file_root.parent

    return CompilerConfig(
        compiler_path=compiler_path.resolve(),
        project_root=project_root,
        cases_dir=file_root / "cases",
        expected_dir=file_root / "expected",
        artifacts_dir=project_root / "artifacts",
        keep_artifacts=False,
        default_args=(),
    )
