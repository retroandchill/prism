import os
import subprocess
from dataclasses import dataclass
from pathlib import Path
from typing import Optional

CaseName = str | Path | list[str | Path] | tuple[str | Path, ...]


@dataclass
class RunResult:
    command: tuple[str, ...]
    exit_code: int
    stdout: str
    stderr: str

    @property
    def succeeded(self) -> bool:
        return self.exit_code == 0


@dataclass
class CompilerConfig:
    compiler_path: Path
    project_root: Path
    cases_dir: Path
    expected_dir: Path
    artifacts_dir: Path
    keep_artifacts: bool
    default_args: tuple[str, ...]

    def resolve_case_path(self, *parts: str | Path) -> Path:
        return self.cases_dir.joinpath(*map(Path, parts))

    def build_command(
        self,
        inputs: str | Path | list[str | Path] | tuple[str | Path, ...],
        *args: str,
    ) -> tuple[str, ...]:
        normalized_inputs = normalize_inputs(inputs)

        return (
            str(self.compiler_path),
            *self.default_args,
            *args,
            *(str(path) for path in normalized_inputs),
        )

    def run(
        self,
        inputs: str | Path | list[str | Path] | tuple[str | Path, ...],
        *args: str,
        cwd: Path | None = None,
    ) -> RunResult:
        command = self.build_command(inputs, *args)

        if cwd is not None and not cwd.is_dir():
            raise ValueError(f"cwd must be a directory, got {cwd}")

        completed = subprocess.run(
            command,
            cwd=cwd or self.project_root,
            capture_output=True,
            text=True,
            check=False,
        )

        return RunResult(
            command=command,
            exit_code=completed.returncode,
            stdout=completed.stdout,
            stderr=completed.stderr,
        )

    def run_case(
        self,
        case: CaseName,
        *args: str,
        cwd: Optional[Path] = None,
        name: Optional[str] = None,
    ) -> RunResult:
        normalized_inputs = normalize_inputs(case)
        normalized_name = normalize_case_name(case) if name is None else name
        case_paths = tuple(
            path
            if path.is_absolute()
            else self.cases_dir / normalize_file_name(path, ".pr")
            for path in normalized_inputs
        )
        artifacts_dir = self.artifacts_dir / normalized_name
        os.makedirs(artifacts_dir, exist_ok=True)
        return self.run(
            case_paths,
            "--name",
            normalized_name,
            "--output",
            str(artifacts_dir),
            *args,
            cwd=cwd,
        )

    def run_clang(
        self, case: CaseName, *args: str, cwd: Optional[Path] = None
    ) -> RunResult:
        normalized_inputs = normalize_inputs(case)
        normalized_name = normalize_case_name(case)
        case_paths = tuple(
            path
            if path.is_absolute()
            else self.cases_dir / normalize_file_name(path, ".cpp")
            for path in normalized_inputs
        )
        artifacts_dir = self.artifacts_dir / normalized_name
        os.makedirs(artifacts_dir, exist_ok=True)
        return self.run(
            case_paths,
            *args,
            cwd=cwd,
        )


def normalize_inputs(inputs: CaseName) -> tuple[Path, ...]:
    if isinstance(inputs, (str, Path)):
        values = [inputs]
    else:
        values = list(inputs)

    return tuple(value if isinstance(value, Path) else Path(value) for value in values)


def normalize_case_name(inputs: CaseName) -> str:
    if isinstance(inputs, (str, Path)):
        values = [inputs]
    else:
        values = list(inputs)

    if len(values) != 1:
        raise ValueError("If using more than one input, provide a name for the case")

    value = values[0]

    if isinstance(value, Path):
        return value.stem
    else:
        return Path(value).stem


def normalize_file_name(value: Path, extension: str) -> Path:
    return value if value.name.endswith(extension) else Path(f"{value}{extension}")


def assert_success(result: RunResult) -> None:
    assert result.exit_code == 0, (
        f"Expected command to succeed, but it exited with code {result.exit_code}.\n"
        f"Command: {' '.join(result.command)}\n"
        f"stdout:\n{result.stdout}\n"
        f"stderr:\n{result.stderr}"
    )


def assert_exit_code(result: RunResult, exit_code: int) -> None:
    assert result.exit_code == exit_code, (
        f"Expected exit code {exit_code}, but got {result.exit_code}.\n"
        f"Command: {' '.join(result.command)}\n"
        f"stdout:\n{result.stdout}\n"
        f"stderr:\n{result.stderr}"
    )


def assert_stdout(run: RunResult, expected: str) -> None:
    assert run.stdout == expected, (
        f"Expected stdout to be:\n{expected}\n"
        f"But got:\n{run.stdout}\n"
        f"Command: {' '.join(run.command)}\n"
        f"stderr:\n{run.stderr}"
    )


def run_output_executable(
    file: str | Path, *args: str, cwd: Optional[Path] = None
) -> RunResult:
    command = (str(file), *args)
    completed = subprocess.run(
        command,
        cwd=cwd,
        capture_output=True,
        text=True,
        check=False,
    )

    return RunResult(
        command=command,
        exit_code=completed.returncode,
        stdout=completed.stdout,
        stderr=completed.stderr,
    )
