#!/usr/bin/env python3
"""Radeon City CLI setup for the experimental Linux edition."""

import argparse
import hashlib
import os
from pathlib import Path
import shutil
import stat
import subprocess
import sys
import tempfile
import zipfile


ROOT = Path(__file__).resolve().parent
RUNTIME_NAME = "Sherex-AMD-2.5.28"
ZIP_NAME = RUNTIME_NAME + "-win64.zip"
ZIP_SIZE = 418_404_813
ZIP_SHA256 = "dcb5388e2999ce4a3df2cf6da3d2ab4a8e2029ad244e8b0a176092aec5370226"
CORE_SHA256 = "61ef5c6e30f9d2af7a01acf39fc4961d544ff7d7fc387ae428dcd05f8193b0ad"
SHADERS = "shader-replace-amd-wide"
PORTABLE_FILES = {"vodka.exe", "README.md", "CHANGELOG-VODKA.md", "LICENSE.txt", "SDL3.dll",
                  "licenses", "licencas", SHADERS, "fsr"}
UPSTREAM_SCRIPTS = {
    "common.sh": "eba8b11a6f623540325abd683b6bd870b2cf4028e00c600ed5b0b49a453dfa7a",
    "setup.sh": "222188ff6b5718d5c8c45e0ca9a903d4199fcbd3b1cb64a28e55de051d895f08",
    "run.sh": "6332d4381f186ba72ee36307d2f820c9c2b08c0c8cfb078a89d61b08bdb9ba2a",
}
PROFILE = {
    "LARP_RESOLUTION": "1920x1080",
    "LARP_UPSCALER": "fsr",
    "LARP_FSR_VERSION": "4",
    "LARP_UPSCALER_SCALE": "0.77",
    "LARP_TEXTURE_DETAIL": "0",
    "LARP_DRAW_SCALE": "0.75",
    "LARP_CROWD_DENSITY": "0.75",
    "LARP_TRAFFIC_DENSITY": "0.75",
    "LARP_RT": "hardware",
    "LARP_FRAME_GENERATION": "0",
    "LARP_FRAME_RATE": "30",
    "LARP_POOL_LIMIT": "cenas",
    "LARP_VRAM_RESERVE_PCT": "85",
    "LARP_MEM_LOG": "1",
    "LARP_PERF_OVERLAY": "1",
    "LARP_LOG": "info",
}
RUNTIME_ARGS = ["--console", "series-s", "--card-budget", "6500", "--stream-budget", "2800"]


def validate_runtime(runtime):
    required = (
        runtime / "vodka.exe",
        runtime / "fsr" / "amd_fidelityfx_loader_dx12.dll",
        runtime / "fsr" / "amd_fidelityfx_upscaler_dx12.dll",
    )
    for path in required:
        if path.resolve() != path or not path.is_file() or path.stat().st_size == 0:
            raise ValueError(f"Arquivo de runtime ausente ou inválido em {path}")
    digest = hashlib.sha256()
    with required[0].open("rb") as core:
        for block in iter(lambda: core.read(1024 * 1024), b""):
            digest.update(block)
    if digest.hexdigest() != CORE_SHA256:
        raise ValueError("vodka.exe diverge do SHA-256 do Sherex AMD 2.5.28. Importe o ZIP oficial.")
    shader_dir = runtime / SHADERS
    if shader_dir.resolve() != shader_dir or not any(path.is_file() for path in shader_dir.glob("*.dxil")):
        raise ValueError(f"Shaders AMD ausentes ou inválidos em {shader_dir}")


def extract_release(staged_zip, staging):
    with zipfile.ZipFile(staged_zip) as archive:
        members = archive.infolist()
        paths = set()
        portable_members = []
        if sum(info.file_size for info in members) > 3 * 1024**3:
            raise ValueError("O ZIP excede o tamanho máximo de extração.")
        for info in members:
            name = info.orig_filename
            parts = (name[:-1] if info.is_dir() else name).split("/")
            mode = stat.S_IFMT(info.external_attr >> 16)
            valid_types = (0, stat.S_IFDIR) if info.is_dir() else (0, stat.S_IFREG)
            if (parts[0] != RUNTIME_NAME or any(part in ("", ".", "..") for part in parts)
                    or any(char in name for char in "\\:\x00\r\n") or mode not in valid_types):
                raise ValueError(f"Entrada inválida no ZIP {name!r}")
            path = tuple(part.casefold() for part in parts)
            if path in paths:
                raise ValueError(f"Entrada repetida no ZIP {name!r}")
            paths.add(path)
            if len(parts) > 1 and parts[1] in PORTABLE_FILES:
                portable_members.append(info)
        archive.extractall(staging, members=portable_members)


def import_runtime(source, runtime):
    import fcntl

    if not source.is_file() or source.stat().st_size != ZIP_SIZE:
        raise ValueError(f"Selecione o ZIP completo da versão 2.5.28 ({ZIP_NAME}).")
    runtime.parent.mkdir(exist_ok=True)
    if runtime.parent.resolve() != runtime.parent:
        raise ValueError(f"A pasta de runtime precisa estar dentro do kit em {runtime.parent}")
    lock_file = runtime.parent / ".importacao.lock"
    with os.fdopen(os.open(lock_file, os.O_WRONLY | os.O_CREAT | os.O_NOFOLLOW, 0o600), "wb") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        if runtime.exists() or runtime.is_symlink():
            raise ValueError(f"Já existe uma instalação em {runtime}. Para manter as duas, extraia outro kit.")
        with tempfile.TemporaryDirectory(prefix=".importacao-", dir=runtime.parent) as directory:
            staging = Path(directory)
            staged_zip = staging / ZIP_NAME
            digest = hashlib.sha256()
            remaining = ZIP_SIZE
            with source.open("rb") as incoming, staged_zip.open("xb") as snapshot:
                while remaining:
                    block = incoming.read(min(remaining, 1024 * 1024))
                    if not block:
                        break
                    snapshot.write(block)
                    digest.update(block)
                    remaining -= len(block)
                if remaining or incoming.read(1) or digest.hexdigest() != ZIP_SHA256:
                    raise ValueError("SHA-256 do ZIP inválido. Baixe o pacote completo da release oficial.")
            extract_release(staged_zip, staging)
            installed = staging / RUNTIME_NAME
            validate_runtime(installed)
            scripts = installed / "linux"
            scripts.mkdir(exist_ok=True)
            for name, expected in UPSTREAM_SCRIPTS.items():
                script = (ROOT / "linux" / name).read_bytes()
                if hashlib.sha256(script).hexdigest() != expected:
                    raise ValueError(f"O script do kit diverge da revisão upstream em linux/{name}")
                (scripts / name).write_bytes(script)
            installed.rename(runtime)
    print(f"Sherex AMD 2.5.28 conferido e importado em {runtime}")


def runner_env(runtime, headroom):
    state = ROOT / "estado"
    data = state / "saves"
    cache = state / "cache"
    prefix = state / "prefixo-proton"
    for path in (runtime, state, data, cache, prefix):
        if path.resolve() != path:
            raise ValueError(f"Use uma pasta local do kit, sem links, em {path}")

    # Keep the test profile and state independent of another launcher session.
    env = {
        key: value for key, value in os.environ.items()
        if not key.startswith(("LARP_", "STEAM_COMPAT_"))
    }
    env.update(PROFILE)
    env.update({
        "GAMEID": "umu-default",
        "VODKA_EXPECTED_CORE": str(runtime / "vodka.exe"),
        "VODKA_RUNNER": "proton",
        "WINEPREFIX": str(prefix),
        "LARP_LINUX_DATA": str(data),
        "LARP_LINUX_CACHE": str(cache),
        "LARP_SHADER_REPLACE": str(runtime / SHADERS),
        "LARP_FSR_PATH": str(runtime / "fsr"),
        "LARP_CARD_HEADROOM_MB": str(headroom),
    })
    return env


def run_command(args, runtime):
    validate_runtime(runtime)
    bash = shutil.which("bash")
    if not bash:
        raise ValueError("Instale Bash com o gerenciador de pacotes da distribuição.")
    env = runner_env(runtime, getattr(args, "folga_vram", 640))
    if args.command in ("checar", "compilador"):
        script = "setup.sh"
        script_args = ["--check" if args.command == "checar" else "--install-compiler"]
    else:
        script = "run.sh"
        game = str(args.jogo.expanduser().resolve(strict=True))
        script_args = (["--print-env"] if args.command == "previa" else []) + [game, "--"] + RUNTIME_ARGS
        if args.command == "previa":
            for key in (*PROFILE, "LARP_CARD_HEADROOM_MB"):
                print(f"{key}={env[key]}", flush=True)
    script_path = runtime / "linux" / script
    for name in dict.fromkeys(("common.sh", script)):
        path = script_path.with_name(name)
        if path.resolve() != path or not path.is_file():
            raise ValueError(f"Script ausente ou alterado em {path}. Importe o ZIP em outra cópia do kit.")
        if hashlib.sha256(path.read_bytes()).hexdigest() != UPSTREAM_SCRIPTS[name]:
            raise ValueError(f"O SHA-256 do script diverge em {path}. Importe o ZIP em outra cópia do kit.")
    result = subprocess.run([bash, str(script_path), *script_args], env=env, check=False)
    return result.returncode if result.returncode >= 0 else 128 - result.returncode


def main():
    parser = argparse.ArgumentParser(description="Radeon City experimental para Linux com Sherex AMD 2.5.28.")
    commands = parser.add_subparsers(dest="command", required=True)
    importar = commands.add_parser("importar", help="verificar o ZIP oficial e instalar o runtime no kit")
    importar.add_argument("zip", type=Path)
    commands.add_parser("checar", help="verificar arquivos e dependências locais")
    commands.add_parser("compilador", help="baixar o compilador D3D do SDK oficial com verificação de hash")
    for command, description in (("previa", "mostrar o plano sem iniciar o runtime"),
                                 ("jogar", "iniciar com umu e Proton")):
        run = commands.add_parser(command, help=description)
        run.add_argument("jogo", type=Path, help="pasta do jogo ou caminho para seu executável")
        run.add_argument("--folga-vram", type=int, choices=(512, 640), default=640,
                         help="folga de VRAM em MiB para comparação A/B (padrão 640)")
    args = parser.parse_args()
    if sys.platform != "linux" or os.uname().machine != "x86_64":
        parser.exit(1, "Este kit requer Linux x86-64.\n")
    runtime = ROOT / "runtime" / RUNTIME_NAME
    try:
        if args.command == "importar":
            import_runtime(args.zip.expanduser(), runtime)
            return 0
        if not runtime.is_dir():
            raise ValueError(f"Importe {ZIP_NAME} antes de usar este comando.")
        return run_command(args, runtime)
    except KeyboardInterrupt:
        parser.exit(130, "Operação interrompida.\n")
    except (OSError, RuntimeError, ValueError, zipfile.BadZipFile) as error:
        parser.exit(1, f"Radeon City: {error}\n")


if __name__ == "__main__":
    sys.exit(main())
